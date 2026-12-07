namespace DACS_Nhom19.Options;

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
    public int LateGraceMinutes { get; set; } = 10;

    // Cho phép chấm ra muộn tối đa 120 phút sau cuối ca.
    // Phần ngoài lịch không tự động tính thành tăng ca.
    public int CheckOutLateMinutes { get; set; } = 120;

    // Làm đủ 100% thời lượng trong lịch mới được tính một ca đủ.
    public decimal FullShiftPercent { get; set; } = 100;

    public int ReconcileIntervalSeconds { get; set; } = 30;
}
