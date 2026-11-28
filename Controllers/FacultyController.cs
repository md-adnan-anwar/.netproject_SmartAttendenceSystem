using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartAttendance.Data;
using SmartAttendance.Models;
using SmartAttendance.Models.ViewModels;
using SmartAttendance.Services;

namespace SmartAttendance.Controllers
{
    [Authorize(Roles = "Faculty")]
    public class FacultyController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly QrTokenService _qrTokenService;
        private readonly PermanentQrService _permanentQrService;
        private readonly QrSettings _qrSettings;

        public FacultyController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            QrTokenService qrTokenService,
            PermanentQrService permanentQrService,
            IOptions<QrSettings> qrSettings)
        {
            _db = db;
            _userManager = userManager;
            _qrTokenService = qrTokenService;
            _permanentQrService = permanentQrService;
            _qrSettings = qrSettings.Value;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var subjects = await GetFacultySubjectsAsync(faculty.Id);

            var activeSessions = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .Where(s => s.FacultyId == faculty.Id && s.Status == AttendanceSessionStatus.Active)
                .OrderByDescending(s => s.StartedAtUtc)
                .Select(s => new FacultySessionItemViewModel
                {
                    SessionId = s.Id,
                    SubjectId = s.SubjectId,
                    SubjectCode = s.Subject!.Code,
                    SubjectName = s.Subject.Name,
                    CourseName = s.Subject.Course!.Name,
                    StartedAtUtc = s.StartedAtUtc,
                    Status = s.Status,
                    PresentCount = _db.AttendanceRecords.Count(r => r.AttendanceSessionId == s.Id),
                    EnrolledCount = _db.StudentEnrollments.Count(e => e.SubjectId == s.SubjectId),
                    Notes = s.Notes
                })
                .ToListAsync();

            foreach (var session in activeSessions)
            {
                session.AttendancePercentage = session.EnrolledCount > 0
                    ? Math.Round((double)session.PresentCount / session.EnrolledCount * 100, 1)
                    : 0;
            }

            var model = new FacultyDashboardViewModel
            {
                FacultyName = faculty.FullName,
                TotalSubjects = subjects.Count,
                ActiveSessionsCount = activeSessions.Count,
                TotalSessionsConducted = await _db.AttendanceSessions.CountAsync(s => s.FacultyId == faculty.Id),
                TotalAttendanceMarked = await _db.AttendanceRecords.CountAsync(r => r.AttendanceSession!.FacultyId == faculty.Id),
                Subjects = subjects,
                ActiveSessions = activeSessions
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> MySubjects()
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var subjects = await GetFacultySubjectsAsync(faculty.Id);
            return View(subjects);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartSession(int subjectId, string? notes)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return Unauthorized();
            }

            var subject = await _db.Subjects
                .Include(s => s.Course)
                .FirstOrDefaultAsync(s => s.Id == subjectId && s.FacultyId == faculty.Id);

            if (subject == null)
            {
                return Forbid();
            }

            if (!subject.IsActive || subject.Course == null || !subject.Course.IsActive)
            {
                TempData["Error"] = "Cannot start a session for an inactive subject or course.";
                return RedirectToAction("MySubjects");
            }

            var existingActive = await _db.AttendanceSessions
                .FirstOrDefaultAsync(s =>
                    s.SubjectId == subjectId &&
                    s.FacultyId == faculty.Id &&
                    s.Status == AttendanceSessionStatus.Active);

            if (existingActive != null)
            {
                TempData["Info"] = $"An active session for {subject.Code} is already running.";
                return RedirectToAction("LiveSession", new { id = existingActive.Id });
            }

            int intervalSeconds = Math.Clamp(_qrSettings.TokenLifetimeSeconds, 5, 300);

            var session = new AttendanceSession
            {
                SubjectId = subject.Id,
                FacultyId = faculty.Id,
                StartedAtUtc = DateTime.UtcNow,
                Status = AttendanceSessionStatus.Active,
                QrIntervalSeconds = intervalSeconds,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
            };

            _db.AttendanceSessions.Add(session);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Attendance session started for {subject.Code} - {subject.Name}.";
            return RedirectToAction("LiveSession", new { id = session.Id });
        }

        [HttpGet]
        public async Task<IActionResult> LiveSession(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var session = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (session == null)
            {
                return NotFound();
            }

            if (session.Status != AttendanceSessionStatus.Active)
            {
                TempData["Info"] = "This session has already ended.";
                return RedirectToAction("SessionDetails", new { id = session.Id });
            }

            int enrolledCount = await _db.StudentEnrollments
                .CountAsync(e => e.SubjectId == session.SubjectId);

            var model = new FacultyLiveSessionViewModel
            {
                SessionId = session.Id,
                SubjectId = session.SubjectId,
                SubjectCode = session.Subject!.Code,
                SubjectName = session.Subject.Name,
                CourseName = session.Subject.Course!.Name,
                StartedAtUtc = session.StartedAtUtc,
                QrIntervalSeconds = session.QrIntervalSeconds,
                EnrolledCount = enrolledCount,
                Notes = session.Notes,
                Status = session.Status
            };

            ViewBag.BaseUrl = _permanentQrService.ResolveBaseUrl(Request);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RotateQrToken(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return Unauthorized(new { message = "Faculty account is inactive or unauthorized." });
            }

            var session = await _db.AttendanceSessions
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (session == null)
            {
                return NotFound(new { message = "Session not found." });
            }

            if (session.Status != AttendanceSessionStatus.Active)
            {
                return BadRequest(new { message = "Session is closed." });
            }

            var (rawToken, expiresAtUtc) = await _qrTokenService.IssueTokenAsync(
                session.Id,
                session.QrIntervalSeconds);

            return Json(new
            {
                token = rawToken,
                expiresAtUtc = expiresAtUtc.ToString("O"),
                intervalSeconds = session.QrIntervalSeconds
            });
        }

        [HttpGet]
        public async Task<IActionResult> LiveAttendees(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return Unauthorized();
            }

            var session = await _db.AttendanceSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (session == null)
            {
                return NotFound();
            }

            int enrolledCount = await _db.StudentEnrollments
                .CountAsync(e => e.SubjectId == session.SubjectId);

            var attendees = await _db.AttendanceRecords
                .AsNoTracking()
                .Include(r => r.Student)
                .Where(r => r.AttendanceSessionId == session.Id)
                .OrderByDescending(r => r.MarkedAtUtc)
                .Select(r => new
                {
                    fullName = r.Student!.FullName,
                    email = r.Student.Email ?? string.Empty,
                    markedAtUtc = r.MarkedAtUtc.ToString("O")
                })
                .ToListAsync();

            return Json(new
            {
                status = session.Status.ToString(),
                enrolledCount,
                presentCount = attendees.Count,
                attendees
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StopSession(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return Unauthorized();
            }

            var session = await _db.AttendanceSessions
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (session == null)
            {
                return NotFound();
            }

            if (session.Status == AttendanceSessionStatus.Active)
            {
                session.Status = AttendanceSessionStatus.Closed;
                session.EndedAtUtc = DateTime.UtcNow;

                await _db.QrTokens
                    .Where(q => q.AttendanceSessionId == session.Id)
                    .ExecuteDeleteAsync();

                await _db.SaveChangesAsync();
                TempData["Success"] = "Attendance session closed successfully.";
            }

            return RedirectToAction("SessionDetails", new { id = session.Id });
        }

        [HttpGet]
        public async Task<IActionResult> Sessions(int? subjectId)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var subjects = await GetFacultySubjectsAsync(faculty.Id);

            if (subjectId.HasValue && subjects.All(s => s.Id != subjectId.Value))
            {
                return Forbid();
            }

            var query = _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .Where(s => s.FacultyId == faculty.Id);

            if (subjectId.HasValue)
            {
                query = query.Where(s => s.SubjectId == subjectId.Value);
            }

            var sessions = await query
                .OrderByDescending(s => s.StartedAtUtc)
                .Select(s => new FacultySessionItemViewModel
                {
                    SessionId = s.Id,
                    SubjectId = s.SubjectId,
                    SubjectCode = s.Subject!.Code,
                    SubjectName = s.Subject.Name,
                    CourseName = s.Subject.Course!.Name,
                    StartedAtUtc = s.StartedAtUtc,
                    EndedAtUtc = s.EndedAtUtc,
                    Status = s.Status,
                    PresentCount = _db.AttendanceRecords.Count(r => r.AttendanceSessionId == s.Id),
                    EnrolledCount = _db.StudentEnrollments.Count(e => e.SubjectId == s.SubjectId),
                    Notes = s.Notes
                })
                .ToListAsync();

            foreach (var session in sessions)
            {
                session.AttendancePercentage = session.EnrolledCount > 0
                    ? Math.Round((double)session.PresentCount / session.EnrolledCount * 100, 1)
                    : 0;
            }

            return View(new FacultySessionsHistoryViewModel
            {
                SubjectId = subjectId,
                Subjects = subjects,
                Sessions = sessions
            });
        }

        [HttpGet]
        public async Task<IActionResult> SessionDetails(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var session = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (session == null)
            {
                return NotFound();
            }

            var present = await _db.AttendanceRecords
                .AsNoTracking()
                .Include(r => r.Student)
                .Where(r => r.AttendanceSessionId == session.Id)
                .OrderBy(r => r.Student!.FullName)
                .Select(r => new SessionAttendeeItem
                {
                    StudentId = r.StudentId,
                    FullName = r.Student!.FullName,
                    Email = r.Student.Email ?? string.Empty,
                    MarkedAtUtc = r.MarkedAtUtc
                })
                .ToListAsync();

            var presentIds = present.Select(p => p.StudentId).ToHashSet();

            var enrolled = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Student)
                .Where(e => e.SubjectId == session.SubjectId)
                .OrderBy(e => e.Student!.FullName)
                .Select(e => new SessionAttendeeItem
                {
                    StudentId = e.StudentId,
                    FullName = e.Student!.FullName,
                    Email = e.Student.Email ?? string.Empty
                })
                .ToListAsync();

            var absent = enrolled.Where(e => !presentIds.Contains(e.StudentId)).ToList();

            return View(new FacultySessionDetailsViewModel
            {
                SessionId = session.Id,
                SubjectId = session.SubjectId,
                SubjectCode = session.Subject!.Code,
                SubjectName = session.Subject.Name,
                CourseName = session.Subject.Course!.Name,
                StartedAtUtc = session.StartedAtUtc,
                EndedAtUtc = session.EndedAtUtc,
                Status = session.Status,
                Notes = session.Notes,
                PresentStudents = present,
                AbsentStudents = absent
            });
        }

        [HttpGet]
        public async Task<IActionResult> SubjectStatistics(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var subject = await _db.Subjects
                .AsNoTracking()
                .Include(s => s.Course)
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (subject == null)
            {
                return NotFound();
            }

            int totalSessions = await _db.AttendanceSessions
                .CountAsync(s => s.SubjectId == id && s.FacultyId == faculty.Id);

            var enrolledStudents = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Student)
                .Where(e => e.SubjectId == id)
                .OrderBy(e => e.Student!.FullName)
                .Select(e => new
                {
                    e.StudentId,
                    e.Student!.FullName,
                    Email = e.Student.Email ?? string.Empty
                })
                .ToListAsync();

            var countsByStudent = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.AttendanceSession!.SubjectId == id && r.AttendanceSession.FacultyId == faculty.Id)
                .GroupBy(r => r.StudentId)
                .Select(g => new { StudentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.StudentId, x => x.Count);

            var rows = enrolledStudents.Select(s =>
            {
                int attended = countsByStudent.GetValueOrDefault(s.StudentId, 0);
                double pct = totalSessions > 0 ? Math.Round((double)attended / totalSessions * 100, 1) : 0;
                return new StudentSubjectAttendanceRow
                {
                    StudentId = s.StudentId,
                    FullName = s.FullName,
                    Email = s.Email,
                    AttendedSessions = attended,
                    TotalSessions = totalSessions,
                    Percentage = pct
                };
            }).ToList();

            int totalExpected = totalSessions * enrolledStudents.Count;
            int totalAttended = rows.Sum(r => r.AttendedSessions);
            double overallPct = totalExpected > 0 ? Math.Round((double)totalAttended / totalExpected * 100, 1) : 0;

            return View(new FacultySubjectStatisticsViewModel
            {
                SubjectId = subject.Id,
                SubjectCode = subject.Code,
                SubjectName = subject.Name,
                CourseName = subject.Course!.Name,
                TotalSessions = totalSessions,
                EnrolledCount = enrolledStudents.Count,
                OverallPercentage = overallPct,
                StudentStats = rows
            });
        }

        [HttpGet]
        public async Task<IActionResult> ExportSessionCsv(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return Unauthorized();
            }

            var session = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject)
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (session == null)
            {
                return NotFound();
            }

            var records = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.AttendanceSessionId == id)
                .ToDictionaryAsync(r => r.StudentId, r => r.MarkedAtUtc);

            var enrolled = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Student)
                .Where(e => e.SubjectId == session.SubjectId)
                .OrderBy(e => e.Student!.FullName)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("SubjectCode,SubjectName,SessionId,SessionStartedUtc,StudentName,StudentEmail,Status,MarkedAtUtc");

            foreach (var item in enrolled)
            {
                bool present = records.TryGetValue(item.StudentId, out DateTime markedAtUtc);
                sb.AppendLine(string.Join(",",
                    CsvCell(session.Subject!.Code),
                    CsvCell(session.Subject.Name),
                    session.Id.ToString(),
                    CsvCell(session.StartedAtUtc.ToString("O")),
                    CsvCell(item.Student?.FullName ?? string.Empty),
                    CsvCell(item.Student?.Email ?? string.Empty),
                    present ? "Present" : "Absent",
                    present ? CsvCell(markedAtUtc.ToString("O")) : string.Empty));
            }

            string fileName = $"{session.Subject!.Code}_Session_{session.Id}_{session.StartedAtUtc:yyyyMMdd_HHmm}.csv";
            byte[] csvBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(csvBytes, "text/csv; charset=utf-8", fileName);
        }

        [HttpGet]
        public async Task<IActionResult> ExportSubjectCsv(int id)
        {
            var faculty = await GetActiveFacultyAsync();
            if (faculty == null)
            {
                return Unauthorized();
            }

            var subject = await _db.Subjects
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id && s.FacultyId == faculty.Id);

            if (subject == null)
            {
                return NotFound();
            }

            int totalSessions = await _db.AttendanceSessions
                .CountAsync(s => s.SubjectId == id && s.FacultyId == faculty.Id);

            var enrolled = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Student)
                .Where(e => e.SubjectId == id)
                .OrderBy(e => e.Student!.FullName)
                .ToListAsync();

            var countsByStudent = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.AttendanceSession!.SubjectId == id && r.AttendanceSession.FacultyId == faculty.Id)
                .GroupBy(r => r.StudentId)
                .Select(g => new { StudentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.StudentId, x => x.Count);

            var sb = new StringBuilder();
            sb.AppendLine("SubjectCode,SubjectName,StudentName,StudentEmail,AttendedSessions,TotalSessions,AttendancePercentage");

            foreach (var item in enrolled)
            {
                int attended = countsByStudent.GetValueOrDefault(item.StudentId, 0);
                double pct = totalSessions > 0 ? Math.Round((double)attended / totalSessions * 100, 1) : 0;

                sb.AppendLine(string.Join(",",
                    CsvCell(subject.Code),
                    CsvCell(subject.Name),
                    CsvCell(item.Student?.FullName ?? string.Empty),
                    CsvCell(item.Student?.Email ?? string.Empty),
                    attended.ToString(),
                    totalSessions.ToString(),
                    pct.ToString("0.0")));
            }

            string fileName = $"{subject.Code}_Attendance_Summary_{DateTime.UtcNow:yyyyMMdd}.csv";
            byte[] csvBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(csvBytes, "text/csv; charset=utf-8", fileName);
        }

        // ==================== HELPERS ====================

        private async Task<ApplicationUser?> GetActiveFacultyAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null || !user.IsActive)
            {
                return null;
            }
            return user;
        }

        private async Task<List<FacultySubjectItemViewModel>> GetFacultySubjectsAsync(string facultyId)
        {
            return await _db.Subjects
                .AsNoTracking()
                .Include(s => s.Course)
                .Where(s => s.FacultyId == facultyId)
                .OrderBy(s => s.Code)
                .Select(s => new FacultySubjectItemViewModel
                {
                    Id = s.Id,
                    Code = s.Code,
                    Name = s.Name,
                    CourseCode = s.Course!.Code,
                    CourseName = s.Course.Name,
                    IsActive = s.IsActive && s.Course.IsActive,
                    EnrolledCount = s.Enrollments.Count,
                    TotalSessionsCount = s.AttendanceSessions.Count(a => a.FacultyId == facultyId),
                    ActiveSessionId = s.AttendanceSessions
                        .Where(a => a.FacultyId == facultyId && a.Status == AttendanceSessionStatus.Active)
                        .Select(a => (int?)a.Id)
                        .FirstOrDefault()
                })
                .ToListAsync();
        }

        private static string CsvCell(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            string trimmedStart = value.TrimStart();
            if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ||
                (trimmedStart.Length > 0 && trimmedStart[0] is '=' or '+' or '-' or '@'))
            {
                value = "'" + value;
            }

            if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            {
                value = "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            return value;
        }
    }
}
