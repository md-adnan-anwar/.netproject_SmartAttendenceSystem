using SmartAttendance.Models;

namespace SmartAttendance.Models.ViewModels
{
    public class FacultyDashboardViewModel
    {
        public string FacultyName { get; set; } = string.Empty;
        public int TotalSubjects { get; set; }
        public int ActiveSessionsCount { get; set; }
        public int TotalSessionsConducted { get; set; }
        public int TotalAttendanceMarked { get; set; }
        public List<FacultySubjectItemViewModel> Subjects { get; set; } = new();
        public List<FacultySessionItemViewModel> ActiveSessions { get; set; } = new();
    }

    public class FacultySubjectItemViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CourseCode { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int EnrolledCount { get; set; }
        public int TotalSessionsCount { get; set; }
        public int? ActiveSessionId { get; set; }
    }

    public class FacultyLiveSessionViewModel
    {
        public int SessionId { get; set; }
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public DateTime StartedAtUtc { get; set; }
        public int QrIntervalSeconds { get; set; }
        public int EnrolledCount { get; set; }
        public string? Notes { get; set; }
        public AttendanceSessionStatus Status { get; set; }
    }

    public class FacultySessionItemViewModel
    {
        public int SessionId { get; set; }
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public DateTime StartedAtUtc { get; set; }
        public DateTime? EndedAtUtc { get; set; }
        public AttendanceSessionStatus Status { get; set; }
        public int PresentCount { get; set; }
        public int EnrolledCount { get; set; }
        public double AttendancePercentage { get; set; }
        public string? Notes { get; set; }
    }

    public class FacultySessionsHistoryViewModel
    {
        public int? SubjectId { get; set; }
        public List<FacultySubjectItemViewModel> Subjects { get; set; } = new();
        public List<FacultySessionItemViewModel> Sessions { get; set; } = new();
    }

    public class FacultySessionDetailsViewModel
    {
        public int SessionId { get; set; }
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public DateTime StartedAtUtc { get; set; }
        public DateTime? EndedAtUtc { get; set; }
        public AttendanceSessionStatus Status { get; set; }
        public string? Notes { get; set; }
        public List<SessionAttendeeItem> PresentStudents { get; set; } = new();
        public List<SessionAttendeeItem> AbsentStudents { get; set; } = new();
    }

    public class SessionAttendeeItem
    {
        public string StudentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime? MarkedAtUtc { get; set; }
    }

    public class FacultySubjectStatisticsViewModel
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string CourseName { get; set; } = string.Empty;
        public int TotalSessions { get; set; }
        public int EnrolledCount { get; set; }
        public double OverallPercentage { get; set; }
        public List<StudentSubjectAttendanceRow> StudentStats { get; set; } = new();
    }

    public class StudentSubjectAttendanceRow
    {
        public string StudentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int AttendedSessions { get; set; }
        public int TotalSessions { get; set; }
        public double Percentage { get; set; }
    }
}
