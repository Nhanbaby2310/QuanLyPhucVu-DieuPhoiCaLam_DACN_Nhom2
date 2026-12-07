using System.Security.Claims;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.ViewModels;
using DACS_Nhom19.Services.Dining;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Controllers;

[Authorize(Roles = "Admin,Quản lý,Nhân viên")]
public class GoiMonController : Controller
{
    private readonly ApplicationDbContext _db;
    public GoiMonController(ApplicationDbContext db) => _db = db;
    private int AccountId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Ban(int id)
    {
        var table = await _db.BanAns.AsNoTracking().FirstOrDefaultAsync(x => x.MaBan == id);
        if (table == null) return NotFound();
        var visit = await _db.LuotPhucVus.AsNoTracking()
            .Include(x => x.PhieuGoiMons).ThenInclude(x => x.ChiTietGoiMons).ThenInclude(x => x.MonAn)
            .FirstOrDefaultAsync(x => x.MaBan == id && x.GioDong == null);
        ViewBag.Luot = visit;
        ViewBag.MonAn = await _db.MonAns.AsNoTracking().Where(x => x.TrangThai != "Ngừng bán")
            .OrderBy(x => x.NhomMon).ThenBy(x => x.TenMon).ToListAsync();
        return View(table);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuiMon(int id, GoiMonBatchForm form)
    {
        if (!ModelState.IsValid || form.MaLuot <= 0 || form.MaYeuCau == Guid.Empty ||
            form.MonAn == null || form.MonAn.Count is < 1 or > 50 ||
            form.MonAn.Any(x => x == null || x.MaMon <= 0 || x.SoLuong is < 1 or > 99 || x.GhiChu?.Length > 255))
        {
            return BadRequest(new { message = "Danh sách cần có từ 1 đến 50 dòng món; số lượng mỗi món từ 1 đến 99, ghi chú tối đa 255 ký tự." });
        }

        var lines = form.MonAn.GroupBy(x => (x.MaMon, GhiChu: x.GhiChu?.Trim() ?? ""))
            .Select(g => new GoiMonForm { MaMon = g.Key.MaMon, GhiChu = g.Key.GhiChu, SoLuong = g.Sum(x => x.SoLuong) }).ToList();
        if (lines.Any(x => x.SoLuong > 99))
            return BadRequest(new { message = "Tổng số lượng của cùng món và cùng ghi chú không được vượt 99." });

        bool active = await _db.TaiKhoans.AnyAsync(x => x.MaTaiKhoan == AccountId && x.TrangThai == "Hoạt động"
            && (x.MaVaiTroNavigation.TenVaiTro == "Admin" || x.MaVaiTroNavigation.TenVaiTro == "Quản lý" || x.MaVaiTroNavigation.TenVaiTro == "Nhân viên"));
        if (!active) return Forbid();

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await DiningWriteLock.AcquireAsync(_db);

        var previous = await _db.PhieuGoiMons.Include(x => x.ChiTietGoiMons).Include(x => x.LuotPhucVu)
            .SingleOrDefaultAsync(x => x.MaYeuCauGui == form.MaYeuCau);
        if (previous != null)
        {
            bool same = previous.NguoiGui == AccountId && previous.MaLuot == form.MaLuot && previous.LuotPhucVu.MaBan == id
                && previous.ChiTietGoiMons.Count == lines.Count
                && lines.All(x => previous.ChiTietGoiMons.Any(y => y.MaMon == x.MaMon && y.SoLuong == x.SoLuong && (y.GhiChu ?? "") == x.GhiChu));
            if (!same) return Conflict(new { message = "Yêu cầu này đã được gửi với nội dung khác. Kiểm tra các món đã gọi trước khi lập danh sách mới." });
            return Json(new { success = true, maPhieu = previous.MaPhieu, message = "Danh sách này đã được gửi bếp. Không tạo phiếu trùng." });
        }

        var visit = await _db.LuotPhucVus.FirstOrDefaultAsync(x => x.MaBan == id && x.MaLuot == form.MaLuot && x.GioDong == null);
        if (visit == null) return Conflict(new { message = "Lượt phục vụ đã đóng hoặc đã thay đổi. Kiểm tra lại bàn trước khi gọi món." });

        var ids = lines.Select(x => x.MaMon).Distinct().ToList();
        var dishes = await _db.MonAns.Where(x => ids.Contains(x.MaMon)).ToDictionaryAsync(x => x.MaMon);
        var unavailable = ids.Where(x => !dishes.TryGetValue(x, out var dish) || dish.TrangThai != "Còn bán").ToArray();
        if (unavailable.Length > 0)
            return BadRequest(new { message = "Chưa gửi danh sách: có món vừa hết hoặc ngừng bán. Hãy bỏ/đổi món đó rồi gửi lại.", unavailableDishIds = unavailable });

        var now = DiningClock.VietnamNow;
        var ticket = new PhieuGoiMon { MaLuot = visit.MaLuot, NguoiGui = AccountId, GioGui = now, MaYeuCauGui = form.MaYeuCau };
        foreach (var line in lines)
        {
            var dish = dishes[line.MaMon];
            var item = new ChiTietGoiMon
            {
                MaMon = dish.MaMon, SoLuong = line.SoLuong, DonGiaLucGoi = dish.DonGia,
                GhiChu = string.IsNullOrEmpty(line.GhiChu) ? null : line.GhiChu,
                TrangThai = "Mới nhận", CapNhatLuc = now, NguoiCapNhat = AccountId
            };
            ticket.ChiTietGoiMons.Add(item);
            item.LichSuMons.Add(new LichSuMon { TrangThai = "Mới nhận", ThoiDiem = now, NguoiThucHien = AccountId });
        }
        _db.PhieuGoiMons.Add(ticket);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Json(new { success = true, maPhieu = ticket.MaPhieu, message = $"Đã gửi {lines.Count} dòng món tới bếp trong một phiếu." });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DaPhucVu(int id)
    {
        var item = await _db.ChiTietGoiMons.Include(x => x.PhieuGoiMon).ThenInclude(x => x.LuotPhucVu)
            .FirstOrDefaultAsync(x => x.MaChiTiet == id);
        if (item == null) return NotFound();
        if (item.TrangThai != "Sẵn sàng" || item.PhieuGoiMon.LuotPhucVu.GioDong != null) return BadRequest();
        item.TrangThai = "Đã phục vụ";
        item.CapNhatLuc = DiningClock.VietnamNow;
        item.NguoiCapNhat = AccountId;
        _db.LichSuMons.Add(new LichSuMon { MaChiTiet = id, TrangThai = item.TrangThai, ThoiDiem = item.CapNhatLuc, NguoiThucHien = AccountId });
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Ban), new { id = item.PhieuGoiMon.LuotPhucVu.MaBan });
    }
}
