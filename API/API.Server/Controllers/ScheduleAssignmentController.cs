using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MySql.Data.MySqlClient;
using Model;
using ShiftMaster.DAL;

namespace ShiftMaster.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ScheduleAssignmentController : ControllerBase
    {
        private readonly ScheduleAssignmentDal _dal;
        private readonly string _connectionString;
        private readonly string? _geminiApiKey;

        public ScheduleAssignmentController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")!;
            _geminiApiKey = configuration["GeminiApiKey"];
            _dal = new ScheduleAssignmentDal(_connectionString);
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
            if (assignment == null || assignment.UserID <= 0 || assignment.ShiftID <= 0)
                return BadRequest(new { message = "נתוני שיבוץ לא תקינים" });

            try
            {
                bool added = _dal.AddAssignment(assignment);
                if (added)
                    return Ok(new { message = "השיבוץ נשמר בהצלחה" });

                return BadRequest(new { message = "העובד כבר משובץ למשמרת זו" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בשמירת השיבוץ", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public IActionResult Delete(int id)
        {
            try
            {
                bool deleted = _dal.DeleteAssignment(id);
                if (deleted)
                    return Ok(new { message = "השיבוץ הוסר בהצלחה" });

                return NotFound(new { message = "השיבוץ לא נמצא" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהסרת השיבוץ", error = ex.Message });
            }
        }

        // נקודת קצה לשיבוץ אוטומטי חכם (AI) עם תמיכה בהערות מנהל, זמינות קשיחה ומחלקות מורשות
        [HttpPost("auto-schedule")]
        public async Task<IActionResult> AutoSchedule([FromBody] AutoScheduleRequest request)
        {
            if (request == null || request.BranchId <= 0)
                return BadRequest(new { message = "נתוני בקשה לא תקינים" });

            try
            {
                DateTime weekStart = request.WeekStartDate.Date;
                DateTime weekEnd = weekStart.AddDays(6);

                var shifts = await LoadBranchWeekShiftsAsync(request.BranchId, weekStart, weekEnd);

                if (request.AllowedDepartments != null && request.AllowedDepartments.Count > 0)
                {
                    var allowedSet = new HashSet<string>(
                        request.AllowedDepartments.Select(d => d.Trim()),
                        StringComparer.OrdinalIgnoreCase);

                    shifts = shifts
                        .Where(s => !string.IsNullOrWhiteSpace(s.Department) && allowedSet.Contains(s.Department.Trim()))
                        .ToList();
                }

                if (shifts.Count == 0)
                {
                    return Ok(new AutoScheduleResponse
                    {
                        Success = true,
                        EngineUsed = "ShiftMaster AI Engine",
                        Message = "לא נמצאו משמרות פתוחות בשבוע ובמחלקות שנבחרו.",
                        AssignedCount = 0
                    });
                }

                var employees = await LoadBranchEmployeesAsync(request.BranchId);
                var departments = await LoadBranchDepartmentsAsync(request.BranchId);
                var availability = await LoadWeekAvailabilityAsync(weekStart, weekEnd);
                var constraints = await LoadWeekConstraintsAsync(weekStart, weekEnd);
                var existingAssignments = _dal.GetAllAssignments();

                // בדיקה אם המנהל ביקש לשבץ אך ורק משמרות שהעובדים הגישו להן זמינות
                bool strictAvailabilityOnly = HasGlobalStrictAvailabilityInstruction(request.ManagerNotes);
                var managerRules = ParseManagerNotes(request.ManagerNotes, employees);

                var shiftIdsInWeek = shifts.Select(s => s.Id).ToHashSet();
                var weeklyShiftCount = employees.ToDictionary(
                    e => e.Id,
                    e => existingAssignments.Count(a => a.UserID == e.Id && shiftIdsInWeek.Contains(a.ShiftID))
                );

                var assignedDatesByUser = employees.ToDictionary(e => e.Id, _ => new HashSet<DateTime>());
                foreach (var a in existingAssignments)
                {
                    var matchedShift = shifts.FirstOrDefault(s => s.Id == a.ShiftID);
                    if (matchedShift != null && assignedDatesByUser.ContainsKey(a.UserID))
                    {
                        assignedDatesByUser[a.UserID].Add(matchedShift.ShiftDate.Date);
                    }
                }

                var openSlots = new List<OpenSlotInfo>();
                foreach (var shift in shifts.OrderBy(s => s.ShiftDate).ThenBy(s => s.StartTime))
                {
                    int alreadyAssigned = existingAssignments.Count(a => a.ShiftID == shift.Id);
                    int missing = Math.Max(0, shift.RequiredWorkers - alreadyAssigned);
                    for (int i = 0; i < missing; i++)
                    {
                        openSlots.Add(new OpenSlotInfo
                        {
                            ShiftId = shift.Id,
                            ShiftDate = shift.ShiftDate.Date,
                            ShiftType = shift.ShiftType,
                            Department = shift.Department ?? string.Empty
                        });
                    }
                }

                if (openSlots.Count == 0)
                {
                    return Ok(new AutoScheduleResponse
                    {
                        Success = true,
                        EngineUsed = "ShiftMaster AI Engine",
                        Message = "כל המשמרות במחלקות שנבחרו לשבוע זה כבר מאוישות במלואן!",
                        AssignedCount = 0
                    });
                }

                var plannedPicks = new List<PlannedAssignment>();
                string engineUsed = "ShiftMaster AI Engine";

                if (!string.IsNullOrWhiteSpace(_geminiApiKey))
                {
                    var geminiPicks = await TryGetGeminiAssignmentsAsync(
                        _geminiApiKey!, request.ManagerNotes, strictAvailabilityOnly,
                        openSlots, employees, departments, availability, constraints, weeklyShiftCount);

                    if (geminiPicks.Count > 0)
                    {
                        engineUsed = "Google Gemini AI";
                        foreach (var pick in geminiPicks)
                        {
                            var shift = shifts.FirstOrDefault(s => s.Id == pick.ShiftId);
                            var emp = employees.FirstOrDefault(e => e.Id == pick.UserId);
                            if (shift == null || emp == null) continue;

                            int currentShiftCount = existingAssignments.Count(a => a.ShiftID == shift.Id)
                                                    + plannedPicks.Count(p => p.ShiftId == shift.Id);
                            if (currentShiftCount >= shift.RequiredWorkers) continue;

                            if (!IsEmployeeEligibleForShift(
                                emp, shift, departments, availability, constraints,
                                existingAssignments, plannedPicks, assignedDatesByUser,
                                weeklyShiftCount, managerRules, strictAvailabilityOnly))
                                continue;

                            plannedPicks.Add(new PlannedAssignment
                            {
                                ShiftId = shift.Id,
                                UserId = emp.Id,
                                UserName = emp.DisplayName,
                                ShiftDate = shift.ShiftDate.Date,
                                ShiftType = shift.ShiftType,
                                Department = string.IsNullOrWhiteSpace(shift.Department) ? "כללי" : shift.Department,
                                Reason = string.IsNullOrWhiteSpace(pick.Reason) ? "נבחר על ידי Gemini AI בהתאם להנחיות" : pick.Reason
                            });

                            weeklyShiftCount[emp.Id]++;
                            assignedDatesByUser[emp.Id].Add(shift.ShiftDate.Date);
                        }
                    }
                }

                // אלגוריתם האופטימיזציה החכם ב-C# (אוכף זמינות, הסמכות, אילוצים והנחיות מנהל)
                foreach (var shift in shifts.OrderBy(s => s.ShiftDate).ThenBy(s => s.StartTime))
                {
                    int currentAssigned = existingAssignments.Count(a => a.ShiftID == shift.Id)
                                          + plannedPicks.Count(p => p.ShiftId == shift.Id);

                    while (currentAssigned < shift.RequiredWorkers)
                    {
                        var candidates = employees
                            .Where(emp => IsEmployeeEligibleForShift(
                                emp, shift, departments, availability, constraints,
                                existingAssignments, plannedPicks, assignedDatesByUser,
                                weeklyShiftCount, managerRules, strictAvailabilityOnly))
                            .Select(emp =>
                            {
                                bool explicitlyAvailable = HasSubmittedAvailability(availability, emp.Id, shift);
                                bool submittedAnyAvailability = availability.Any(av => av.UserId == emp.Id);

                                int score = 0;
                                if (explicitlyAvailable) score += 100;
                                else if (!submittedAnyAvailability) score += 20;

                                if (managerRules.TryGetValue(emp.Id, out var rule))
                                {
                                    score += rule.PreferenceBonus;
                                }

                                score -= weeklyShiftCount[emp.Id] * 15;

                                return new { Employee = emp, Score = score, ExplicitlyAvailable = explicitlyAvailable };
                            })
                            .OrderByDescending(x => x.Score)
                            .ThenBy(x => weeklyShiftCount[x.Employee.Id])
                            .ThenBy(x => x.Employee.Id)
                            .ToList();

                        var best = candidates.FirstOrDefault();
                        if (best == null)
                            break;

                        bool hasCustomNote = strictAvailabilityOnly ||
                                             managerRules.ContainsKey(best.Employee.Id) ||
                                             !string.IsNullOrWhiteSpace(request.ManagerNotes);
                        string noteSuffix = hasCustomNote ? " ועומד בהנחיות המנהל" : "";

                        string reason = best.ExplicitlyAvailable
                            ? $"הגיש זמינות למשמרת {shift.ShiftType}, מוסמך למחלקה, איזון עומסים ({weeklyShiftCount[best.Employee.Id] + 1} משמרות){noteSuffix}"
                            : $"מוסמך למחלקה, פנוי מאילוצים, איזון עומסים ({weeklyShiftCount[best.Employee.Id] + 1} משמרות){noteSuffix}";

                        plannedPicks.Add(new PlannedAssignment
                        {
                            ShiftId = shift.Id,
                            UserId = best.Employee.Id,
                            UserName = best.Employee.DisplayName,
                            ShiftDate = shift.ShiftDate.Date,
                            ShiftType = shift.ShiftType,
                            Department = string.IsNullOrWhiteSpace(shift.Department) ? "כללי" : shift.Department,
                            Reason = reason
                        });

                        weeklyShiftCount[best.Employee.Id]++;
                        assignedDatesByUser[best.Employee.Id].Add(shift.ShiftDate.Date);
                        currentAssigned++;
                    }
                }

                int savedCount = 0;
                var decisionLogs = new List<AiDecisionItem>();

                foreach (var pick in plannedPicks)
                {
                    bool saved = _dal.AddAssignment(new ScheduleAssignment
                    {
                        UserID = pick.UserId,
                        ShiftID = pick.ShiftId,
                        AssignmentDate = pick.ShiftDate,
                        Status = "Approved"
                    });

                    if (saved)
                    {
                        savedCount++;
                        decisionLogs.Add(new AiDecisionItem
                        {
                            UserName = pick.UserName,
                            ShiftDate = pick.ShiftDate,
                            ShiftType = pick.ShiftType,
                            Department = pick.Department,
                            Reason = pick.Reason
                        });
                    }
                }

                int remainingOpen = openSlots.Count - savedCount;
                string summaryMessage = savedCount > 0
                    ? $"המערכת שיבצה אוטומטית {savedCount} תקנים מתוך {openSlots.Count} משבצות פתוחות!"
                    : "לא נמצאו עובדים זמינים ומוסמכים התואמים לאילוצים ולהנחיות עבור המשבצות הפתוחות.";

                if (savedCount > 0 && remainingOpen > 0)
                {
                    summaryMessage += $" ({remainingOpen} תקנים נותרו פתוחים עקב חוסר בעובדים שהגישו זמינות/מוסמכים).";
                }

                return Ok(new AutoScheduleResponse
                {
                    Success = true,
                    EngineUsed = engineUsed,
                    Message = summaryMessage,
                    AssignedCount = savedCount,
                    RemainingOpenSlots = Math.Max(0, remainingOpen),
                    Decisions = decisionLogs
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "שגיאה בהרצת השיבוץ האוטומטי", error = ex.Message });
            }
        }

        private bool HasSubmittedAvailability(List<AvailabilityInfo> availability, int userId, ShiftInfo shift)
        {
            return availability.Any(av =>
                av.UserId == userId &&
                av.AvailableDate.Date == shift.ShiftDate.Date &&
                av.ShiftType.Trim().Equals(shift.ShiftType.Trim(), StringComparison.OrdinalIgnoreCase) &&
                av.IsAvailable);
        }

        private bool IsEmployeeEligibleForShift(
            EmployeeInfo emp,
            ShiftInfo shift,
            Dictionary<string, int> branchDepartments,
            List<AvailabilityInfo> availability,
            List<ConstraintInfo> constraints,
            List<ScheduleAssignment> existingAssignments,
            List<PlannedAssignment> plannedPicks,
            Dictionary<int, HashSet<DateTime>> assignedDatesByUser,
            Dictionary<int, int> weeklyShiftCount,
            Dictionary<int, EmployeeNoteRule> managerRules,
            bool strictAvailabilityOnly)
        {
            // 1. מניעת שיבוץ כפול לאותה משמרת או לאותו יום
            if (existingAssignments.Any(a => a.ShiftID == shift.Id && a.UserID == emp.Id))
                return false;

            if (plannedPicks.Any(p => p.ShiftId == shift.Id && p.UserId == emp.Id))
                return false;

            if (assignedDatesByUser.TryGetValue(emp.Id, out var dates) && dates.Contains(shift.ShiftDate.Date))
                return false;

            // 2. בדיקת אילוצים (כל אילוץ שלא נדחה חוסם שיבוץ באותו יום)
            bool hasBlockingConstraint = constraints.Any(c =>
                c.UserId == emp.Id &&
                c.ConstraintDate.Date == shift.ShiftDate.Date &&
                !c.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase));

            if (hasBlockingConstraint)
                return false;

            // 3. בדיקת הסמכה למחלקה של המשמרת
            if (!string.IsNullOrWhiteSpace(shift.Department) &&
                branchDepartments.TryGetValue(shift.Department.Trim(), out int requiredDeptId))
            {
                if (!emp.AllowedDepartmentIds.Contains(requiredDeptId))
                    return false;
            }

            // 4. אכיפת "שבץ רק משמרות שהגישו זמינות" (ברמת כלל הסניף או ברמת עובד ספציפי)
            managerRules.TryGetValue(emp.Id, out var rule);
            if (strictAvailabilityOnly || (rule != null && rule.OnlySubmittedAvailability))
            {
                if (!HasSubmittedAvailability(availability, emp.Id, shift))
                    return false;
            }

            // 5. אכיפת הערות והנחיות המנהל הנוספות לעובד
            if (rule != null)
            {
                if (rule.MaxWeeklyShifts.HasValue && weeklyShiftCount[emp.Id] >= rule.MaxWeeklyShifts.Value)
                    return false;

                if (rule.BannedShiftTypes.Any(b => shift.ShiftType.Contains(b, StringComparison.OrdinalIgnoreCase)))
                    return false;

                if (!string.IsNullOrWhiteSpace(rule.OnlyShiftType) &&
                    !shift.ShiftType.Contains(rule.OnlyShiftType, StringComparison.OrdinalIgnoreCase))
                    return false;

                if (rule.BannedDaysOfWeek.Contains(shift.ShiftDate.DayOfWeek))
                    return false;
            }

            return true;
        }

        private bool HasGlobalStrictAvailabilityInstruction(string? notes)
        {
            if (string.IsNullOrWhiteSpace(notes))
                return false;

            string[] strictPhrases =
            {
                "רק את מה שהגישו",
                "רק מה שהגישו",
                "רק משמרות שהגישו",
                "רק משמרות שהוגשו",
                "רק לפי זמינות",
                "רק לפי הזמינות",
                "רק זמינות",
                "אל תשבץ מי שלא הגיש",
                "לא לשבץ מי שלא הגיש",
                "בלי משמרות שלא הגישו"
            };

            return strictPhrases.Any(p => notes.Contains(p, StringComparison.OrdinalIgnoreCase));
        }

        private Dictionary<int, EmployeeNoteRule> ParseManagerNotes(string? notes, List<EmployeeInfo> employees)
        {
            var rules = new Dictionary<int, EmployeeNoteRule>();
            if (string.IsNullOrWhiteSpace(notes))
                return rules;

            var clauses = Regex.Split(notes, @"[,.\n;]+")
                .Select(c => c.Trim())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToList();

            foreach (var clause in clauses)
            {
                foreach (var emp in employees)
                {
                    var nameTokens = new List<string>();
                    if (!string.IsNullOrWhiteSpace(emp.DisplayName))
                    {
                        nameTokens.Add(emp.DisplayName.Trim());
                        var firstPart = emp.DisplayName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                        if (!string.IsNullOrWhiteSpace(firstPart) && firstPart.Length >= 2)
                            nameTokens.Add(firstPart);
                    }
                    if (!string.IsNullOrWhiteSpace(emp.Username) && emp.Username.Length >= 2)
                        nameTokens.Add(emp.Username.Trim());

                    bool mentioned = nameTokens.Any(tok => clause.Contains(tok, StringComparison.OrdinalIgnoreCase));
                    if (!mentioned)
                        continue;

                    if (!rules.TryGetValue(emp.Id, out var rule))
                    {
                        rule = new EmployeeNoteRule();
                        rules[emp.Id] = rule;
                    }

                    // אכיפת זמינות קשיחה ברמת עובד ספציפי ("את אורטל רק מה שהגישה")
                    if (clause.Contains("רק מה שהגיש") ||
                        clause.Contains("רק את מה שהגיש") ||
                        clause.Contains("רק לפי זמינות") ||
                        clause.Contains("שלא הגיש") ||
                        clause.Contains("שלא הגישה"))
                    {
                        rule.OnlySubmittedAvailability = true;
                    }

                    string[] shiftTypes = { "בוקר", "צהריים", "ערב", "לילה" };
                    foreach (var st in shiftTypes)
                    {
                        if (clause.Contains($"לא {st}") ||
                            clause.Contains($"בלי {st}") ||
                            clause.Contains($"אל תשים {st}") ||
                            clause.Contains($"אל תשבץ {st}") ||
                            clause.Contains($"לא טוב בעבודה ב{st}") ||
                            clause.Contains($"לא עובד {st}") ||
                            clause.Contains($"לא עובדת {st}"))
                        {
                            rule.BannedShiftTypes.Add(st);
                        }

                        if (clause.Contains($"רק {st}") || clause.Contains($"רק ב{st}"))
                        {
                            rule.OnlyShiftType = st;
                        }
                    }

                    if (clause.Contains("פעם אחת") || clause.Contains("רק 1") || clause.Contains("עד 1") || clause.Contains("מקסימום 1"))
                        rule.MaxWeeklyShifts = 1;
                    else if (clause.Contains("פעמיים") || clause.Contains("רק 2") || clause.Contains("עד 2") || clause.Contains("מקסימום 2"))
                        rule.MaxWeeklyShifts = 2;
                    else if (clause.Contains("שלוש פעמים") || clause.Contains("3 פעמים") || clause.Contains("רק 3") || clause.Contains("עד 3") || clause.Contains("מקסימום 3"))
                        rule.MaxWeeklyShifts = 3;
                    else if (clause.Contains("ארבע פעמים") || clause.Contains("4 פעמים") || clause.Contains("רק 4") || clause.Contains("עד 4") || clause.Contains("מקסימום 4"))
                        rule.MaxWeeklyShifts = 4;
                    else if (clause.Contains("חמש פעמים") || clause.Contains("5 פעמים") || clause.Contains("רק 5") || clause.Contains("עד 5") || clause.Contains("מקסימום 5"))
                        rule.MaxWeeklyShifts = 5;

                    var dayMap = new Dictionary<string, DayOfWeek>
                    {
                        { "ראשון", DayOfWeek.Sunday },
                        { "שני", DayOfWeek.Monday },
                        { "שלישי", DayOfWeek.Tuesday },
                        { "רביעי", DayOfWeek.Wednesday },
                        { "חמישי", DayOfWeek.Thursday },
                        { "שישי", DayOfWeek.Friday },
                        { "שבת", DayOfWeek.Saturday }
                    };

                    foreach (var kv in dayMap)
                    {
                        if (clause.Contains($"לא {kv.Key}") ||
                            clause.Contains($"לא ביום {kv.Key}") ||
                            clause.Contains($"בלי {kv.Key}") ||
                            clause.Contains($"בלי יום {kv.Key}"))
                        {
                            rule.BannedDaysOfWeek.Add(kv.Value);
                        }
                    }

                    if (clause.Contains("תעדיף") || clause.Contains("עדיפות") || clause.Contains("תן עדיפות"))
                    {
                        rule.PreferenceBonus += 80;
                    }
                }
            }

            return rules;
        }

        private async Task<List<GeminiPickDto>> TryGetGeminiAssignmentsAsync(
            string apiKey,
            string? managerNotes,
            bool strictAvailabilityOnly,
            List<OpenSlotInfo> openSlots,
            List<EmployeeInfo> employees,
            Dictionary<string, int> branchDepartments,
            List<AvailabilityInfo> availability,
            List<ConstraintInfo> constraints,
            Dictionary<int, int> weeklyShiftCount)
        {
            try
            {
                var payloadObj = new
                {
                    managerSpecialInstructions = managerNotes ?? "",
                    strictAvailabilityOnly,
                    openSlots = openSlots.Select(s => new
                    {
                        s.ShiftId,
                        Date = s.ShiftDate.ToString("yyyy-MM-dd"),
                        s.ShiftType,
                        s.Department
                    }),
                    employees = employees.Select(e => new
                    {
                        e.Id,
                        Name = e.DisplayName,
                        CurrentWeeklyShifts = weeklyShiftCount[e.Id],
                        CertifiedDepartments = branchDepartments
                            .Where(kv => e.AllowedDepartmentIds.Contains(kv.Value))
                            .Select(kv => kv.Key)
                            .ToList(),
                        AvailableFor = availability
                            .Where(a => a.UserId == e.Id && a.IsAvailable)
                            .Select(a => new { Date = a.AvailableDate.ToString("yyyy-MM-dd"), a.ShiftType })
                            .ToList(),
                        BlockedDates = constraints
                            .Where(c => c.UserId == e.Id && !c.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
                            .Select(c => c.ConstraintDate.ToString("yyyy-MM-dd"))
                            .ToList()
                    })
                };

                string availabilityRule = strictAvailabilityOnly
                    ? "5. STRICT AVAILABILITY MODE IS ON: You MUST ONLY assign an employee if that exact Date and ShiftType appears in their AvailableFor list. Leave slots unassigned if nobody submitted availability for them.\n"
                    : "5. Prefer employees who listed that Date and ShiftType in AvailableFor, unless managerSpecialInstructions requires strict availability for a specific employee.\n";

                string prompt = "You are an expert workforce shift scheduler AI. Assign employees to openSlots fairly.\n" +
                                "Rules:\n" +
                                "1. Strictly obey managerSpecialInstructions (written in Hebrew).\n" +
                                "2. Never assign an employee on any of their BlockedDates.\n" +
                                "3. Only assign an employee if Department is in their CertifiedDepartments (when CertifiedDepartments is non-empty).\n" +
                                "4. Never assign the same employee twice on the same Date.\n" +
                                availabilityRule +
                                "6. Keep CurrentWeeklyShifts balanced.\n" +
                                "Return ONLY a valid JSON array of objects with fields: shiftId (int), userId (int), reason (short Hebrew explanation).\n" +
                                "Data:\n" + JsonSerializer.Serialize(payloadObj);

                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                string url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={apiKey}";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new { parts = new[] { new { text = prompt } } }
                    },
                    generationConfig = new
                    {
                        responseMimeType = "application/json"
                    }
                };

                var response = await http.PostAsJsonAsync(url, requestBody);
                if (!response.IsSuccessStatusCode)
                    return new List<GeminiPickDto>();

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                string? rawText = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text")
                    .GetString();

                if (string.IsNullOrWhiteSpace(rawText))
                    return new List<GeminiPickDto>();

                rawText = rawText.Trim();
                if (rawText.StartsWith("```"))
                {
                    int firstNewLine = rawText.IndexOf('\n');
                    int lastFence = rawText.LastIndexOf("```");
                    if (firstNewLine >= 0 && lastFence > firstNewLine)
                        rawText = rawText.Substring(firstNewLine + 1, lastFence - firstNewLine - 1).Trim();
                }

                return JsonSerializer.Deserialize<List<GeminiPickDto>>(rawText, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }) ?? new List<GeminiPickDto>();
            }
            catch
            {
                return new List<GeminiPickDto>();
            }
        }

        private async Task<List<ShiftInfo>> LoadBranchWeekShiftsAsync(int branchId, DateTime weekStart, DateTime weekEnd)
        {
            var list = new List<ShiftInfo>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = @"SELECT Id, BranchId, Department, ShiftDate, StartTime, EndTime, ShiftType, RequiredWorkers
                           FROM Shifts
                           WHERE BranchId = @BranchId
                             AND IsActive = 1
                             AND ShiftDate >= @StartDate
                             AND ShiftDate <= @EndDate;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@BranchId", branchId);
            cmd.Parameters.AddWithValue("@StartDate", weekStart.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@EndDate", weekEnd.ToString("yyyy-MM-dd"));

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ShiftInfo
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    BranchId = Convert.ToInt32(reader["BranchId"]),
                    Department = reader["Department"] != DBNull.Value ? reader["Department"].ToString() : string.Empty,
                    ShiftDate = Convert.ToDateTime(reader["ShiftDate"]),
                    StartTime = (TimeSpan)reader["StartTime"],
                    EndTime = (TimeSpan)reader["EndTime"],
                    ShiftType = reader["ShiftType"].ToString() ?? string.Empty,
                    RequiredWorkers = Convert.ToInt32(reader["RequiredWorkers"])
                });
            }
            return list;
        }

        private async Task<List<EmployeeInfo>> LoadBranchEmployeesAsync(int branchId)
        {
            var list = new List<EmployeeInfo>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = @"SELECT Id, Username, FullName, RoleId
                           FROM Users
                           WHERE BranchId = @BranchId AND IsActive = 1 AND (RoleId = 2 OR RoleId = 3);";

            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@BranchId", branchId);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString()! : string.Empty;
                    string username = reader["Username"] != DBNull.Value ? reader["Username"].ToString()! : string.Empty;
                    list.Add(new EmployeeInfo
                    {
                        Id = Convert.ToInt32(reader["Id"]),
                        Username = username,
                        DisplayName = !string.IsNullOrWhiteSpace(fullName) ? fullName : username
                    });
                }
            }

            if (list.Count > 0)
            {
                string deptSql = "SELECT UserId, DepartmentId FROM UserDepartments;";
                using var deptCmd = new MySqlCommand(deptSql, conn);
                using var deptReader = await deptCmd.ExecuteReaderAsync();
                while (await deptReader.ReadAsync())
                {
                    int uid = Convert.ToInt32(deptReader["UserId"]);
                    int did = Convert.ToInt32(deptReader["DepartmentId"]);
                    var emp = list.FirstOrDefault(e => e.Id == uid);
                    emp?.AllowedDepartmentIds.Add(did);
                }
            }

            return list;
        }

        private async Task<Dictionary<string, int>> LoadBranchDepartmentsAsync(int branchId)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = "SELECT Id, Name FROM Departments WHERE BranchId = @BranchId AND IsActive = 1;";
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@BranchId", branchId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                string name = reader["Name"]?.ToString()?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(name) && !map.ContainsKey(name))
                {
                    map[name] = Convert.ToInt32(reader["Id"]);
                }
            }
            return map;
        }

        private async Task<List<AvailabilityInfo>> LoadWeekAvailabilityAsync(DateTime weekStart, DateTime weekEnd)
        {
            var list = new List<AvailabilityInfo>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = @"SELECT UserId, AvailableDate, ShiftType, IsAvailable
                           FROM Availability
                           WHERE AvailableDate >= @StartDate AND AvailableDate <= @EndDate;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@StartDate", weekStart.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@EndDate", weekEnd.ToString("yyyy-MM-dd"));

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new AvailabilityInfo
                {
                    UserId = Convert.ToInt32(reader["UserId"]),
                    AvailableDate = Convert.ToDateTime(reader["AvailableDate"]),
                    ShiftType = reader["ShiftType"].ToString() ?? string.Empty,
                    IsAvailable = Convert.ToBoolean(reader["IsAvailable"])
                });
            }
            return list;
        }

        private async Task<List<ConstraintInfo>> LoadWeekConstraintsAsync(DateTime weekStart, DateTime weekEnd)
        {
            var list = new List<ConstraintInfo>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = @"SELECT UserId, ConstraintDate, Status
                           FROM Constraints
                           WHERE ConstraintDate >= @StartDate AND ConstraintDate <= @EndDate;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@StartDate", weekStart.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@EndDate", weekEnd.ToString("yyyy-MM-dd"));

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ConstraintInfo
                {
                    UserId = Convert.ToInt32(reader["UserId"]),
                    ConstraintDate = Convert.ToDateTime(reader["ConstraintDate"]),
                    Status = reader["Status"] != DBNull.Value ? reader["Status"].ToString()! : "Pending"
                });
            }
            return list;
        }

        private class EmployeeNoteRule
        {
            public int? MaxWeeklyShifts { get; set; }
            public HashSet<string> BannedShiftTypes { get; } = new(StringComparer.OrdinalIgnoreCase);
            public string? OnlyShiftType { get; set; }
            public HashSet<DayOfWeek> BannedDaysOfWeek { get; } = new();
            public int PreferenceBonus { get; set; }
            public bool OnlySubmittedAvailability { get; set; }
        }

        private class ShiftInfo
        {
            public int Id { get; set; }
            public int BranchId { get; set; }
            public string? Department { get; set; }
            public DateTime ShiftDate { get; set; }
            public TimeSpan StartTime { get; set; }
            public TimeSpan EndTime { get; set; }
            public string ShiftType { get; set; } = string.Empty;
            public int RequiredWorkers { get; set; }
        }

        private class EmployeeInfo
        {
            public int Id { get; set; }
            public string Username { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public List<int> AllowedDepartmentIds { get; set; } = new();
        }

        private class AvailabilityInfo
        {
            public int UserId { get; set; }
            public DateTime AvailableDate { get; set; }
            public string ShiftType { get; set; } = string.Empty;
            public bool IsAvailable { get; set; }
        }

        private class ConstraintInfo
        {
            public int UserId { get; set; }
            public DateTime ConstraintDate { get; set; }
            public string Status { get; set; } = "Pending";
        }

        private class OpenSlotInfo
        {
            public int ShiftId { get; set; }
            public DateTime ShiftDate { get; set; }
            public string ShiftType { get; set; } = string.Empty;
            public string Department { get; set; } = string.Empty;
        }

        private class PlannedAssignment
        {
            public int ShiftId { get; set; }
            public int UserId { get; set; }
            public string UserName { get; set; } = string.Empty;
            public DateTime ShiftDate { get; set; }
            public string ShiftType { get; set; } = string.Empty;
            public string Department { get; set; } = string.Empty;
            public string Reason { get; set; } = string.Empty;
        }

        private class GeminiPickDto
        {
            public int ShiftId { get; set; }
            public int UserId { get; set; }
            public string? Reason { get; set; }
        }
    }

    public class AutoScheduleRequest
    {
        public int BranchId { get; set; }
        public DateTime WeekStartDate { get; set; }
        public List<string>? AllowedDepartments { get; set; }
        public string? ManagerNotes { get; set; }
    }

    public class AutoScheduleResponse
    {
        public bool Success { get; set; }
        public string EngineUsed { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public int AssignedCount { get; set; }
        public int RemainingOpenSlots { get; set; }
        public List<AiDecisionItem> Decisions { get; set; } = new();
    }

    public class AiDecisionItem
    {
        public string UserName { get; set; } = string.Empty;
        public DateTime ShiftDate { get; set; }
        public string ShiftType { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }
}