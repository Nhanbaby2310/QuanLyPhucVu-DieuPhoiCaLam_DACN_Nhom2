using DACN_Nhom2.Models;
using DACN_Nhom2.Options;
using DACN_Nhom2.Services.Scheduling;

namespace DACN_Nhom2.Services.Attendance;

public static class AttendanceCalculator
{
    public static DateTime VietnamNow =>
        DateTime.UtcNow.AddHours(7);

    public static void Calculate(
        ChamCongCa attendance,
        AttendanceOptions options,
        DateTime now)
    {
        // Kết quả đã chốt (kể cả do quản lý duyệt) không tính lại theo quy tắc hay
        // cấu hình mới; chỉ bổ sung số giây đi trễ cho dữ liệu cũ chưa có.
        if (attendance.DaChot && (attendance.GioVao == null || attendance.SoGiayDiTre != null))
            return;

        var assignment = attendance.PhanCong;

        var interval = ShiftTimeCalculator.CreateInterval(
            assignment.NgayLam,
            assignment.MaCaNavigation.GioBatDau,
            assignment.MaCaNavigation.GioKetThuc);

        attendance.SoGiayDiTre = attendance.GioVao == null ? null
            : (int)Math.Clamp(Math.Floor((attendance.GioVao.Value - interval.Start).TotalSeconds), 0, int.MaxValue);
        attendance.DiTre = attendance.SoGiayDiTre.GetValueOrDefault() > options.LateGraceMinutes * 60;
        attendance.CapNhatLuc = now;
        if (attendance.DaChot)
            return;

        attendance.GiayDuocGhiNhan = 0;
        attendance.DuCa = false;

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

        attendance.DaChot = true;

        // Tổng thời gian thiếu (đến trễ + về sớm) trong dung sai: tính đủ ca.
        // Vượt dung sai: chỉ công nhận thời gian có mặt trong khung giờ ca.
        // Vào sớm, ra muộn không cộng thêm công.
        int planned = (int)(interval.End - interval.Start).TotalSeconds;
        int present = PresentSeconds(attendance, interval);
        attendance.DuCa = planned - present <= options.LateGraceMinutes * 60;
        attendance.GiayDuocGhiNhan = attendance.DuCa ? planned : present;
        attendance.KetQua = attendance.DuCa
            ? "Đã chốt - đủ ca"
            : "Đã chốt - tính theo giờ có mặt";

        // Hoàn thành ở bảng phân công nghĩa là đã chốt xử lý.
        // DuCa quyết định có được tính là một ca đủ hay không.
        assignment.TrangThai = "Hoàn thành";
    }

    /// <summary>Thời gian có mặt thực tế nằm trong khung giờ ca.</summary>
    public static int PresentSeconds(ChamCongCa? attendance, ShiftInterval interval)
    {
        if (attendance?.GioVao == null || attendance.GioRa == null)
            return 0;

        var from = attendance.GioVao.Value > interval.Start ? attendance.GioVao.Value : interval.Start;
        var to = attendance.GioRa.Value < interval.End ? attendance.GioRa.Value : interval.End;
        return (int)Math.Max(0, Math.Floor((to - from).TotalSeconds));
    }

    /// <summary>Số giây về trước giờ kết thúc ca; tính từ giờ quét, không lưu CSDL.</summary>
    public static int EarlyLeaveSeconds(ChamCongCa? attendance, ShiftInterval interval) =>
        attendance?.GioRa == null ? 0
            : (int)Math.Max(0, Math.Ceiling((interval.End - attendance.GioRa.Value).TotalSeconds));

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
