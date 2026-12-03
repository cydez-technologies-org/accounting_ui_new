using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.BranchBarcodeSetting
{
    public class BranchBarcodeSettingDto
    {
        public int Id { get; set; }
        public int BranchId { get; set; }
        public int StoreId { get; set; }
        public string BarcodePrefix { get; set; } = string.Empty;
        public int StartingNumber { get; set; }
    }

    public class UpdateBranchBarcodeSettingDto
    {
        [Required]
        [MaxLength(50)]
        public string BarcodePrefix { get; set; } = string.Empty;

        public int StartingNumber { get; set; }
    }
}
