namespace BillingManagementSystem.Application.Dtos.Invoice
{
    /// <summary>
    /// Response for invoice share API
    /// </summary>
    public class InvoiceShareDto
    {
        /// <summary>
        /// Direct URL to download/view the PDF (includes security token)
        /// </summary>
        public string PdfUrl { get; set; } = string.Empty;

        /// <summary>
        /// Pre-formatted message for WhatsApp sharing
        /// </summary>
        public string WhatsAppMessage { get; set; } = string.Empty;

        /// <summary>
        /// WhatsApp intent URL (opens WhatsApp with pre-filled message)
        /// </summary>
        public string WhatsAppUrl { get; set; } = string.Empty;

        /// <summary>
        /// Plain text message for SMS
        /// </summary>
        public string SmsMessage { get; set; } = string.Empty;

        /// <summary>
        /// Invoice details summary
        /// </summary>
        public InvoiceShareSummary Summary { get; set; } = new();

        /// <summary>
        /// Security token for PDF access (expires in 7 days)
        /// </summary>
        public string Token { get; set; } = string.Empty;

        /// <summary>
        /// Token expiry time
        /// </summary>
        public DateTime TokenExpiry { get; set; }
    }

    public class InvoiceShareSummary
    {
        public string BillNo { get; set; } = string.Empty;
        public string StoreName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal Total { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
    }
}
