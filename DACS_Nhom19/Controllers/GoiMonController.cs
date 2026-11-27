using System.Security.Claims;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.ViewModels;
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
    public async Task<IActionResult> GuiMon(int id, GoiMonForm form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Số lượng hoặc ghi chú không hợp lệ.";
            return RedirectToAction(nameof(Ban), new { id });
        }
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var visit = await _db.LuotPhucVus.FirstOrDefaultAsync(x => x.MaBan == id && x.GioDong == null);
        if (visit == null) return NotFound();
        var dish = await _db.MonAns.FirstOrDefaultAsync(x => x.MaMon == form.MaMon);
        if (dish == null || dish.TrangThai != "Còn bán")
        {
            TempData["Error"] = "Món vừa hết hoặc ngừng bán. Vui lòng chọn món khác.";
            return RedirectToAction(nameof(Ban), new { id });
        }
        var now = DiningClock.VietnamNow;
        var ticket = new PhieuGoiMon { MaLuot = visit.MaLuot, NguoiGui = AccountId, GioGui = now };
        var item = new ChiTietGoiMon
        {
            MaMon = dish.MaMon, SoLuong = form.SoLuong, DonGiaLucGoi = dish.DonGia,
            GhiChu = string.IsNullOrWhiteSpace(form.GhiChu) ? null : form.GhiChu.Trim(),
            TrangThai = "Mới nhận", CapNhatLuc = now, NguoiCapNhat = AccountId
        };
        ticket.ChiTietGoiMons.Add(item);
        item.LichSuMons.Add(new LichSuMon { TrangThai = "Mới nhận", ThoiDiem = now, NguoiThucHien = AccountId });
        _db.PhieuGoiMons.Add(ticket);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Success"] = $"Đã gửi {form.SoLuong} × {dish.TenMon} tới bếp.";
        return RedirectToAction(nameof(Ban), new { id });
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
