using System.ComponentModel.DataAnnotations;

namespace SmartAttendance.Models
{
    public class StudentEnrollment
    {
        public int Id { get; set; }

        [Required]
        public string StudentId { get; set; } = string.Empty;

        public ApplicationUser? Student { get; set; }

        public int SubjectId { get; set; }

        public Subject? Subject { get; set; }

        public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;
    }
}
