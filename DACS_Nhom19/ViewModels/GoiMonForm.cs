using System.ComponentModel.DataAnnotations;

namespace DACS_Nhom19.ViewModels;

public class GoiMonForm
{
    [Range(1, int.MaxValue)] public int MaMon { get; set; }
    [Range(1, 99)] public int SoLuong { get; set; } = 1;
    [StringLength(255)] public string? GhiChu { get; set; }
}
