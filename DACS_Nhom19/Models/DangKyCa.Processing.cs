using System.ComponentModel.DataAnnotations;

namespace DACS_Nhom19.Models;

public partial class DangKyCa
{
    [StringLength(255)]
    public string? KetQuaXuLy { get; set; }

    public bool TuDongDuyet { get; set; }
}