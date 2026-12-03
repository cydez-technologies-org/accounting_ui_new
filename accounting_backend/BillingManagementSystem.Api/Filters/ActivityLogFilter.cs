using System.Reflection;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BillingManagementSystem.Api.Filters
{
    public class ActivityLogActionFilter : IAsyncActionFilter
    {
        private readonly IActivityLogService _activityLogService;

        // Map controller+action to user-friendly descriptions
        private static readonly Dictionary<string, (string Action, string Description)> ActionMap = new(StringComparer.OrdinalIgnoreCase)
        {
            // Sales
            { "Pos.ProcessSale", ("CreateSale", "Created a new sale") },
            { "Pos.UpdateSale", ("UpdateSale", "Updated a sale") },
            { "Pos.DeleteSale", ("DeleteSale", "Deleted a sale") },
            { "Pos.QuickBill", ("QuickBill", "Created a quick bill") },
            { "Invoice.Create", ("CreateInvoice", "Created a new invoice") },
            { "Invoice.Update", ("UpdateInvoice", "Updated an invoice") },
            { "Invoice.Delete", ("DeleteInvoice", "Deleted an invoice") },
            { "Invoice.BulkDelete", ("BulkDeleteInvoice", "Bulk deleted invoices") },

            // Purchase
            { "Purchase.Create", ("CreatePurchase", "Created a new purchase") },
            { "Purchase.Update", ("UpdatePurchase", "Updated a purchase") },
            { "Purchase.Delete", ("DeletePurchase", "Deleted a purchase") },
            { "PurchaseOrder.Create", ("CreatePurchaseOrder", "Created a purchase order") },
            { "PurchaseOrder.Update", ("UpdatePurchaseOrder", "Updated a purchase order") },
            { "PurchaseOrder.Delete", ("DeletePurchaseOrder", "Deleted a purchase order") },
            { "PurchaseReturn.Create", ("CreatePurchaseReturn", "Created a purchase return") },
            { "PurchaseReturn.Update", ("UpdatePurchaseReturn", "Updated a purchase return") },
            { "PurchaseReturn.Delete", ("DeletePurchaseReturn", "Deleted a purchase return") },

            // Items
            { "Items.Create", ("CreateItem", "Created a new item") },
            { "Items.Update", ("UpdateItem", "Updated an item") },
            { "Items.Delete", ("DeleteItem", "Deleted an item") },

            // Customers
            { "Customer.Create", ("CreateCustomer", "Created a new customer") },
            { "Customer.Update", ("UpdateCustomer", "Updated a customer") },
            { "Customer.Delete", ("DeleteCustomer", "Deleted a customer") },

            // Vendors
            { "Vendor.Create", ("CreateVendor", "Created a new vendor") },
            { "Vendor.Update", ("UpdateVendor", "Updated a vendor") },
            { "Vendor.Delete", ("DeleteVendor", "Deleted a vendor") },

            // Users
            { "Account.CreateUser", ("CreateUser", "Created a new user") },
            { "Account.UpdateUser", ("UpdateUser", "Updated a user") },
            { "Account.DeleteUser", ("DeleteUser", "Deleted a user") },
            { "Account.ChangePassword", ("ChangePassword", "Changed password") },

            // Ledger
            { "Ledger.Create", ("CreateLedger", "Created a new ledger") },
            { "Ledger.Update", ("UpdateLedger", "Updated a ledger") },
            { "Ledger.Delete", ("DeleteLedger", "Deleted a ledger") },

            // Categories
            { "Category.Create", ("CreateCategory", "Created a new category") },
            { "Category.Update", ("UpdateCategory", "Updated a category") },
            { "Category.Delete", ("DeleteCategory", "Deleted a category") },

            // Manufacturer
            { "Manufacturer.Create", ("CreateManufacturer", "Created a new manufacturer") },
            { "Manufacturer.Update", ("UpdateManufacturer", "Updated a manufacturer") },
            { "Manufacturer.Delete", ("DeleteManufacturer", "Deleted a manufacturer") },

            // Price List
            { "PriceList.Create", ("CreatePriceList", "Created a new price list") },
            { "PriceList.Delete", ("DeletePriceList", "Deleted a price list") },

            // Customer Area
            { "CustomerArea.Create", ("CreateCustomerArea", "Created a new customer area") },
            { "CustomerArea.Update", ("UpdateCustomerArea", "Updated a customer area") },
            { "CustomerArea.Delete", ("DeleteCustomerArea", "Deleted a customer area") },

            // BOM
            { "BOM.Create", ("CreateBOM", "Created a new BOM") },
            { "BOM.Update", ("UpdateBOM", "Updated a BOM") },
            { "BOM.Delete", ("DeleteBOM", "Deleted a BOM") },

            // Production
            { "ProductionEntry.Create", ("CreateProduction", "Created a production entry") },
            { "ProductionEntry.Update", ("UpdateProduction", "Updated a production entry") },
            { "ProductionEntry.Delete", ("DeleteProduction", "Deleted a production entry") },

            // Sales Return
            { "SalesReturn.Create", ("CreateSalesReturn", "Created a sales return") },
            { "SalesReturn.Update", ("UpdateSalesReturn", "Updated a sales return") },
            { "SalesReturn.Delete", ("DeleteSalesReturn", "Deleted a sales return") },

            // Quotation
            { "Quotation.Create", ("CreateQuotation", "Created a quotation") },
            { "Quotation.Update", ("UpdateQuotation", "Updated a quotation") },
            { "Quotation.Delete", ("DeleteQuotation", "Deleted a quotation") },

            // Inventory
            { "OpeningStock.Create", ("CreateOpeningStock", "Added opening stock") },
            { "StockAdjustment.Create", ("StockAdjustment", "Performed stock adjustment") },
            { "ReceiptNote.Create", ("CreateReceiptNote", "Created a receipt note") },
            { "ReceiptNote.Update", ("UpdateReceiptNote", "Updated a receipt note") },
            { "ReceiptNote.Delete", ("DeleteReceiptNote", "Deleted a receipt note") },
            { "DeliveryNote.Create", ("CreateDeliveryNote", "Created a delivery note") },
            { "DeliveryNote.Update", ("UpdateDeliveryNote", "Updated a delivery note") },
            { "DeliveryNote.Delete", ("DeleteDeliveryNote", "Deleted a delivery note") },

            // Vouchers
            { "PaymentVoucher.Create", ("CreatePaymentVoucher", "Created a payment voucher") },
            { "PaymentVoucher.Update", ("UpdatePaymentVoucher", "Updated a payment voucher") },
            { "PaymentVoucher.Delete", ("DeletePaymentVoucher", "Deleted a payment voucher") },
            { "ReceiptVoucher.Create", ("CreateReceiptVoucher", "Created a receipt voucher") },
            { "ReceiptVoucher.Update", ("UpdateReceiptVoucher", "Updated a receipt voucher") },
            { "ReceiptVoucher.Delete", ("DeleteReceiptVoucher", "Deleted a receipt voucher") },

            // Settings
            { "Store.UpdateSettings", ("UpdateSettings", "Updated store settings") },
            { "Branch.Create", ("CreateBranch", "Created a new branch") },

            // KOT
            { "KotSale.GenerateKot", ("GenerateKOT", "Generated a KOT order") },
            { "KotSale.SettleKot", ("SettleKOT", "Settled a KOT order") },

            // CRM - Masters only (lead/task/proposal/interaction are logged explicitly with leadId)
            { "Crm.CreateLeadStage", ("CreateCrmLeadStage", "Created a CRM lead stage") },
            { "Crm.UpdateLeadStage", ("UpdateCrmLeadStage", "Updated a CRM lead stage") },
            { "Crm.DeleteLeadStage", ("DeleteCrmLeadStage", "Deleted a CRM lead stage") },
            { "Crm.CreateLeadPriority", ("CreateCrmLeadPriority", "Created a CRM lead priority") },
            { "Crm.UpdateLeadPriority", ("UpdateCrmLeadPriority", "Updated a CRM lead priority") },
            { "Crm.DeleteLeadPriority", ("DeleteCrmLeadPriority", "Deleted a CRM lead priority") },
            { "Crm.CreateLeadStatus", ("CreateCrmLeadStatus", "Created a CRM lead status") },
            { "Crm.UpdateLeadStatus", ("UpdateCrmLeadStatus", "Updated a CRM lead status") },
            { "Crm.DeleteLeadStatus", ("DeleteCrmLeadStatus", "Deleted a CRM lead status") },
            { "Crm.CreateProposalStage", ("CreateCrmProposalStage", "Created a CRM proposal stage") },
            { "Crm.UpdateProposalStage", ("UpdateCrmProposalStage", "Updated a CRM proposal stage") },
            { "Crm.DeleteProposalStage", ("DeleteCrmProposalStage", "Deleted a CRM proposal stage") },
            { "Crm.CreateCrmProduct", ("CreateCrmProduct", "Created a CRM product") },
            { "Crm.UpdateCrmProduct", ("UpdateCrmProduct", "Updated a CRM product") },
            { "Crm.UpdateCrmProductCategory", ("UpdateCrmProductCategory", "Updated a CRM product category") },
            { "Crm.DeleteCrmProductCategory", ("DeleteCrmProductCategory", "Deleted a CRM product category") },
        };

        // Actions to skip logging (read-only operations)
        private static readonly HashSet<string> SkipMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "GET"
        };

        // Controllers excluded from generic write logging (auth flows, reports, lookups).
        private static readonly HashSet<string> SkipControllers = new(StringComparer.OrdinalIgnoreCase)
        {
            "Account", "Reports", "StatementOfAccount", "StateAndDistrict",
            "SuperAdminDashboard", "DealerDashboard", "DealerSalesReport",
            "ActivityLog", "AppVersion", "WindowsExe"
        };

        // Action-name prefixes that indicate a non-mutating operation even on POST/PUT.
        private static readonly string[] ReadLikeActionPrefixes =
        {
            "Get", "List", "Search", "Filter", "Export", "Download", "Print",
            "Preview", "Report", "Validate", "Check", "Lookup", "Fetch", "View",
            "Calculate", "Login", "Logout", "Refresh", "Verify", "Resend"
        };

        // Maps action-name prefixes to a friendly action verb and past tense for descriptions.
        private static readonly (string Prefix, string Verb, string Past)[] WriteActionVerbs =
        {
            ("Create", "Create", "Created"),
            ("Add", "Create", "Created"),
            ("Register", "Create", "Created"),
            ("Update", "Update", "Updated"),
            ("Edit", "Update", "Updated"),
            ("Modify", "Update", "Updated"),
            ("Save", "Update", "Updated"),
            ("Upsert", "Update", "Updated"),
            ("Toggle", "Update", "Updated"),
            ("Set", "Update", "Updated"),
            ("Delete", "Delete", "Deleted"),
            ("Remove", "Delete", "Deleted"),
            ("BulkDelete", "BulkDelete", "Bulk deleted"),
            ("Cancel", "Cancel", "Cancelled"),
            ("Approve", "Approve", "Approved"),
            ("Reject", "Reject", "Rejected"),
            ("Settle", "Settle", "Settled"),
            ("Convert", "Convert", "Converted"),
            ("Generate", "Generate", "Generated"),
            ("Assign", "Assign", "Assigned"),
            ("Import", "Import", "Imported"),
            ("Upload", "Upload", "Uploaded"),
            ("Close", "Close", "Closed"),
            ("Open", "Open", "Opened"),
            ("Complete", "Complete", "Completed")
        };

        // Unique identifier property names to extract from response bodies
        private static readonly string[] IdentifierProperties =
        {
            "BillNo", "InvoiceNumber", "OrderNumber", "ReturnNumber",
            "VoucherNo", "QuotationNo", "RNNumber"
        };

        public ActivityLogActionFilter(IActivityLogService activityLogService)
        {
            _activityLogService = activityLogService;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var result = await next();

            // Never let activity logging break a request
            try
            {
                // Skip GET requests
                if (SkipMethods.Contains(context.HttpContext.Request.Method))
                    return;

                // Skip if action threw an exception
                if (result.Exception != null)
                    return;

                // Skip error responses
                if (result.Result is ObjectResult objResult && objResult.StatusCode.HasValue && objResult.StatusCode >= 300)
                    return;

                // Skip if user is not authenticated
                if (context.HttpContext.User?.Identity?.IsAuthenticated != true)
                    return;

                var controllerName = context.RouteData.Values["controller"]?.ToString() ?? "";
                var actionName = context.RouteData.Values["action"]?.ToString() ?? "";
                var key = $"{controllerName}.{actionName}";

                if (ActionMap.TryGetValue(key, out var mapped))
                {
                    var entityId = ExtractEntityId(result.Result, context);

                    var description = mapped.Description;
                    if (!string.IsNullOrEmpty(entityId))
                        description = $"{mapped.Description} -{entityId}";

                    // Optional change details stashed by services (e.g. PosService) for this request.
                    var items = context.HttpContext.Items;
                    var changes = items.TryGetValue("ActivityChanges", out var c) ? c as string : null;
                    var amountBefore = items.TryGetValue("ActivityAmountBefore", out var ab) ? ab as decimal? : null;
                    var amountAfter = items.TryGetValue("ActivityAmountAfter", out var aa) ? aa as decimal? : null;

                    await _activityLogService.LogAsync(mapped.Action, description, controllerName, entityId, changes, amountBefore, amountAfter);
                }
                else if (TryBuildGenericLog(controllerName, actionName, context.HttpContext.Request.Method, out var genAction, out var genDescription))
                {
                    var entityId = ExtractEntityId(result.Result, context);
                    var description = string.IsNullOrEmpty(entityId) ? genDescription : $"{genDescription} -{entityId}";
                    await _activityLogService.LogAsync(genAction, description, controllerName, entityId);
                }
            }
            catch
            {
                // Don't let logging failures break the request
            }
        }

        // Builds a log entry for any write action not explicitly mapped, so every mutating
        // endpoint is captured without maintaining a per-action map. Returns false to skip.
        private static bool TryBuildGenericLog(string controller, string action, string method, out string genAction, out string genDescription)
        {
            genAction = string.Empty;
            genDescription = string.Empty;

            if (string.IsNullOrEmpty(controller) || SkipControllers.Contains(controller))
                return false;

            // Skip read-like actions that may use POST (search, export, login, etc.).
            foreach (var prefix in ReadLikeActionPrefixes)
                if (action.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return false;

            var entity = SplitCamelCase(controller);

            // Prefer a verb derived from the action method name (e.g. "CancelOrder" -> Cancelled).
            foreach (var (Prefix, Verb, Past) in WriteActionVerbs)
            {
                if (action.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                {
                    genAction = $"{Verb}{controller}";
                    genDescription = $"{Past} {entity}";
                    return true;
                }
            }

            // Otherwise fall back to the HTTP method.
            switch (method.ToUpperInvariant())
            {
                case "POST":
                    genAction = $"Create{controller}";
                    genDescription = $"Created {entity}";
                    return true;
                case "PUT":
                case "PATCH":
                    genAction = $"Update{controller}";
                    genDescription = $"Updated {entity}";
                    return true;
                case "DELETE":
                    genAction = $"Delete{controller}";
                    genDescription = $"Deleted {entity}";
                    return true;
                default:
                    return false;
            }
        }

        // Inserts spaces before capital letters: "WastageNote" -> "Wastage Note".
        private static string SplitCamelCase(string value)
            => System.Text.RegularExpressions.Regex.Replace(value, "(?<=[a-z0-9])(?=[A-Z])", " ");

        private static string ExtractEntityId(IActionResult? actionResult, ActionExecutingContext context)
        {
            var responseValue = (actionResult as ObjectResult)?.Value;

            if (responseValue != null)
            {
                var id = FindIdentifier(responseValue);
                if (!string.IsNullOrEmpty(id)) return id;

                // Check common wrapper properties (e.g., { Data = ..., Message = ... })
                foreach (var wrapper in new[] { "Data", "Quotation" })
                {
                    var nested = GetRawProperty(responseValue, wrapper);
                    if (nested != null)
                    {
                        id = FindIdentifier(nested);
                        if (!string.IsNullOrEmpty(id)) return id;
                    }
                }
            }

            // Fallback to route values
            if (context.RouteData.Values.TryGetValue("billNo", out var billVal))
                return billVal?.ToString() ?? "";
            if (context.RouteData.Values.TryGetValue("id", out var idVal))
                return idVal?.ToString() ?? "";

            return "";
        }

        private static string? FindIdentifier(object obj)
        {
            foreach (var prop in IdentifierProperties)
            {
                var val = GetStringProperty(obj, prop);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            return null;
        }

        private static string? GetStringProperty(object obj, string name)
            => obj.GetType()
                .GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?.GetValue(obj)?.ToString();

        private static object? GetRawProperty(object obj, string name)
            => obj.GetType()
                .GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?.GetValue(obj);
    }
}
