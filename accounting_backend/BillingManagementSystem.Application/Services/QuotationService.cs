using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Quotation;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class QuotationService : IQuotationService
    {
        private readonly IQuotationRepository _quotationRepository;
        private readonly ICustomerRepository _customerRepository;
        private readonly IItemRepository _itemRepository;
        private readonly ITenantService _tenantService;
        private readonly IEmailSender _emailSender;

        public QuotationService(
            IQuotationRepository quotationRepository,
            ICustomerRepository customerRepository, 
            IItemRepository itemRepository,
            ITenantService tenantService,
            IEmailSender emailSender)
        {
            _quotationRepository = quotationRepository;
            _customerRepository = customerRepository;
            _itemRepository = itemRepository;
            _tenantService = tenantService;
            _emailSender = emailSender;
        }

        public async Task<int> CreateQuotationAsync(CreateQuotationDto dto)
        {
            // Validate customer if provided
            if (dto.CustomerId.HasValue)
            {
                var customer = await _customerRepository.GetByIdAsync(dto.CustomerId.Value);
                if (customer == null)
                    throw new Exception($"Customer with ID {dto.CustomerId.Value} not found");
            }

            // Validate items
            if (dto.Items == null || dto.Items.Count == 0)
                throw new Exception("At least one item is required");

            foreach (var item in dto.Items)
            {
                var itemEntity = await _itemRepository.GetByIdAsync(item.ItemId);
                if (itemEntity == null)
                    throw new Exception($"Item with ID {item.ItemId} not found");

                if (item.Quantity <= 0)
                    throw new Exception($"Quantity must be greater than 0 for item {item.ItemId}");

                if (item.Rate < 0)
                    throw new Exception($"Rate cannot be negative for item {item.ItemId}");
            }

            // Generate unique quotation number
            string quotationNo = await GenerateQuotationNumberAsync();

            // Determine BranchId: use provided value or fallback to user's branch
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
            if (!branchId.HasValue)
                throw new Exception("BranchId is required. Please specify which branch this quotation belongs to.");

            var quotation = new QuotationHeader
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = branchId,
                CustomerId = dto.CustomerId,
                QuotationNo = quotationNo,
                QuotationDate = dto.QuotationDate,
                SubTotal = dto.SubTotal,
                TaxAmount = dto.TaxAmount,
                GrandTotal = dto.GrandTotal,
                Remarks = dto.Remarks,
                TransportMode = dto.TransportMode,
                VehicleNumber = dto.VehicleNumber,
                DeliveryLocation = dto.DeliveryLocation,
                DeliveryDate = dto.DeliveryDate,
                OpticalMode = dto.OpticalMode,
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                UpdatedByUserId = _tenantService.GetCurrentUserId(),
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                QuotationItems = dto.Items.Select(item => new QuotationItem
                {
                    ItemId = item.ItemId,
                    VariantId = item.VariantId,
                    Multiplier = item.Multiplier,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    Tax = item.Tax,
                    Amount = item.Amount
                }).ToList(),
                EyeRightSph = dto.EyeRight?.Sph,
                EyeRightCyl = dto.EyeRight?.Cyl,
                EyeRightAxis = dto.EyeRight?.Axis,
                EyeRightAdd = dto.EyeRight?.Add,
                EyeRightPrism = dto.EyeRight?.Prism,
                EyeRightPd = dto.EyeRight?.Pd,
                EyeLeftSph = dto.EyeLeft?.Sph,
                EyeLeftCyl = dto.EyeLeft?.Cyl,
                EyeLeftAxis = dto.EyeLeft?.Axis,
                EyeLeftAdd = dto.EyeLeft?.Add,
                EyeLeftPrism = dto.EyeLeft?.Prism,
                EyeLeftPd = dto.EyeLeft?.Pd,
                ReadingAddition = dto.ReadingAddition,
                TotalPd = dto.TotalPd,
                AdvancePaymentAmount = dto.AdvancePaymentAmount,
                AdvancePaymentMethod = dto.AdvancePaymentMethod,
                AdvancePayments = dto.AdvancePaymentDetails?.Select(p => new QuotationAdvancePayment
                {
                    PaymentMethod = p.PaymentMethod,
                    Amount = p.Amount
                }).ToList() ?? new List<QuotationAdvancePayment>()
            };
            
            var created = await _quotationRepository.AddAsync(quotation);
            return created.QuotationId;
        }

        private async Task<string> GenerateQuotationNumberAsync()
        {
            var lastQuotationNo = await _quotationRepository.GetLastQuotationNumberAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastQuotationNo) && lastQuotationNo.StartsWith("QT") && lastQuotationNo.Length > 2)
            {
                var numberPart = lastQuotationNo.Substring(2);
                if (int.TryParse(numberPart, out int lastNumber))
                {
                    nextNumber = lastNumber + 1;
                }
            }

            return $"QT{nextNumber:D3}";
        }

        public async Task<QuotationHeaderDto?> GetQuotationAsync(int id)
        {
            var quotation = await _quotationRepository.GetByIdAsync(id);
            if (quotation == null)
                return null;

            return MapToDto(quotation);
        }

        public async Task<QuotationHeaderDto> UpdateQuotationAsync(UpdateQuotationDto dto)
        {
            // Find existing quotation
            var quotation = await _quotationRepository.GetByIdAsync(dto.QuotationId);
            if (quotation == null)
                throw new Exception($"Quotation with ID {dto.QuotationId} not found");

            if (quotation.IsConvertedToSale)
                throw new Exception($"Quotation {quotation.QuotationNo} cannot be edited because it has already been converted to Sale ID {quotation.ConvertedSaleId}.");

            // Validate customer if provided
            if (dto.CustomerId.HasValue)
            {
                var customer = await _customerRepository.GetByIdAsync(dto.CustomerId.Value);
                if (customer == null)
                    throw new Exception($"Customer with ID {dto.CustomerId.Value} not found");
            }

            // Validate items
            if (dto.Items == null || dto.Items.Count == 0)
                throw new Exception("At least one item is required");

            foreach (var item in dto.Items)
            {
                var itemEntity = await _itemRepository.GetByIdAsync(item.ItemId);
                if (itemEntity == null)
                    throw new Exception($"Item with ID {item.ItemId} not found");

                if (item.Quantity <= 0)
                    throw new Exception($"Quantity must be greater than 0 for item {item.ItemId}");

                if (item.Rate < 0)
                    throw new Exception($"Rate cannot be negative for item {item.ItemId}");
            }

            // Update quotation
            quotation.CustomerId = dto.CustomerId;
            quotation.QuotationDate = dto.QuotationDate;
            quotation.SubTotal = dto.SubTotal;
            quotation.TaxAmount = dto.TaxAmount;
            quotation.GrandTotal = dto.GrandTotal;
            quotation.Remarks = dto.Remarks;
            quotation.TransportMode = dto.TransportMode;
            quotation.VehicleNumber = dto.VehicleNumber;
            quotation.DeliveryLocation = dto.DeliveryLocation;
            quotation.DeliveryDate = dto.DeliveryDate;
            quotation.OpticalMode = dto.OpticalMode;
            quotation.UpdatedByUserId = _tenantService.GetCurrentUserId();
            quotation.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            quotation.QuotationItems = dto.Items.Select(item => new QuotationItem
            {
                QuotationId = dto.QuotationId,
                ItemId = item.ItemId,
                VariantId = item.VariantId,
                Multiplier = item.Multiplier,
                Quantity = item.Quantity,
                Rate = item.Rate,
                Tax = item.Tax,
                Amount = item.Amount
            }).ToList();

            quotation.EyeRightSph = dto.EyeRight?.Sph;
            quotation.EyeRightCyl = dto.EyeRight?.Cyl;
            quotation.EyeRightAxis = dto.EyeRight?.Axis;
            quotation.EyeRightAdd = dto.EyeRight?.Add;
            quotation.EyeRightPrism = dto.EyeRight?.Prism;
            quotation.EyeRightPd = dto.EyeRight?.Pd;
            quotation.EyeLeftSph = dto.EyeLeft?.Sph;
            quotation.EyeLeftCyl = dto.EyeLeft?.Cyl;
            quotation.EyeLeftAxis = dto.EyeLeft?.Axis;
            quotation.EyeLeftAdd = dto.EyeLeft?.Add;
            quotation.EyeLeftPrism = dto.EyeLeft?.Prism;
            quotation.EyeLeftPd = dto.EyeLeft?.Pd;
            quotation.ReadingAddition = dto.ReadingAddition;
            quotation.TotalPd = dto.TotalPd;
            quotation.AdvancePaymentAmount = dto.AdvancePaymentAmount;
            quotation.AdvancePaymentMethod = dto.AdvancePaymentMethod;
            quotation.AdvancePayments = dto.AdvancePaymentDetails?.Select(p => new QuotationAdvancePayment
            {
                QuotationId = dto.QuotationId,
                PaymentMethod = p.PaymentMethod,
                Amount = p.Amount
            }).ToList() ?? new List<QuotationAdvancePayment>();

            var updated = await _quotationRepository.UpdateAsync(quotation);
            return MapToDto(updated);
        }

        public async Task<IEnumerable<QuotationHeaderDto>> GetQuotationsAsync()
        {
            var quotations = await _quotationRepository.GetAllAsync();
            return quotations
                .OrderByDescending(q => q.QuotationDate)
                .ThenByDescending(q => q.QuotationId)
                .Select(MapToDto)
                .ToList();
        }

        public async Task<PaginatedResult<QuotationHeaderDto>> GetQuotationsPaginatedAsync(int page, int pageSize, bool? isConverted, string? search, int? branchId, DateTime? fromDate, DateTime? toDate)
        {
            var (items, totalCount) = await _quotationRepository.GetPaginatedAsync(page, pageSize, isConverted, search, branchId, fromDate, toDate);
            return new PaginatedResult<QuotationHeaderDto>
            {
                Data = items.Select(MapToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task DeleteQuotationAsync(int id)
        {
            var quotation = await _quotationRepository.GetByIdAsync(id);
            if (quotation == null)
                throw new Exception($"Quotation with ID {id} not found");

            if (quotation.IsConvertedToSale)
                throw new Exception($"Quotation {quotation.QuotationNo} cannot be deleted because it has been converted to Sale ID {quotation.ConvertedSaleId}.");

            await _quotationRepository.DeleteAsync(quotation);
        }

        private QuotationHeaderDto MapToDto(QuotationHeader quotation)
        {
            return new QuotationHeaderDto
            {
                QuotationId = quotation.QuotationId,
                CustomerId = quotation.CustomerId,
                CustomerName = quotation.Customer?.Name,
                CustomerMobile = quotation.Customer?.MobileNumber,
                CustomerEmail = quotation.Customer?.Email,
                CustomerLocation = quotation.Customer?.Location,
                BranchId = quotation.BranchId,
                BranchName = quotation.Branch?.BranchName,
                QuotationNo = quotation.QuotationNo,
                QuotationDate = quotation.QuotationDate,
                SubTotal = quotation.SubTotal,
                TaxAmount = quotation.TaxAmount,
                GrandTotal = quotation.GrandTotal,
                Remarks = quotation.Remarks ?? string.Empty,
                TransportMode = quotation.TransportMode,
                VehicleNumber = quotation.VehicleNumber,
                DeliveryLocation = quotation.DeliveryLocation,
                DeliveryDate = quotation.DeliveryDate,
                CreatedDate = quotation.CreatedDate,
                UpdatedAt = quotation.UpdatedAt,
                CreatedByUserId = quotation.CreatedByUserId,
                CreatedByUserName = quotation.CreatedByUser?.FullName,
                CreatedByUserEmail = quotation.CreatedByUser?.Email,
                UpdatedByUserId = quotation.UpdatedByUserId,
                UpdatedByUserName = quotation.UpdatedByUser?.FullName,
                UpdatedByUserEmail = quotation.UpdatedByUser?.Email,
                OpticalMode = quotation.OpticalMode,
                IsConvertedToSale = quotation.IsConvertedToSale,
                ConvertedSaleId = quotation.ConvertedSaleId,
                ConvertedAt = quotation.ConvertedAt,
                Items = quotation.QuotationItems.Select(item => new QuotationItemDto
                {
                    Id = item.QuotationItemId,
                    QuotationId = item.QuotationId,
                    ItemId = item.ItemId,
                    ItemName = item.Item?.ItemName,
                    VariantId = item.VariantId,
                    VariantName = item.Variant?.Name,
                    Multiplier = item.Multiplier,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    Tax = item.Tax,
                    Amount = item.Amount,
                    SerialNumberAvailable = item.Item?.SerialNumberAvailable ?? false,
                    SerialNumbers = GetAvailableSerialNumbers(item)
                }).ToList(),
                EyeRight = quotation.EyeRightSph == null && quotation.EyeRightCyl == null ? null : new OpticalEyeDto
                {
                    Sph = quotation.EyeRightSph,
                    Cyl = quotation.EyeRightCyl,
                    Axis = quotation.EyeRightAxis,
                    Add = quotation.EyeRightAdd,
                    Prism = quotation.EyeRightPrism,
                    Pd = quotation.EyeRightPd
                },
                EyeLeft = quotation.EyeLeftSph == null && quotation.EyeLeftCyl == null ? null : new OpticalEyeDto
                {
                    Sph = quotation.EyeLeftSph,
                    Cyl = quotation.EyeLeftCyl,
                    Axis = quotation.EyeLeftAxis,
                    Add = quotation.EyeLeftAdd,
                    Prism = quotation.EyeLeftPrism,
                    Pd = quotation.EyeLeftPd
                },
                ReadingAddition = quotation.ReadingAddition,
                TotalPd = quotation.TotalPd,
                AdvancePaymentAmount = quotation.AdvancePaymentAmount,
                AdvancePaymentMethod = quotation.AdvancePaymentMethod,
                AdvancePaymentDetails = quotation.AdvancePayments.Any()
                    ? quotation.AdvancePayments.Select(p => new AdvancePaymentDetailDto
                    {
                        PaymentMethod = p.PaymentMethod,
                        Amount = p.Amount
                    }).ToList()
                    : null
            };
        }

        private static List<string>? GetAvailableSerialNumbers(QuotationItem item)
        {
            if (item.Item == null || !item.Item.SerialNumberAvailable)
                return null;

            // For Feature variants, get serial numbers from the variant
            if (item.VariantId.HasValue && item.VariantId.Value > 0 && item.Variant != null
                && item.Item.HasVariants && item.Item.VariantType == Domain.Enums.VariantType.Feature)
            {
                return DeserializeSerialNumbers(item.Variant.SerialNumbersJson);
            }

            // For simple items and Qty variants, get from item level
            return DeserializeSerialNumbers(item.Item.SerialNumbersJson);
        }

        private static List<string>? DeserializeSerialNumbers(string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson))
                return null;

            try
            {
                var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(serialNumbersJson);
                return list != null && list.Count > 0 ? list : null;
            }
            catch
            {
                return null;
            }
        }

        public async Task<bool> SendQuotationEmailAsync(int quotationId)
        {
            try
            {
                var quotation = await _quotationRepository.GetByIdAsync(quotationId);
                if (quotation == null)
                    return false;

                if (!quotation.CustomerId.HasValue)
                    return false;

                var customer = await _customerRepository.GetByIdAsync(quotation.CustomerId.Value);
                if (customer == null || string.IsNullOrWhiteSpace(customer.Email))
                    return false;

                var subject = $"Quotation #{quotation.QuotationNo}";
                var htmlBody = GenerateQuotationEmailHtml(quotation, customer);

                return await _emailSender.SendEmailAsync(customer.Email, subject, htmlBody);
            }
            catch
            {
                // Log error in production - email failure should not block operations
                return false;
            }
        }

        private static string GenerateQuotationEmailHtml(QuotationHeader quotation, Customer customer)
        {
            var itemsHtml = new System.Text.StringBuilder();
            foreach (var item in quotation.QuotationItems)
            {
                var itemName = item.Item?.ItemName ?? "Item";
                itemsHtml.Append($"<tr>" +
                    $"<td style='padding: 8px; border: 1px solid #ddd;'>{WebUtility.HtmlEncode(itemName)}</td>" +
                    $"<td style='padding: 8px; border: 1px solid #ddd; text-align: center;'>{item.Quantity}</td>" +
                    $"<td style='padding: 8px; border: 1px solid #ddd; text-align: right;'>{item.Rate:N2}</td>" +
                    $"<td style='padding: 8px; border: 1px solid #ddd; text-align: center;'>{item.Tax:N0}%</td>" +
                    $"<td style='padding: 8px; border: 1px solid #ddd; text-align: right;'>{item.Amount:N2}</td>" +
                    $"</tr>");
            }

            return $@"
                <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                    <h2 style='color: #333; border-bottom: 2px solid #4CAF50; padding-bottom: 10px;'>Quotation #{WebUtility.HtmlEncode(quotation.QuotationNo)}</h2>
                    
                    <div style='margin-bottom: 20px;'>
                        <p><strong>Date:</strong> {quotation.QuotationDate:dd MMM yyyy}</p>
                        <p><strong>Customer:</strong> {WebUtility.HtmlEncode(customer.Name)}</p>
                        {(string.IsNullOrEmpty(customer.MobileNumber) ? "" : $"<p><strong>Mobile:</strong> {WebUtility.HtmlEncode(customer.MobileNumber)}</p>")}
                    </div>

                    <table style='width: 100%; border-collapse: collapse; margin-bottom: 20px;'>
                        <thead>
                            <tr style='background-color: #4CAF50; color: white;'>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: left;'>Item</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: center;'>Qty</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: right;'>Rate</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: center;'>Tax %</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: right;'>Amount</th>
                            </tr>
                        </thead>
                        <tbody>
                            {itemsHtml}
                        </tbody>
                    </table>

                    <div style='text-align: right; margin-top: 20px;'>
                        <p><strong>Sub Total:</strong> {quotation.SubTotal:N2}</p>
                        <p><strong>Tax Amount:</strong> {quotation.TaxAmount:N2}</p>
                        <p style='font-size: 18px; color: #4CAF50;'><strong>Grand Total: {quotation.GrandTotal:N2}</strong></p>
                    </div>

                    {(string.IsNullOrEmpty(quotation.Remarks) ? "" : $"<div style='margin-top: 20px; padding: 10px; background-color: #f9f9f9; border-left: 4px solid #4CAF50;'><strong>Remarks:</strong> {WebUtility.HtmlEncode(quotation.Remarks)}</div>")}

                    <p style='margin-top: 30px; color: #666; font-size: 12px;'>This is a computer-generated quotation. Please contact us for any queries.</p>
                </div>";
        }
    }
}
