using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DAL;
using Model;

namespace API.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ShiftController : ControllerBase
    {
        private readonly ShiftDal _shiftDal;

        public ShiftController(ShiftDal shiftDal)
        {
            _shiftDal = shiftDal;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllShifts()
        {
            try
            {
                var shifts = await _shiftDal.GetAllShiftsAsync();
                return Ok(shifts);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת המשמרות", error = ex.Message });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetShiftById(int id)
        {
            try
            {
                var shifts = await _shiftDal.GetAllShiftsAsync();
                var shift = shifts.FirstOrDefault(s => s.Id == id);
                if (shift == null)
                    return NotFound(new { message = "המשמרת לא נמצאה" });

                return Ok(shift);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת המשמרת", error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> AddShift([FromBody] Shift shift)
        {
            try
            {
                if (shift == null)
                    return BadRequest(new { message = "נתוני משמרת לא תקינים" });

                bool created = await _shiftDal.AddShiftAsync(shift);
                if (!created)
                    return BadRequest(new { message = "יצירת המשמרת נכשלה" });

                return Ok(new { message = "המשמרת נוצרה בהצלחה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה ביצירת משמרת", error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateShift(int id, [FromBody] Shift shift)
        {
            try
            {
                if (shift == null)
                    return BadRequest(new { message = "נתוני משמרת לא תקינים" });

                shift.Id = id;
                bool updated = await _shiftDal.UpdateShiftAsync(shift);
                if (!updated)
                    return NotFound(new { message = "המשמרת לא נמצאה" });

                return Ok(new { message = "המשמרת עודכנה בהצלחה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בעדכון המשמרת", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteShift(int id)
        {
            try
            {
                bool deleted = await _shiftDal.DeleteShiftAsync(id);
                if (!deleted)
                    return NotFound(new { message = "המשמרת לא נמצאה" });

                return Ok(new { message = "המשמרת נמחקה בהצלחה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה במחיקת המשמרת", error = ex.Message });
            }
        }
    }
}