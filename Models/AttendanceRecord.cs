using System.ComponentModel.DataAnnotations;

namespace SmartAttendance.Models
{
    public class AttendanceRecord
    {
        public int Id { get; set; }

        public int AttendanceSessionId { get; set; }

        public AttendanceSession? AttendanceSession { get; set; }

        [Required]
        public string StudentId { get; set; } = string.Empty;

        public ApplicationUser? Student { get; set; }

        public DateTime MarkedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
