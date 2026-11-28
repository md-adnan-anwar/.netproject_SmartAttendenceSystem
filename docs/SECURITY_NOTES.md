# SmartAttendance Security Notes & Known Limitations

## Implemented Security Controls

1. **Authentication & Lockout (`AccountController`, `Program.cs`)**
   - ASP.NET Core Identity with password complexity (8+ chars, upper, lower, digit, symbol) and 15-minute lockout after 5 failed attempts.
   - `StudentLogin` verifies password before checking role/active status to prevent pre-authentication user enumeration.
   - Public registration (`/Account/Register`) always assigns the `Student` role on the server.
   - `Logout` requires `POST` + `[ValidateAntiForgeryToken]`.
   - `ReturnUrl` is validated with `Url.IsLocalUrl()`.

2. **Authorization & IDOR Prevention**
   - `[Authorize(Roles = "Admin" / "Faculty" / "Student")]` on every protected controller.
   - Faculty actions filter all queries by `FacultyId == currentUser.Id`.
   - Student attendance marking always uses the logged-in user's ID (`_userManager.GetUserAsync(User)`), never a form/URL parameter.

3. **QR Token & Attendance Integrity (`QrTokenService`, `StudentController`, `ApplicationDbContext`)**
   - Tokens are 32 cryptographically random bytes (`RandomNumberGenerator.GetBytes(32)`), stored only as SHA-256 hashes (`TokenHash`), never plaintext.
   - Tokens expire automatically (`QrSettings:TokenLifetimeSeconds`, default 20s) and belong to a single active `AttendanceSession`.
   - Database unique index on `(AttendanceSessionId, StudentId)` plus `DbUpdateException` handling prevents duplicate attendance even under double-click or race conditions.

4. **Rate Limiting, CSRF, Headers & CSV Safety**
   - Built-in ASP.NET Core rate limiter (`scan`: 20 req / 30s per IP; `auth`: 15 req / 60s per IP).
   - `[ValidateAntiForgeryToken]` on all state-changing POST endpoints.
   - Security headers: `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin`.
   - CSV exports escape leading `= + - @ \t \r` (including after leading whitespace) to prevent spreadsheet formula injection.

## Honest Limitations (Proxy Attendance)

- **Rotating QR codes alone do NOT completely prevent proxy attendance.**
- A student inside the classroom can still photograph or screen-share the live QR code to an absent friend via messaging apps within the 20-second token window.
- **Realistic mitigations** you can use or add later:
  1. Keep rotation short (10–20 seconds) and project the QR only while the faculty is watching.
  2. One attendance record per student per session (already enforced).
  3. Live attendance counter on the faculty screen so faculty can compare present count vs. students physically in the room.
  4. Optional future additions: classroom Wi-Fi subnet check, device-binding, or geofencing/location check.
