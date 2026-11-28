using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartAttendance.Models;

namespace SmartAttendance.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Course> Courses => Set<Course>();
        public DbSet<Subject> Subjects => Set<Subject>();
        public DbSet<StudentEnrollment> StudentEnrollments => Set<StudentEnrollment>();
        public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
        public DbSet<QrToken> QrTokens => Set<QrToken>();
        public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(u => u.IsActive)
                    .HasDefaultValue(true);

                entity.HasIndex(u => u.EnrollmentNumber)
                    .IsUnique()
                    .HasFilter("[EnrollmentNumber] IS NOT NULL");
            });

            builder.Entity<Course>(entity =>
            {
                entity.HasIndex(c => c.Code).IsUnique();
                entity.Property(c => c.IsActive).HasDefaultValue(true);
            });

            builder.Entity<Subject>(entity =>
            {
                entity.HasIndex(s => s.Code).IsUnique();
                entity.Property(s => s.IsActive).HasDefaultValue(true);

                entity.HasOne(s => s.Course)
                    .WithMany(c => c.Subjects)
                    .HasForeignKey(s => s.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(s => s.Faculty)
                    .WithMany()
                    .HasForeignKey(s => s.FacultyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<StudentEnrollment>(entity =>
            {
                entity.HasIndex(e => new { e.StudentId, e.SubjectId }).IsUnique();

                entity.HasOne(e => e.Student)
                    .WithMany()
                    .HasForeignKey(e => e.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Subject)
                    .WithMany(s => s.Enrollments)
                    .HasForeignKey(e => e.SubjectId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<AttendanceSession>(entity =>
            {
                entity.Property(s => s.Status)
                    .HasConversion<string>()
                    .HasMaxLength(20);

                entity.HasIndex(s => new { s.SubjectId, s.Status });
                entity.HasIndex(s => new { s.FacultyId, s.StartedAtUtc });

                entity.HasOne(s => s.Subject)
                    .WithMany(sub => sub.AttendanceSessions)
                    .HasForeignKey(s => s.SubjectId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(s => s.Faculty)
                    .WithMany()
                    .HasForeignKey(s => s.FacultyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<QrToken>(entity =>
            {
                entity.HasIndex(q => q.TokenHash).IsUnique();
                entity.HasIndex(q => new { q.AttendanceSessionId, q.ExpiresAtUtc });

                entity.HasOne(q => q.AttendanceSession)
                    .WithMany(s => s.QrTokens)
                    .HasForeignKey(q => q.AttendanceSessionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<AttendanceRecord>(entity =>
            {
                entity.HasIndex(r => new { r.AttendanceSessionId, r.StudentId }).IsUnique();
                entity.HasIndex(r => new { r.StudentId, r.MarkedAtUtc });

                entity.HasOne(r => r.AttendanceSession)
                    .WithMany(s => s.AttendanceRecords)
                    .HasForeignKey(r => r.AttendanceSessionId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(r => r.Student)
                    .WithMany()
                    .HasForeignKey(r => r.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
