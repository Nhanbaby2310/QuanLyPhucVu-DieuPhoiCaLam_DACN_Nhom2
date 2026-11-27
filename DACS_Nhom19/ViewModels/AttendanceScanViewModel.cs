using DACS_Nhom19.Models;

namespace DACS_Nhom19.ViewModels;

public sealed class AttendanceScanViewModel
{
    public string Token { get; set; } = "";
    public string Loai { get; set; } = "";
    public List<PhanCongCa> PhanCongs { get; set; } = new();
}