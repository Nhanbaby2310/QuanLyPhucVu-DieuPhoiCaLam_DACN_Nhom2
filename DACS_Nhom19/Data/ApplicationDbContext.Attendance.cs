using DACS_Nhom19.Models;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Data;

public partial class ApplicationDbContext
{
    public DbSet<MaQrChamCong> MaQrChamCongs => Set<MaQrChamCong>();

    public DbSet<ChamCongCa> ChamCongCas => Set<ChamCongCa>();
    public DbSet<DieuChinhChuyenCan> DieuChinhChuyenCans => Set<DieuChinhChuyenCan>();

    public DbSet<NhatKyChamCong> NhatKyChamCongs =>
        Set<NhatKyChamCong>();

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MaQrChamCong>(entity =>
        {
            entity.ToTable("MaQrChamCong");
            entity.HasKey(x => x.Nonce);
            entity.Property(x => x.Nonce).HasMaxLength(32).IsUnicode(false);
            entity.Property(x => x.Loai).HasMaxLength(10);
            entity.HasIndex(x => x.HetHanUtc);
            entity.HasOne<TaiKhoan>().WithMany().HasForeignKey(x => x.TaoBoi)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TaiKhoan>().WithMany().HasForeignKey(x => x.MaTaiKhoanSuDung)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PhanCongCa>().WithMany().HasForeignKey(x => x.MaPhanCong)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ChamCongCa>(entity =>
        {
            entity.ToTable("ChamCongCa");

            entity.HasKey(x => x.MaPhanCong);

            entity.Property(x => x.MaPhanCong)
                .ValueGeneratedNever();

            entity.Property(x => x.KetQua)
                .HasMaxLength(60);

            entity.HasOne(x => x.PhanCong)
                .WithOne(x => x.ChamCong)
                .HasForeignKey<ChamCongCa>(x => x.MaPhanCong)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.NguoiDieuChinhChuyenCanNavigation)
                .WithMany().HasForeignKey(x => x.NguoiDieuChinhChuyenCan)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DieuChinhChuyenCan>(entity =>
        {
            entity.ToTable("DieuChinhChuyenCan");
            entity.HasKey(x => x.MaDieuChinh);
            entity.Property(x => x.LyDo).HasMaxLength(255);
            entity.HasIndex(x => new { x.MaPhanCong, x.ThoiDiem, x.MaDieuChinh });
            entity.HasOne(x => x.ChamCong).WithMany(x => x.DieuChinhChuyenCans)
                .HasForeignKey(x => x.MaPhanCong).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.NguoiThucHien).WithMany()
                .HasForeignKey(x => x.MaTaiKhoan).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<NhatKyChamCong>(entity =>
        {
            entity.ToTable("NhatKyChamCong");

            entity.HasKey(x => x.MaNhatKy);

            entity.Property(x => x.Loai)
                .HasMaxLength(10);

            // Một phân công chỉ có một sự kiện Vào và một sự kiện Ra.
            entity.HasIndex(x => new
            {
                x.MaPhanCong,
                x.Loai
            }).IsUnique();

            entity.HasOne(x => x.ChamCong)
                .WithMany()
                .HasForeignKey(x => x.MaPhanCong)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<TaiKhoan>()
                .WithMany()
                .HasForeignKey(x => x.MaTaiKhoan)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
