namespace DACS_Nhom19.Services.Scheduling
{
    /// <summary>
    /// Kết quả thuật toán xét một yêu cầu đăng ký ca.
    /// </summary>
    public enum ShiftDecision
    {
        Approved,
        WaitingList,
        Rejected
    }

    public sealed record ShiftApprovalResult(
        ShiftDecision Decision,
        string Code,
        string Message
    );

    /// <summary>
    /// Khoảng thời gian thực tế của một ca.
    /// Start và End phải sử dụng cùng múi giờ của nhà hàng.
    /// </summary>
    public sealed record ShiftInterval(
        DateTime Start,
        DateTime End
    )
    {
        public decimal Hours =>
            (decimal)(End - Start).TotalMinutes / 60m;
    }

    /// <summary>
    /// Một phân công đã có của nhân viên.
    /// Không đưa các phân công đã hủy/nghỉ được chấp thuận vào danh sách này.
    /// </summary>
    public sealed record ExistingAssignment(
        int ShiftId,
        DateOnly WorkDate,
        DateTime Start,
        DateTime End
    );

    /// <summary>
    /// Dữ liệu đã lấy từ database để thuật toán xét duyệt.
    /// Không nhận trực tiếp các giá trị như CurrentAssignedCount từ trình duyệt.
    /// </summary>
    public sealed class ShiftApprovalRequest
    {
        public int EmployeeId { get; init; }

        public bool EmployeeIsActive { get; init; }

        public bool EmployeeHasApprovedLeave { get; init; }

        public bool EmployeeMeetsPositionRequirement { get; init; } = true;

        public int ShiftId { get; init; }

        public bool ShiftIsActive { get; init; }

        public bool RegistrationIsOpen { get; init; } = true;

        public DateOnly WorkDate { get; init; }

        public TimeOnly StartTime { get; init; }

        public TimeOnly EndTime { get; init; }

        public int MaximumEmployees { get; init; }

        /// <summary>
        /// Số người đã được phân công chính thức cho đúng ca/ngày.
        /// Nếu có chỉ tiêu theo vị trí, phải xét đúng nhóm vị trí tương ứng.
        /// </summary>
        public int CurrentAssignedCount { get; init; }

        public bool HasDuplicateRegistration { get; init; }

        /// <summary>
        /// Thời điểm hiện tại theo múi giờ nhà hàng.
        /// Truyền từ phía máy chủ để có thể kiểm thử thuật toán.
        /// </summary>
        public DateTime Now { get; init; }

        public IReadOnlyList<ExistingAssignment> ExistingAssignments
        { get; init; } = Array.Empty<ExistingAssignment>();
    }
}