using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using DACS_Nhom19.Services.Scheduling;

namespace DACS_Nhom19.Controllers
{
    [Authorize(Roles = "Admin,Quản lý,Nhân viên")]
    public class DangKyCaController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ShiftSchedulingService _scheduling;

        public DangKyCaController(
            ApplicationDbContext context,
            ShiftSchedulingService scheduling)
        {
            _context = context;
            _scheduling = scheduling;
        }

        // =====================================
        // DANH SÁCH
        // =====================================
        public async Task<IActionResult> Index(string keyword, string ngayLam, string trangThai)
        {
            var query = _context.DangKyCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .Include(x => x.NguoiDuyetNavigation)
                .AsQueryable();

            // Nhân viên chỉ xem của mình
            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();
                if (currentNhanVienId == null) return Forbid();

                query = query.Where(x => x.MaNhanVien == currentNhanVienId.Value);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.MaNhanVienNavigation.HoTen.Contains(keyword) ||
                    x.MaNhanVienNavigation.MaNhanVienCode.Contains(keyword) ||
                    x.MaCaNavigation.TenCa.Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(ngayLam) && DateOnly.TryParse(ngayLam, out var dateValue))
            {
                query = query.Where(x => x.NgayLam == dateValue);
            }

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(x => x.TrangThai == trangThai);
            }

            ViewBag.Keyword = keyword;
            ViewBag.NgayLam = ngayLam;
            ViewBag.TrangThai = trangThai;

            var data = await query
                .OrderByDescending(x => x.NgayDangKy)
                .ToListAsync();

            return View(data);
        }

        // =====================================
        // CHI TIẾT
        // =====================================
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var dangKyCa = await _context.DangKyCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .Include(x => x.NguoiDuyetNavigation)
                .FirstOrDefaultAsync(x => x.MaDangKy == id);

            if (dangKyCa == null) return NotFound();

            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();
                if (currentNhanVienId == null || dangKyCa.MaNhanVien != currentNhanVienId.Value)
                    return Forbid();
            }

            return View(dangKyCa);
        }

        // =====================================
        // CREATE (GET)
        // =====================================
        public async Task<IActionResult> Create()
        {
            await LoadDropdowns();

            var vm = new DangKyCaFormViewModel
            {
                NgayLam = DateOnly.FromDateTime(DateTime.Today)
            };

            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();
                if (currentNhanVienId == null) return Forbid();

                vm.MaNhanVien = currentNhanVienId.Value;

                var nv = await _context.NhanViens.FirstOrDefaultAsync(x => x.MaNhanVien == currentNhanVienId.Value);
                ViewBag.CurrentNhanVienText = nv != null ? $"{nv.MaNhanVienCode} - {nv.HoTen}" : "";
                ViewBag.CurrentNhanVienId = currentNhanVienId.Value;
            }

            return View(vm);
        }

        // =====================================
        // CREATE (POST)
        // =====================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            DangKyCaFormViewModel model)
        {
            if (IsNhanVien())
            {
                var employeeId = await GetCurrentNhanVienIdAsync();

                if (employeeId == null)
                    return Forbid();

                // Luôn lấy mã nhân viên từ tài khoản đang đăng nhập.
                model.MaNhanVien = employeeId.Value;

                // Bỏ giá trị mà trình duyệt đã gửi cho trường này.
                ModelState.Remove(nameof(model.MaNhanVien));
            }

            if (!ModelState.IsValid)
            {
                await PrepareCreateEditView(model);
                return View(model);
            }

            var result = await _scheduling.RegisterAsync(
                model.MaNhanVien,
                model.MaCa,
                model.NgayLam,
                model.GhiChu);

            if (result.Decision == ShiftDecision.Rejected)
            {
                ModelState.AddModelError("", result.Message);

                await PrepareCreateEditView(model);
                return View(model);
            }

            TempData["Success"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        // =====================================
        // EDIT (GET)
        // =====================================
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var dangKyCa = await _context.DangKyCas.FindAsync(id);

            if (dangKyCa == null)
                return NotFound();

            // Nhân viên chỉ được truy cập đăng ký của chính mình.
            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();

                if (currentNhanVienId == null ||
                    dangKyCa.MaNhanVien != currentNhanVienId.Value)
                {
                    return Forbid();
                }
            }

            // Áp dụng cho cả nhân viên và quản lý.
            if (dangKyCa.TrangThai != "Chờ duyệt")
            {
                TempData["Error"] =
                    "Chỉ được sửa đăng ký đang chờ. " +
                    "Đăng ký đã duyệt phải được xử lý tại mục Phân công ca.";

                return RedirectToAction(nameof(Index));
            }

            var model = new DangKyCaFormViewModel
            {
                MaNhanVien = dangKyCa.MaNhanVien,
                MaCa = dangKyCa.MaCa,
                NgayLam = dangKyCa.NgayLam,
                GhiChu = dangKyCa.GhiChu
            };

            await PrepareCreateEditView(model);

            ViewBag.MaDangKy = dangKyCa.MaDangKy;

            return View(model);
        }

        // =====================================
        // EDIT (POST)
        // =====================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
             int id,
             DangKyCaFormViewModel model)
        {
            var dangKyCa = await _context.DangKyCas.FindAsync(id);

            if (dangKyCa == null)
                return NotFound();

            // Xác minh quyền trước khi sửa dữ liệu.
            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();

                if (currentNhanVienId == null ||
                    dangKyCa.MaNhanVien != currentNhanVienId.Value)
                {
                    return Forbid();
                }

                // Không tin mã nhân viên do trình duyệt gửi lên.
                model.MaNhanVien = currentNhanVienId.Value;

                ModelState.Remove(nameof(model.MaNhanVien));
            }

            // Quản lý cũng không được sửa đăng ký đã được xử lý.
            if (dangKyCa.TrangThai != "Chờ duyệt")
            {
                TempData["Error"] =
                    "Chỉ được sửa đăng ký đang chờ. " +
                    "Đăng ký đã duyệt phải được xử lý tại mục Phân công ca.";

                return RedirectToAction(nameof(Index));
            }

            if (model.GhiChu?.Length > 255)
            {
                ModelState.AddModelError(
                    nameof(model.GhiChu),
                    "Ghi chú không được vượt quá 255 ký tự.");
            }

            if (!ModelState.IsValid)
            {
                await PrepareCreateEditView(model);

                ViewBag.MaDangKy = id;

                return View(model);
            }

            // Kiểm tra bằng cùng thuật toán đang dùng khi đăng ký mới.
            // Bỏ qua chính bản ghi đang sửa khi kiểm tra trùng đăng ký.
            var check = await _scheduling.CheckAsync(
                model.MaNhanVien,
                model.MaCa,
                model.NgayLam,
                ignoreRegistrationId: id);

            if (check.Decision == ShiftDecision.Rejected)
            {
                ModelState.AddModelError("", check.Message);

                await PrepareCreateEditView(model);

                ViewBag.MaDangKy = id;

                return View(model);
            }

            // Nếu đổi nhân viên, ca hoặc ngày thì tính lại thời điểm
            // vào hàng chờ, tránh giữ ưu tiên của yêu cầu cũ.
            bool changedTarget =
                dangKyCa.MaNhanVien != model.MaNhanVien ||
                dangKyCa.MaCa != model.MaCa ||
                dangKyCa.NgayLam != model.NgayLam;

            if (changedTarget)
            {
                dangKyCa.NgayDangKy =
                    ShiftSchedulingService.VietnamNow;
            }

            dangKyCa.MaNhanVien = model.MaNhanVien;
            dangKyCa.MaCa = model.MaCa;
            dangKyCa.NgayLam = model.NgayLam;

            dangKyCa.GhiChu = string.IsNullOrWhiteSpace(model.GhiChu)
                ? null
                : model.GhiChu.Trim();

            dangKyCa.KetQuaXuLy = check.Message;

            dangKyCa.TuDongDuyet = false;
            dangKyCa.NgayDuyet = null;
            dangKyCa.NguoiDuyet = null;

            await _context.SaveChangesAsync();

            // SchedulingWriteFilter sẽ xét lại danh sách chờ
            // trước khi hoàn tất transaction của yêu cầu này.
            TempData["Success"] =
                "Đã cập nhật đăng ký. Hệ thống sẽ xét lại điều kiện duyệt.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================
        // DELETE (GET)
        // =====================================
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var dangKyCa = await _context.DangKyCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .FirstOrDefaultAsync(x => x.MaDangKy == id);

            if (dangKyCa == null)
                return NotFound();

            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();

                if (currentNhanVienId == null ||
                    dangKyCa.MaNhanVien != currentNhanVienId.Value)
                {
                    return Forbid();
                }
            }

            // Áp dụng cho mọi vai trò được truy cập controller.
            if (dangKyCa.TrangThai != "Chờ duyệt")
            {
                TempData["Error"] =
                    "Chỉ được xóa đăng ký đang chờ. " +
                    "Đăng ký đã duyệt phải được xử lý tại mục Phân công ca.";

                return RedirectToAction(nameof(Index));
            }

            return View(dangKyCa);
        }

        // =====================================
        // DELETE (POST)
        // =====================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var dangKyCa = await _context.DangKyCas.FindAsync(id);

            if (dangKyCa == null)
                return NotFound();

            if (IsNhanVien())
            {
                var currentNhanVienId = await GetCurrentNhanVienIdAsync();

                if (currentNhanVienId == null ||
                    dangKyCa.MaNhanVien != currentNhanVienId.Value)
                {
                    return Forbid();
                }
            }

            // Kiểm tra lại tại POST, không chỉ kiểm tra ở trang GET.
            if (dangKyCa.TrangThai != "Chờ duyệt")
            {
                TempData["Error"] =
                    "Chỉ được xóa đăng ký đang chờ. " +
                    "Đăng ký đã duyệt phải được xử lý tại mục Phân công ca.";

                return RedirectToAction(nameof(Index));
            }

            _context.DangKyCas.Remove(dangKyCa);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xóa đăng ký đang chờ.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================
        // DUYỆT (POST) — tạo luôn bản ghi PhanCongCa
        // =====================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Quản lý")]
        public async Task<IActionResult> Duyet(int id)
        {
            var registration = await _context.DangKyCas
                .FirstOrDefaultAsync(x => x.MaDangKy == id);

            if (registration == null)
                return NotFound();

            // Xét cả hàng chờ theo thứ tự, không nhảy người phía trước.
            await _scheduling.ProcessWaitingAsync();

            if (registration.TrangThai == "Đã duyệt")
            {
                TempData["Success"] =
                    registration.KetQuaXuLy ?? "Đăng ký đã được duyệt.";
            }
            else
            {
                TempData["Error"] =
                    registration.KetQuaXuLy
                    ?? "Đăng ký chưa đủ điều kiện được duyệt.";
            }

            return RedirectToAction(nameof(Index));
        }


        // =====================================
        // Xet Lai danh sach cho` (POST)
        // =====================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Quản lý")]
        public async Task<IActionResult> XetLaiDanhSachCho()
        {
            await _scheduling.SynchronizeAndProcessAsync();

            TempData["Success"] =
                "Đã kiểm tra lại danh sách chờ theo thứ tự đăng ký.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================
        // TỪ CHỐI (POST)
        // =====================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Quản lý")]
        public async Task<IActionResult> TuChoi(
    int id,
    string? lyDo)
        {
            var dangKyCa = await _context.DangKyCas.FindAsync(id);

            if (dangKyCa == null)
                return NotFound();

            if (dangKyCa.TrangThai != "Chờ duyệt")
            {
                TempData["Error"] =
                    "Chỉ được từ chối đăng ký đang chờ.";

                return RedirectToAction(nameof(Index));
            }

            if (lyDo?.Length > 200)
            {
                TempData["Error"] =
                    "Lý do từ chối không được vượt quá 200 ký tự.";

                return RedirectToAction(nameof(Index));
            }

            dangKyCa.TrangThai = "Từ chối";

            dangKyCa.NgayDuyet =
                ShiftSchedulingService.VietnamNow;

            dangKyCa.NguoiDuyet = GetCurrentTaiKhoanId();

            dangKyCa.TuDongDuyet = false;

            dangKyCa.KetQuaXuLy = string.IsNullOrWhiteSpace(lyDo)
                ? "Quản lý từ chối đăng ký."
                : $"Quản lý từ chối: {lyDo.Trim()}";

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã từ chối đăng ký ca.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================
        // HELPERS
        // =====================================
        private async Task PrepareCreateEditView(DangKyCaFormViewModel model)
        {
            await LoadDropdowns(model.MaNhanVien, model.MaCa);

            if (IsNhanVien())
            {
                var nv = await _context.NhanViens.FirstOrDefaultAsync(x => x.MaNhanVien == model.MaNhanVien);
                ViewBag.CurrentNhanVienText = nv != null ? $"{nv.MaNhanVienCode} - {nv.HoTen}" : "";
                ViewBag.CurrentNhanVienId = model.MaNhanVien;
            }
        }

        private async Task LoadDropdowns(int? selectedNhanVien = null, int? selectedCa = null)
        {
            var nhanViens = await _context.NhanViens
                .Where(x => x.TrangThai != "Nghỉ việc")
                .OrderBy(x => x.HoTen)
                .ToListAsync();

            var nhanVienData = nhanViens.Select(x => new
            {
                x.MaNhanVien,
                HienThi = x.MaNhanVienCode + " - " + x.HoTen
            }).ToList();

            ViewBag.MaNhanVien = new SelectList(nhanVienData, "MaNhanVien", "HienThi", selectedNhanVien);

            var caLams = await _context.CaLams
                .Where(x => x.TrangThai == "Hoạt động")
                .OrderBy(x => x.GioBatDau)
                .ToListAsync();

            var caLamData = caLams.Select(x => new
            {
                x.MaCa,
                HienThi = x.MaCaCode + " - " + x.TenCa
            }).ToList();

            ViewBag.MaCa = new SelectList(caLamData, "MaCa", "HienThi", selectedCa);
        }

        private async Task<string?> CheckDangKyCaBiTrungGio(int maNhanVien, int maCa, DateOnly ngayLam, int? currentId = null)
        {
            var caMoi = await _context.CaLams.FirstOrDefaultAsync(x => x.MaCa == maCa);
            if (caMoi == null) return "Ca làm không hợp lệ.";

            // 1. Kiểm tra trùng đăng ký cùng ca, cùng ngày
            var dangKyTrungCa = await _context.DangKyCas
                .Include(x => x.MaCaNavigation)
                .FirstOrDefaultAsync(x =>
                    x.MaNhanVien == maNhanVien &&
                    x.NgayLam == ngayLam &&
                    x.MaCa == maCa &&
                    x.MaDangKy != currentId &&
                    x.TrangThai != "Từ chối");

            if (dangKyTrungCa != null)
            {
                return $"Bạn đã đăng ký ca '{dangKyTrungCa.MaCaNavigation.TenCa}' trong ngày này.";
            }

            // 2. Kiểm tra đã được phân công đúng ca này trong ngày chưa
            var phanCongTrungCa = await _context.PhanCongCas
                .Include(x => x.MaCaNavigation)
                .FirstOrDefaultAsync(x =>
                    x.MaNhanVien == maNhanVien &&
                    x.NgayLam == ngayLam &&
                    x.MaCa == maCa &&
                    x.TrangThai != "Đã hủy");

            if (phanCongTrungCa != null)
            {
                return $"Nhân viên đã được phân công ca '{phanCongTrungCa.MaCaNavigation.TenCa}' trong ngày này.";
            }

            // 3. Kiểm tra chồng giờ với đăng ký ca khác
            var dangKyKhac = await _context.DangKyCas
                .Include(x => x.MaCaNavigation)
                .Where(x =>
                    x.MaNhanVien == maNhanVien &&
                    x.NgayLam == ngayLam &&
                    x.MaDangKy != currentId &&
                    x.MaCa != maCa &&
                    x.TrangThai != "Từ chối")
                .ToListAsync();

            foreach (var item in dangKyKhac)
            {
                var caCu = item.MaCaNavigation;
                bool biChongGio = caMoi.GioBatDau < caCu.GioKetThuc && caCu.GioBatDau < caMoi.GioKetThuc;
                if (biChongGio)
                    return $"Ca đăng ký bị chồng giờ với ca đăng ký '{caCu.TenCa}' trong cùng ngày.";
            }

            // 4. Kiểm tra chồng giờ với phân công ca khác
            var phanCongKhac = await _context.PhanCongCas
                .Include(x => x.MaCaNavigation)
                .Where(x =>
                    x.MaNhanVien == maNhanVien &&
                    x.NgayLam == ngayLam &&
                    x.MaCa != maCa &&
                    x.TrangThai != "Đã hủy")
                .ToListAsync();

            foreach (var item in phanCongKhac)
            {
                var caCu = item.MaCaNavigation;
                bool biChongGio = caMoi.GioBatDau < caCu.GioKetThuc && caCu.GioBatDau < caMoi.GioKetThuc;
                if (biChongGio)
                    return $"Ca đăng ký bị chồng giờ với phân công '{caCu.TenCa}' đã có trong ngày.";
            }

            return null;
        }

        private int? GetCurrentTaiKhoanId()
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(claim)) return null;
            if (int.TryParse(claim, out var id)) return id;
            return null;
        }

        private async Task<int?> GetCurrentNhanVienIdAsync()
        {
            var maTaiKhoan = GetCurrentTaiKhoanId();
            if (maTaiKhoan == null) return null;

            return await _context.NhanViens
                .Where(x => x.MaTaiKhoan == maTaiKhoan)
                .Select(x => (int?)x.MaNhanVien)
                .FirstOrDefaultAsync();
        }

        private bool IsNhanVien() => User.IsInRole("Nhân viên");
    }
}
