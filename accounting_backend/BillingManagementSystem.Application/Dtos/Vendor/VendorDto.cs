namespace BillingManagementSystem.Application.Dtos.Vendor
{
    public class VendorDto
    {
        public int Id { get; set; }

        public string VendorCode { get; set; }

        public string VendorName { get; set; }

        public string? ContactPerson { get; set; }

        public string? MobileNumber { get; set; }

        public string? Email { get; set; }

        public string? GstNumber { get; set; }
    }
}
