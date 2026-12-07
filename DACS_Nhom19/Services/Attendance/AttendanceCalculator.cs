using DACS_Nhom19.Models;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Scheduling;

namespace DACS_Nhom19.Services.Attendance;

public static class AttendanceCalculator
{
    public static DateTime VietnamNow =>
        DateTime.UtcNow.AddHours(7);

    public static void Calculate(
        ChamCongCa attendance,
        AttendanceOptions options,
        DateTime now)
    {
        var assignment = attendance.PhanCong;

        var interval = ShiftTimeCalculator.CreateInterval(
            assignment.NgayLam,
            assignment.MaCaNavigation.GioBatDau,
            assignment.MaCaNavigation.GioKetThuc);

        attendance.CapNhatLuc = now;

        attendance.GiayDuocGhiNhan = 0;
        attendance.DaChot = false;
        attendance.DuCa = false;
        attendance.SoGiayDiTre = attendance.GioVao == null ? null
            : (int)Math.Clamp(Math.Floor((attendance.GioVao.Value - interval.Start).TotalSeconds), 0, int.MaxValue);
        attendance.DiTre = attendance.SoGiayDiTre.GetValueOrDefault() > options.LateGraceMinutes * 60;

        if (assignment.TrangThai == "Đã hủy" ||
            assignment.TrangThai == "Nghỉ")
        {
            attendance.KetQua = "Phân công đã hủy hoặc nghỉ";
            return;
        }

        if (attendance.GioVao == null)
        {
            attendance.KetQua =
                now > interval.End.AddMinutes(
                    options.CheckOutLateMinutes)
                    ? "Chưa có dữ liệu chấm công"
                    : "Chưa vào ca";

            return;
        }

        if (attendance.GioRa == null)
        {
            attendance.KetQua =
                now > interval.End.AddMinutes(
                    options.CheckOutLateMinutes)
                    ? "Thiếu giờ ra"
                    : "Đang trong ca";

            return;
        }

        if (attendance.GioRa <= attendance.GioVao)
        {
            attendance.KetQua = "Dữ liệu vào ra không hợp lệ";
            return;
        }

        var start = attendance.GioVao.Value > interval.Start
            ? attendance.GioVao.Value
            : interval.Start;

        var end = attendance.GioRa.Value < interval.End
            ? attendance.GioRa.Value
            : interval.End;

        int seconds = Math.Max(
            0,
            (int)Math.Floor((end - start).TotalSeconds));

        // Có đủ lượt vào/ra thì ghi nhận ngay, kể cả khi ra sớm.
        // Chốt dữ liệu không đồng nghĩa với được tính một ca đủ.
        attendance.GiayDuocGhiNhan = seconds;
        attendance.DaChot = true;

        decimal plannedSeconds =
            (decimal)(interval.End - interval.Start).TotalSeconds;

        attendance.DuCa =
            seconds > 0 &&
            seconds >= plannedSeconds *
                options.FullShiftPercent / 100m;

        attendance.KetQua = attendance.DuCa
            ? "Đã chốt - đủ ca"
            : "Đã chốt - thiếu thời lượng";

        // Hoàn thành ở bảng phân công nghĩa là đã chốt xử lý.
        // DuCa quyết định có được tính là một ca đủ hay không.
        assignment.TrangThai = "Hoàn thành";
    }

    public static int ActualElapsedSeconds(
        ChamCongCa? attendance,
        DateTime now)
    {
        if (attendance?.GioVao == null)
            return 0;

        var end = attendance.GioRa ?? now;
        return (int)Math.Clamp(
            Math.Floor((end - attendance.GioVao.Value).TotalSeconds),
            0,
            int.MaxValue);
    }

    public static string FormatDuration(int seconds)
    {
        var duration = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return $"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}";
    }

    public static bool CanScan(PhanCongCa assignment, string kind,
        AttendanceOptions options, DateTime now)
    {
        if (assignment.TrangThai is "Đã hủy" or "Nghỉ" or "Hoàn thành")
            return false;

        var interval = ShiftTimeCalculator.CreateInterval(assignment.NgayLam,
            assignment.MaCaNavigation.GioBatDau, assignment.MaCaNavigation.GioKetThuc);

        return kind switch
        {
            "Vào" => assignment.ChamCong?.GioVao == null
                && now >= interval.Start.AddMinutes(-options.CheckInEarlyMinutes)
                && now < interval.End,
            "Ra" => assignment.ChamCong?.GioVao != null
                && assignment.ChamCong.GioRa == null
                && now > assignment.ChamCong.GioVao.Value
                && now <= interval.End.AddMinutes(options.CheckOutLateMinutes),
            _ => false
        };
    }

    public static bool IsFullShift(PhanCongCa assignment)
    {
        if (assignment.ChamCong != null)
        {
            return assignment.ChamCong.DaChot &&
                   assignment.ChamCong.DuCa;
        }

        // Giữ cách thống kê dữ liệu lịch sử trước khi có chấm công.
        return assignment.TrangThai == "Hoàn thành";
    }

    public static decimal RecognizedHours(PhanCongCa assignment)
    {
        if (assignment.ChamCong != null)
        {
            return assignment.ChamCong.DaChot
                ? assignment.ChamCong.GiayDuocGhiNhan / 3600m
                : 0m;
        }

        // Dữ liệu cũ đã được quản lý xác nhận thủ công.
        return assignment.TrangThai == "Hoàn thành"
            ? assignment.MaCaNavigation.SoGio ?? 0m
            : 0m;
    }
}
