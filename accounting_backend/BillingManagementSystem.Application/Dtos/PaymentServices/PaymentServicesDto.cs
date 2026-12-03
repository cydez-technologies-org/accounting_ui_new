namespace BillingManagementSystem.Application.Dtos.PaymentServices
{
    public class PaymentServicesDto
    {
        public bool Cash { get; set; }
        public bool Card { get; set; }
        public bool Upi { get; set; }
        public bool Credit { get; set; }
        public bool Split { get; set; }
        public string? SelectedPosTerminal { get; set; }
        public string? SelectedUPI { get; set; }
        
        /// <summary>
        /// UPI deep link template for payment. Replace {amount} and {transactionNote} with actual values.
        /// Example: upi://pay?pa=store@upi&pn=StoreName&am={amount}&tn={transactionNote}&cu=INR
        /// </summary>
        public string? UpiDeepLinkTemplate { get; set; }
    }

    public class UpdatePaymentServicesDto
    {
        public bool Cash { get; set; } = true;
        public bool Card { get; set; } = false;
        public bool Upi { get; set; } = false;
        public bool Credit { get; set; } = true;
        public bool Split { get; set; } = true;
    }
}
