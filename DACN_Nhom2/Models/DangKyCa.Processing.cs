using System.ComponentModel.DataAnnotations;

namespace DACN_Nhom2.Models;

public partial class DangKyCa
{
    [StringLength(255)]
    public string? KetQuaXuLy { get; set; }

    public bool TuDongDuyet { get; set; }
}