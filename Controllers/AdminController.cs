using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SmartAttendance.Data;
using SmartAttendance.Models;
using SmartAttendance.Models.ViewModels;
using SmartAttendance.Services;

namespace SmartAttendance.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;
        private readonly PermanentQrService _permanentQrService;

        public AdminController(
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db,
            PermanentQrService permanentQrService)
        {
            _userManager = userManager;
            _db = db;
            _permanentQrService = permanentQrService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var students = await _userManager.GetUsersInRoleAsync("Student");
            var faculty = await _userManager.GetUsersInRoleAsync("Faculty");

            var recentSessions = await _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .Include(s => s.Faculty)
                .OrderByDescending(s => s.StartedAtUtc)
                .Take(6)
                .Select(s => new AdminSessionItemViewModel
                {
                    SessionId = s.Id,
                    SubjectCode = s.Subject!.Code,
                    SubjectName = s.Subject.Name,
                    CourseName = s.Subject.Course!.Name,
                    FacultyName = s.Faculty!.FullName,
                    StartedAtUtc = s.StartedAtUtc,
                    EndedAtUtc = s.EndedAtUtc,
                    Status = s.Status,
                    PresentCount = _db.AttendanceRecords.Count(r => r.AttendanceSessionId == s.Id),
                    EnrolledCount = _db.StudentEnrollments.Count(e => e.SubjectId == s.SubjectId)
                })
                .ToListAsync();

            var model = new AdminDashboardViewModel
            {
                TotalStudents = students.Count,
                ActiveStudents = students.Count(s => s.IsActive),
                TotalFaculty = faculty.Count,
                ActiveFaculty = faculty.Count(f => f.IsActive),
                TotalCourses = await _db.Courses.CountAsync(),
                TotalSubjects = await _db.Subjects.CountAsync(),
                ActiveSessionsCount = await _db.AttendanceSessions.CountAsync(s => s.Status == AttendanceSessionStatus.Active),
                TotalAttendanceRecords = await _db.AttendanceRecords.CountAsync(),
                RecentSessions = recentSessions
            };

            ViewBag.TotalStudents = model.TotalStudents;
            ViewBag.TotalFaculty = model.TotalFaculty;

            return View(model);
        }

        // ==================== FACULTY MANAGEMENT ====================

        [HttpGet]
        public async Task<IActionResult> ManageFaculty(string? search, string? status)
        {
            var facultyUsers = await _userManager.GetUsersInRoleAsync("Faculty");
            var subjectCounts = await _db.Subjects
                .GroupBy(s => s.FacultyId)
                .Select(g => new { FacultyId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.FacultyId, x => x.Count);

            var filtered = FilterUsers(facultyUsers, search, status)
                .Select(u => new UserListItemViewModel
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Email = u.Email ?? string.Empty,
                    IsActive = u.IsActive,
                    IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow,
                    RelatedCount = subjectCounts.GetValueOrDefault(u.Id, 0)
                })
                .ToList();

            return View(new ManageUsersViewModel
            {
                RoleName = "Faculty",
                Search = search,
                Status = status,
                Users = filtered
            });
        }

        [HttpGet]
        public IActionResult CreateFaculty()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFaculty(
            string fullName, string email, string password)
        {
            if (string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "All fields are required.";
                return View();
            }

            fullName = fullName.Trim();
            email = email.Trim();

            if (fullName.Length > 100 ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ViewBag.Error = "Please enter valid details.";
                return View();
            }

            if (await _userManager.FindByEmailAsync(email) != null)
            {
                ViewBag.Error = "This email is already registered.";
                return View();
            }

            var faculty = new ApplicationUser
            {
                FullName = fullName,
                UserName = email,
                Email = email,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(faculty, password);

            if (!result.Succeeded)
            {
                ViewBag.Error = string.Join(" ",
                    result.Errors.Select(e => e.Description));
                return View();
            }

            var roleResult = await _userManager.AddToRoleAsync(faculty, "Faculty");

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(faculty);
                ViewBag.Error = "Faculty role assignment failed.";
                return View();
            }

            TempData["Success"] = "Faculty account created successfully!";
            return RedirectToAction("ManageFaculty");
        }

        // ==================== STUDENT MANAGEMENT ====================

        [HttpGet]
        public async Task<IActionResult> ManageStudents(string? search, string? status)
        {
            var students = await _userManager.GetUsersInRoleAsync("Student");
            var enrollmentCounts = await _db.StudentEnrollments
                .GroupBy(e => e.StudentId)
                .Select(g => new { StudentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.StudentId, x => x.Count);

            var filtered = FilterUsers(students, search, status)
                .Select(u => new UserListItemViewModel
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Email = u.Email ?? string.Empty,
                    IsActive = u.IsActive,
                    IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow,
                    RelatedCount = enrollmentCounts.GetValueOrDefault(u.Id, 0)
                })
                .ToList();

            ViewBag.Search = search;
            ViewBag.Status = status;

            return View(filtered);
        }

        [HttpGet]
        public IActionResult CreateStudent()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStudent(
            string fullName, string email, string password)
        {
            if (string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "All fields are required.";
                return View();
            }

            fullName = fullName.Trim();
            email = email.Trim();

            if (fullName.Length > 100 ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ViewBag.Error = "Please enter valid details.";
                return View();
            }

            if (await _userManager.FindByEmailAsync(email) != null)
            {
                ViewBag.Error = "This email is already registered.";
                return View();
            }

            var student = new ApplicationUser
            {
                FullName = fullName,
                UserName = email,
                Email = email,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(student, password);

            if (!result.Succeeded)
            {
                ViewBag.Error = string.Join(" ",
                    result.Errors.Select(e => e.Description));
                return View();
            }

            var roleResult = await _userManager.AddToRoleAsync(student, "Student");

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(student);
                ViewBag.Error = "Student role assignment failed.";
                return View();
            }

            TempData["Success"] = "Student account created successfully!";
            return RedirectToAction("ManageStudents");
        }

        [HttpGet]
        public async Task<IActionResult> EditStudent(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var student = await _userManager.FindByIdAsync(id);

            if (student == null ||
                !await _userManager.IsInRoleAsync(student, "Student"))
                return NotFound();

            return View(student);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditStudent(
            string id, string fullName, string email)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var student = await _userManager.FindByIdAsync(id);

            if (student == null ||
                !await _userManager.IsInRoleAsync(student, "Student"))
                return NotFound();

            fullName = fullName?.Trim() ?? "";
            email = email?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(fullName) ||
                fullName.Length > 100 ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ViewBag.Error = "Please enter a valid name and email.";
                return View(student);
            }

            var existingUser = await _userManager.FindByEmailAsync(email);

            if (existingUser != null && existingUser.Id != student.Id)
            {
                ViewBag.Error = "This email is already in use.";
                return View(student);
            }

            student.FullName = fullName;
            student.Email = email;
            student.UserName = email;

            var result = await _userManager.UpdateAsync(student);

            if (!result.Succeeded)
            {
                ViewBag.Error = string.Join(" ",
                    result.Errors.Select(e => e.Description));
                return View(student);
            }

            TempData["Success"] = "Student updated successfully!";
            return RedirectToAction("ManageStudents");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteStudent(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var student = await _userManager.FindByIdAsync(id);

            if (student == null ||
                !await _userManager.IsInRoleAsync(student, "Student"))
                return NotFound();

            bool hasHistory = await _db.StudentEnrollments.AnyAsync(e => e.StudentId == id)
                || await _db.AttendanceRecords.AnyAsync(r => r.StudentId == id);

            if (hasHistory)
            {
                TempData["Error"] = "Cannot delete student with existing enrollments or attendance records. Deactivate the account instead.";
                return RedirectToAction("ManageStudents");
            }

            var result = await _userManager.DeleteAsync(student);

            if (result.Succeeded)
            {
                TempData["Success"] = "Student deleted successfully!";
            }
            else
            {
                TempData["Error"] = "Unable to delete student.";
            }

            return RedirectToAction("ManageStudents");
        }

        // ==================== USER DETAILS & STATUS ====================

        [HttpGet]
        public async Task<IActionResult> UserDetails(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            string roleName = roles.FirstOrDefault() ?? "User";

            var model = new UserDetailsViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                RoleName = roleName,
                IsActive = user.IsActive,
                IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow,
                LockoutEnd = user.LockoutEnd
            };

            if (roleName == "Faculty")
            {
                model.AssignedSubjects = await _db.Subjects
                    .AsNoTracking()
                    .Include(s => s.Course)
                    .Where(s => s.FacultyId == user.Id)
                    .OrderBy(s => s.Code)
                    .Select(s => new SubjectSummaryItem
                    {
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        CourseName = s.Course!.Name,
                        FacultyName = user.FullName,
                        IsActive = s.IsActive
                    })
                    .ToListAsync();

                model.SessionsConductedCount = await _db.AttendanceSessions
                    .CountAsync(s => s.FacultyId == user.Id);
            }
            else if (roleName == "Student")
            {
                model.EnrolledSubjects = await _db.StudentEnrollments
                    .AsNoTracking()
                    .Include(e => e.Subject!)
                        .ThenInclude(s => s.Course)
                    .Include(e => e.Subject!)
                        .ThenInclude(s => s.Faculty)
                    .Where(e => e.StudentId == user.Id)
                    .OrderBy(e => e.Subject!.Code)
                    .Select(e => new SubjectSummaryItem
                    {
                        Id = e.SubjectId,
                        Code = e.Subject!.Code,
                        Name = e.Subject.Name,
                        CourseName = e.Subject.Course!.Name,
                        FacultyName = e.Subject.Faculty!.FullName,
                        IsActive = e.Subject.IsActive
                    })
                    .ToListAsync();

                model.AttendanceRecordsCount = await _db.AttendanceRecords
                    .CountAsync(r => r.StudentId == user.Id);
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(string id, string? returnTo)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            var currentUserId = _userManager.GetUserId(User);
            if (user.Id == currentUserId || await _userManager.IsInRoleAsync(user, "Admin"))
            {
                TempData["Error"] = "Admin accounts cannot be deactivated.";
                return RedirectToAction("Index");
            }

            user.IsActive = !user.IsActive;
            var updateResult = await _userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                TempData["Error"] = "Could not update user status.";
            }
            else
            {
                if (!user.IsActive)
                {
                    await _userManager.UpdateSecurityStampAsync(user);
                }

                TempData["Success"] = user.IsActive
                    ? $"{user.FullName}'s account has been activated."
                    : $"{user.FullName}'s account has been deactivated.";
            }

            if (returnTo == "UserDetails")
            {
                return RedirectToAction("UserDetails", new { id = user.Id });
            }

            if (await _userManager.IsInRoleAsync(user, "Faculty"))
            {
                return RedirectToAction("ManageFaculty");
            }

            return RedirectToAction("ManageStudents");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnlockUser(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            TempData["Success"] = $"{user.FullName}'s lockout has been cleared.";
            return RedirectToAction("UserDetails", new { id });
        }

        // ==================== COURSE MANAGEMENT ====================

        [HttpGet]
        public async Task<IActionResult> Courses()
        {
            var courses = await _db.Courses
                .AsNoTracking()
                .OrderBy(c => c.Code)
                .Select(c => new CourseListItemViewModel
                {
                    Id = c.Id,
                    Code = c.Code,
                    Name = c.Name,
                    Description = c.Description,
                    IsActive = c.IsActive,
                    SubjectCount = c.Subjects.Count,
                    CreatedAtUtc = c.CreatedAtUtc
                })
                .ToListAsync();

            return View(courses);
        }

        [HttpGet]
        public IActionResult CreateCourse()
        {
            return View(new CourseFormViewModel { IsActive = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCourse(CourseFormViewModel model)
        {
            model.Code = (model.Code ?? string.Empty).Trim().ToUpperInvariant();
            model.Name = (model.Name ?? string.Empty).Trim();
            model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            bool codeExists = await _db.Courses.AnyAsync(c => c.Code == model.Code);
            if (codeExists)
            {
                ModelState.AddModelError(nameof(model.Code), "A course with this code already exists.");
                return View(model);
            }

            var course = new Course
            {
                Code = model.Code,
                Name = model.Name,
                Description = model.Description,
                IsActive = model.IsActive,
                CreatedAtUtc = DateTime.UtcNow
            };

            _db.Courses.Add(course);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Course '{course.Code} - {course.Name}' created successfully.";
            return RedirectToAction("Courses");
        }

        [HttpGet]
        public async Task<IActionResult> EditCourse(int id)
        {
            var course = await _db.Courses.FindAsync(id);
            if (course == null)
                return NotFound();

            return View(new CourseFormViewModel
            {
                Id = course.Id,
                Code = course.Code,
                Name = course.Name,
                Description = course.Description,
                IsActive = course.IsActive
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCourse(CourseFormViewModel model)
        {
            model.Code = (model.Code ?? string.Empty).Trim().ToUpperInvariant();
            model.Name = (model.Name ?? string.Empty).Trim();
            model.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var course = await _db.Courses.FindAsync(model.Id);
            if (course == null)
                return NotFound();

            bool duplicateCode = await _db.Courses.AnyAsync(c => c.Code == model.Code && c.Id != model.Id);
            if (duplicateCode)
            {
                ModelState.AddModelError(nameof(model.Code), "Another course already uses this code.");
                return View(model);
            }

            course.Code = model.Code;
            course.Name = model.Name;
            course.Description = model.Description;
            course.IsActive = model.IsActive;

            await _db.SaveChangesAsync();

            TempData["Success"] = $"Course '{course.Code}' updated successfully.";
            return RedirectToAction("Courses");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCourseStatus(int id)
        {
            var course = await _db.Courses.FindAsync(id);
            if (course == null)
                return NotFound();

            course.IsActive = !course.IsActive;
            await _db.SaveChangesAsync();

            TempData["Success"] = course.IsActive
                ? $"Course '{course.Code}' activated."
                : $"Course '{course.Code}' deactivated.";

            return RedirectToAction("Courses");
        }

        // ==================== SUBJECT MANAGEMENT & ENROLLMENT ====================

        [HttpGet]
        public async Task<IActionResult> Subjects(int? courseId, string? search)
        {
            var query = _db.Subjects
                .AsNoTracking()
                .Include(s => s.Course)
                .Include(s => s.Faculty)
                .AsQueryable();

            if (courseId.HasValue)
            {
                query = query.Where(s => s.CourseId == courseId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                query = query.Where(s =>
                    s.Code.Contains(term) ||
                    s.Name.Contains(term) ||
                    s.Faculty!.FullName.Contains(term));
            }

            var subjects = await query
                .OrderBy(s => s.Course!.Code)
                .ThenBy(s => s.Code)
                .Select(s => new SubjectListItemViewModel
                {
                    Id = s.Id,
                    Code = s.Code,
                    Name = s.Name,
                    CourseCode = s.Course!.Code,
                    CourseName = s.Course.Name,
                    FacultyId = s.FacultyId,
                    FacultyName = s.Faculty!.FullName,
                    IsActive = s.IsActive,
                    EnrolledCount = s.Enrollments.Count,
                    SessionsCount = s.AttendanceSessions.Count
                })
                .ToListAsync();

            ViewBag.CourseId = courseId;
            ViewBag.Search = search;
            ViewBag.Courses = await _db.Courses
                .AsNoTracking()
                .OrderBy(c => c.Code)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = $"{c.Code} - {c.Name}"
                })
                .ToListAsync();

            return View(subjects);
        }

        [HttpGet]
        public async Task<IActionResult> CreateSubject()
        {
            var model = new SubjectFormViewModel { IsActive = true };
            await PopulateSubjectDropdownsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSubject(SubjectFormViewModel model)
        {
            model.Code = (model.Code ?? string.Empty).Trim().ToUpperInvariant();
            model.Name = (model.Name ?? string.Empty).Trim();

            if (!ModelState.IsValid)
            {
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            bool courseExists = await _db.Courses.AnyAsync(c => c.Id == model.CourseId);
            if (!courseExists)
            {
                ModelState.AddModelError(nameof(model.CourseId), "Selected course was not found.");
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            var faculty = await _userManager.FindByIdAsync(model.FacultyId);
            if (faculty == null || !await _userManager.IsInRoleAsync(faculty, "Faculty"))
            {
                ModelState.AddModelError(nameof(model.FacultyId), "Please select a valid faculty member.");
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            bool duplicateCode = await _db.Subjects.AnyAsync(s => s.Code == model.Code);
            if (duplicateCode)
            {
                ModelState.AddModelError(nameof(model.Code), "A subject with this code already exists.");
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            var subject = new Subject
            {
                CourseId = model.CourseId,
                Code = model.Code,
                Name = model.Name,
                FacultyId = model.FacultyId,
                IsActive = model.IsActive,
                CreatedAtUtc = DateTime.UtcNow
            };

            _db.Subjects.Add(subject);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Subject '{subject.Code} - {subject.Name}' created and assigned to {faculty.FullName}.";
            return RedirectToAction("Subjects");
        }

        [HttpGet]
        public async Task<IActionResult> EditSubject(int id)
        {
            var subject = await _db.Subjects.FindAsync(id);
            if (subject == null)
                return NotFound();

            var model = new SubjectFormViewModel
            {
                Id = subject.Id,
                CourseId = subject.CourseId,
                Code = subject.Code,
                Name = subject.Name,
                FacultyId = subject.FacultyId,
                IsActive = subject.IsActive
            };

            await PopulateSubjectDropdownsAsync(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditSubject(SubjectFormViewModel model)
        {
            model.Code = (model.Code ?? string.Empty).Trim().ToUpperInvariant();
            model.Name = (model.Name ?? string.Empty).Trim();

            if (!ModelState.IsValid)
            {
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            var subject = await _db.Subjects.FindAsync(model.Id);
            if (subject == null)
                return NotFound();

            bool courseExists = await _db.Courses.AnyAsync(c => c.Id == model.CourseId);
            if (!courseExists)
            {
                ModelState.AddModelError(nameof(model.CourseId), "Selected course was not found.");
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            var faculty = await _userManager.FindByIdAsync(model.FacultyId);
            if (faculty == null || !await _userManager.IsInRoleAsync(faculty, "Faculty"))
            {
                ModelState.AddModelError(nameof(model.FacultyId), "Please select a valid faculty member.");
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            bool duplicateCode = await _db.Subjects.AnyAsync(s => s.Code == model.Code && s.Id != model.Id);
            if (duplicateCode)
            {
                ModelState.AddModelError(nameof(model.Code), "Another subject already uses this code.");
                await PopulateSubjectDropdownsAsync(model);
                return View(model);
            }

            subject.CourseId = model.CourseId;
            subject.Code = model.Code;
            subject.Name = model.Name;
            subject.FacultyId = model.FacultyId;
            subject.IsActive = model.IsActive;

            await _db.SaveChangesAsync();

            TempData["Success"] = $"Subject '{subject.Code}' updated successfully.";
            return RedirectToAction("Subjects");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSubjectStatus(int id)
        {
            var subject = await _db.Subjects.FindAsync(id);
            if (subject == null)
                return NotFound();

            subject.IsActive = !subject.IsActive;
            await _db.SaveChangesAsync();

            TempData["Success"] = subject.IsActive
                ? $"Subject '{subject.Code}' activated."
                : $"Subject '{subject.Code}' deactivated.";

            return RedirectToAction("Subjects");
        }

        [HttpGet]
        public async Task<IActionResult> ManageEnrollments(int id, string? search)
        {
            var subject = await _db.Subjects
                .AsNoTracking()
                .Include(s => s.Course)
                .Include(s => s.Faculty)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (subject == null)
                return NotFound();

            var enrollments = await _db.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Student)
                .Where(e => e.SubjectId == id)
                .OrderBy(e => e.Student!.FullName)
                .Select(e => new EnrolledStudentItem
                {
                    EnrollmentId = e.Id,
                    StudentId = e.StudentId,
                    FullName = e.Student!.FullName,
                    Email = e.Student.Email ?? string.Empty,
                    IsActive = e.Student.IsActive,
                    EnrolledAtUtc = e.EnrolledAtUtc
                })
                .ToListAsync();

            var enrolledIds = enrollments.Select(e => e.StudentId).ToHashSet();
            var allStudents = await _userManager.GetUsersInRoleAsync("Student");

            var availableQuery = allStudents
                .Where(s => !enrolledIds.Contains(s.Id));

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                availableQuery = availableQuery.Where(s =>
                    s.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (s.Email != null && s.Email.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            var available = availableQuery
                .OrderBy(s => s.FullName)
                .Select(s => new AvailableStudentItem
                {
                    StudentId = s.Id,
                    FullName = s.FullName,
                    Email = s.Email ?? string.Empty,
                    IsActive = s.IsActive
                })
                .ToList();

            var model = new ManageEnrollmentsViewModel
            {
                SubjectId = subject.Id,
                SubjectCode = subject.Code,
                SubjectName = subject.Name,
                CourseName = subject.Course!.Name,
                FacultyName = subject.Faculty!.FullName,
                Search = search,
                EnrolledStudents = enrollments,
                AvailableStudents = available
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnrollStudent(int subjectId, string studentId)
        {
            if (string.IsNullOrWhiteSpace(studentId))
                return RedirectToAction("ManageEnrollments", new { id = subjectId });

            bool subjectExists = await _db.Subjects.AnyAsync(s => s.Id == subjectId);
            if (!subjectExists)
                return NotFound();

            var student = await _userManager.FindByIdAsync(studentId);
            if (student == null || !await _userManager.IsInRoleAsync(student, "Student"))
            {
                TempData["Error"] = "Selected user is not a valid student.";
                return RedirectToAction("ManageEnrollments", new { id = subjectId });
            }

            bool alreadyEnrolled = await _db.StudentEnrollments
                .AnyAsync(e => e.SubjectId == subjectId && e.StudentId == studentId);

            if (alreadyEnrolled)
            {
                TempData["Error"] = $"{student.FullName} is already enrolled in this subject.";
                return RedirectToAction("ManageEnrollments", new { id = subjectId });
            }

            _db.StudentEnrollments.Add(new StudentEnrollment
            {
                SubjectId = subjectId,
                StudentId = studentId,
                EnrolledAtUtc = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            TempData["Success"] = $"{student.FullName} enrolled successfully.";
            return RedirectToAction("ManageEnrollments", new { id = subjectId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnrollStudentsBulk(int subjectId, List<string> studentIds)
        {
            if (studentIds == null || studentIds.Count == 0)
            {
                TempData["Error"] = "Please select at least one student to enroll.";
                return RedirectToAction("ManageEnrollments", new { id = subjectId });
            }

            bool subjectExists = await _db.Subjects.AnyAsync(s => s.Id == subjectId);
            if (!subjectExists)
                return NotFound();

            var validStudents = (await _userManager.GetUsersInRoleAsync("Student"))
                .Select(s => s.Id)
                .ToHashSet();

            var existingIds = await _db.StudentEnrollments
                .Where(e => e.SubjectId == subjectId)
                .Select(e => e.StudentId)
                .ToListAsync();

            var existingSet = existingIds.ToHashSet();
            int addedCount = 0;

            foreach (string studentId in studentIds.Distinct())
            {
                if (validStudents.Contains(studentId) && !existingSet.Contains(studentId))
                {
                    _db.StudentEnrollments.Add(new StudentEnrollment
                    {
                        SubjectId = subjectId,
                        StudentId = studentId,
                        EnrolledAtUtc = DateTime.UtcNow
                    });
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                await _db.SaveChangesAsync();
                TempData["Success"] = $"{addedCount} student(s) enrolled successfully.";
            }
            else
            {
                TempData["Error"] = "No new students were enrolled.";
            }

            return RedirectToAction("ManageEnrollments", new { id = subjectId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnenrollStudent(int enrollmentId, int subjectId)
        {
            var enrollment = await _db.StudentEnrollments
                .FirstOrDefaultAsync(e => e.Id == enrollmentId && e.SubjectId == subjectId);

            if (enrollment == null)
            {
                TempData["Error"] = "Enrollment record not found.";
                return RedirectToAction("ManageEnrollments", new { id = subjectId });
            }

            _db.StudentEnrollments.Remove(enrollment);
            await _db.SaveChangesAsync();

            TempData["Success"] = "Student removed from subject.";
            return RedirectToAction("ManageEnrollments", new { id = subjectId });
        }

        // ==================== SESSIONS & REPORTS ====================

        [HttpGet]
        public async Task<IActionResult> Sessions(
            int? subjectId,
            string? facultyId,
            string? status,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var query = _db.AttendanceSessions
                .AsNoTracking()
                .Include(s => s.Subject!)
                    .ThenInclude(sub => sub.Course)
                .Include(s => s.Faculty)
                .AsQueryable();

            if (subjectId.HasValue)
            {
                query = query.Where(s => s.SubjectId == subjectId.Value);
            }

            if (!string.IsNullOrWhiteSpace(facultyId))
            {
                query = query.Where(s => s.FacultyId == facultyId);
            }

            if (Enum.TryParse<AttendanceSessionStatus>(status, true, out var parsedStatus))
            {
                query = query.Where(s => s.Status == parsedStatus);
            }

            if (fromDate.HasValue)
            {
                DateTime fromUtc = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc);
                query = query.Where(s => s.StartedAtUtc >= fromUtc);
            }

            if (toDate.HasValue)
            {
                DateTime toExclusiveUtc = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Utc);
                query = query.Where(s => s.StartedAtUtc < toExclusiveUtc);
            }

            var sessions = await query
                .OrderByDescending(s => s.StartedAtUtc)
                .Select(s => new AdminSessionItemViewModel
                {
                    SessionId = s.Id,
                    SubjectCode = s.Subject!.Code,
                    SubjectName = s.Subject.Name,
                    CourseName = s.Subject.Course!.Name,
                    FacultyName = s.Faculty!.FullName,
                    StartedAtUtc = s.StartedAtUtc,
                    EndedAtUtc = s.EndedAtUtc,
                    Status = s.Status,
                    PresentCount = _db.AttendanceRecords.Count(r => r.AttendanceSessionId == s.Id),
                    EnrolledCount = _db.StudentEnrollments.Count(e => e.SubjectId == s.SubjectId)
                })
                .ToListAsync();

            var model = new AdminSessionsViewModel
            {
                SubjectId = subjectId,
                FacultyId = facultyId,
                Status = status,
                FromDate = fromDate,
                ToDate = toDate,
                Subjects = await GetSubjectSelectListAsync(),
                FacultyMembers = await GetRoleSelectListAsync("Faculty"),
                Sessions = sessions
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Reports(
            string? studentId,
            string? facultyId,
            int? subjectId,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var recordsQuery = _db.AttendanceRecords
                .AsNoTracking()
                .Include(r => r.Student)
                .Include(r => r.AttendanceSession!)
                    .ThenInclude(s => s.Subject)
                .Include(r => r.AttendanceSession!)
                    .ThenInclude(s => s.Faculty)
                .AsQueryable();

            var sessionsQuery = _db.AttendanceSessions.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(studentId))
            {
                recordsQuery = recordsQuery.Where(r => r.StudentId == studentId);
                var enrolledSubjectIds = await _db.StudentEnrollments
                    .Where(e => e.StudentId == studentId)
                    .Select(e => e.SubjectId)
                    .ToListAsync();
                sessionsQuery = sessionsQuery.Where(s => enrolledSubjectIds.Contains(s.SubjectId));
            }

            if (!string.IsNullOrWhiteSpace(facultyId))
            {
                recordsQuery = recordsQuery.Where(r => r.AttendanceSession!.FacultyId == facultyId);
                sessionsQuery = sessionsQuery.Where(s => s.FacultyId == facultyId);
            }

            if (subjectId.HasValue)
            {
                recordsQuery = recordsQuery.Where(r => r.AttendanceSession!.SubjectId == subjectId.Value);
                sessionsQuery = sessionsQuery.Where(s => s.SubjectId == subjectId.Value);
            }

            if (fromDate.HasValue)
            {
                DateTime fromUtc = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc);
                recordsQuery = recordsQuery.Where(r => r.AttendanceSession!.StartedAtUtc >= fromUtc);
                sessionsQuery = sessionsQuery.Where(s => s.StartedAtUtc >= fromUtc);
            }

            if (toDate.HasValue)
            {
                DateTime toExclusiveUtc = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1), DateTimeKind.Utc);
                recordsQuery = recordsQuery.Where(r => r.AttendanceSession!.StartedAtUtc < toExclusiveUtc);
                sessionsQuery = sessionsQuery.Where(s => s.StartedAtUtc < toExclusiveUtc);
            }

            var records = await recordsQuery
                .OrderByDescending(r => r.MarkedAtUtc)
                .Take(500)
                .Select(r => new AdminReportRecordItem
                {
                    RecordId = r.Id,
                    SessionId = r.AttendanceSessionId,
                    StudentName = r.Student!.FullName,
                    StudentEmail = r.Student.Email ?? string.Empty,
                    SubjectCode = r.AttendanceSession!.Subject!.Code,
                    SubjectName = r.AttendanceSession.Subject.Name,
                    FacultyName = r.AttendanceSession.Faculty!.FullName,
                    SessionStartedAtUtc = r.AttendanceSession.StartedAtUtc,
                    MarkedAtUtc = r.MarkedAtUtc
                })
                .ToListAsync();

            var matchingSessionSubjectIds = await sessionsQuery
                .Select(s => s.SubjectId)
                .ToListAsync();

            int matchingSessionsCount = matchingSessionSubjectIds.Count;
            int totalMarksCount = await recordsQuery.CountAsync();

            int expectedMarksCount;
            if (!string.IsNullOrWhiteSpace(studentId))
            {
                expectedMarksCount = matchingSessionsCount;
            }
            else
            {
                var enrollmentCounts = await _db.StudentEnrollments
                    .GroupBy(e => e.SubjectId)
                    .Select(g => new { SubjectId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.SubjectId, x => x.Count);

                expectedMarksCount = matchingSessionSubjectIds
                    .Sum(sid => enrollmentCounts.GetValueOrDefault(sid, 0));
            }

            double overallPercentage = expectedMarksCount > 0
                ? Math.Round((double)totalMarksCount / expectedMarksCount * 100, 1)
                : 0;

            var model = new AdminReportsViewModel
            {
                StudentId = studentId,
                FacultyId = facultyId,
                SubjectId = subjectId,
                FromDate = fromDate,
                ToDate = toDate,
                Students = await GetRoleSelectListAsync("Student"),
                FacultyMembers = await GetRoleSelectListAsync("Faculty"),
                Subjects = await GetSubjectSelectListAsync(),
                MatchingSessionsCount = matchingSessionsCount,
                TotalMarksCount = totalMarksCount,
                ExpectedMarksCount = expectedMarksCount,
                OverallAttendancePercentage = overallPercentage,
                Records = records
            };

            return View(model);
        }

        // ==================== HELPERS ====================

        private static IEnumerable<ApplicationUser> FilterUsers(
            IEnumerable<ApplicationUser> users,
            string? search,
            string? status)
        {
            var query = users;

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                query = query.Where(u =>
                    u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (u.Email != null && u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            if (status == "active")
            {
                query = query.Where(u => u.IsActive);
            }
            else if (status == "inactive")
            {
                query = query.Where(u => !u.IsActive);
            }

            return query.OrderBy(u => u.FullName);
        }

        private async Task PopulateSubjectDropdownsAsync(SubjectFormViewModel model)
        {
            model.Courses = await _db.Courses
                .AsNoTracking()
                .Where(c => c.IsActive || c.Id == model.CourseId)
                .OrderBy(c => c.Code)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = $"{c.Code} - {c.Name}"
                })
                .ToListAsync();

            var faculty = await _userManager.GetUsersInRoleAsync("Faculty");
            model.FacultyMembers = faculty
                .Where(f => f.IsActive || f.Id == model.FacultyId)
                .OrderBy(f => f.FullName)
                .Select(f => new SelectListItem
                {
                    Value = f.Id,
                    Text = $"{f.FullName} ({f.Email})" + (f.IsActive ? string.Empty : " [Inactive]")
                })
                .ToList();
        }

        private async Task<List<SelectListItem>> GetSubjectSelectListAsync()
        {
            return await _db.Subjects
                .AsNoTracking()
                .OrderBy(s => s.Code)
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = $"{s.Code} - {s.Name}"
                })
                .ToListAsync();
        }

        private async Task<List<SelectListItem>> GetRoleSelectListAsync(string roleName)
        {
            var users = await _userManager.GetUsersInRoleAsync(roleName);
            return users
                .OrderBy(u => u.FullName)
                .Select(u => new SelectListItem
                {
                    Value = u.Id,
                    Text = $"{u.FullName} ({u.Email})"
                })
                .ToList();
        }

        // ==================== PERMANENT STUDENT LOGIN QR ====================

        [HttpGet]
        public IActionResult StudentLoginQr(string? customBaseUrl = null)
        {
            string baseUrl = _permanentQrService.ResolveBaseUrl(Request, customBaseUrl);
            string loginPath = Url.Action("StudentLogin", "Account") ?? "/Account/StudentLogin";
            string targetUrl = $"{baseUrl}{loginPath}";
            string qrBase64 = _permanentQrService.GenerateBase64Png(targetUrl, pixelsPerModule: 12);

            ViewBag.TargetUrl = targetUrl;
            ViewBag.ResolvedBaseUrl = baseUrl;
            ViewBag.CustomBaseUrl = customBaseUrl;
            ViewBag.PublicBaseUrlWarning = _permanentQrService.GetStaleIpWarning();
            ViewBag.QrImageDataUrl = $"data:image/png;base64,{qrBase64}";
            return View();
        }

        [HttpGet]
        public IActionResult DownloadStudentLoginQr(string? customBaseUrl = null)
        {
            string baseUrl = _permanentQrService.ResolveBaseUrl(Request, customBaseUrl);
            string loginPath = Url.Action("StudentLogin", "Account") ?? "/Account/StudentLogin";
            string targetUrl = $"{baseUrl}{loginPath}";
            byte[] pngBytes = _permanentQrService.GeneratePng(targetUrl, pixelsPerModule: 14);

            return File(pngBytes, "image/png", "SmartAttendance-Student-Login-QR.png");
        }
    }
}
