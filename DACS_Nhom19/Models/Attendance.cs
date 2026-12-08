using System.ComponentModel.DataAnnotations;

using System.ComponentModel.DataAnnotations.Schema;

namespace DACS_Nhom19.Models;

// Một kết quả chấm công cho một phân công.
public class ChamCongCa
{
    public int MaPhanCong { get; set; }

    // Giờ nghiệp vụ Việt Nam, do máy chủ ghi.
    public DateTime? GioVao { get; set; }
    public DateTime? GioRa { get; set; }

    // Giờ công theo thời lượng lịch khi được tính 1 ca; không phải thời gian ở lại.
    public int GiayDuocGhiNhan { get; set; }

    public bool DaChot { get; set; }
    public bool DuCa { get; set; }

    public int? SoGiayDiTre { get; set; }
    public bool DiTre { get; set; }
    public bool MienViPhamChuyenCan { get; set; }

    [StringLength(255)]
    public string? LyDoDieuChinhChuyenCan { get; set; }
    public int? NguoiDieuChinhChuyenCan { get; set; }
    public DateTime? DieuChinhChuyenCanLuc { get; set; }

    [NotMapped]
    public bool ViPhamChuyenCan => DiTre && !MienViPhamChuyenCan;

    [NotMapped]
    public string TrangThaiChuyenCan => GioVao == null ? "Chưa có giờ vào"
        : !DiTre ? "Không vi phạm"
        : MienViPhamChuyenCan ? "Được miễn vi phạm" : "Vi phạm đi trễ";

    [StringLength(60)]
    public string KetQua { get; set; } = "Chưa vào ca";

    public DateTime CapNhatLuc { get; set; }

    public PhanCongCa PhanCong { get; set; } = null!;
    public TaiKhoan? NguoiDieuChinhChuyenCanNavigation { get; set; }
    public ICollection<DieuChinhChuyenCan> DieuChinhChuyenCans { get; set; } = new List<DieuChinhChuyenCan>();
}

public class DieuChinhChuyenCan
{
    public int MaDieuChinh { get; set; }
    public int MaPhanCong { get; set; }
    public int MaTaiKhoan { get; set; }
    public bool MienViPham { get; set; }
    [Required, StringLength(255)]
    public string LyDo { get; set; } = "";
    public DateTime ThoiDiem { get; set; }
    public ChamCongCa ChamCong { get; set; } = null!;
    public TaiKhoan NguoiThucHien { get; set; } = null!;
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

// QR được cấp tại quầy: dùng đúng một lần trên toàn hệ thống.
// Mốc UTC tách với giờ nghiệp vụ Việt Nam trong ChamCongCa.
public class MaQrChamCong
{
    [StringLength(32)]
    public string Nonce { get; set; } = "";
    [StringLength(10)]
    public string Loai { get; set; } = "";
    public DateTime TaoLucUtc { get; set; }
    public DateTime HetHanUtc { get; set; }
    public int TaoBoi { get; set; }
    public DateTime? HuyLucUtc { get; set; }
    public DateTime? DaDungLucUtc { get; set; }
    public int? MaTaiKhoanSuDung { get; set; }
    public int? MaPhanCong { get; set; }
}
