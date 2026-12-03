namespace BillingManagementSystem.Application.Dtos.Reports
{
    public class AreaWiseReportDto
    {
        public List<AreaReportGroup> Areas { get; set; } = new();
        public decimal GrandTotalQty { get; set; }
        public decimal GrandTotalAmount { get; set; }
    }

    public class AreaReportGroup
    {
        public string AreaName { get; set; } = string.Empty;
        public List<AreaReportCustomerDetail> Customers { get; set; } = new();
        public decimal TotalQty { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class AreaReportCustomerDetail
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? MobileNumber { get; set; }
        public List<AreaReportItem> Items { get; set; } = new();
        public decimal TotalQty { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class AreaReportItem
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? HSNCode { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public string? InvoiceNo { get; set; }
        public decimal Qty { get; set; }
        public decimal Amount { get; set; }
    }

    // --- Area Wise Summary Report DTOs ---
    public class AreaWiseSummaryReportDto
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public List<AreaSummaryGroup> Areas { get; set; } = new();
        public decimal GrandTotalQty { get; set; }
    }

    public class AreaSummaryGroup
    {
        public string AreaName { get; set; } = string.Empty;
        public List<AreaSummaryItem> Items { get; set; } = new();
        public decimal TotalQty { get; set; }
    }

    public class AreaSummaryItem
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? HSNCode { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Qty { get; set; }
    }
}
