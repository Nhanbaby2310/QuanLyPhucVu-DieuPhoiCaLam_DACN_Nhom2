namespace DACS_Nhom19.Options;

public sealed class AttendanceOptions
{
    public const string SectionName = "Attendance";

    // Khi triển khai, điền địa chỉ HTTPS thật.
    // Khi thử trên máy, có thể để trống.
    public string PublicBaseUrl { get; set; } = "";

    // QR có hiệu lực trong 90 giây.
    public int QrLifetimeSeconds { get; set; } = 90;

    // Được vào ca sớm tối đa 30 phút.
    public int CheckInEarlyMinutes { get; set; } = 30;

    // Cho phép chấm ra muộn tối đa 120 phút sau cuối ca.
    // Phần ngoài lịch không tự động tính thành tăng ca.
    public int CheckOutLateMinutes { get; set; } = 120;

    // Ví dụ: làm ít nhất 95% thời lượng lịch thì tính đủ một ca.
    // Đây là quy tắc demo, cần thống nhất lại theo nghiệp vụ.
    public decimal FullShiftPercent { get; set; } = 95;

    public int ReconcileIntervalSeconds { get; set; } = 30;
}