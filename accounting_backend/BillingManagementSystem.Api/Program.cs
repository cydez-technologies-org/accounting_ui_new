// Pipeline test - Dec 3 2026
using BillingManagementSystem.Api.Extensions;
using BillingManagementSystem.Api.Middleware;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System.Text;

const string CorsPolicyName = "ClientApp";

// Configure Serilog early for startup logging
var logPath = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "log-.txt");

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File(
        logPath,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateBootstrapLogger();

try
{
Log.Information("Starting Billing Management System API");

var builder = WebApplication.CreateBuilder(args);

// Raise Kestrel's request body limit (default ~28.6MB) so large uploads (e.g. Windows exe builds) don't get aborted mid-transfer
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1_073_741_824; // 1 GB
});

// Serilog - read full config from appsettings
builder.Host.UseSerilog((context, services, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .WriteTo.File(
            logPath,
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30,
            outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}"));


// Add HttpClient factory for RazorpayService and other services
builder.Services.AddHttpClient();
// Memory Cache for permission caching
builder.Services.AddMemoryCache();

// HttpContextAccessor (needed for ActivityLogService)
builder.Services.AddHttpContextAccessor();

// SignalR
builder.Services.AddSignalR();

// Controllers
builder.Services.AddControllers(options =>
    {
        options.Filters.AddService<BillingManagementSystem.Api.Filters.ActivityLogActionFilter>();
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        options.JsonSerializerOptions.Converters.Add(new BillingManagementSystem.Api.Extensions.DecimalJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new BillingManagementSystem.Api.Extensions.DateTimeIstJsonConverter());
    });

// DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Identity (REQUIRED for UserManager & RoleManager)
builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// JWT Authentication
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("JWT SecretKey is not configured");
const string SessionRevokedReason = "SessionRevoked";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey))
    };

    // Custom error responses for authentication failures
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            // Allow SignalR to pass JWT via query string (required for WebSocket connections)
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            // Tokens issued to a device (mobile app) are only valid while that device's
            // session is active. A session ends when its refresh tokens are revoked:
            // password change on another device, "log out device", or re-login.
            // Tokens without a DeviceId claim (e.g. web) are not checked.
            var deviceId = context.Principal?.FindFirst(JwtTokenService.DeviceIdClaim)?.Value;
            if (string.IsNullOrEmpty(deviceId))
                return;

            var userId = context.Principal?.FindFirst("UserId")?.Value;
            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var sessionActive = await db.RefreshTokens
                .AsNoTracking()
                .AnyAsync(rt => rt.UserId == userId && rt.DeviceId == deviceId && !rt.IsRevoked);

            if (!sessionActive)
                context.Fail(SessionRevokedReason);
        },
        OnChallenge = context =>
        {
            // Skip the default logic
            context.HandleResponse();

            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";

            if (context.AuthenticateFailure?.Message == SessionRevokedReason)
            {
                context.Response.Headers["Session-Revoked"] = "true";
                return context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new
                {
                    error = "Unauthorized",
                    code = "SESSION_REVOKED",
                    message = "You have been logged out on this device. Please log in again.",
                    statusCode = 401
                }));
            }

            var errorMessage = "Authentication failed. ";
            if (context.Error == "invalid_token")
            {
                errorMessage += "The token is invalid.";
            }
            else if (context.ErrorDescription?.Contains("expired") == true)
            {
                errorMessage += "The token has expired.";
            }
            else if (string.IsNullOrEmpty(context.Request.Headers.Authorization))
            {
                errorMessage += "No authorization token was provided. Please login to get a valid token.";
            }
            else
            {
                errorMessage += "Please provide a valid JWT token.";
            }

            var result = System.Text.Json.JsonSerializer.Serialize(new
            {
                error = "Unauthorized",
                message = errorMessage,
                statusCode = 401
            });

            return context.Response.WriteAsync(result);
        },
        OnAuthenticationFailed = context =>
        {
            Console.WriteLine($"❌ JWT Authentication failed: {context.Exception.Message}");
            if (context.Exception.GetType() == typeof(SecurityTokenExpiredException))
            {
                context.Response.Headers.Add("Token-Expired", "true");
                Console.WriteLine($"❌ Token expired");
            }
            return Task.CompletedTask;
        }
    };
});

