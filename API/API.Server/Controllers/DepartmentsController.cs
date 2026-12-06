using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DAL;
using Model;

namespace API.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DepartmentController : ControllerBase
    {
        private readonly DepartmentDal _departmentDal;

        public DepartmentController(DepartmentDal departmentDal)
        {
            _departmentDal = departmentDal;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var list = await _departmentDal.GetAllDepartmentsAsync();
                return Ok(list);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת המחלקות", error = ex.Message });
            }
        }

        [HttpGet("branch/{branchId}")]
        public async Task<IActionResult> GetByBranch(int branchId)
        {
            try
            {
                var list = await _departmentDal.GetDepartmentsByBranchAsync(branchId);
                return Ok(list);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת מחלקות הסניף", error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Department dept)
        {
            if (dept == null || string.IsNullOrWhiteSpace(dept.Name))
            {
                return BadRequest(new { message = "חובה להזין שם מחלקה" });
            }

            try
            {
                var created = await _departmentDal.AddDepartmentAsync(dept);
                if (created != null)
                {
                    return Ok(created);
                }
                return BadRequest(new { message = "יצירת המחלקה נכשלה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה ביצירת המחלקה", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                bool deleted = await _departmentDal.DeleteDepartmentAsync(id);
                if (deleted)
                {
                    return Ok(new { message = "המחלקה נמחקה בהצלחה" });
                }
                return NotFound(new { message = "המחלקה לא נמצאה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה במחיקת המחלקה", error = ex.Message });
            }
        }
    }
}