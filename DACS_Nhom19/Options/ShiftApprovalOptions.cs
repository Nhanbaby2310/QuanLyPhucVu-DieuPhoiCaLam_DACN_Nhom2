namespace DACS_Nhom19.Options
{
    /// <summary>
    /// Các ngưỡng nghiệp vụ dùng để xét đăng ký ca.
    /// Đây là cấu hình của hệ thống, cần thống nhất với yêu cầu khảo sát.
    /// </summary>
    public sealed class ShiftApprovalOptions
    {
        public const string SectionName = "ShiftApproval";

        /// <summary>
        /// Tổng giờ được phân công tối đa trong một ngày.
        /// </summary>
        public decimal MaxHoursPerDay { get; set; } = 8;

        /// <summary>
        /// Tổng giờ được phân công tối đa từ thứ Hai đến Chủ nhật.
        /// </summary>
        public decimal MaxHoursPerWeek { get; set; } = 40;

        /// <summary>
        /// Khoảng nghỉ tối thiểu giữa hai ca, tính bằng giờ.
        /// Có thể đặt bằng 0 nếu cho phép nhận hai ca liền nhau.
        /// </summary>
        public decimal MinimumRestHours { get; set; } = 0;

        /// <summary>
        /// Thời gian phải đăng ký trước khi ca bắt đầu.
        /// </summary>
        public int RegistrationLeadMinutes { get; set; } = 30;
    }
}