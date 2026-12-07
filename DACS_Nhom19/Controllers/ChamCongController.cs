using System.Security.Claims;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Attendance;
using DACS_Nhom19.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRCoder;

namespace DACS_Nhom19.Controllers;

[Authorize(Roles = "Admin,Quản lý,Nhân viên,Bếp")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ChamCongController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly AttendanceService _attendance;
    private readonly AttendanceQrService _qr;
    private readonly AttendanceOptions _options;

    public ChamCongController(
        ApplicationDbContext db,
        AttendanceService attendance,
        AttendanceQrService qr,
        IOptions<AttendanceOptions> options)
    {
        _db = db;
        _attendance = attendance;
        _qr = qr;
        _options = options.Value;
    }

    private int AccountId =>
        int.Parse(User.FindFirstValue(
            ClaimTypes.NameIdentifier)!);

    private bool IsManager =>
        User.IsInRole("Admin") ||
        User.IsInRole("Quản lý");

    public async Task<IActionResult> Index(DateOnly? ngay)
    {
        var date = ngay ?? DateOnly.FromDateTime(
            AttendanceCalculator.VietnamNow);

        var query = _db.PhanCongCas
            .AsNoTracking()
            .Include(x => x.MaNhanVienNavigation)
            .Include(x => x.MaCaNavigation)
            .Include(x => x.ChamCong)
            .Where(x => x.NgayLam == date);

        if (!IsManager)
        {
            query = query.Where(x =>
                x.MaNhanVienNavigation.MaTaiKhoan == AccountId);
        }

        ViewBag.Ngay = date.ToString("yyyy-MM-dd");
        ViewBag.IsManager = IsManager;

        var data = await query
            .OrderBy(x => x.MaCaNavigation.GioBatDau)
            .ThenBy(x => x.MaNhanVienNavigation.HoTen)
            .ToListAsync();

        return View(data);
    }

    [Authorize(Roles = "Admin,Quản lý")]
    public IActionResult ManHinhQr()
    {
        ViewBag.PhoneBaseUrl = AttendancePublicUrl.Resolve(Request, _options);
        return View();
    }

    public async Task<IActionResult> QuetQr()
    {
        var employee = await _db.NhanViens.AsNoTracking()
            .FirstOrDefaultAsync(x => x.MaTaiKhoan == AccountId && x.TrangThai == "Đang làm");
        return View(new AttendanceScannerViewModel
        {
            PublicBaseUrl = AttendancePublicUrl.Resolve(Request, _options),
            HasEmployee = employee != null,
            HoTen = employee?.HoTen ?? "",
            MaNhanVienCode = employee?.MaNhanVienCode ?? ""
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> TaoQr(string loai)
    {
        if (loai != "Vào" && loai != "Ra")
            return BadRequest("Loại chấm công không hợp lệ.");

        // Không chỉ dựa vào cookie cũ của tài khoản đã bị khóa.
        bool active = await _db.TaiKhoans.AnyAsync(x =>
            x.MaTaiKhoan == AccountId &&
            x.TrangThai == "Hoạt động" &&
            (x.MaVaiTroNavigation.TenVaiTro == "Admin" ||
             x.MaVaiTroNavigation.TenVaiTro == "Quản lý"));

        if (!active)
            return Forbid();

        var token = _qr.Create(loai);

        string relativeUrl = Url.Action(
            nameof(Quet),
            "ChamCong",
            new { token })!;

        string baseUrl = AttendancePublicUrl.Resolve(Request, _options);

        string url = baseUrl + relativeUrl;

        byte[] png = PngByteQRCodeHelper.GetQRCode(
            url,
            QRCodeGenerator.ECCLevel.M,
            8);

        return Json(new
        {
            image = "data:image/png;base64," +
                    Convert.ToBase64String(png),

            url,
            lifetimeSeconds = _options.QrLifetimeSeconds
        });
    }

    public async Task<IActionResult> Quet(string token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";

        var payload = _qr.Read(token);

        if (payload == null)
        {
            TempData["Error"] =
                "QR đã hết hạn hoặc không hợp lệ. " +
                "Hãy quét mã mới tại quầy.";

            return RedirectToAction(nameof(Index));
        }

        var employee = await _db.NhanViens
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.MaTaiKhoan == AccountId &&
                x.TrangThai == "Đang làm");

        if (employee == null)
        {
            TempData["Error"] =
                "Tài khoản chưa gắn với nhân viên đang làm việc.";

            return RedirectToAction(nameof(Index));
        }

        var today = DateOnly.FromDateTime(
            AttendanceCalculator.VietnamNow);

        var from = today.AddDays(-1);
        var to = today.AddDays(1);

        var assignments = await _db.PhanCongCas
            .AsNoTracking()
            .Include(x => x.MaCaNavigation)
            .Include(x => x.ChamCong)
            .Where(x =>
                x.MaNhanVien == employee.MaNhanVien &&
                x.NgayLam >= from &&
                x.NgayLam <= to &&
                x.TrangThai != "Đã hủy" &&
                x.TrangThai != "Nghỉ" &&
                x.TrangThai != "Hoàn thành")
            .OrderBy(x => x.NgayLam)
            .ThenBy(x => x.MaCaNavigation.GioBatDau)
            .ToListAsync();

        var now = AttendanceCalculator.VietnamNow;
        assignments = assignments
            .Where(x => AttendanceCalculator.CanScan(x, payload.Loai, _options, now))
            .ToList();

        return View(new AttendanceScanViewModel
        {
            Token = token,
            Loai = payload.Loai,
            HoTenNhanVien = employee.HoTen,
            MaNhanVienCode = employee.MaNhanVienCode,
            LateGraceMinutes = _options.LateGraceMinutes,
            PhanCongs = assignments
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> XacNhan(
        int maPhanCong,
        string token)
    {
        if (!ModelState.IsValid)
            return BadRequest();

        try
        {
            string message = await _attendance.RecordAsync(
                AccountId,
                maPhanCong,
                token);

            TempData["Success"] = message;
        }
        catch (AttendanceRuleException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> DieuChinhChuyenCan(int id)
    {
        var model = await LoadAdjustmentAsync(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> DieuChinhChuyenCan(int id,
        [Bind(Prefix = "Form")] AttendanceAdjustmentForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _attendance.AdjustPunctualityAsync(AccountId, id,
                    form.MienViPhamChuyenCan, form.LyDo);
                TempData["Success"] = "Đã ghi nhận điều chỉnh chuyên cần. Giữ nguyên giờ quét và thời lượng công.";
                return RedirectToAction(nameof(DieuChinhChuyenCan), new { id });
            }
            catch (AttendanceRuleException exception)
            {
                ModelState.AddModelError("", exception.Message);
            }
        }

        var model = await LoadAdjustmentAsync(id);
        if (model == null) return NotFound();
        model.Form = form;
        return View(model);
    }

    private async Task<AttendanceAdjustmentViewModel?> LoadAdjustmentAsync(int id)
    {
        var attendance = await _db.ChamCongCas.AsNoTracking()
            .Include(x => x.PhanCong).ThenInclude(x => x.MaNhanVienNavigation)
            .Include(x => x.PhanCong).ThenInclude(x => x.MaCaNavigation)
            .Include(x => x.DieuChinhChuyenCans).ThenInclude(x => x.NguoiThucHien)
            .SingleOrDefaultAsync(x => x.MaPhanCong == id);
        return attendance == null ? null : new AttendanceAdjustmentViewModel
        {
            ChamCong = attendance,
            Form = new AttendanceAdjustmentForm { MienViPhamChuyenCan = attendance.MienViPhamChuyenCan }
        };
    }
}
