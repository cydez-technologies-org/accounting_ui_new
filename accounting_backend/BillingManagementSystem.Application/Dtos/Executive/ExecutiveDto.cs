using System;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Executive
{
    public class ExecutiveDto
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; }

        [Required]
        [MaxLength(50)]
        public string ExecutiveCode { get; set; }

        [Required]
        public int DealerId { get; set; }

        [MaxLength(120)]
        public string? City { get; set; }

        [MaxLength(50)]
        public string? Status { get; set; }
        public DateTime? LastActiveOn { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }
    }
}
