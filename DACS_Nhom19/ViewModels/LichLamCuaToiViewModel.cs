using DACS_Nhom19.Models;

namespace DACS_Nhom19.ViewModels;

public class LichLamCuaToiViewModel
{
    public string HoTen { get; set; } = "";
    public string MaNhanVienCode { get; set; } = "";
    public DateOnly TuNgay { get; set; }
    public List<PhanCongCa> CaSapToi { get; set; } = new();
    public List<DangKyCa> DangKySapToi { get; set; } = new();
}
