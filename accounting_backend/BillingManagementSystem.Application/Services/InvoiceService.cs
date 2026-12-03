using BillingManagementSystem.Application.Dtos.Invoice;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class InvoiceService : IInvoiceService
    {
        private readonly BillingManagementSystem.Infrastructure.ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public InvoiceService(BillingManagementSystem.Infrastructure.ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        private static decimal RecalculateTotal(BillingManagementSystem.Domain.Models.SalesHeader h)
        {
            if (h.SalesItems == null || h.SalesItems.Count == 0)
                return h.Total ?? 0m;

            decimal total = 0m;
            foreach (var i in h.SalesItems)
            {
                var salesInclusive = i.Item?.SalesInclusive ?? (i.GstType == "Inclusive");
                var gross = i.Rate * i.Quantity;
                var baseAmt = salesInclusive ? Math.Round(gross / (1 + i.TaxPercent / 100m), 2) : gross;
                var discAmt = Math.Round(baseAmt * (i.DiscountPercent / 100m), 2);
                var taxable = Math.Round(baseAmt - discAmt, 2);
                var lineTax = Math.Round(taxable * i.TaxPercent / 100m, 2);
                total += Math.Round(taxable + lineTax, 2);
            }
            total = Math.Round(total, 2);
            if (h.InvoiceDiscountPercent > 0m)
                total = Math.Round(total * (1 - h.InvoiceDiscountPercent / 100m), 2);
            return total;
        }

        /// <summary>
        /// Filters by payment method. Null/empty or "All" means no filter.
        /// "Split Payment" also matches "Other" (frontend may save split payments as either).
        /// Comparison is case-insensitive since some flows store e.g. "CASH".
        /// </summary>
        private static IQueryable<BillingManagementSystem.Domain.Models.SalesHeader> ApplyPaymentMethodFilter(
            IQueryable<BillingManagementSystem.Domain.Models.SalesHeader> query, string? paymentMethod)
        {
            if (string.IsNullOrWhiteSpace(paymentMethod))
                return query;

            var pm = paymentMethod.Trim().ToUpper();
            if (pm == "ALL")
                return query;

            if (pm == "SPLIT PAYMENT" || pm == "OTHER")
                return query.Where(h => h.PaymentMethod != null &&
                    (h.PaymentMethod.ToUpper() == "SPLIT PAYMENT" || h.PaymentMethod.ToUpper() == "OTHER"));

            return query.Where(h => h.PaymentMethod != null && h.PaymentMethod.ToUpper() == pm);
        }

        public async Task<IEnumerable<InvoiceDto>> GetAllAsync(int? branchId = null, DateTime? fromDate = null, DateTime? toDate = null, string? paymentMethod = null, int? vendorId = null)
        {
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var query = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(h => h.Status != InvoiceStatus.Cancelled)
                .AsQueryable();

            // Vendor filter (POS sales made to a vendor)
            if (vendorId.HasValue && vendorId.Value > 0)
            {
                query = query.Where(h => h.VendorId == vendorId.Value);
            }

            if (branchId.HasValue && branchId.Value > 0)
            {
                query = query.Where(h => h.BranchId == branchId.Value);
            }

            if (fromDate.HasValue)
            {
                var from = fromDate.Value.Date;
                query = query.Where(h => (h.BillDates ?? h.InvoiceDate ?? h.CreatedAt) >= from);
            }

            if (toDate.HasValue)
            {
                var to = toDate.Value.Date.AddDays(1);
                query = query.Where(h => (h.BillDates ?? h.InvoiceDate ?? h.CreatedAt) < to);
            }

            query = ApplyPaymentMethodFilter(query, paymentMethod);

            return await query
                .OrderByDescending(h => h.Id)
                .Select(h => new InvoiceDto
                {
                    Id = h.Id,
                    CustomerId = h.CustomerId ?? 0,
                    InvoiceNumber = h.BillNo ?? h.InvoiceNumber ?? string.Empty,
                    Date = (h.BillDates ?? h.InvoiceDate ?? now).ToString("yyyy-MM-ddTHH:mm:ss"),
                    TotalAmount = h.Total ?? 0m,
                    CustomerName = h.CustomerId != null
                        ? _db.Customers.Where(c => c.Id == h.CustomerId).Select(c => c.Name).FirstOrDefault()
                        : h.VendorId != null
                            ? _db.Vendors.Where(v => v.Id == h.VendorId).Select(v => v.VendorName).FirstOrDefault()
                            : null,
                    CustomerPhone = h.CustomerId != null
                        ? _db.Customers.Where(c => c.Id == h.CustomerId).Select(c => c.MobileNumber).FirstOrDefault()
                        : h.VendorId != null
                            ? _db.Vendors.Where(v => v.Id == h.VendorId).Select(v => v.MobileNumber).FirstOrDefault()
                            : null,
                    PaymentMethod = h.PaymentMethod,
                    BranchId = h.BranchId,
                    KotId = _db.KotHeaders
                        .Where(k => k.SalesHeaderId == h.Id && !k.MergedIntoKotId.HasValue)
                        .Select(k => (int?)k.Id)
                        .FirstOrDefault(),
                    TableName = _db.KotHeaders
                        .Where(k => k.SalesHeaderId == h.Id && !k.MergedIntoKotId.HasValue)
                        .Select(k => k.TableNo != null
                            ? _db.BranchTables
                                .Where(bt => bt.BranchId == h.BranchId && bt.TableNo == k.TableNo)
                                .Select(bt => bt.TableName)
                                .FirstOrDefault() ?? k.TableNo
                            : null)
                        .FirstOrDefault(),
                    CreatedAt = h.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ss")
                })
                .ToListAsync();
        }

        public async Task<IEnumerable<InvoiceDto>> GetByCustomerIdAsync(int customerId, int? branchId = null, DateTime? fromDate = null, DateTime? toDate = null, string? paymentMethod = null)
        {
            var now2 = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var query = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(h => h.Status != InvoiceStatus.Cancelled)
                .Where(h => h.CustomerId == customerId);

            if (branchId.HasValue && branchId.Value > 0)
            {
                query = query.Where(h => h.BranchId == branchId.Value);
            }

            if (fromDate.HasValue)
            {
                var from = fromDate.Value.Date;
                query = query.Where(h => (h.BillDates ?? h.InvoiceDate ?? h.CreatedAt) >= from);
            }

            if (toDate.HasValue)
            {
                var to = toDate.Value.Date.AddDays(1);
                query = query.Where(h => (h.BillDates ?? h.InvoiceDate ?? h.CreatedAt) < to);
            }

            query = ApplyPaymentMethodFilter(query, paymentMethod);

            return await query
                .OrderByDescending(h => h.Id)
                .Select(h => new InvoiceDto
                {
                    Id = h.Id,
                    CustomerId = h.CustomerId ?? 0,
                    InvoiceNumber = h.BillNo ?? h.InvoiceNumber ?? string.Empty,
                    Date = (h.BillDates ?? h.InvoiceDate ?? now2).ToString("yyyy-MM-ddTHH:mm:ss"),
                    TotalAmount = h.Subtotal ?? 0m,
                    CustomerName = _db.Customers.Where(c => c.Id == h.CustomerId).Select(c => c.Name).FirstOrDefault()
                        ?? _db.Vendors.Where(v => v.Id == h.VendorId).Select(v => v.VendorName).FirstOrDefault(),
                    CustomerPhone = _db.Customers.Where(c => c.Id == h.CustomerId).Select(c => c.MobileNumber).FirstOrDefault()
                        ?? _db.Vendors.Where(v => v.Id == h.VendorId).Select(v => v.MobileNumber).FirstOrDefault()
                })
                .ToListAsync();
        }

        public async Task<IEnumerable<InvoiceItemDto>> GetItemsByInvoiceIdAsync(int invoiceId)
        {
            var invoice = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.SalesItems)
                .ThenInclude(si => si.Item)
                .Include(h => h.SalesItems)
                .ThenInclude(si => si.Variant)
                .FirstOrDefaultAsync(h => h.Id == invoiceId);

            if (invoice?.SalesItems == null)
                return new List<InvoiceItemDto>();

            return invoice.SalesItems.Select(si => new InvoiceItemDto
            {
                Id = si.Id,
                InvoiceId = invoice.Id,
                ItemName = si.Item?.ItemName ?? si.CustomItemName ?? string.Empty,
                VariantId = si.VariantId,
                VariantName = si.VariantName ?? si.Variant?.Name,
                Multiplier = si.Multiplier,
                Quantity = si.Quantity,
                Rate = si.Rate,
                DiscountPercent = si.DiscountPercent,
                TaxPercent = si.TaxPercent,
                Tax = si.Tax,
                Amount = si.Amount
            }).ToList();
        }
    }
}
