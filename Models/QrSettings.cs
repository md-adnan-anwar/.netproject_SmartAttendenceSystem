namespace SmartAttendance.Models
{
    public class QrSettings
    {
        public const string SectionName = "QrSettings";

        public int TokenLifetimeSeconds { get; set; } = 20;
    }
}
