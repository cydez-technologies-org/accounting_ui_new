namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class AddKotItemsDto
    {
        public required List<KotSaleItemDto> Items { get; set; }
        public string? KotNote { get; set; }
    }
}
