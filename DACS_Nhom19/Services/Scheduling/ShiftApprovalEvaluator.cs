using DACS_Nhom19.Options;
using Microsoft.Extensions.Options;

namespace DACS_Nhom19.Services.Scheduling
{
    /// <summary>
    /// Bộ kiểm tra ràng buộc cho đăng ký ca.
    ///
    /// Chưa ghi dữ liệu vào database.
    /// Chưa tự tạo PhanCongCa.
    ///
    /// Tầng xử lý đăng ký sẽ gọi Evaluate trong giao dịch,
    /// sau khi đã khóa và đọc dữ liệu mới nhất.
    /// </summary>
    public sealed class ShiftApprovalEvaluator
    {
        private readonly ShiftApprovalOptions _options;

        public ShiftApprovalEvaluator(
            IOptions<ShiftApprovalOptions> options)
        {
            _options = options.Value;
        }

        public ShiftApprovalResult Evaluate(
            ShiftApprovalRequest request)
        {
            // 1. Kiểm tra dữ liệu và trạng thái nền.
            if (request.EmployeeId <= 0 || request.ShiftId <= 0)
            {
                return Reject(
                    "INVALID_REFERENCE",
                    "Thông tin nhân viên hoặc ca làm không hợp lệ.");
            }

            if (!request.EmployeeIsActive)
            {
                return Reject(
                    "EMPLOYEE_INACTIVE",
                    "Nhân viên hiện không ở trạng thái được nhận ca.");
            }

            if (request.EmployeeHasApprovedLeave)
            {
                return Reject(
                    "APPROVED_LEAVE",
                    "Nhân viên có lịch nghỉ đã được chấp thuận trong thời gian này.");
            }

            if (!request.ShiftIsActive)
            {
                return Reject(
                    "SHIFT_INACTIVE",
                    "Ca làm đang ngừng hoạt động.");
            }

            if (!request.RegistrationIsOpen)
            {
                return Reject(
                    "REGISTRATION_CLOSED",
                    "Ca này đã đóng đăng ký.");
            }

            if (!request.EmployeeMeetsPositionRequirement)
            {
                return Reject(
                    "POSITION_MISMATCH",
                    "Nhân viên chưa đáp ứng vị trí công việc của ca.");
            }

            if (request.MaximumEmployees <= 0
                || request.CurrentAssignedCount < 0)
            {
                return Reject(
                    "INVALID_CAPACITY",
                    "Cấu hình số lượng nhân viên của ca chưa hợp lệ.");
            }

            if (request.StartTime == request.EndTime)
            {
                return Reject(
                    "INVALID_TIME",
                    "Giờ bắt đầu và giờ kết thúc không được bằng nhau.");
            }

            ShiftInterval candidate =
                ShiftTimeCalculator.CreateInterval(
                    request.WorkDate,
                    request.StartTime,
                    request.EndTime);

            // 2. Không nhận ca đã bắt đầu hoặc quá sát thời điểm bắt đầu.
            DateTime registrationDeadline = candidate.Start
                .AddMinutes(-_options.RegistrationLeadMinutes);

            if (request.Now >= registrationDeadline)
            {
                return Reject(
                    "REGISTRATION_DEADLINE",
                    "Đã hết thời hạn đăng ký ca này.");
            }

            // 3. Không tạo lại yêu cầu đăng ký trùng.
            if (request.HasDuplicateRegistration)
            {
                return Reject(
                    "DUPLICATE_REGISTRATION",
                    "Nhân viên đã có đăng ký cho ca này trong ngày đã chọn.");
            }

            // 4. Kiểm tra các phân công chính thức đã có.
            foreach (ExistingAssignment assignment
                     in request.ExistingAssignments)
            {
                if (assignment.End <= assignment.Start)
                {
                    return Reject(
                        "INVALID_EXISTING_SCHEDULE",
                        "Lịch hiện có chứa dữ liệu thời gian không hợp lệ; cần quản lý kiểm tra.");
                }

                if (assignment.ShiftId == request.ShiftId
                    && assignment.WorkDate == request.WorkDate)
                {
                    return Reject(
                        "DUPLICATE_ASSIGNMENT",
                        "Nhân viên đã được phân công ca này trong ngày đã chọn.");
                }

                bool overlaps = ShiftTimeCalculator.Overlaps(
                    candidate.Start,
                    candidate.End,
                    assignment.Start,
                    assignment.End);

                if (overlaps)
                {
                    return Reject(
                        "TIME_OVERLAP",
                        $"Ca đăng ký chồng với lịch " +
                        $"{assignment.Start:dd/MM HH:mm} – " +
                        $"{assignment.End:dd/MM HH:mm}.");
                }

                // Hai ca không chồng giờ vẫn có thể không đủ giờ nghỉ.
                if (_options.MinimumRestHours > 0)
                {
                    decimal gapHours;

                    if (assignment.End <= candidate.Start)
                    {
                        gapHours = (decimal)
                            (candidate.Start - assignment.End)
                            .TotalMinutes / 60m;
                    }
                    else
                    {
                        gapHours = (decimal)
                            (assignment.Start - candidate.End)
                            .TotalMinutes / 60m;
                    }

                    if (gapHours < _options.MinimumRestHours)
                    {
                        return Reject(
                            "INSUFFICIENT_REST",
                            $"Khoảng nghỉ giữa hai ca phải đạt tối thiểu " +
                            $"{_options.MinimumRestHours:0.##} giờ.");
                    }
                }
            }

            // 5. Kiểm tra tổng giờ của từng ngày mà ca mới đi qua.
            for (DateTime day = candidate.Start.Date;
                 day < candidate.End;
                 day = day.AddDays(1))
            {
                DateTime nextDay = day.AddDays(1);

                decimal existingHours = request.ExistingAssignments.Sum(
                    x => ShiftTimeCalculator.HoursInside(
                        x.Start,
                        x.End,
                        day,
                        nextDay));

                decimal newHours = ShiftTimeCalculator.HoursInside(
                    candidate.Start,
                    candidate.End,
                    day,
                    nextDay);

                if (existingHours + newHours > _options.MaxHoursPerDay)
                {
                    return Reject(
                        "DAILY_HOURS_EXCEEDED",
                        $"Tổng giờ ngày {day:dd/MM/yyyy} sẽ vượt " +
                        $"{_options.MaxHoursPerDay:0.##} giờ.");
                }
            }

            // 6. Kiểm tra từng tuần mà ca mới đi qua.
            DateTime firstWeek =
                ShiftTimeCalculator.StartOfWeek(candidate.Start);

            DateTime lastWeek =
                ShiftTimeCalculator.StartOfWeek(
                    candidate.End.AddTicks(-1));

            for (DateTime week = firstWeek;
                 week <= lastWeek;
                 week = week.AddDays(7))
            {
                DateTime nextWeek = week.AddDays(7);

                decimal existingHours = request.ExistingAssignments.Sum(
                    x => ShiftTimeCalculator.HoursInside(
                        x.Start,
                        x.End,
                        week,
                        nextWeek));

                decimal newHours = ShiftTimeCalculator.HoursInside(
                    candidate.Start,
                    candidate.End,
                    week,
                    nextWeek);

                if (existingHours + newHours > _options.MaxHoursPerWeek)
                {
                    return Reject(
                        "WEEKLY_HOURS_EXCEEDED",
                        $"Tổng giờ tuần bắt đầu ngày {week:dd/MM/yyyy} " +
                        $"sẽ vượt {_options.MaxHoursPerWeek:0.##} giờ.");
                }
            }

            // 7. Hợp lệ về lịch nhưng ca đã đủ người: đưa vào chờ.
            if (request.CurrentAssignedCount
                >= request.MaximumEmployees)
            {
                return new ShiftApprovalResult(
                    ShiftDecision.WaitingList,
                    "CAPACITY_FULL",
                    "Ca đã đủ người. Đăng ký được đưa vào danh sách chờ.");
            }

            // 8. Đáp ứng toàn bộ ràng buộc.
            return new ShiftApprovalResult(
                ShiftDecision.Approved,
                "ELIGIBLE",
                "Đăng ký đáp ứng điều kiện tự động duyệt.");
        }

        private static ShiftApprovalResult Reject(
            string code,
            string message)
        {
            return new ShiftApprovalResult(
                ShiftDecision.Rejected,
                code,
                message);
        }
    }
}