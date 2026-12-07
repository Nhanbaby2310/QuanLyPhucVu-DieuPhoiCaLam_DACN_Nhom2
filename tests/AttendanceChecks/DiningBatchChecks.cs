using System.Security.Claims;
using DACS_Nhom19.Controllers;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class DiningBatchChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        await using var connection=new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var account=new TaiKhoan { TenDangNhap="dining",MatKhau="not-used",HoTenHienThi="Phục vụ",NgayTao=DateTime.Now,
            TrangThai="Hoạt động",MaVaiTroNavigation=new VaiTro {TenVaiTro="Nhân viên"} };
        var table=new BanAn {TenBan="Test batch",KhuVuc="Test",SoCho=4};
        var available=new MonAn {TenMon="Món A",NhomMon="Món chính",DonGia=65000,TrangThai="Còn bán"};
        var second=new MonAn {TenMon="Món B",NhomMon="Món chính",DonGia=85000,TrangThai="Còn bán"};
        var unavailable=new MonAn {TenMon="Món hết",NhomMon="Món chính",DonGia=90000,TrangThai="Tạm hết"};
        db.AddRange(account,table,available,second,unavailable);await db.SaveChangesAsync();
        var visit=new LuotPhucVu {MaBan=table.MaBan,NguoiMo=account.MaTaiKhoan,GioMo=DiningClock.VietnamNow};
        db.LuotPhucVus.Add(visit);await db.SaveChangesAsync();
        var controller=new GoiMonController(db) {ControllerContext=new ControllerContext {HttpContext=new DefaultHttpContext {
            User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,account.MaTaiKhoan.ToString())},"test"))}}};
        GoiMonBatchForm Form(params GoiMonForm[] items)=>new(){MaLuot=visit.MaLuot,MaYeuCau=Guid.NewGuid(),MonAn=items.ToList()};
        check(await controller.GuiMon(table.MaBan,Form()) is BadRequestObjectResult,"empty basket cannot create a kitchen ticket");
        check(await controller.GuiMon(table.MaBan,Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=0})) is BadRequestObjectResult,"invalid quantity is rejected server-side");
        var invalid=Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=2},new GoiMonForm(){MaMon=unavailable.MaMon,SoLuong=1});
        check(await controller.GuiMon(table.MaBan,invalid) is BadRequestObjectResult
            && !await db.PhieuGoiMons.AnyAsync() && !await db.ChiTietGoiMons.AnyAsync(),"one unavailable dish rejects the entire basket atomically");
        var batch=Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=2,GhiChu="  Ít cay  "},new GoiMonForm(){MaMon=second.MaMon,SoLuong=1});
        check(await controller.GuiMon(table.MaBan,batch) is JsonResult,"valid basket is accepted");
        var ticket=await db.PhieuGoiMons.Include(x=>x.ChiTietGoiMons).SingleAsync();
        check(ticket.ChiTietGoiMons.Count==2 && await db.LichSuMons.CountAsync()==2,"two dishes create one ticket, two lines and two initial histories");
        check(ticket.ChiTietGoiMons.Single(x=>x.MaMon==available.MaMon).DonGiaLucGoi==65000
            && ticket.ChiTietGoiMons.Single(x=>x.MaMon==available.MaMon).GhiChu=="Ít cay","server sets menu price and trims kitchen notes");
        check(await controller.GuiMon(table.MaBan,batch) is JsonResult && await db.PhieuGoiMons.CountAsync()==1
            && await db.LichSuMons.CountAsync()==2,"retrying the same batch does not duplicate ticket or histories");
        batch.MonAn[0].SoLuong=3;
        check(await controller.GuiMon(table.MaBan,batch) is ConflictObjectResult && await db.PhieuGoiMons.CountAsync()==1,
            "reusing a submitted request ID with changed contents is rejected");
        var duplicate=Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=50},new GoiMonForm(){MaMon=available.MaMon,SoLuong=50});
        check(await controller.GuiMon(table.MaBan,duplicate) is BadRequestObjectResult,"combined quantity above 99 is rejected");
        duplicate=Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=2},new GoiMonForm(){MaMon=available.MaMon,SoLuong=3});
        await controller.GuiMon(table.MaBan,duplicate);
        check((await db.PhieuGoiMons.Include(x=>x.ChiTietGoiMons).SingleAsync(x=>x.MaYeuCauGui==duplicate.MaYeuCau))
            .ChiTietGoiMons.Single().SoLuong==5,"identical dishes and notes merge into one quantity");
        visit.GioDong=DiningClock.VietnamNow;await db.SaveChangesAsync();
        check(await controller.GuiMon(table.MaBan,Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=1})) is ConflictObjectResult,
            "closed visit rejects a new basket");
        batch.MonAn[0].SoLuong=2;
        check(await controller.GuiMon(table.MaBan,batch) is JsonResult && await db.PhieuGoiMons.CountAsync()==2,
            "retry after visit closes still returns the original successful order");
        var nextVisit=new LuotPhucVu {MaBan=table.MaBan,NguoiMo=account.MaTaiKhoan,GioMo=DiningClock.VietnamNow};
        db.LuotPhucVus.Add(nextVisit);await db.SaveChangesAsync();
        check(await controller.GuiMon(table.MaBan,Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=1})) is ConflictObjectResult,
            "old browser basket cannot be attached to a later guest at the same table");
        account.TrangThai="Khóa";await db.SaveChangesAsync();
        var locked=Form(new GoiMonForm(){MaMon=available.MaMon,SoLuong=1}); locked.MaLuot=nextVisit.MaLuot;
        check(await controller.GuiMon(table.MaBan,locked) is ForbidResult,"locked employee cannot submit a basket using an old session");
    }
}
