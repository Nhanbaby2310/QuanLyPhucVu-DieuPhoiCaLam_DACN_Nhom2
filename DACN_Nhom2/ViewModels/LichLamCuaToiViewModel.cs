using DACN_Nhom2.Models;

namespace DACN_Nhom2.ViewModels;

public class LichLamCuaToiViewModel
{
    public string HoTen { get; set; } = "";
    public string MaNhanVienCode { get; set; } = "";
    public DateOnly TuNgay { get; set; }
    public List<PhanCongCa> CaSapToi { get; set; } = new();
    public List<DangKyCa> DangKySapToi { get; set; } = new();
}
