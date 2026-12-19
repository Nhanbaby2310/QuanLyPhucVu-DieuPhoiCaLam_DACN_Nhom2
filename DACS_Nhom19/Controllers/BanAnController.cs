using System.Security.Claims;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DACS_Nhom19.Services.Dining;

namespace DACS_Nhom19.Controllers;

[Authorize(Roles = "Admin,Quản lý,Nhân viên")]
public class BanAnController : Controller
{
    private readonly ApplicationDbContext _db;
    public BanAnController(ApplicationDbContext db) => _db = db;
    private int AccountId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var tables = await _db.BanAns.AsNoTracking()
            .Include(x => x.LuotPhucVus.OrderByDescending(v => v.GioMo).ThenByDescending(v => v.MaLuot).Take(1))
            .OrderBy(x => x.KhuVuc).ThenBy(x => x.TenBan).ToListAsync();
        return View(tables);
    }

    [Authorize(Roles = "Admin,Quản lý")]
    public IActionResult Create() => View(new BanAn());

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> Create(BanAn form)
    {
        form.TenBan = form.TenBan?.Trim() ?? "";
        if (await _db.BanAns.AnyAsync(x => x.TenBan == form.TenBan))
            ModelState.AddModelError(nameof(form.TenBan), "Tên bàn đã tồn tại.");
        if (!ModelState.IsValid) return View(form);
        _db.BanAns.Add(new BanAn { TenBan = form.TenBan.Trim(), KhuVuc = form.KhuVuc.Trim(), SoCho = form.SoCho, NgungSuDung = form.NgungSuDung });
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> Edit(int id)
    {
        var table = await _db.BanAns.FindAsync(id);
        return table == null ? NotFound() : View(table);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> Edit(int id, BanAn form)
    {
        form.TenBan = form.TenBan?.Trim() ?? "";
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var table = await _db.BanAns.FindAsync(id);
        if (table == null) return NotFound();
        var latest = await LatestVisitAsync(id);
        if (latest != null && (latest.GioDong == null || latest.GioDonXong == null))
            ModelState.AddModelError("", "Chỉ sửa bàn trống hoặc ngưng sử dụng.");
        if (await _db.BanAns.AnyAsync(x => x.TenBan == form.TenBan && x.MaBan != id))
            ModelState.AddModelError(nameof(form.TenBan), "Tên bàn đã tồn tại.");
        if (!ModelState.IsValid) return View(form);
        table.TenBan = form.TenBan.Trim();
        table.KhuVuc = form.KhuVuc.Trim();
        table.SoCho = form.SoCho;
        table.NgungSuDung = form.NgungSuDung;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoBan(int id)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var table = await _db.BanAns.FirstOrDefaultAsync(x => x.MaBan == id);
        if (table == null) return NotFound();
        var latest = await LatestVisitAsync(id);
        if (table.NgungSuDung || (latest != null && (latest.GioDong == null || latest.GioDonXong == null)))
        {
            TempData["Error"] = "Bàn chưa sẵn sàng để mở.";
            return RedirectToAction(nameof(Index));
        }
        _db.LuotPhucVus.Add(new LuotPhucVu { MaBan = id, NguoiMo = AccountId, GioMo = DiningClock.VietnamNow });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction("Ban", "GoiMon", new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DongBan(int id)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await DiningWriteLock.AcquireAsync(_db);
        var table = await _db.BanAns.FirstOrDefaultAsync(x => x.MaBan == id);
        var visit = await _db.LuotPhucVus.FirstOrDefaultAsync(x => x.MaBan == id && x.GioDong == null);
        if (table == null || visit == null) return NotFound();
        bool pending = await _db.ChiTietGoiMons.AnyAsync(x => x.PhieuGoiMon.MaLuot == visit.MaLuot &&
            (x.TrangThai == "Mới nhận" || x.TrangThai == "Đang làm" || x.TrangThai == "Sẵn sàng"));
        if (pending)
        {
            TempData["Error"] = "Còn món chưa được phục vụ hoặc xử lý. Không thể đóng bàn.";
            return RedirectToAction("Ban", "GoiMon", new { id });
        }
        visit.GioDong = DiningClock.VietnamNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DaDon(int id)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var table = await _db.BanAns.FirstOrDefaultAsync(x => x.MaBan == id);
        if (table == null) return NotFound();
        var latest = await LatestVisitAsync(id);
        if (latest?.GioDong == null || latest.GioDonXong != null) return BadRequest();
        latest.GioDonXong = DiningClock.VietnamNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    private Task<LuotPhucVu?> LatestVisitAsync(int tableId) =>
        _db.LuotPhucVus.Where(x => x.MaBan == tableId)
            .OrderByDescending(x => x.GioMo).ThenByDescending(x => x.MaLuot)
            .FirstOrDefaultAsync();
}
