namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class MergeKotsDto
    {
        public List<int> KotIds { get; set; } = new();
    }

    public class MergeKotsResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int? PrimaryKotId { get; set; }
        public string? PrimaryKotNo { get; set; }
        public List<string> MergedKotNos { get; set; } = new();
    }
}
