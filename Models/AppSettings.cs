namespace SmartAttendance.Models
{
    public class AppSettings
    {
        public const string SectionName = "AppSettings";

        /// <summary>
        /// Optional public HTTPS base URL (e.g., https://attendance.college.edu or a Dev Tunnel URL).
        /// Leave empty to fall back to the active request origin / detected LAN address.
        /// </summary>
        public string PublicBaseUrl { get; set; } = string.Empty;
    }
}
