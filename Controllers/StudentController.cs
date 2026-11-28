using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartAttendance.Data;
using SmartAttendance.Models;
using SmartAttendance.Models.ViewModels;
using SmartAttendance.Services;

namespace SmartAttendance.Controllers
{
    [Authorize(Roles = "Student")]
    public class StudentController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public StudentController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var activeSessions = await GetActiveSessionsForStudentAsync(student.Id);
            var subjectStats = await GetSubjectStatsForStudentAsync(student.Id);

            int totalAttended = subjectStats.Sum(s => s.AttendedCount);
            int totalSessions = subjectStats.Sum(s => s.TotalSessionsCount);
            double overallPct = totalSessions > 0
                ? Math.Round((double)totalAttended / totalSessions * 100, 1)
                : 0;

            var model = new StudentDashboardViewModel
            {
                StudentName = student.FullName,
                EnrolledSubjectsCount = subjectStats.Count,
                ActiveSessionsCount = activeSessions.Count(s => !s.AlreadyMarked),
                TotalAttended = totalAttended,
                TotalSessions = totalSessions,
                OverallPercentage = overallPct,
                ActiveSessions = activeSessions,
                SubjectStats = subjectStats
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var enrolled = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Subject!)
                    .ThenInclude(s => s.Course)
                .Include(e => e.Subject!)
                    .ThenInclude(s => s.Faculty)
                .Where(e => e.StudentId == student.Id)
                .OrderBy(e => e.Subject!.Code)
                .Select(e => new StudentEnrolledSubjectItem
                {
                    SubjectId = e.SubjectId,
                    SubjectCode = e.Subject!.Code,
                    SubjectName = e.Subject.Name,
                    CourseName = e.Subject.Course!.Name,
                    FacultyName = e.Subject.Faculty!.FullName,
                    EnrolledAtUtc = e.EnrolledAtUtc
                })
                .ToListAsync();

