using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using SmartAttendance.Models;

namespace SmartAttendance.Models.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalStudents { get; set; }
        public int ActiveStudents { get; set; }
        public int TotalFaculty { get; set; }
        public int ActiveFaculty { get; set; }
        public int TotalCourses { get; set; }
        public int TotalSubjects { get; set; }
        public int ActiveSessionsCount { get; set; }
        public int TotalAttendanceRecords { get; set; }
        public List<AdminSessionItemViewModel> RecentSessions { get; set; } = new();
    }

    public class UserListItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsLockedOut { get; set; }
        public int RelatedCount { get; set; }
    }

    public class ManageUsersViewModel
    {
        public string RoleName { get; set; } = string.Empty;
        public string? Search { get; set; }
        public string? Status { get; set; }
        public List<UserListItemViewModel> Users { get; set; } = new();
    }

    public class UserDetailsViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsLockedOut { get; set; }
        public DateTimeOffset? LockoutEnd { get; set; }
        public List<SubjectSummaryItem> AssignedSubjects { get; set; } = new();
        public List<SubjectSummaryItem> EnrolledSubjects { get; set; } = new();
        public int AttendanceRecordsCount { get; set; }
        public int SessionsConductedCount { get; set; }
    }

    public class SubjectSummaryItem
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class CourseFormViewModel
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class CourseListItemViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public int SubjectCount { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }

    public class SubjectFormViewModel
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "Course")]
        public int CourseId { get; set; }

        [Required]
        [StringLength(20)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Assigned Faculty")]
        public string FacultyId { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public List<SelectListItem> Courses { get; set; } = new();
        public List<SelectListItem> FacultyMembers { get; set; } = new();
    }

    public class SubjectListItemViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CourseCode { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyId { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int EnrolledCount { get; set; }
        public int SessionsCount { get; set; }
    }

    public class ManageEnrollmentsViewModel
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public string? Search { get; set; }
        public List<EnrolledStudentItem> EnrolledStudents { get; set; } = new();
        public List<AvailableStudentItem> AvailableStudents { get; set; } = new();
    }

    public class EnrolledStudentItem
    {
        public int EnrollmentId { get; set; }
        public string StudentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime EnrolledAtUtc { get; set; }
    }

    public class AvailableStudentItem
    {
        public string StudentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class AdminSessionItemViewModel
    {
        public int SessionId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public DateTime StartedAtUtc { get; set; }
        public DateTime? EndedAtUtc { get; set; }
        public AttendanceSessionStatus Status { get; set; }
        public int PresentCount { get; set; }
        public int EnrolledCount { get; set; }
    }

    public class AdminSessionsViewModel
    {
        public int? SubjectId { get; set; }
        public string? FacultyId { get; set; }
        public string? Status { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public List<SelectListItem> Subjects { get; set; } = new();
        public List<SelectListItem> FacultyMembers { get; set; } = new();
        public List<AdminSessionItemViewModel> Sessions { get; set; } = new();
    }

    public class AdminReportRecordItem
    {
        public int RecordId { get; set; }
        public int SessionId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string StudentEmail { get; set; } = string.Empty;
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public DateTime SessionStartedAtUtc { get; set; }
        public DateTime MarkedAtUtc { get; set; }
    }

    public class AdminReportsViewModel
    {
        public string? StudentId { get; set; }
        public string? FacultyId { get; set; }
        public int? SubjectId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public List<SelectListItem> Students { get; set; } = new();
        public List<SelectListItem> FacultyMembers { get; set; } = new();
        public List<SelectListItem> Subjects { get; set; } = new();
        public int MatchingSessionsCount { get; set; }
        public int TotalMarksCount { get; set; }
        public int ExpectedMarksCount { get; set; }
        public double OverallAttendancePercentage { get; set; }
        public List<AdminReportRecordItem> Records { get; set; } = new();
    }
}
