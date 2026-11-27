using System.ComponentModel.DataAnnotations;

namespace DACS_Nhom19.Models;

// Một kết quả chấm công cho một phân công.
public class ChamCongCa
{
    public int MaPhanCong { get; set; }

    // Giờ nghiệp vụ Việt Nam, do máy chủ ghi.
    public DateTime? GioVao { get; set; }
    public DateTime? GioRa { get; set; }

    public int GiayDuocGhiNhan { get; set; }

    public bool DaChot { get; set; }
    public bool DuCa { get; set; }

    [StringLength(60)]
    public string KetQua { get; set; } = "Chưa vào ca";

    public DateTime CapNhatLuc { get; set; }

    public PhanCongCa PhanCong { get; set; } = null!;
}

// Nhật ký gốc: không chỉnh sửa khi tính lại kết quả.
public class NhatKyChamCong
{
    public int MaNhatKy { get; set; }
    public int MaPhanCong { get; set; }
    public int MaTaiKhoan { get; set; }

    [StringLength(10)]
    public string Loai { get; set; } = "";

    public DateTime ThoiDiem { get; set; }

    public ChamCongCa ChamCong { get; set; } = null!;
}

// Bổ sung navigation cho model cũ.
public partial class PhanCongCa
{
    public ChamCongCa? ChamCong { get; set; }
}