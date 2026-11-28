using System.ComponentModel.DataAnnotations;

namespace SmartAttendance.Models
{
    public class Subject
    {
        public int Id { get; set; }

        public int CourseId { get; set; }

        public Course? Course { get; set; }

        [Required]
        [StringLength(20)]
        public string Code { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string FacultyId { get; set; } = string.Empty;

        public ApplicationUser? Faculty { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public ICollection<StudentEnrollment> Enrollments { get; set; } = new List<StudentEnrollment>();

        public ICollection<AttendanceSession> AttendanceSessions { get; set; } = new List<AttendanceSession>();
    }
}
 