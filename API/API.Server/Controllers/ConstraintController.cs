using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Model;
using ShiftMaster.DAL;

namespace ShiftMaster.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ConstraintController : ControllerBase
    {
        private readonly ConstraintDal _dal;

        public ConstraintController(IConfiguration configuration)
        {
            string connStr = configuration.GetConnectionString("DefaultConnection")!;
            _dal = new ConstraintDal(connStr);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var result = await _dal.GetAllAsync();
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת האילוצים", error = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult Create([FromBody] ConstraintModel constraint)
        {
            try
            {
                bool success = _dal.AddConstraint(constraint);
                if (success)
                    return Ok(new { message = "האילוץ נוצר בהצלחה" });
                return BadRequest(new { message = "נכשל ביצירת האילוץ" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהוספת האילוץ", error = ex.Message });
            }
        }

        [HttpPost("week")]
        public async Task<IActionResult> SaveWeek([FromBody] WeekConstraintRequest request)
        {
            if (request == null || request.UserId <= 0)
                return BadRequest(new { message = "נתוני בקשה לא תקינים" });

            try
            {
                await _dal.SaveWeekConstraintsAsync(request.UserId, request.WeekStartDate, request.Items ?? new());
                return Ok(new { message = "האילוצים השבועיים נשמרו בהצלחה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשמירת האילוצים השבועיים", error = ex.Message });
            }
        }

        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] string status)
        {
            try
            {
                bool updated = await _dal.UpdateStatusAsync(id, status);
                if (updated)
                    return Ok(new { message = "סטטוס האילוץ עודכן בהצלחה" });
                return NotFound(new { message = "האילוץ לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בעדכון סטטוס האילוץ", error = ex.Message });
            }
        }
    }

    public class WeekConstraintRequest
    {
        public int UserId { get; set; }
        public DateTime WeekStartDate { get; set; }
        public List<ConstraintRecord> Items { get; set; } = new();
    }
}