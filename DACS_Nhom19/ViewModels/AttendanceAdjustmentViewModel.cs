using System.ComponentModel.DataAnnotations;
using DACS_Nhom19.Models;

namespace DACS_Nhom19.ViewModels;

public sealed class AttendanceAdjustmentForm
{
    public bool MienViPhamChuyenCan { get; set; }
    [Required(ErrorMessage = "Cần nhập lý do điều chỉnh.")]
    [StringLength(255, ErrorMessage = "Lý do tối đa 255 ký tự.")]
    public string LyDo { get; set; } = "";
}

public sealed class AttendanceAdjustmentViewModel
{
    public ChamCongCa ChamCong { get; set; } = null!;
    public AttendanceAdjustmentForm Form { get; set; } = new();
}