            return View(new StudentProfileViewModel
            {
                FullName = student.FullName,
                Email = student.Email ?? string.Empty,
                IsActive = student.IsActive,
                EnrolledSubjects = enrolled
            });
        }

        [HttpGet]
        public async Task<IActionResult> ActiveSessions()
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var sessions = await GetActiveSessionsForStudentAsync(student.Id);
            return View(sessions);
        }

        [HttpGet]
        public async Task<IActionResult> Waiting()
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("StudentLogin", "Account");
            }

            var activeSessions = await GetActiveSessionsForStudentAsync(student.Id);
            int enrolledCount = await _db.StudentEnrollments
                .CountAsync(e => e.StudentId == student.Id);

            return View(new StudentWaitingViewModel
            {
                StudentName = student.FullName,
                Email = student.Email ?? string.Empty,
                EnrollmentNumber = student.EnrollmentNumber,
                EnrolledSubjectsCount = enrolledCount,
                ActiveSessions = activeSessions
            });
        }

        [HttpGet]
        public async Task<IActionResult> WaitingStatus()
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return Unauthorized(new { message = "Student account is inactive or unauthorized." });
            }

            var activeSessions = await GetActiveSessionsForStudentAsync(student.Id);
            return Json(new { activeSessions });
        }

        [HttpGet]
        [EnableRateLimiting("scan")]
        public async Task<IActionResult> VerifyAttendance(string? token)
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("StudentLogin", "Account");
            }

            var outcome = await TryMarkAttendanceByTokenAsync(student, token);
            if (outcome.Success && outcome.SessionId.HasValue)
            {
                TempData["Success"] = outcome.Message;
                return RedirectToAction("Confirmation", new { sessionId = outcome.SessionId.Value });
            }

            return View(new VerifyAttendanceResultViewModel
            {
                Success = false,
                AlreadyMarked = outcome.StatusCode == StatusCodes.Status409Conflict,
                Message = outcome.Message,
                SubjectCode = outcome.SubjectCode,
                SubjectName = outcome.SubjectName
            });
        }

        [HttpGet]
        public async Task<IActionResult> Scan()
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("Login", "Account");
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("scan")]
        public async Task<IActionResult> SubmitScan([FromBody] ScanSubmitRequest? request)
        {
            if (User.Identity?.IsAuthenticated != true || !User.IsInRole("Student"))
            {
                return Unauthorized(new { message = "You must be signed in as a student." });
            }

            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Your student account is inactive. Please contact the administrator."
                });
            }

            var outcome = await TryMarkAttendanceByTokenAsync(student, request?.Token);
            if (!outcome.Success)
            {
                return StatusCode(outcome.StatusCode, new { message = outcome.Message });
            }

            return Ok(new
            {
                success = true,
                message = outcome.Message,
                redirectUrl = Url.Action("Confirmation", "Student", new { sessionId = outcome.SessionId })
            });
        }

        private async Task<(bool Success, int StatusCode, string Message, int? SessionId, string? SubjectCode, string? SubjectName)>
            TryMarkAttendanceByTokenAsync(ApplicationUser student, string? rawInput)
        {
            string? rawToken = ExtractTokenFromPayload(rawInput);
            if (string.IsNullOrWhiteSpace(rawToken) || rawToken.Length > 256)
            {
                return (false, StatusCodes.Status400BadRequest, "No valid QR token was provided.", null, null, null);
            }

            string tokenHash = QrTokenService.ComputeSha256Hex(rawToken);
            DateTime nowUtc = DateTime.UtcNow;

            var qrToken = await _db.QrTokens
                .AsNoTracking()
                .Include(q => q.AttendanceSession!)
                    .ThenInclude(s => s.Subject!)
                        .ThenInclude(sub => sub.Course)
                .FirstOrDefaultAsync(q => q.TokenHash == tokenHash);

            if (qrToken == null)
            {
                return (false, StatusCodes.Status400BadRequest,
                    "Invalid QR code. Please scan the live QR displayed by your faculty.", null, null, null);
            }

            var session = qrToken.AttendanceSession;
            string? subjectCode = session?.Subject?.Code;
            string? subjectName = session?.Subject?.Name;

            if (qrToken.ExpiresAtUtc < nowUtc)
            {
                return (false, StatusCodes.Status400BadRequest,
                    "This QR code has expired. Please scan the newly refreshed QR code.", null, subjectCode, subjectName);
            }

            if (session == null ||
                session.Status != AttendanceSessionStatus.Active ||
                session.Subject == null ||
                !session.Subject.IsActive ||
                session.Subject.Course == null ||
                !session.Subject.Course.IsActive)
            {
                return (false, StatusCodes.Status400BadRequest,
                    "This attendance session is no longer active.", null, subjectCode, subjectName);
            }

            bool isEnrolled = await _db.StudentEnrollments
                .AnyAsync(e => e.SubjectId == session.SubjectId && e.StudentId == student.Id);

            if (!isEnrolled)
            {
                return (false, StatusCodes.Status403Forbidden,
                    $"You are not enrolled in {session.Subject.Code} - {session.Subject.Name}.",
                    null, subjectCode, subjectName);
            }

            bool alreadyMarked = await _db.AttendanceRecords
                .AnyAsync(r => r.AttendanceSessionId == session.Id && r.StudentId == student.Id);

            if (alreadyMarked)
            {
                return (false, StatusCodes.Status409Conflict,
                    $"Your attendance for {session.Subject.Code} has already been marked in this session.",
                    session.Id, subjectCode, subjectName);
            }

            var record = new AttendanceRecord
            {
                AttendanceSessionId = session.Id,
                StudentId = student.Id,
                MarkedAtUtc = nowUtc
            };

            _db.AttendanceRecords.Add(record);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                bool duplicateExists = IsUniqueConstraintViolation(ex) ||
                    await _db.AttendanceRecords.AnyAsync(r => r.AttendanceSessionId == session.Id && r.StudentId == student.Id);

                if (duplicateExists)
                {
                    return (false, StatusCodes.Status409Conflict,
                        $"Your attendance for {session.Subject.Code} has already been marked in this session.",
                        session.Id, subjectCode, subjectName);
                }

                throw;
            }

            return (true, StatusCodes.Status200OK,
                "Attendance marked successfully!", session.Id, subjectCode, subjectName);
        }

        private static string? ExtractTokenFromPayload(string? payload)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return null;
            }

            string trimmed = payload.Trim();
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Query))
            {
                var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
                if (query.TryGetValue("token", out var tokenValues) && !string.IsNullOrWhiteSpace(tokenValues.FirstOrDefault()))
                {
                    return tokenValues.First()!.Trim();
                }
            }

            return trimmed;
        }

        [HttpGet]
        public async Task<IActionResult> Confirmation(int sessionId)
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var record = await _db.AttendanceRecords
                .AsNoTracking()
                .Include(r => r.AttendanceSession!)
                    .ThenInclude(s => s.Subject!)
                        .ThenInclude(sub => sub.Course)
                .Include(r => r.AttendanceSession!)
                    .ThenInclude(s => s.Faculty)
                .FirstOrDefaultAsync(r => r.AttendanceSessionId == sessionId && r.StudentId == student.Id);

            if (record == null || record.AttendanceSession == null)
            {
                TempData["Error"] = "Attendance confirmation record not found.";
                return RedirectToAction("ActiveSessions");
            }

            var session = record.AttendanceSession;

            return View(new ScanConfirmationViewModel
            {
                SessionId = session.Id,
                SubjectCode = session.Subject!.Code,
                SubjectName = session.Subject.Name,
                CourseName = session.Subject.Course!.Name,
                FacultyName = session.Faculty!.FullName,
                SessionStartedAtUtc = session.StartedAtUtc,
                MarkedAtUtc = record.MarkedAtUtc
            });
        }

        [HttpGet]
        public async Task<IActionResult> History(int? subjectId)
        {
            var student = await GetActiveStudentAsync();
            if (student == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var subjectStats = await GetSubjectStatsForStudentAsync(student.Id);
            var enrolledSubjectIds = subjectStats.Select(s => s.SubjectId).ToList();

            if (subjectId.HasValue && !enrolledSubjectIds.Contains(subjectId.Value))
            {
                return Forbid();
            }

            var targetSubjectIds = subjectId.HasValue
                ? new List<int> { subjectId.Value }
                : enrolledSubjectIds;

            var sessions = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .Include(s => s.Faculty)
                .Where(s => targetSubjectIds.Contains(s.SubjectId))
                .OrderByDescending(s => s.StartedAtUtc)
                .ToListAsync();

            var markedBySession = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.StudentId == student.Id)
                .ToDictionaryAsync(r => r.AttendanceSessionId, r => r.MarkedAtUtc);

            var records = sessions.Select(s =>
            {
                bool present = markedBySession.TryGetValue(s.Id, out DateTime markedAtUtc);
                return new StudentHistoryRecordViewModel
                {
                    SessionId = s.Id,
                    SubjectCode = s.Subject!.Code,
                    SubjectName = s.Subject.Name,
                    CourseName = s.Subject.Course!.Name,
                    FacultyName = s.Faculty!.FullName,
                    SessionStartedAtUtc = s.StartedAtUtc,
                    MarkedAtUtc = present ? markedAtUtc : null,
                    WasPresent = present
                };
            }).ToList();

            int overallAttended = subjectStats.Sum(s => s.AttendedCount);
            int overallSessions = subjectStats.Sum(s => s.TotalSessionsCount);
            double overallPct = overallSessions > 0
                ? Math.Round((double)overallAttended / overallSessions * 100, 1)
                : 0;

            return View(new StudentHistoryViewModel
            {
                SubjectId = subjectId,
                OverallAttended = overallAttended,
                OverallSessions = overallSessions,
                OverallPercentage = overallPct,
                SubjectStats = subjectStats,
                Records = records
            });
        }

        // ==================== HELPERS ====================

        private async Task<ApplicationUser?> GetActiveStudentAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null || !user.IsActive)
            {
                return null;
            }
            return user;
        }

        private async Task<List<StudentActiveSessionViewModel>> GetActiveSessionsForStudentAsync(string studentId)
        {
            var enrolledSubjectIds = await _db.StudentEnrollments
                .AsNoTracking()
                .Where(e => e.StudentId == studentId)
                .Select(e => e.SubjectId)
                .ToListAsync();

            if (enrolledSubjectIds.Count == 0)
            {
                return new List<StudentActiveSessionViewModel>();
            }

            var markedMap = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.StudentId == studentId)
                .ToDictionaryAsync(r => r.AttendanceSessionId, r => r.MarkedAtUtc);

            var activeSessions = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .Include(s => s.Faculty)
                .Where(s =>
                    enrolledSubjectIds.Contains(s.SubjectId) &&
                    s.Status == AttendanceSessionStatus.Active &&
                    s.Subject!.IsActive &&
                    s.Subject.Course!.IsActive)
                .OrderByDescending(s => s.StartedAtUtc)
                .ToListAsync();

            return activeSessions.Select(s =>
            {
                bool alreadyMarked = markedMap.TryGetValue(s.Id, out DateTime markedAtUtc);
                return new StudentActiveSessionViewModel
                {
                    SessionId = s.Id,
                    SubjectCode = s.Subject!.Code,
                    SubjectName = s.Subject.Name,
                    CourseName = s.Subject.Course!.Name,
                    FacultyName = s.Faculty!.FullName,
                    StartedAtUtc = s.StartedAtUtc,
                    AlreadyMarked = alreadyMarked,
                    MarkedAtUtc = alreadyMarked ? markedAtUtc : null
                };
            }).ToList();
        }

        private async Task<List<StudentSubjectStatViewModel>> GetSubjectStatsForStudentAsync(string studentId)
        {
            var enrolledSubjects = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Subject!)
                    .ThenInclude(s => s.Course)
                .Include(e => e.Subject!)
                    .ThenInclude(s => s.Faculty)
                .Where(e => e.StudentId == studentId)
                .OrderBy(e => e.Subject!.Code)
                .Select(e => e.Subject!)
                .ToListAsync();

            if (enrolledSubjects.Count == 0)
            {
                return new List<StudentSubjectStatViewModel>();
            }

            var subjectIds = enrolledSubjects.Select(s => s.Id).ToList();

            var sessionCounts = await _db.AttendanceSessions
                .AsNoTracking()
                .Where(s => subjectIds.Contains(s.SubjectId))
                .GroupBy(s => s.SubjectId)
                .Select(g => new { SubjectId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SubjectId, x => x.Count);

            var attendedCounts = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.StudentId == studentId && subjectIds.Contains(r.AttendanceSession!.SubjectId))
                .GroupBy(r => r.AttendanceSession!.SubjectId)
                .Select(g => new { SubjectId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SubjectId, x => x.Count);

            return enrolledSubjects.Select(s =>
            {
                int total = sessionCounts.GetValueOrDefault(s.Id, 0);
                int attended = attendedCounts.GetValueOrDefault(s.Id, 0);
                double pct = total > 0 ? Math.Round((double)attended / total * 100, 1) : 0;

                return new StudentSubjectStatViewModel
                {
                    SubjectId = s.Id,
                    SubjectCode = s.Code,
                    SubjectName = s.Name,
                    CourseName = s.Course!.Name,
                    FacultyName = s.Faculty!.FullName,
                    AttendedCount = attended,
                    TotalSessionsCount = total,
                    Percentage = pct
                };
            }).ToList();
        }

        private static bool IsUniqueConstraintViolation(DbUpdateException ex)
        {
            return ex.InnerException is SqlException sqlEx &&
                   (sqlEx.Number == 2601 || sqlEx.Number == 2627);
        }
    }
}
