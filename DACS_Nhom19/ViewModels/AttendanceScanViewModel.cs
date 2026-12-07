using DACS_Nhom19.Models;

namespace DACS_Nhom19.ViewModels;

public sealed class AttendanceScanViewModel
{
    public string Token { get; set; } = "";
    public string Loai { get; set; } = "";
    public string HoTenNhanVien { get; set; } = "";
    public string MaNhanVienCode { get; set; } = "";
    public int LateGraceMinutes { get; set; }
    public List<PhanCongCa> PhanCongs { get; set; } = new();
}
