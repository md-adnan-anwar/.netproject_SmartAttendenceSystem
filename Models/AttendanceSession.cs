using System.ComponentModel.DataAnnotations;

namespace SmartAttendance.Models
{
    public enum AttendanceSessionStatus
    {
        Active = 1,
        Closed = 2
    }

    public class AttendanceSession
    {
        public int Id { get; set; }

        public int SubjectId { get; set; }

        public Subject? Subject { get; set; }

        [Required]
        public string FacultyId { get; set; } = string.Empty;

        public ApplicationUser? Faculty { get; set; }

        public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? EndedAtUtc { get; set; }

        public AttendanceSessionStatus Status { get; set; } = AttendanceSessionStatus.Active;

        [Range(5, 300)]
        public int QrIntervalSeconds { get; set; } = 20;

        [StringLength(250)]
        public string? Notes { get; set; }

        public ICollection<QrToken> QrTokens { get; set; } = new List<QrToken>();

        public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
    }
}
