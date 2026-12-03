namespace BillingManagementSystem.Application.Dtos.Pos
{
    public class PosSaleResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public int SaleId { get; set; }
        public string BillNo { get; set; }
        public decimal Total { get; set; }
        public decimal CashGiven { get; set; }
        public decimal BalanceGiven { get; set; }
    }
}