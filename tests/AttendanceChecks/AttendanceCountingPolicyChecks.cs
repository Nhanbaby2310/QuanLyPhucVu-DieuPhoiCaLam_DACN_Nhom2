using DACS_Nhom19.Models;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Attendance;

static class AttendanceCountingPolicyChecks
{
    public static void Run(Action<bool, string> check)
    {
        var day = new DateOnly(2026,12,8);
        DateTime At(int hour, int minute, int second = 0) => day.ToDateTime(new(hour,minute,second));
        ChamCongCa Calculate(DateTime start, DateTime end, DateTime entry, DateTime? exit)
        {
            var assignment = new PhanCongCa { NgayLam=day, TrangThai="Đã phân công",
                MaCaNavigation=new CaLam { GioBatDau=TimeOnly.FromDateTime(start),
                    GioKetThuc=TimeOnly.FromDateTime(end) } };
            var record = new ChamCongCa { PhanCong=assignment,GioVao=entry,GioRa=exit };
            assignment.ChamCong=record;
            AttendanceCalculator.Calculate(record,new AttendanceOptions(),exit ?? entry.AddMinutes(1));
            return record;
        }

        var grace = Calculate(At(7,0),At(11,0),At(7,10),At(11,0));
        check(grace.DuCa && !grace.DiTre && grace.GiayDuocGhiNhan==14400,
            "07:10 to 11:00 earns one four-hour shift and has no late violation");
        var late = Calculate(At(7,0),At(11,0),At(7,20),At(11,0));
        check(late.DuCa && late.DiTre && late.GiayDuocGhiNhan==14400,
            "07:20 to 11:00 earns full scheduled four-hour shift with a separate late violation");
        var lateBoundary = Calculate(At(7,0),At(11,0),At(7,10,1),At(11,0));
        check(lateBoundary.DuCa && lateBoundary.DiTre && lateBoundary.SoGiayDiTre==601,
            "10m01s late affects punctuality but does not remove completed shift");
        var compensated = Calculate(At(7,0),At(11,0),At(7,20),At(11,20));
        check(compensated.DuCa && compensated.DiTre && compensated.GiayDuocGhiNhan==14400,
            "07:20 to 11:20 earns the same four-hour shift without a make-up requirement");
        var extra = Calculate(At(7,0),At(11,0),At(7,0),At(11,30));
        check(extra.DuCa && extra.GiayDuocGhiNhan==14400,
            "staying thirty minutes later does not create extra work credit");
        var earlyEntry = Calculate(At(7,0),At(11,0),At(6,50),At(11,0));
        check(earlyEntry.DuCa && !earlyEntry.DiTre && earlyEntry.GiayDuocGhiNhan==14400,
            "early entry does not inflate the scheduled work credit");
        var earlyExit = Calculate(At(7,0),At(11,0),At(7,0),At(7,30));
        check(earlyExit.DaChot && !earlyExit.DuCa && earlyExit.GiayDuocGhiNhan==0
            && earlyExit.GioVao==At(7,0) && earlyExit.GioRa==At(7,30),
            "early checkout retains raw punches for manager review instead of completing the shift");
        var oneSecondEarly = Calculate(At(7,0),At(11,0),At(7,20),At(10,59,59));
        check(!oneSecondEarly.DuCa && oneSecondEarly.DiTre && oneSecondEarly.GiayDuocGhiNhan==0,
            "late-arrival grace is not an invented early-departure grace");
        var demo = Calculate(At(21,0),At(21,15),At(21,4),At(21,19));
        check(demo.DuCa && !demo.DiTre && demo.GiayDuocGhiNhan==900,
            "21:04 to 21:19 earns one scheduled fifteen-minute demo shift");
        var demoAtEnd = Calculate(At(21,0),At(21,15),At(21,4),At(21,15));
        check(demoAtEnd.DuCa && !demoAtEnd.DiTre && demoAtEnd.GiayDuocGhiNhan==900,
            "21:04 to 21:15 earns the same demo shift without missing-minute deductions");
        var missing = Calculate(At(7,0),At(11,0),At(7,10),null);
        check(!missing.DaChot && !missing.DuCa && missing.GiayDuocGhiNhan==0,
            "no checkout never becomes a completed shift automatically");
        var invalid = Calculate(At(7,0),At(11,0),At(11,1),At(11,20));
        check(!invalid.DuCa && invalid.GiayDuocGhiNhan==0,
            "record entirely after scheduled shift cannot earn that shift");
    }
}
