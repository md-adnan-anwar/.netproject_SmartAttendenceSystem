using System.ComponentModel.DataAnnotations;

namespace SmartAttendance.Models.ViewModels
{
    public class StudentDashboardViewModel
    {
        public string StudentName { get; set; } = string.Empty;
        public int EnrolledSubjectsCount { get; set; }
        public int ActiveSessionsCount { get; set; }
        public int TotalAttended { get; set; }
        public int TotalSessions { get; set; }
        public double OverallPercentage { get; set; }
        public List<StudentActiveSessionViewModel> ActiveSessions { get; set; } = new();
        public List<StudentSubjectStatViewModel> SubjectStats { get; set; } = new();
    }

    public class StudentProfileViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public List<StudentEnrolledSubjectItem> EnrolledSubjects { get; set; } = new();
    }

    public class StudentEnrolledSubjectItem
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public DateTime EnrolledAtUtc { get; set; }
    }

    public class StudentActiveSessionViewModel
    {
        public int SessionId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public DateTime StartedAtUtc { get; set; }
        public bool AlreadyMarked { get; set; }
        public DateTime? MarkedAtUtc { get; set; }
    }

    public class ScanSubmitRequest
    {
        [Required]
        [StringLength(256)]
        public string Token { get; set; } = string.Empty;
    }

    public class ScanConfirmationViewModel
    {
        public int SessionId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public DateTime SessionStartedAtUtc { get; set; }
        public DateTime MarkedAtUtc { get; set; }
    }

    public class StudentSubjectStatViewModel
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public int AttendedCount { get; set; }
        public int TotalSessionsCount { get; set; }
        public double Percentage { get; set; }
    }

    public class StudentHistoryRecordViewModel
    {
        public int SessionId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public string FacultyName { get; set; } = string.Empty;
        public DateTime SessionStartedAtUtc { get; set; }
        public DateTime? MarkedAtUtc { get; set; }
        public bool WasPresent { get; set; }
    }

    public class StudentHistoryViewModel
    {
        public int? SubjectId { get; set; }
        public int OverallAttended { get; set; }
        public int OverallSessions { get; set; }
        public double OverallPercentage { get; set; }
        public List<StudentSubjectStatViewModel> SubjectStats { get; set; } = new();
        public List<StudentHistoryRecordViewModel> Records { get; set; } = new();
    }

    public class StudentWaitingViewModel
    {
        public string StudentName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? EnrollmentNumber { get; set; }
        public int EnrolledSubjectsCount { get; set; }
        public List<StudentActiveSessionViewModel> ActiveSessions { get; set; } = new();
    }

    public class VerifyAttendanceResultViewModel
    {
        public bool Success { get; set; }
        public bool AlreadyMarked { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? SubjectCode { get; set; }
        public string? SubjectName { get; set; }
    }
}
