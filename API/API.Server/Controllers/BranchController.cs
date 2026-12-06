using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DAL;
using Model;

namespace API.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class BranchController : ControllerBase
    {
        private readonly BranchDal _branchDal;

        public BranchController(BranchDal branchDal)
        {
            _branchDal = branchDal;
        }

        [HttpGet]
        public async Task<IActionResult> GetActiveBranches()
        {
            try
            {
                var branches = await _branchDal.GetAllActiveBranchesAsync();
                return Ok(branches);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת מקומות העבודה", error = ex.Message });
            }
        }

        [HttpGet("all")]
        public async Task<IActionResult> GetAllBranches()
        {
            try
            {
                var branches = await _branchDal.GetAllBranchesAsync();
                return Ok(branches);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת כל הסניפים", error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> CreateBranch([FromBody] Branch branch)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.Name) || string.IsNullOrWhiteSpace(branch.JoinCode))
            {
                return BadRequest(new { message = "חובה להזין שם סניף וקוד הצטרפות" });
            }

            try
            {
                var created = await _branchDal.AddBranchAsync(branch);
                if (created != null)
                {
                    return Ok(created);
                }
                return BadRequest(new { message = "יצירת הסניף נכשלה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה ביצירת הסניף (ייתכן שקוד ההצטרפות כבר קיים)", error = ex.Message });
            }
        }

        [HttpPut("{id}/toggle")]
        public async Task<IActionResult> ToggleBranch(int id)
        {
            try
            {
                bool updated = await _branchDal.ToggleBranchStatusAsync(id);
                if (updated)
                {
                    return Ok(new { message = "סטטוס הסניף עודכן בהצלחה" });
                }
                return NotFound(new { message = "הסניף לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בעדכון סטטוס הסניף", error = ex.Message });
            }
        }

        [HttpGet("code/{joinCode}")]
        public async Task<IActionResult> GetBranchByJoinCode(string joinCode)
        {
            if (string.IsNullOrWhiteSpace(joinCode))
            {
                return BadRequest(new { message = "יש להזין קוד הצטרפות" });
            }

            try
            {
                var branch = await _branchDal.GetBranchByJoinCodeAsync(joinCode);
                if (branch == null)
                {
                    return NotFound(new { message = "קוד ההצטרפות אינו תקין או שמקום העבודה אינו פעיל" });
                }
                return Ok(branch);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה באימות קוד ההצטרפות", error = ex.Message });
            }
        }
    }
}