namespace BillingManagementSystem.Application.Dtos.Account
{
    public class ActiveDeviceDto
    {
        public int Id { get; set; }
        public string? DeviceId { get; set; }
        public string? DeviceName { get; set; }
        public string? Platform { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastActiveAt { get; set; }
    }

    public class ActiveDevicesResponseDto
    {
        public int Count { get; set; }
        public List<ActiveDeviceDto> Devices { get; set; } = new();
    }
}
