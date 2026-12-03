namespace BillingManagementSystem.Application.Dtos.A4Template
{
    public class WtsParseResultDto
    {
        public string FileName { get; set; } = "";
        public decimal PageWidth { get; set; }
        public decimal PageHeight { get; set; }
        public bool Landscape { get; set; }
        public List<string> VisibleColumns { get; set; } = new();
        public List<string> HiddenColumns { get; set; } = new();
        public Dictionary<string, bool> HeaderFields { get; set; } = new();
        public Dictionary<string, bool> FooterFields { get; set; } = new();
    }
}
