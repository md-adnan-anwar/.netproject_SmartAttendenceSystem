using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace SmartAttendance.Models
{
    // ApplicationUser = ek insaan jo hamare system mein login kar sakta hai
    // (Admin, Faculty ya Student).
    // ": IdentityUser" ka matlab: IdentityUser ki saari cheezein
    // (Id, UserName, Email, PasswordHash, PhoneNumber...) hamein free mil gayi.
    public class ApplicationUser : IdentityUser
    {
        // Yeh hamari apni extra field hai: user ka poora naam.
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        // Account active status; inactive users cannot log in or scan attendance.
        public bool IsActive { get; set; } = true;

        // Optional Student Enrollment Number / Student ID for student login.
        [StringLength(50)]
        public string? EnrollmentNumber { get; set; }
    }
}