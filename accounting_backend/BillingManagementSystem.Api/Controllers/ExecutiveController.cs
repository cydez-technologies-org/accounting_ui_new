using BillingManagementSystem.Application.Dtos.Executive;
using BillingManagementSystem.Application.Services.Interfaces;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ExecutiveController : ControllerBase
    {
        private readonly IExecutiveService service;

        public ExecutiveController(IExecutiveService service)
        {
            this.service = service;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ExecutiveDto>>> GetAll()
        {
            if (User.IsInRole("Dealer"))
            {
                var dealerId = GetDealerIdFromClaims();
                if (!dealerId.HasValue)
                {
                    return Forbid("Dealer context missing from token.");
                }

                var scopedExecutives = await service.GetByDealerIdAsync(dealerId.Value);
                return Ok(scopedExecutives);
            }

            var executives = await service.GetAllAsync();
            return Ok(executives);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<ExecutiveDto>> GetById(int id)
        {
            var executive = await service.GetByIdAsync(id);
            if (executive == null) return NotFound();

            if (User.IsInRole("Dealer"))
            {
                var dealerId = GetDealerIdFromClaims();
                if (!dealerId.HasValue)
                {
                    return Forbid("Dealer context missing from token.");
                }

                if (executive.DealerId != dealerId.Value)
                {
                    return NotFound();
                }
            }

            return Ok(executive);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateExecutiveDto dto)
        {
            if (User.IsInRole("Dealer"))
            {
                var dealerId = GetDealerIdFromClaims();
                if (!dealerId.HasValue)
                {
                    return Forbid("Dealer context missing from token.");
                }
                dto.DealerId = dealerId.Value;
            }

            if (dto.DealerId <= 0)
            {
                return BadRequest(new { message = "DealerId is required." });
            }

            var created = await service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateExecutiveDto dto)
        {
            int? dealerGuardId = null;
            if (User.IsInRole("Dealer"))
            {
                dealerGuardId = GetDealerIdFromClaims();
                if (!dealerGuardId.HasValue)
                {
                    return Forbid("Dealer context missing from token.");
                }
                dto.DealerId = dealerGuardId.Value;
            }

            if (dto.DealerId <= 0)
            {
                return BadRequest(new { message = "DealerId is required." });
            }

            var updated = await service.UpdateAsync(id, dto, dealerGuardId);
            if (!updated) return NotFound();

            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            int? dealerGuardId = null;
            if (User.IsInRole("Dealer"))
            {
                dealerGuardId = GetDealerIdFromClaims();
                if (!dealerGuardId.HasValue)
                {
                    return Forbid("Dealer context missing from token.");
                }
            }

            var deleted = await service.DeleteAsync(id, dealerGuardId);
            if (!deleted) return NotFound();

            return NoContent();
        }

        private int? GetDealerIdFromClaims()
        {
            var value = User.FindFirst("DealerId")?.Value;
            return int.TryParse(value, out var dealerId) ? dealerId : null;
        }

        /// <summary>
        /// Export executives to an Excel (.xlsx) file.
        /// </summary>
        [HttpGet("export")]
        public async Task<ActionResult> ExportExecutives()
        {
            IEnumerable<ExecutiveDto> executives;

            if (User.IsInRole("Dealer"))
            {
                var dealerId = GetDealerIdFromClaims();
                if (!dealerId.HasValue)
                    return Forbid("Dealer context missing from token.");

                executives = await service.GetByDealerIdAsync(dealerId.Value);
            }
            else
            {
                executives = await service.GetAllAsync();
            }

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Executives");

            // Headers
            var headers = new[] { "Executive Code", "Name", "City", "Email", "Mobile Number", "Status", "Last Active" };
            for (int i = 0; i < headers.Length; i++)
                worksheet.Cell(1, i + 1).Value = headers[i];

            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;

            // Data rows
            int rowNum = 2;
            foreach (var exec in executives)
            {
                worksheet.Cell(rowNum, 1).Value = exec.ExecutiveCode ?? "";
                worksheet.Cell(rowNum, 2).Value = exec.Name ?? "";
                worksheet.Cell(rowNum, 3).Value = exec.City ?? "";
                worksheet.Cell(rowNum, 4).Value = exec.Email ?? "";
                worksheet.Cell(rowNum, 5).Value = exec.MobileNumber ?? "";
                worksheet.Cell(rowNum, 6).Value = exec.Status ?? "";
                worksheet.Cell(rowNum, 7).Value = exec.LastActiveOn?.ToString("yyyy-MM-dd") ?? "";
                rowNum++;
            }

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var bytes = stream.ToArray();

            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "dealer_executives.xlsx");
        }
    }
}
