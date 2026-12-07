using System.ComponentModel.DataAnnotations;

namespace DACS_Nhom19.Models;

public static class DiningClock
{
    public static DateTime VietnamNow => DateTime.UtcNow.AddHours(7);
}

public class BanAn
{
    public int MaBan { get; set; }
    [Required, StringLength(30)] public string TenBan { get; set; } = "";
    [Required, StringLength(50)] public string KhuVuc { get; set; } = "";
    [Range(1, 50)] public int SoCho { get; set; } = 4;
    public bool NgungSuDung { get; set; }
    public ICollection<LuotPhucVu> LuotPhucVus { get; set; } = new List<LuotPhucVu>();

    // Chỉ dùng khi đã nạp lượt phục vụ mới nhất của bàn.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string TrangThai
    {
        get
        {
            if (NgungSuDung) return "Ngưng sử dụng";
            var latest = LuotPhucVus.OrderByDescending(x => x.GioMo)
                .ThenByDescending(x => x.MaLuot).FirstOrDefault();
            if (latest == null) return "Trống";
            if (latest.GioDong == null) return "Đang phục vụ";
            return latest.GioDonXong == null ? "Cần dọn" : "Trống";
        }
    }
}

public class MonAn
{
    public int MaMon { get; set; }
    [Required, StringLength(100)] public string TenMon { get; set; } = "";
    [Required, StringLength(50)] public string NhomMon { get; set; } = "";
    [Range(0, 100000000)] public decimal DonGia { get; set; }
    [Required, StringLength(20)] public string TrangThai { get; set; } = "Còn bán";
}

public class LuotPhucVu
{
    public int MaLuot { get; set; }
    public int MaBan { get; set; }
    public int NguoiMo { get; set; }
    public DateTime GioMo { get; set; }
    public DateTime? GioDong { get; set; }
    public DateTime? GioDonXong { get; set; }
    public BanAn BanAn { get; set; } = null!;
    public ICollection<PhieuGoiMon> PhieuGoiMons { get; set; } = new List<PhieuGoiMon>();
}

public class PhieuGoiMon
{
    public int MaPhieu { get; set; }
    public Guid? MaYeuCauGui { get; set; }
    public int MaLuot { get; set; }
    public int NguoiGui { get; set; }
    public DateTime GioGui { get; set; }
    public LuotPhucVu LuotPhucVu { get; set; } = null!;
    public ICollection<ChiTietGoiMon> ChiTietGoiMons { get; set; } = new List<ChiTietGoiMon>();
}

public class ChiTietGoiMon
{
    public int MaChiTiet { get; set; }
    public int MaPhieu { get; set; }
    public int MaMon { get; set; }
    public int SoLuong { get; set; }
    public decimal DonGiaLucGoi { get; set; }
    public string? GhiChu { get; set; }
    public string TrangThai { get; set; } = "Mới nhận";
    public string? LyDoTuChoi { get; set; }
    public DateTime CapNhatLuc { get; set; }
    public int? NguoiCapNhat { get; set; }
    public PhieuGoiMon PhieuGoiMon { get; set; } = null!;
    public MonAn MonAn { get; set; } = null!;
    public ICollection<LichSuMon> LichSuMons { get; set; } = new List<LichSuMon>();
}

public class LichSuMon
{
    public int MaLichSu { get; set; }
    public int MaChiTiet { get; set; }
    public string TrangThai { get; set; } = "";
    public string? GhiChu { get; set; }
    public DateTime ThoiDiem { get; set; }
    public int NguoiThucHien { get; set; }
    public ChiTietGoiMon ChiTietGoiMon { get; set; } = null!;
}
