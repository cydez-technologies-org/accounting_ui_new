namespace BillingManagementSystem.Application.Dtos.GuestCheckIn
{
    public class GuestCheckInDto
    {
        public int Id { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public string? GroupId { get; set; }
        public bool IsGroupBooking { get; set; }
        public string CheckInNo { get; set; } = string.Empty;
        public string? InvoiceNo { get; set; }
        public int RoomId { get; set; }
        public string RoomNo { get; set; } = string.Empty;
        public string RoomTypeName { get; set; } = string.Empty;
        public string GuestName { get; set; } = string.Empty;
        public string GuestPhone { get; set; } = string.Empty;
        public string? GuestAddress { get; set; }
        public string? IdProofType { get; set; }
        public string? IdProofNumber { get; set; }
        public string? IdProofImageUrl { get; set; }
        public string? GuestPhotoUrl { get; set; }
        public int NumberOfGuests { get; set; }
        public DateTime CheckInDate { get; set; }
        public DateTime ExpectedCheckOutDate { get; set; }
        public DateTime? ActualCheckOutDate { get; set; }
        public decimal RoomRate { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AdvanceAmount { get; set; }
        public decimal CheckoutAmount { get; set; }
        public decimal BalanceAmount { get; set; }
        public string BookingType { get; set; } = "Day";
        public string Status { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public List<GuestCheckInPaymentDto> Payments { get; set; } = new();
        public List<AdditionalGuestResponseDto> AdditionalGuests { get; set; } = new();
        public List<GuestKotBillDto> KotBills { get; set; } = new();
        public decimal TotalKotAmount { get; set; }
        public decimal KotDue { get; set; }
        public decimal GrandTotal { get; set; }
        public GroupDetailDto? GroupDetails { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class GuestCheckInPaymentDto
    {
        public int Id { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string PaymentType { get; set; } = string.Empty;
        public DateTime PaidAt { get; set; }
    }

    public class GroupDetailDto
    {
        public string PrimaryGuestName { get; set; } = string.Empty;
        public string PrimaryGuestPhone { get; set; } = string.Empty;
        public int TotalGuests { get; set; }
        public int TotalRooms { get; set; }
        public List<GroupRoomDto> Rooms { get; set; } = new();
    }

    public class GroupRoomDto
    {
        public int CheckInId { get; set; }
        public string CheckInNo { get; set; } = string.Empty;
        public int RoomId { get; set; }
        public string RoomNo { get; set; } = string.Empty;
        public string RoomTypeName { get; set; } = string.Empty;
        public string GuestName { get; set; } = string.Empty;
        public string GuestPhone { get; set; } = string.Empty;
        public string? GuestAddress { get; set; }
        public string? IdProofType { get; set; }
        public string? IdProofNumber { get; set; }
        public string? IdProofImageUrl { get; set; }
        public string? GuestPhotoUrl { get; set; }
        public int NumberOfGuests { get; set; }
        public decimal RoomRate { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AdvanceAmount { get; set; }
        public decimal BalanceAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public List<GuestCheckInPaymentDto> Payments { get; set; } = new();
        public List<AdditionalGuestResponseDto> AdditionalGuests { get; set; } = new();
    }

    public class AdditionalGuestResponseDto
    {
        public int Id { get; set; }
        public string GuestName { get; set; } = string.Empty;
        public string GuestPhone { get; set; } = string.Empty;
        public string? GuestAddress { get; set; }
        public string? IdProofType { get; set; }
        public string? IdProofNumber { get; set; }
        public string? IdProofImageUrl { get; set; }
        public string? GuestPhotoUrl { get; set; }
    }

    public class GuestKotBillDto
    {
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public List<GuestKotItemDto> Items { get; set; } = new();
    }

    public class GuestKotItemDto
    {
        public string ItemName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Amount { get; set; }
    }

    public class RoomInvoiceListDto
    {
        public int Id { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public string CheckInNo { get; set; } = string.Empty;
        public string GuestName { get; set; } = string.Empty;
        public string GuestPhone { get; set; } = string.Empty;
        public string RoomNo { get; set; } = string.Empty;
        public string RoomTypeName { get; set; } = string.Empty;
        public DateTime CheckInDate { get; set; }
        public DateTime ExpectedCheckOutDate { get; set; }
        public DateTime? ActualCheckOutDate { get; set; }
        public string BookingType { get; set; } = "Day";
        public decimal RoomRate { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AdvanceAmount { get; set; }
        public decimal GrandTotal { get; set; }
    }
}
