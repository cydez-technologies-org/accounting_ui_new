namespace BillingManagementSystem.Application.Dtos.BranchTable
{
    public class BranchTableDto
    {
        public int Id { get; set; }
        public int BranchId { get; set; }
        public string TableNo { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public string TableType { get; set; } = "Dine in";
    }

    public class BranchTableListDto
    {
        public int BranchId { get; set; }
        public string? BranchName { get; set; }
        public int TableCount { get; set; }
        public List<BranchTableDto> Tables { get; set; } = new();
    }

    public class UpdateBranchTableDto
    {
        public string? TableName { get; set; }
        public string? TableType { get; set; }
    }
}
