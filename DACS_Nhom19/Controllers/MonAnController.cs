using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Controllers;

[Authorize(Roles = "Admin,Quản lý,Bếp")]
public class MonAnController : Controller
{
    private readonly ApplicationDbContext _db;
    public MonAnController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index() => View(await _db.MonAns.AsNoTracking()
        .OrderBy(x => x.NhomMon).ThenBy(x => x.TenMon).ToListAsync());

    [Authorize(Roles = "Admin,Quản lý")]
    public IActionResult Create() => View(new MonAn());

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> Create(MonAn form)
    {
        if (!ValidStatus(form.TrangThai)) ModelState.AddModelError(nameof(form.TrangThai), "Trạng thái không hợp lệ.");
        if (!ModelState.IsValid) return View(form);
        _db.MonAns.Add(new MonAn { TenMon = form.TenMon.Trim(), NhomMon = form.NhomMon.Trim(), DonGia = form.DonGia, TrangThai = form.TrangThai });
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> Edit(int id)
    {
        var dish = await _db.MonAns.FindAsync(id);
        return dish == null ? NotFound() : View(dish);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Quản lý")]
    public async Task<IActionResult> Edit(int id, MonAn form)
    {
        if (!ValidStatus(form.TrangThai)) ModelState.AddModelError(nameof(form.TrangThai), "Trạng thái không hợp lệ.");
        if (!ModelState.IsValid) return View(form);
        var dish = await _db.MonAns.FindAsync(id);
        if (dish == null) return NotFound();
        dish.TenMon = form.TenMon.Trim();
        dish.NhomMon = form.NhomMon.Trim();
        dish.DonGia = form.DonGia;
        dish.TrangThai = form.TrangThai;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DoiTrangThai(int id, string trangThai)
    {
        if (!ValidStatus(trangThai)) return BadRequest();
        var dish = await _db.MonAns.FindAsync(id);
        if (dish == null) return NotFound();
        if (User.IsInRole("Bếp") && !User.IsInRole("Admin") && !User.IsInRole("Quản lý") &&
            (trangThai == "Ngừng bán" || dish.TrangThai == "Ngừng bán")) return Forbid();
        dish.TrangThai = trangThai;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private static bool ValidStatus(string status) =>
        status is "Còn bán" or "Tạm hết" or "Ngừng bán";
}