// Application services & repositories
builder.Services.AddApplicationServices();
builder.Services.AddScoped<ICrmService, CrmService>();

// Background services
builder.Services.AddHostedService<BillingManagementSystem.Api.Services.SubscriptionBackgroundService>();
builder.Services.AddHostedService<BillingManagementSystem.Api.Services.StorefrontPaymentBackgroundService>();

// CORS: trusted origins from appsettings + wildcard subdomain support
var trustedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "http://localhost:4200",
    "https://billing.cydeztechnologies.com",
    "https://web.interface360.in"
};

var configOrigins = builder.Configuration.GetSection("CorsOrigins").Get<string[]>();
if (configOrigins != null)
{
    foreach (var origin in configOrigins)
        trustedOrigins.Add(origin);
}

// Wildcard subdomains from appsettings (e.g., ".cydeztechnologies.com")
var wildcardDomains = builder.Configuration.GetSection("CorsWildcardDomains").Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        policy.SetIsOriginAllowed(origin =>
              {
                  if (trustedOrigins.Contains(origin)) return true;

                  if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                  {
                      var host = uri.Host.ToLowerInvariant();
                      if (host == "localhost") return true;

                      // Check wildcard domains (e.g., any *.cydeztechnologies.com)
                      foreach (var wildcard in wildcardDomains)
                      {
                          if (host.EndsWith(wildcard.ToLowerInvariant())) return true;
                      }
                  }

                  return false;
              })
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Swagger (UI)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    // Custom schema IDs to avoid conflicts between DTOs with same name in different namespaces
    c.CustomSchemaIds(type => type.FullName?.Replace("+", "."));
    
    c.MapType<IFormFile>(() => new Microsoft.OpenApi.Models.OpenApiSchema
    {
        Type = "string",
        Format = "binary"
    });
    
    // Add JWT Authentication to Swagger
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token in the text input below.",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Wire up IHttpContextAccessor for the DateTime JSON converter
BillingManagementSystem.Api.Extensions.DateTimeIstJsonConverter.HttpContextAccessor =
    app.Services.GetRequiredService<IHttpContextAccessor>();

// Ensure upload directories exist
var wwwRootPath = app.Environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
Directory.CreateDirectory(Path.Combine(wwwRootPath, "uploads"));
Directory.CreateDirectory(Path.Combine(wwwRootPath, "uploads", "items"));
Directory.CreateDirectory(Path.Combine(wwwRootPath, "uploads", "invoices"));
Directory.CreateDirectory(Path.Combine(wwwRootPath, "uploads", "documents"));
Directory.CreateDirectory(Path.Combine(wwwRootPath, "uploads", "plans"));
Directory.CreateDirectory(Path.Combine(wwwRootPath, "uploads", "windowsexe"));

// Swagger
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Billing Management API v1");
});

// Redirect root URL to Swagger UI
app.MapGet("/", context =>
{
    context.Response.Redirect("/swagger");
    return Task.CompletedTask;
});


app.UseSerilogRequestLogging();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

// Serve the uploaded Windows exe build as a forced download (attachment) rather than inline
app.UseStaticFiles(new Microsoft.AspNetCore.Builder.StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(
        Path.Combine(wwwRootPath, "uploads", "windowsexe")),
    RequestPath = "/downloads/windowsexe",
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.ContentType = "application/octet-stream";
        ctx.Context.Response.Headers.Append(
            "Content-Disposition", $"attachment; filename=\"{Path.GetFileName(ctx.File.Name)}\"");
    }
});

app.UseCors(CorsPolicyName);

// Domain-based distributor resolution (runs before auth so login can validate the domain)
app.UseMiddleware<DistributorDomainMiddleware>();

