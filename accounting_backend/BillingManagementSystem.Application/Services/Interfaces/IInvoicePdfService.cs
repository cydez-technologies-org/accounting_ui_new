using BillingManagementSystem.Application.Dtos.Invoice;
using BillingManagementSystem.Application.Dtos.Pos;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IInvoicePdfService
    {
        /// <summary>
        /// Generates a PDF for the given invoice and returns the byte array
        /// </summary>
        Task<byte[]> GeneratePdfAsync(string billNo);

        /// <summary>
        /// Gets the share information including PDF URL and formatted messages
        /// </summary>
        Task<InvoiceShareDto?> GetShareInfoAsync(string billNo, string baseUrl);

        /// <summary>
        /// Gets the PDF file path if it exists, or generates it
        /// </summary>
        Task<string> GetOrCreatePdfPathAsync(string billNo);

        /// <summary>
        /// Gets PDF bytes for a specific store's invoice (for public access with token)
        /// </summary>
        Task<byte[]?> GetPdfByTokenAsync(int storeId, string billNo);

        /// <summary>
        /// Generates a secure token for PDF access
        /// </summary>
        string GenerateShareToken(int storeId, string billNo, DateTime expiry);

        /// <summary>
        /// Validates a share token and extracts storeId and billNo
        /// Returns: isValid, storeId, billNo, errorReason (null if valid)
        /// </summary>
        (bool isValid, int storeId, string billNo, string? errorReason) ValidateShareToken(string token);

        /// <summary>
        /// Gets the store name by store ID (for error pages)
        /// </summary>
        Task<string?> GetStoreNameAsync(int storeId);

        /// <summary>
        /// Deletes the cached PDF file for an invoice
        /// </summary>
        Task DeletePdfAsync(string billNo);
    }
}
