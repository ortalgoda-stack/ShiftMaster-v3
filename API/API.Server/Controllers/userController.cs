using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DAL;
using Model;

namespace API.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class userController : ControllerBase
    {
        private readonly userDal _userDal;

        public userController(userDal userDal)
        {
            _userDal = userDal;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllUsers()
        {
            try
            {
                var users = await _userDal.GetAllUsersAsync();
                foreach (var u in users)
                {
                    u.Password = string.Empty;
                }
                return Ok(users);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשליפת המשתמשים", error = ex.Message });
            }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] User user)
        {
            if (user == null)
            {
                return BadRequest(new { message = "נתוני הרשמה אינם תקינים" });
            }

            List<string> errors = UserValidator.Validate(user);
            if (errors.Count > 0)
            {
                return BadRequest(errors);
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(user.Username) && await _userDal.IsUsernameExistsAsync(user.Username))
                {
                    return BadRequest(new { message = "שם המשתמש כבר קיים במערכת" });
                }

                if (await _userDal.IsEmailExistsAsync(user.Email))
                {
                    return BadRequest(new { message = "כתובת האימייל כבר קיימת במערכת" });
                }

                bool success = await _userDal.AddUserAsync(user);
                if (success)
                {
                    return Ok(new { message = "המשתמש נרשם בהצלחה!" });
                }
                return BadRequest(new { message = "הרשמת המשתמש נכשלה" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהרשמת המשתמש", error = ex.Message });
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "פרטי התחברות חסרים" });
            }

            try
            {
                var user = await _userDal.LoginAsync(request.Email, request.Password);
                if (user == null)
                {
                    return Unauthorized(new { message = "שם המשתמש או הסיסמה שגויים." });
                }

                if (!user.IsActive)
                {
                    return StatusCode(403, new { message = "חשבונך ממתין לאישור מנהל העבודה. ניתן יהיה להתחבר לאחר האישור." });
                }

                user.Password = string.Empty;
                return Ok(user);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בתהליך ההתחברות", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            try
            {
                bool success = await _userDal.DeleteUserAsync(id);
                if (success)
                {
                    return Ok(new { message = "המשתמש הועבר למצב לא-פעיל בהצלחה!" });
                }
                return NotFound(new { message = "המשתמש לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בביטול המשתמש", error = ex.Message });
            }
        }

        [HttpPut("{id}/activate")]
        public async Task<IActionResult> ActivateUser(int id)
        {
            try
            {
                bool success = await _userDal.ActivateUserAsync(id);
                if (success)
                {
                    return Ok(new { message = "המשתמש אושר והופעל בהצלחה!" });
                }
                return NotFound(new { message = "המשתמש לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהפעלת המשתמש", error = ex.Message });
            }
        }

        [HttpPut("{id}/role/{roleId}")]
        public async Task<IActionResult> UpdateUserRole(int id, int roleId)
        {
            if (roleId < 1 || roleId > 4)
            {
                return BadRequest(new { message = "מזהה תפקיד לא תקין" });
            }

            try
            {
                bool success = await _userDal.UpdateUserRoleAsync(id, roleId);
                if (success)
                {
                    return Ok(new { message = "תפקיד המשתמש עודכן בהצלחה!" });
                }
                return NotFound(new { message = "המשתמש לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בעדכון תפקיד המשתמש", error = ex.Message });
            }
        }

        [HttpPut("{id}/branch/{branchId}")]
        public async Task<IActionResult> UpdateUserBranch(int id, int branchId)
        {
            if (branchId <= 0)
            {
                return BadRequest(new { message = "מזהה סניף לא תקין" });
            }

            try
            {
                bool success = await _userDal.UpdateUserBranchAsync(id, branchId);
                if (success)
                {
                    return Ok(new { message = "סניף המשתמש עודכן בהצלחה!" });
                }
                return NotFound(new { message = "המשתמש לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בעדכון סניף המשתמש", error = ex.Message });
            }
        }

        [HttpPut("{id}/departments")]
        public async Task<IActionResult> UpdateUserDepartments(int id, [FromBody] List<int> departmentIds)
        {
            try
            {
                await _userDal.UpdateUserDepartmentsAsync(id, departmentIds ?? new List<int>());
                return Ok(new { message = "מחלקות העובד עודכנו בהצלחה!" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בעדכון מחלקות העובד", error = ex.Message });
            }
        }

        public class LoginRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }
    }
}