using System;
using System.Threading.Tasks;
using DAL;
using Microsoft.AspNetCore.Mvc;
using Model;

namespace API.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SalaryController : ControllerBase
    {
        private readonly SalaryDal _salaryDal;

        public SalaryController(SalaryDal salaryDal)
        {
            _salaryDal = salaryDal;
        }

        [HttpGet("settings/{userId}")]
        public async Task<IActionResult> GetSettings(int userId)
        {
            try
            {
                var settings = await _salaryDal.GetSettingsAsync(userId);
                return Ok(settings);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בטעינת הגדרות השכר", error = ex.Message });
            }
        }

        [HttpPost("settings")]
        public async Task<IActionResult> SaveSettings([FromBody] EmployeeSalarySettings settings)
        {
            if (settings == null || settings.UserId <= 0)
                return BadRequest(new { message = "נתוני הגדרות שכר לא תקינים" });

            try
            {
                bool saved = await _salaryDal.SaveSettingsAsync(settings);
                return saved ? Ok(new { message = "הגדרות השכר נשמרו בהצלחה" }) : BadRequest();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשמירת הגדרות השכר", error = ex.Message });
            }
        }

        [HttpGet("logs/{userId}/{year}/{month}")]
        public async Task<IActionResult> GetLogs(int userId, int year, int month)
        {
            try
            {
                var logs = await _salaryDal.GetLogsByMonthAsync(userId, year, month);
                return Ok(logs);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת דיווחי השעות", error = ex.Message });
            }
        }

        [HttpPost("logs")]
        public async Task<IActionResult> SaveLog([FromBody] WorkHourLog log)
        {
            if (log == null || log.UserId <= 0)
                return BadRequest(new { message = "נתוני דיווח שעות לא תקינים" });

            try
            {
                bool saved = await _salaryDal.SaveLogAsync(log);
                return saved ? Ok(new { message = "דיווח השעות נשמר" }) : BadRequest();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשמירת דיווח השעות", error = ex.Message });
            }
        }

        [HttpDelete("logs/{id}")]
        public async Task<IActionResult> DeleteLog(int id)
        {
            try
            {
                bool deleted = await _salaryDal.DeleteLogAsync(id);
                return deleted ? Ok(new { message = "הרשומה נמחקה" }) : NotFound();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה במחיקת הרשומה", error = ex.Message });
            }
        }

        [HttpPost("import-shifts/{userId}/{year}/{month}")]
        public async Task<IActionResult> ImportShifts(int userId, int year, int month)
        {
            try
            {
                int importedCount = await _salaryDal.ImportAssignedShiftsAsync(userId, year, month);
                return Ok(new { importedCount });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בייבוא המשמרות", error = ex.Message });
            }
        }
    }
}