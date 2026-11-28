using System.ComponentModel.DataAnnotations;

namespace SmartAttendance.Models
{
    public class QrToken
    {
        public int Id { get; set; }

        public int AttendanceSessionId { get; set; }

        public AttendanceSession? AttendanceSession { get; set; }

        [Required]
        [StringLength(64)]
        public string TokenHash { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAtUtc { get; set; }
    }
}
