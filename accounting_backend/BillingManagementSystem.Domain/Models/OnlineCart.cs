using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineCart
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public string BuyerUserId { get; set; } = string.Empty;

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int BranchId { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        public virtual ICollection<OnlineCartItem> Items { get; set; } = new List<OnlineCartItem>();
    }
}
