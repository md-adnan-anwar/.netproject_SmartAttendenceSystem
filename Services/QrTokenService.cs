using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using SmartAttendance.Data;
using SmartAttendance.Models;

namespace SmartAttendance.Services
{
    public class QrTokenService
    {
        private readonly ApplicationDbContext _db;

        public QrTokenService(ApplicationDbContext db)
        {
            _db = db;
        }

        public static string ComputeSha256Hex(string rawToken)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(rawToken);
            byte[] hash = SHA256.HashData(bytes);
            return Convert.ToHexStringLower(hash);
        }

        public async Task<(string RawToken, DateTime ExpiresAtUtc)> IssueTokenAsync(
            int attendanceSessionId,
            int lifetimeSeconds,
            CancellationToken cancellationToken = default)
        {
            int safeLifetime = Math.Clamp(lifetimeSeconds, 5, 300);
            DateTime nowUtc = DateTime.UtcNow;

            byte[] randomBytes = RandomNumberGenerator.GetBytes(32);
            string rawToken = WebEncoders.Base64UrlEncode(randomBytes);
            string tokenHash = ComputeSha256Hex(rawToken);

            DateTime expiresAtUtc = nowUtc.AddSeconds(safeLifetime);

            var qrToken = new QrToken
            {
                AttendanceSessionId = attendanceSessionId,
                TokenHash = tokenHash,
                CreatedAtUtc = nowUtc,
                ExpiresAtUtc = expiresAtUtc
            };

            _db.QrTokens.Add(qrToken);

            // Prune old expired tokens for this session so the table stays clean.
            DateTime pruneCutoff = nowUtc.AddMinutes(-2);
            await _db.QrTokens
                .Where(q => q.AttendanceSessionId == attendanceSessionId && q.ExpiresAtUtc < pruneCutoff)
                .ExecuteDeleteAsync(cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);

            return (rawToken, expiresAtUtc);
        }
    }
}
