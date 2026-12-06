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
    public class AvailabilityController : ControllerBase
    {
        private readonly AvailabilityDal _dal;

        public AvailabilityController(IConfiguration configuration)
        {
            string connStr = configuration.GetConnectionString("DefaultConnection")!;
            _dal = new AvailabilityDal(connStr);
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
                return StatusCode(500, new { message = "שגיאה בשליפת הזמינויות", error = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult Create([FromBody] Availability availability)
        {
            try
            {
                bool success = _dal.AddAvailability(availability);
                if (success)
                    return Ok(new { message = "הזמינות נשמרה בהצלחה" });
                return BadRequest(new { message = "נכשל בשמירת הזמינות" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהוספת זמינות", error = ex.Message });
            }
        }

        [HttpPost("week")]
        public async Task<IActionResult> SaveWeek([FromBody] WeekAvailabilityRequest request)
        {
            if (request == null || request.UserId <= 0)
                return BadRequest(new { message = "נתוני בקשה לא תקינים" });

            try
            {
                await _dal.SaveWeekAvailabilityAsync(request.UserId, request.WeekStartDate, request.Items ?? new());
                return Ok(new { message = "הזמינות השבועית נשמרה בהצלחה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשמירת הזמינות השבועית", error = ex.Message });
            }
        }
    }

    public class WeekAvailabilityRequest
    {
        public int UserId { get; set; }
        public DateTime WeekStartDate { get; set; }
        public List<AvailabilityRecord> Items { get; set; } = new();
    }
}