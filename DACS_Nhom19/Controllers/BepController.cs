using System.Security.Claims;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Controllers;

[Authorize(Roles = "Admin,Quản lý,Bếp")]
public class BepController : Controller
{
    private readonly ApplicationDbContext _db;
    public BepController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var items = await _db.ChiTietGoiMons.AsNoTracking()
            .Include(x => x.MonAn)
            .Include(x => x.PhieuGoiMon).ThenInclude(x => x.LuotPhucVu).ThenInclude(x => x.BanAn)
            .Where(x => x.PhieuGoiMon.LuotPhucVu.GioDong == null)
            .OrderBy(x => x.PhieuGoiMon.GioGui).ToListAsync();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChuyenTrangThai(int id, string trangThai, string? lyDo)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var item = await _db.ChiTietGoiMons.Include(x => x.PhieuGoiMon).ThenInclude(x => x.LuotPhucVu)
            .FirstOrDefaultAsync(x => x.MaChiTiet == id);
        if (item == null) return NotFound();
        if (item.PhieuGoiMon.LuotPhucVu.GioDong != null) return BadRequest();
        bool allowed = (item.TrangThai, trangThai) switch
        {
            ("Mới nhận", "Đang làm") => true,
            ("Đang làm", "Sẵn sàng") => true,
            ("Mới nhận", "Không thể làm") => true,
            ("Đang làm", "Không thể làm") => true,
            _ => false
        };
        if (!allowed) return BadRequest("Chuyển trạng thái không hợp lệ.");
        if (trangThai == "Không thể làm" && string.IsNullOrWhiteSpace(lyDo))
        {
            TempData["Error"] = "Cần nhập lý do khi bếp không thể làm món.";
            return RedirectToAction(nameof(Index));
        }
        if (lyDo?.Length > 255) return BadRequest("Lý do quá dài.");
        var accountId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        item.TrangThai = trangThai;
        item.LyDoTuChoi = trangThai == "Không thể làm" ? lyDo!.Trim() : null;
        item.CapNhatLuc = DiningClock.VietnamNow;
        item.NguoiCapNhat = accountId;
        _db.LichSuMons.Add(new LichSuMon { MaChiTiet = id, TrangThai = trangThai,
            GhiChu = item.LyDoTuChoi, ThoiDiem = item.CapNhatLuc, NguoiThucHien = accountId });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
}
