namespace BillingManagementSystem.Application.Dtos.Item
{
    public class AdditionalBarcodeDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string Barcode { get; set; } = null!;
    }

    public class CreateAdditionalBarcodeDto
    {
        public string Barcode { get; set; } = null!;
    }

    public class UpdateAdditionalBarcodeDto
    {
        public string Barcode { get; set; } = null!;
    }
}
