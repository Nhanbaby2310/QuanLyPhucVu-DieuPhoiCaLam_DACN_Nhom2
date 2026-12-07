using System.ComponentModel.DataAnnotations;

namespace DACS_Nhom19.ViewModels;

public class GoiMonForm
{
    [Range(1, int.MaxValue)] public int MaMon { get; set; }
    [Range(1, 99)] public int SoLuong { get; set; } = 1;
    [StringLength(255)] public string? GhiChu { get; set; }
}

public class GoiMonBatchForm
{
    [Range(1, int.MaxValue)] public int MaLuot { get; set; }
    public Guid MaYeuCau { get; set; }
    [MinLength(1), MaxLength(50)]
    public List<GoiMonForm> MonAn { get; set; } = new();
}
