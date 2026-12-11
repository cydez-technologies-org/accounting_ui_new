using BillingManagementSystem.Application.Dtos.Purchase;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// Textiles purchase: same as POST /api/Purchase, but every line with a barcode is booked
    /// against a Feature variant of the item; a new variant is auto-created per new barcode.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class TextilesPurchaseController(IPurchaseService service) : ControllerBase
    {
        [HttpPost]
        public async Task<ActionResult<PurchaseHeaderDto>> Create(CreateTextilesPurchaseDto dto)
        {
            try
            {
                var created = await service.CreateTextilesAsync(dto);
                return CreatedAtAction(nameof(PurchaseController.GetById), "Purchase", new { id = created.PurchaseId }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