app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromMinutes(2)
});

app.UseAuthentication();

// Add Tenant Middleware after Authentication
app.UseMiddleware<TenantMiddleware>();

app.UseAuthorization();

app.MapControllers();
app.MapHub<BillingManagementSystem.Api.Hubs.OrderHub>("/hubs/orders");

// Auto-ensure schema: add ReceiptSettings.ShowOutstandingAmount column if missing.
// Idempotent; keeps the entity in sync with the manually-managed database schema.
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE Name = N'ShowOutstandingAmount'
      AND Object_ID = Object_ID(N'[dbo].[ReceiptSettings]')
)
BEGIN
    ALTER TABLE [dbo].[ReceiptSettings]
        ADD [ShowOutstandingAmount] bit NOT NULL
            CONSTRAINT [DF_ReceiptSettings_ShowOutstandingAmount] DEFAULT (1);
END");

        await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'TransportMode' AND Object_ID = Object_ID(N'[dbo].[QuotationHeaders]'))
    ALTER TABLE [dbo].[QuotationHeaders] ADD [TransportMode] nvarchar(100) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'VehicleNumber' AND Object_ID = Object_ID(N'[dbo].[QuotationHeaders]'))
    ALTER TABLE [dbo].[QuotationHeaders] ADD [VehicleNumber] nvarchar(50) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'DeliveryLocation' AND Object_ID = Object_ID(N'[dbo].[QuotationHeaders]'))
    ALTER TABLE [dbo].[QuotationHeaders] ADD [DeliveryLocation] nvarchar(255) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'DeliveryDate' AND Object_ID = Object_ID(N'[dbo].[QuotationHeaders]'))
    ALTER TABLE [dbo].[QuotationHeaders] ADD [DeliveryDate] datetime2 NULL;");

        await db.Database.ExecuteSqlRawAsync(@"
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'DeliveryCharge' AND Object_ID = Object_ID(N'[dbo].[SalesHeaders]'))
    ALTER TABLE [dbo].[SalesHeaders] ADD [DeliveryCharge] decimal(18,2) NOT NULL CONSTRAINT [DF_SalesHeaders_DeliveryCharge] DEFAULT (0);
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'DeliveryCharge' AND Object_ID = Object_ID(N'[dbo].[KotHeaders]'))
    ALTER TABLE [dbo].[KotHeaders] ADD [DeliveryCharge] decimal(18,2) NOT NULL CONSTRAINT [DF_KotHeaders_DeliveryCharge] DEFAULT (0);");
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "Schema ensure (ReceiptSettings / QuotationHeaders / DeliveryCharge columns) failed at startup");
    }
}

// Auto-backfill: assign uncategorized CRM products to the "CRM Products" category
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var storeIds = await db.Stores.Select(s => s.Id).ToListAsync();
        foreach (var sid in storeIds)
        {
            var crmCat = await db.Categories
                .FirstOrDefaultAsync(c => c.StoreId == sid && c.CategoryName == "CRM Products");
            if (crmCat == null)
            {
                crmCat = new Category { StoreId = sid, CategoryCode = "CRMPRD", CategoryName = "CRM Products" };
                db.Categories.Add(crmCat);
                await db.SaveChangesAsync();
            }
            var orphans = await db.CrmProducts
                .Where(p => p.StoreId == sid && p.IsActive && p.CategoryId == null)
                .ToListAsync();
            foreach (var p in orphans) p.CategoryId = crmCat.Id;
            if (orphans.Count > 0) await db.SaveChangesAsync();
        }
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "CRM product category backfill failed at startup");
    }
}

// Auto-backfill: ensure every existing branch has a default "Employee" ledger
using (var scope = app.Services.CreateScope())
{
    try
    {
        var ledgerService = scope.ServiceProvider.GetRequiredService<ILedgerService>();
        await ledgerService.EnsureAllEmployeeLedgersAsync();
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "Employee ledger backfill failed at startup");
    }
}

app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}