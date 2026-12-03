# BillingManagementSystem — Infrastructure Overview

This document describes the project layout, key infrastructure components, DI patterns, and operational notes for the BillingManagementSystem solution.

## Solution layout (projects)
- BillingManagementSystem.Api
  - ASP.NET Core Web API project that exposes controllers and Swagger.
  - Responsible only for HTTP concerns (controllers, routing, model validation, filters).
  - Should be thin: controllers should call application/service layer DTO-based APIs and not perform domain mapping.

- BillingManagementSystem.Application (Services)
  - Application / Service layer where business logic lives.
  - Contains service interfaces and implementations, DTOs used by controllers, and mapping between domain entities and DTOs.
  - Responsible for orchestrating repositories and performing model-to-dto mapping so controllers remain thin.

- BillingManagementSystem.Domain (Entity / Domain)
  - Domain models, entity definitions and domain interfaces (e.g., repository interfaces).
  - No framework or persistence concerns here.

- BillingManagementSystem.Infrastructure
  - Persistence implementation: DbContext, EF Core configuration, repository implementations.
  - Identity configuration and ApplicationDbContext live here.
  - Implements domain interfaces defined in Domain project.

## Key conventions
- DTOs live in the Application/Services project under namespace BillingManagementSystem.Application.Dtos. Controllers must reference DTOs from the application layer (not the Api project DTOs).
- Application services expose and accept DTOs. Service implementations perform mapping to/from Domain.Models.
- Repositories return domain entities (Domain.Models.*). Services map those entities to DTOs for controllers.
- Dependency injection registrations for application services and repositories are centralised in an extension method (Extensions/ServiceCollectionExtensions.cs) and invoked from Program.cs.

## Notable domain entities added
- Category: simple lookup entity (Id, CategoryName). Used as FK from Item.
- Item: represents catalog items with fields like ItemCode, Barcode, ItemName, CategoryId (FK), PurchaseRate, SalesRate, Stock, Tax.
- Vendor, Salesman, Customer, Manufacturer: CRUD entities exist with repositories, services and controllers.
- Ledger: accounting ledger entity with enum Type (Asset, Income, Expense), Code, Title, Group, Balance.

Each of the above follows the repository -> service -> controller pattern and has corresponding DTOs in the Application project.

## DbContext
- ApplicationDbContext (in Infrastructure) exposes DbSet properties for all persisted entities, for example:
  - DbSet<Manufacturer> Manufacturers
  - DbSet<Customer> Customers
  - DbSet<Salesman> Salesmen
  - DbSet<Vendor> Vendors
  - DbSet<Ledger> Ledgers
  - DbSet<Category> Categories
  - DbSet<Item> Items

When you add new domain entities, add a DbSet<T> to the ApplicationDbContext and create an EF Core migration.

## Dependency Injection
- Register services and repositories via the IServiceCollection extension AddApplicationServices (BillingManagementSystem.Api/Extensions/ServiceCollectionExtensions.cs).
- Recent registrations include repositories and services for: Category, Item, Vendor, Salesman, Ledger, Customer, Manufacturer, and Account services.
- Example registrations:
  - services.AddScoped<IItemRepository, ItemRepository>();
  - services.AddScoped<IItemService, ItemService>();
  - services.AddScoped<ICategoryRepository, CategoryRepository>();
  - services.AddScoped<ICategoryService, CategoryService>();

## Account / Identity changes
- Identity is configured in Program.cs with AddIdentity<ApplicationUser, IdentityRole>() and .AddEntityFrameworkStores<ApplicationDbContext>().
- Registration behavior: when a user registers via POST /api/account/register they are assigned the "Staff" role by default; the registration DTO no longer accepts a role field from the client.
- Role management:
  - POST /api/account/init-roles will create the roles Administrator, Manager, and Staff.
  - POST /api/account/change-role accepts an email and target role (Administrator/Manager/Staff) and will remove current roles and assign the requested role. The AccountService exposes ChangeUserRoleAsync for this purpose.

## Password reset email flow
- The forgot-password flow generates an Identity password-reset token via UserManager.GeneratePasswordResetTokenAsync.
- Instead of returning the token in the response, the token is emailed to the user using an IEmailSender abstraction and a simple SMTP implementation (Infrastructure.Services.SmtpEmailSender).
- Configure SMTP settings in appsettings.Development.json or secure storage (user secrets / Key Vault):
  - Smtp: Host, Port, Username, Password, From, FromName, EnableSsl
  - AppSettings: ResetPasswordUrl (frontend link) to build the reset link in emails.

## API surface & controllers
- Controllers remain thin and work with DTOs from the Application layer. For example:
  - ItemsController -> uses IItemService and accepts CreateItemDto / UpdateItemDto
  - CategoryController -> uses ICategoryService
  - AccountController -> uses IAccountService and exposes init-roles, change-role, forgot-password, reset-password, register, login

## Persistence / EF Core
- ApplicationDbContext (in Infrastructure) configures the database and Identity tables.
- Connection string is configured in appsettings.json under `ConnectionStrings:DefaultConnection`.
- Run EF Core migrations from the Infrastructure project (or the startup project that includes the DbContext) using the CLI or Package Manager Console. Typical commands from solution root:
  - dotnet ef migrations add <Name> -p BillingManagementSystem.Infrastructure -s BillingManagementSystem.Api
  - dotnet ef database update -p BillingManagementSystem.Infrastructure -s BillingManagementSystem.Api

## JWT and tokens
- The project currently does not issue JWT access tokens on login. If you need JWT authentication, add a token-generation step in AccountService.LoginAsync and register JWT authentication in Program.cs.
- Password-reset tokens are generated by ASP.NET Identity and sent to users via email in the current implementation.

## Troubleshooting and tips
- If you change DTO contracts, update both service interfaces and implementations and verify controllers compile.
- When moving DTOs from Api to Application, update namespaces and references in controllers and services.
- Keep mapping logic in services — the services are the single source of truth for DTO shapes and translations to domain entities.
- For SMTP credentials use secrets (dotnet user-secrets) during development and a secure store in production.

## Locations to check for common changes
- Controllers: `BillingManagementSystem.Api/Controllers`
- Services & DTOs: `BillingManagementSystem.Application/Services` and `BillingManagementSystem.Application/Dtos`
- Domain models & interfaces: `BillingManagementSystem.Domain/Models` and `BillingManagementSystem.Domain/Interfaces`
- Infrastructure: `BillingManagementSystem.Infrastructure/` (DbContext, repositories, email sender)
- DI extension: `BillingManagementSystem.Api/Extensions/ServiceCollectionExtensions.cs`

---
This document is intended to be placed next to the solution file so contributors can quickly understand where to make changes and where responsibilities live.
