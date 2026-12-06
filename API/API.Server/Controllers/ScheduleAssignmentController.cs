using System;
using Microsoft.AspNetCore.Mvc;
using Model;
using ShiftMaster.DAL;

namespace ShiftMaster.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ScheduleAssignmentController : ControllerBase
    {
        private readonly ScheduleAssignmentDal _dal;

        public ScheduleAssignmentController(IConfiguration configuration)
        {
            string connStr = configuration.GetConnectionString("DefaultConnection")!;
            _dal = new ScheduleAssignmentDal(connStr);
        }

        [HttpGet]
        public IActionResult GetAll()
        {
            try
            {
                return Ok(_dal.GetAllAssignments());
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת השיבוצים", error = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult Create([FromBody] ScheduleAssignment assignment)
        {
            try
            {
                bool success = _dal.AddAssignment(assignment);
                if (success)
                    return Ok(new { message = "השיבוץ נוצר בהצלחה" });
                return BadRequest(new { message = "העובד כבר משובץ למשמרת זו" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהוספת שיבוץ", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public IActionResult Delete(int id)
        {
            try
            {
                bool success = _dal.DeleteAssignment(id);
                if (success)
                    return Ok(new { message = "השיבוץ הוסר בהצלחה" });
                return NotFound(new { message = "השיבוץ לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהסרת שיבוץ", error = ex.Message });
            }
        }
    }
}