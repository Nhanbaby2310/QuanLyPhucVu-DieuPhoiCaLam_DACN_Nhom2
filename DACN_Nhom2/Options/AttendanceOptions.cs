namespace DACN_Nhom2.Options;

public sealed class AttendanceOptions
{
    public const string SectionName = "Attendance";

    // Khi triển khai, điền địa chỉ HTTPS thật.
    // Khi thử trên máy, có thể để trống.
    public string PublicBaseUrl { get; set; } = "";
    public bool UseLanAddressForLocalRequests { get; set; }
    public int LanHttpPort { get; set; } = 5156;

    // QR có hiệu lực trong 90 giây.
    public int QrLifetimeSeconds { get; set; } = 90;

    // Được vào ca sớm tối đa 30 phút.
    public int CheckInEarlyMinutes { get; set; } = 30;

    // Đến trễ không quá 10 phút không ghi vi phạm chuyên cần.
    // Tổng đến trễ + về sớm không quá mức này thì vẫn tính đủ giờ công của ca.
    public int LateGraceMinutes { get; set; } = 10;

    // Cho phép chấm ra muộn tối đa 120 phút sau cuối ca.
    // Ra sau giờ ca không tự phát sinh thêm công hoặc tiền tăng ca.
    public int CheckOutLateMinutes { get; set; } = 120;

    public int ReconcileIntervalSeconds { get; set; } = 30;
}
