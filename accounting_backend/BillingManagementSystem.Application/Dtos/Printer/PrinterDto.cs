namespace BillingManagementSystem.Application.Dtos.Printer
{
    public class PrinterDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string ConnectionType { get; set; } = "bluetooth";
        public string PaperSize { get; set; } = "mm80";
        public bool AutoCut { get; set; }
        public int PrintDensity { get; set; }
        public int? BranchId { get; set; }
        public bool IsActive { get; set; }
        public bool IsDefault { get; set; }
        public bool IsKot { get; set; }
        public bool IsPrintAll { get; set; }
        public bool IsCash { get; set; }
        public List<PrinterCategoryDto> AssignedCategories { get; set; } = new();
    }

    public class PrinterCategoryDto
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
    }

    public class CreatePrinterDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string ConnectionType { get; set; } = "bluetooth";
        public string PaperSize { get; set; } = "mm80";
        public bool AutoCut { get; set; } = true;
        public int PrintDensity { get; set; } = 5;
        public int? BranchId { get; set; }
        public List<int> CategoryIds { get; set; } = new();
        public bool IsDefault { get; set; }
        public bool IsKot { get; set; }
        public bool IsPrintAll { get; set; }
        public bool IsCash { get; set; }
    }

    public class UpdatePrinterDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string ConnectionType { get; set; } = "bluetooth";
        public string PaperSize { get; set; } = "mm80";
        public bool AutoCut { get; set; } = true;
        public int PrintDensity { get; set; } = 5;
        public int? BranchId { get; set; }
        public List<int> CategoryIds { get; set; } = new();
        public bool IsDefault { get; set; }
        public bool IsKot { get; set; }
        public bool IsPrintAll { get; set; }
        public bool IsCash { get; set; }
    }
}
