using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using System.Linq;

namespace BillingManagementSystem.Infrastructure.Extensions
{
    public static class TenantQueryExtensions
    {
        public static IQueryable<SalesHeader> FilterByTenant(this IQueryable<SalesHeader> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            // If BranchId is null (Administrator), show all transactions in the store
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<PurchaseHeader> FilterByTenant(this IQueryable<PurchaseHeader> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<PurchaseOrderHeader> FilterByTenant(this IQueryable<PurchaseOrderHeader> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<PurchaseReturn> FilterByTenant(this IQueryable<PurchaseReturn> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<SalesReturnHeader> FilterByTenant(this IQueryable<SalesReturnHeader> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<DeliveryNote> FilterByTenant(this IQueryable<DeliveryNote> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<SalesReturn> FilterByTenant(this IQueryable<SalesReturn> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<ReceiptNote> FilterByTenant(this IQueryable<ReceiptNote> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<Item> FilterByTenant(this IQueryable<Item> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            // If BranchId is null (Administrator), show items from all branches in the store
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<Customer> FilterByTenant(this IQueryable<Customer> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<Salesman> FilterByTenant(this IQueryable<Salesman> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            // If BranchId is null (Administrator), show salesman from all branches in the store
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }
        
        public static IQueryable<Vendor> FilterByTenant(this IQueryable<Vendor> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            return query;
        }
        
        public static IQueryable<Category> FilterByTenant(this IQueryable<Category> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            return query;
        }
        
        public static IQueryable<Manufacturer> FilterByTenant(this IQueryable<Manufacturer> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            return query;
        }
        
        public static IQueryable<Ledger> FilterByTenant(this IQueryable<Ledger> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            // Show ledgers belonging to current store OR system-wide ledgers (StoreId = NULL)
            query = query.Where(x => x.StoreId == storeId.Value || x.StoreId == null);
            
            // If BranchId is null (Administrator), show all ledgers in the store
            if (branchId.HasValue)
            {
                // Show ledgers for current branch OR branch-wide ledgers (BranchId = NULL)
                query = query.Where(x => x.BranchId == branchId.Value || x.BranchId == null);
            }
            
            return query;
        }
        
        public static IQueryable<OpeningStock> FilterByTenant(this IQueryable<OpeningStock> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            // If BranchId is null (Administrator), show opening stock from all branches in the store
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<QuotationHeader> FilterByTenant(this IQueryable<QuotationHeader> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            // If BranchId is null (Administrator), show quotations from all branches in the store
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        /// <summary>
        /// Filter Branch entities by the current tenant's StoreId.
        /// Users should only see branches belonging to their store.
        /// </summary>
        public static IQueryable<Branch> FilterByTenant(this IQueryable<Branch> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            return query;
        }

        public static IQueryable<AccountGroup> FilterByTenant(this IQueryable<AccountGroup> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            // Include both default groups (StoreId = null) and tenant-specific groups
            query = query.Where(x => x.StoreId == null || x.StoreId == storeId.Value);
            
            return query;
        }

        public static IQueryable<PaymentVoucher> FilterByTenant(this IQueryable<PaymentVoucher> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<ReceiptVoucher> FilterByTenant(this IQueryable<ReceiptVoucher> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();
            
            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }
            
            query = query.Where(x => x.StoreId == storeId.Value);
            
            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }
            
            return query;
        }

        public static IQueryable<RentalSaleHeader> FilterByTenant(this IQueryable<RentalSaleHeader> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }

        public static IQueryable<ServiceRegisterTemplate> FilterByTenant(this IQueryable<ServiceRegisterTemplate> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            return query;
        }

        public static IQueryable<ServiceRegisterEntry> FilterByTenant(this IQueryable<ServiceRegisterEntry> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // SECURITY: If no StoreId, return empty results to prevent data leak
            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            return query;
        }

        public static IQueryable<Recipe> FilterByTenant(this IQueryable<Recipe> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }

        public static IQueryable<DeliveryItemNote> FilterByTenant(this IQueryable<DeliveryItemNote> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }

        public static IQueryable<BOM> FilterByTenant(this IQueryable<BOM> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }

        public static IQueryable<ProductionEntry> FilterByTenant(this IQueryable<ProductionEntry> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }

        public static IQueryable<RoomType> FilterByTenant(this IQueryable<RoomType> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            return query;
        }

        public static IQueryable<Room> FilterByTenant(this IQueryable<Room> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }

        public static IQueryable<GuestCheckIn> FilterByTenant(this IQueryable<GuestCheckIn> query, ITenantService tenantService)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = tenantService.GetCurrentBranchId();

            if (!storeId.HasValue)
            {
                return query.Where(x => false);
            }

            query = query.Where(x => x.StoreId == storeId.Value);

            if (branchId.HasValue)
            {
                query = query.Where(x => x.BranchId == branchId.Value);
            }

            return query;
        }
    }
}
