using System.ComponentModel.DataAnnotations;
using DACN_Nhom2.Models;

namespace DACN_Nhom2.ViewModels;

public sealed class AttendanceAdjustmentForm
{
    public bool MienViPhamChuyenCan { get; set; }
    [Required(ErrorMessage = "Cần nhập lý do điều chỉnh.")]
    [StringLength(255, ErrorMessage = "Lý do tối đa 255 ký tự.")]
    public string LyDo { get; set; } = "";
}

public sealed class AttendanceCreditForm
{
    [Required(ErrorMessage = "Cần nhập số phút công.")]
    [Range(0, 1440, ErrorMessage = "Số phút công không hợp lệ.")]
    public int? SoPhut { get; set; }
    [Required(ErrorMessage = "Cần nhập lý do điều chỉnh giờ công.")]
    [StringLength(200, ErrorMessage = "Lý do tối đa 200 ký tự.")]
    public string LyDo { get; set; } = "";
}

public sealed class AttendanceAdjustmentViewModel
{
    public ChamCongCa ChamCong { get; set; } = null!;
    public AttendanceAdjustmentForm Form { get; set; } = new();
}
