using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using DACS_Nhom19.Services.Scheduling;


namespace DACS_Nhom19.Controllers
{
    [Authorize(Roles = "Admin,Quản lý")]
    public class PhanCongCaController : Controller
    {

        private readonly ApplicationDbContext _context;
        private readonly ShiftSchedulingService _scheduling;

        public PhanCongCaController(
            ApplicationDbContext context,
            ShiftSchedulingService scheduling)
        {
            _context = context;
            _scheduling = scheduling;
        }

        // =========================================
        // 1. DANH SÁCH PHÂN CÔNG CA

        // =========================================
        public async Task<IActionResult> Index(string keyword, string ngayLam, int? maCa, string trangThai, bool tuanHienTai = false)
        {
            var query = _context.PhanCongCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .Include(x => x.ChamCong)
                .AsQueryable();


            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.MaNhanVienNavigation.HoTen.Contains(keyword) ||
                    x.MaNhanVienNavigation.MaNhanVienCode.Contains(keyword) ||
                    x.MaCaNavigation.TenCa.Contains(keyword) ||
                    x.MaCaNavigation.MaCaCode.Contains(keyword));
            }


            if (tuanHienTai)
            {
                var today = DateOnly.FromDateTime(DACS_Nhom19.Services.Attendance.AttendanceCalculator.VietnamNow);
                var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                var sunday = monday.AddDays(6);
                query = query.Where(x => x.NgayLam >= monday && x.NgayLam <= sunday);
                ngayLam = "";
                ViewBag.TuNgay = monday;
                ViewBag.DenNgay = sunday;
            }
            else if (!string.IsNullOrWhiteSpace(ngayLam) && DateOnly.TryParse(ngayLam, out var dateValue))
            {
                query = query.Where(x => x.NgayLam == dateValue);
            }


            if (maCa.HasValue)
            {
                query = query.Where(x => x.MaCa == maCa.Value);
            }


            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(x => x.TrangThai == trangThai);
            }

            ViewBag.Keyword = keyword;
            ViewBag.NgayLam = ngayLam;
            ViewBag.MaCa = maCa;
            ViewBag.TrangThai = trangThai;
            ViewBag.TuanHienTai = tuanHienTai;

            ViewBag.CaLamList = new SelectList(
                await _context.CaLams.OrderBy(x => x.GioBatDau).ToListAsync(),
                "MaCa",
                "TenCa",
                maCa
            );

            var data = await query
                .OrderByDescending(x => x.NgayLam)
                .ThenBy(x => x.MaCaNavigation.GioBatDau)
                .ThenBy(x => x.MaNhanVienNavigation.HoTen)
                .ToListAsync();

            return View(data);
        }

        // 2. CHI TIẾT
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var phanCong = await _context.PhanCongCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .Include(x => x.ChamCong)
                .Include(x => x.NguoiTaoNavigation)
                .FirstOrDefaultAsync(x => x.MaPhanCong == id);

            if (phanCong == null) return NotFound();

            return View(phanCong);
        }

        // 3. CREATE (GET)
        public async Task<IActionResult> Create()
        {
            await LoadDropdowns();
            return View(new PhanCongCa
            {
                NgayLam = DateOnly.FromDateTime(DACS_Nhom19.Services.Attendance.AttendanceCalculator.VietnamNow),
                TrangThai = "Đã phân công"
            });
        }

        // 4. CREATE (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("MaNhanVien,MaCa,NgayLam,TrangThai,GhiChu")] PhanCongCa phanCongCa)
        {

            ModelState.Remove(nameof(PhanCongCa.MaNhanVienNavigation));
            ModelState.Remove(nameof(PhanCongCa.MaCaNavigation));
            ModelState.Remove(nameof(PhanCongCa.NguoiTaoNavigation));

            await ValidatePhanCongCa(phanCongCa);

            if (ModelState.IsValid)
            {
                phanCongCa.NgayTao = DACS_Nhom19.Services.Attendance.AttendanceCalculator.VietnamNow;
                phanCongCa.NguoiTao = GetCurrentTaiKhoanId();

                try
                {
                    _context.Add(phanCongCa);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Thêm phân công ca thành công.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException ex)
                {
                    var message = ex.InnerException?.Message ?? ex.Message;

                    if (message.Contains("vượt quá số lượng nhân viên tối đa"))
                    {
                        ModelState.AddModelError("", "Ca làm đã vượt quá số lượng nhân viên tối đa cho phép.");
                    }
                    else
                    {
                        ModelState.AddModelError("", "Không thể lưu phân công ca. Vui lòng kiểm tra lại dữ liệu.");
                    }
                }
            }

            await LoadDropdowns(phanCongCa.MaNhanVien, phanCongCa.MaCa);
            return View(phanCongCa);
        }

        // 5. EDIT (GET)
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var phanCongCa = await _context.PhanCongCas.FindAsync(id);
            if (phanCongCa == null) return NotFound();

            if (await HasAttendanceAsync(phanCongCa.MaPhanCong))
            {
                TempData["Error"] = "Phân công đã có hồ sơ chấm công; không sửa, hủy hoặc xóa trực tiếp.";
                return RedirectToAction(nameof(Index));
            }

            await LoadDropdowns(phanCongCa.MaNhanVien, phanCongCa.MaCa);
            return View(phanCongCa);
        }

        // 6. EDIT (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("MaPhanCong,MaNhanVien,MaCa,NgayLam,TrangThai,GhiChu,NgayTao,NguoiTao")] PhanCongCa phanCongCa)
        {
            if (id != phanCongCa.MaPhanCong) return NotFound();

            ModelState.Remove(nameof(PhanCongCa.MaNhanVienNavigation));
            ModelState.Remove(nameof(PhanCongCa.MaCaNavigation));
            ModelState.Remove(nameof(PhanCongCa.NguoiTaoNavigation));

            await ValidatePhanCongCa(phanCongCa, phanCongCa.MaPhanCong);

            if (!ModelState.IsValid)
            {
                await LoadDropdowns(phanCongCa.MaNhanVien, phanCongCa.MaCa);
                return View(phanCongCa);
            }

            try
            {
                _context.Update(phanCongCa);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Cập nhật phân công ca thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!PhanCongCaExists(phanCongCa.MaPhanCong)) return NotFound();
                throw;
            }
        }

        // 7. DELETE (GET)
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var phanCong = await _context.PhanCongCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .Include(x => x.ChamCong)
                .FirstOrDefaultAsync(x => x.MaPhanCong == id);

            if (phanCong == null) return NotFound();

            if (await HasAttendanceAsync(phanCong.MaPhanCong))
            {
                TempData["Error"] = "Phân công đã có hồ sơ chấm công; không sửa, hủy hoặc xóa trực tiếp.";
                return RedirectToAction(nameof(Index));
            }

            return View(phanCong);
        }

        // 8. DELETE (POST)
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var phanCong = await _context.PhanCongCas.FindAsync(id);

            if (phanCong == null)
            {
                TempData["Error"] =
                    "Phân công không tồn tại.";

                return RedirectToAction(nameof(Index));
            }

            if (await HasAttendanceAsync(id))
            {
                TempData["Error"] = "Phân công đã có hồ sơ chấm công; không xóa trực tiếp.";
                return RedirectToAction(nameof(Index));
            }

            if (phanCong.TrangThai == "Hoàn thành")
            {
                TempData["Error"] =
                    "Không xóa phân công đã hoàn thành vì dữ liệu này dùng cho thống kê.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.PhanCongCas.Remove(phanCong);

                await _context.SaveChangesAsync();

                TempData["Success"] =
                    "Đã xóa phân công ca.";
            }
            catch (DbUpdateException)
            {
                // Báo lỗi ModelState để SchedulingWriteFilter
                // không commit transaction và không tiếp tục xét hàng chờ.
                ModelState.AddModelError(
                    "",
                    "Không thể xóa phân công này.");

                TempData["Error"] =
                    "Không thể xóa phân công này do ràng buộc dữ liệu.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =========================================
        // 9. ĐÁNH DẤU HOÀN THÀNH (POST)
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult HoanThanh(int id)
        {
            TempData["Error"] = "Ca được chốt từ dữ liệu vào–ra. Hãy kiểm tra tại mục Chấm công.";
            return RedirectToAction("Index", "ChamCong");
        }

        // =========================================
        // 10. HỦY PHÂN CÔNG (POST)
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Huy(int id)
        {
            var phanCong = await _context.PhanCongCas.FindAsync(id);
            if (phanCong == null) return NotFound();

            if (await HasAttendanceAsync(phanCong.MaPhanCong))
            {
                TempData["Error"] = "Phân công đã có hồ sơ chấm công; không sửa, hủy hoặc xóa trực tiếp.";
                return RedirectToAction(nameof(Index));
            }

            if (phanCong.TrangThai != "Hoàn thành" && phanCong.TrangThai != "Đã hủy")
            {
                phanCong.TrangThai = "Đã hủy";
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã hủy phân công.";
            }
            return RedirectToAction(nameof(Index));
        }

        // 11. CALENDAR VIEW (trang lịch tuần/tháng)
        public IActionResult Calendar()
        {
            ViewBag.HomNay = DateOnly.FromDateTime(DACS_Nhom19.Services.Attendance.AttendanceCalculator.VietnamNow)
                .ToString("yyyy-MM-dd");
            return View();
        }

        // API JSON cho FullCalendar
        [HttpGet]
        public async Task<IActionResult> Events(DateTime start, DateTime end)
        {
            var startDate = DateOnly.FromDateTime(start);
            var endDate = DateOnly.FromDateTime(end);

            var items = await _context.PhanCongCas
                .Include(x => x.MaNhanVienNavigation)
                .Include(x => x.MaCaNavigation)
                .Include(x => x.ChamCong)
                .Where(x => x.NgayLam >= startDate && x.NgayLam <= endDate)
                .ToListAsync();

            var events = items.Select(p =>
            {
                var ngay = p.NgayLam;
                var s = new DateTime(ngay.Year, ngay.Month, ngay.Day,
                    p.MaCaNavigation.GioBatDau.Hour, p.MaCaNavigation.GioBatDau.Minute, 0);

                var gioKT = p.MaCaNavigation.GioKetThuc;
                // Nếu giờ kết thúc <= giờ bắt đầu (ca qua ngày), cộng thêm 1 ngày
                DateTime e;
                if (gioKT <= p.MaCaNavigation.GioBatDau)
                {
                    var next = ngay.AddDays(1);
                    e = new DateTime(next.Year, next.Month, next.Day, gioKT.Hour, gioKT.Minute, 0);
                }
                else
                {
                    e = new DateTime(ngay.Year, ngay.Month, ngay.Day, gioKT.Hour, gioKT.Minute, 0);
                }

                var color = p.TrangThai switch
                {
                    "Hoàn thành" => "#198754",
                    "Đã hủy" => "#6c757d",
                    "Đổi ca" => "#0dcaf0",
                    "Nghỉ" => "#ffc107",
                    _ => "#c1272d" // mặc định (Đã phân công) - màu đỏ burgundy
                };

                return new
                {
                    id = p.MaPhanCong,
                    title = $"{p.MaCaNavigation.TenCa} • {p.MaNhanVienNavigation.HoTen}",
                    start = s.ToString("yyyy-MM-ddTHH:mm:ss"),
                    end = e.ToString("yyyy-MM-ddTHH:mm:ss"),
                    backgroundColor = color,
                    borderColor = color,
                    url = Url.Action("Details", "PhanCongCa", new { id = p.MaPhanCong })
                };
            });

            return Json(events);
        }

        private Task<bool> HasAttendanceAsync(int id) =>
            _context.ChamCongCas.AnyAsync(x => x.MaPhanCong == id);

        private bool PhanCongCaExists(int id) => _context.PhanCongCas.Any(x => x.MaPhanCong == id);

        private int? GetCurrentTaiKhoanId()
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(claim)) return null;
            if (int.TryParse(claim, out var id)) return id;
            return null;
        }


        // VALIDATE: chống trùng + chồng giờ
        // VALIDATE: kiểm tra điều kiện phân công ca
        private async Task ValidatePhanCongCa(
            PhanCongCa phanCongCa,
            int? currentId = null)
        {
            if (phanCongCa.TrangThai == "Hoàn thành")
            {
                ModelState.AddModelError(nameof(phanCongCa.TrangThai),
                    "Trạng thái hoàn thành được hệ thống xác định từ chấm công.");
                return;
            }

            if (currentId.HasValue && await HasAttendanceAsync(currentId.Value))
            {
                ModelState.AddModelError("",
                    "Phân công đã có hồ sơ chấm công, không được đổi lịch trực tiếp.");
                return;
            }

            // 1. Kiểm tra trạng thái hợp lệ.
            var allowedStatuses = new[]
            {
                "Đã phân công",
                "Đổi ca",
                "Nghỉ",
                "Đã hủy",
                "Hoàn thành"
            };

            if (!allowedStatuses.Contains(phanCongCa.TrangThai))
            {
                ModelState.AddModelError(
                    nameof(phanCongCa.TrangThai),
                    "Trạng thái phân công không hợp lệ.");

                return;
            }

            // 2. Kiểm tra độ dài ghi chú.
            if (phanCongCa.GhiChu?.Length > 255)
            {
                ModelState.AddModelError(
                    nameof(phanCongCa.GhiChu),
                    "Ghi chú không được vượt quá 255 ký tự.");

                return;
            }

            bool changedTarget = true;

            // 3. Kiểm tra khi sửa phân công đã tồn tại.
            if (currentId.HasValue)
            {
                var original = await _context.PhanCongCas
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.MaPhanCong == currentId.Value);

                if (original == null)
                {
                    ModelState.AddModelError(
                        "",
                        "Phân công không còn tồn tại.");

                    return;
                }

                // Không sửa lại phân công đã kết thúc
                // hoặc đã giải phóng chỗ.
                if (original.TrangThai == "Hoàn thành" ||
                    original.TrangThai == "Đã hủy" ||
                    original.TrangThai == "Nghỉ")
                {
                    ModelState.AddModelError(
                        "",
                        "Phân công đã kết thúc hoặc đã giải phóng chỗ. " +
                        "Hãy tạo phân công mới nếu cần.");

                    return;
                }

                // Giữ thông tin tạo ban đầu.
                // Không lấy hai giá trị này từ dữ liệu trình duyệt.
                phanCongCa.NgayTao = original.NgayTao;
                phanCongCa.NguoiTao = original.NguoiTao;

                // Xác định có đổi nhân viên, ca hoặc ngày hay không.
                changedTarget =
                    original.MaNhanVien != phanCongCa.MaNhanVien ||
                    original.MaCa != phanCongCa.MaCa ||
                    original.NgayLam != phanCongCa.NgayLam;

                // Kiểm tra liên kết với đăng ký đã duyệt.
                bool linkedToRegistration = await _context.DangKyCas
                    .AnyAsync(x =>
                        x.MaNhanVien == original.MaNhanVien &&
                        x.MaCa == original.MaCa &&
                        x.NgayLam == original.NgayLam &&
                        x.TrangThai == "Đã duyệt");

                if (linkedToRegistration && changedTarget)
                {
                    ModelState.AddModelError(
                        "",
                        "Phân công này liên kết với đăng ký đã duyệt. " +
                        "Hãy hủy phân công cũ rồi tạo đăng ký hoặc phân công mới.");

                    return;
                }

                // Khi hủy hoặc cho nghỉ, không được đồng thời
                // thay đổi nhân viên, ca và ngày của phân công.
                if (changedTarget &&
                    (phanCongCa.TrangThai == "Nghỉ" ||
                     phanCongCa.TrangThai == "Đã hủy"))
                {
                    ModelState.AddModelError(
                        "",
                        "Khi hủy hoặc cho nghỉ, hãy giữ nguyên nhân viên, ca và ngày.");

                    return;
                }
            }
            else if (phanCongCa.TrangThai != "Đã phân công")
            {
                // Phân công mới phải bắt đầu ở trạng thái này.
                ModelState.AddModelError(
                    nameof(phanCongCa.TrangThai),
                    "Phân công mới phải có trạng thái Đã phân công.");

                return;
            }

            // 4. Hủy hoặc nghỉ không chiếm chỗ và không cộng giờ làm.
            if (phanCongCa.TrangThai == "Đã hủy" ||
                phanCongCa.TrangThai == "Nghỉ")
            {
                return;
            }

            // 5. Chỉ cho hoàn thành sau giờ kết thúc ca.
            if (phanCongCa.TrangThai == "Hoàn thành")
            {
                var shift = await _context.CaLams
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.MaCa == phanCongCa.MaCa);

                if (shift == null ||
                    shift.GioBatDau == shift.GioKetThuc)
                {
                    ModelState.AddModelError(
                        "",
                        "Ca làm không hợp lệ.");

                    return;
                }

                var interval = ShiftTimeCalculator.CreateInterval(
                    phanCongCa.NgayLam,
                    shift.GioBatDau,
                    shift.GioKetThuc);

                if (ShiftSchedulingService.VietnamNow < interval.End)
                {
                    ModelState.AddModelError(
                        "",
                        "Chưa đến giờ kết thúc ca nên chưa thể đánh dấu hoàn thành.");

                    return;
                }
            }

            // 6. Dùng chung bộ kiểm tra với chức năng tự động duyệt.
            // Kiểm tra:
            // - Nhân viên và ca làm có hợp lệ không.
            // - Có trùng phân công hoặc chồng giờ không.
            // - Ca còn chỗ không.
            // - Có vượt giới hạn giờ làm không.
            // - Có đáp ứng khoảng nghỉ giữa ca không.
            var result = await _scheduling.CheckAsync(
                phanCongCa.MaNhanVien,
                phanCongCa.MaCa,
                phanCongCa.NgayLam,
                ignoreAssignmentId: currentId,
                checkRegistration: false,
                checkDeadline: !currentId.HasValue || changedTarget);

            if (result.Decision != ShiftDecision.Approved)
            {
                ModelState.AddModelError("", result.Message);
            }
        }

        // Nạp dữ liệu cho các ô chọn trên form.
        private async Task LoadDropdowns(
            int? selectedNhanVien = null,
            int? selectedCa = null)
        {
            var nhanViens = await _context.NhanViens
                .Where(x => x.TrangThai != "Nghỉ việc")
                .OrderBy(x => x.HoTen)
                .ToListAsync();

            var nhanVienData = nhanViens
                .Select(x => new
                {
                    x.MaNhanVien,
                    HienThi = x.MaNhanVienCode + " - " + x.HoTen
                })
                .ToList();

            ViewBag.MaNhanVien = new SelectList(
                nhanVienData,
                "MaNhanVien",
                "HienThi",
                selectedNhanVien);

            var caLams = await _context.CaLams
                .Where(x => x.TrangThai == "Hoạt động")
                .OrderBy(x => x.GioBatDau)
                .ToListAsync();

            var caLamData = caLams
                .Select(x => new
                {
                    x.MaCa,
                    HienThi = x.MaCaCode + " - " + x.TenCa
                })
                .ToList();

            ViewBag.MaCa = new SelectList(
                caLamData,
                "MaCa",
                "HienThi",
                selectedCa);

            ViewBag.TrangThaiList = new SelectList(
                new List<string>
                {
                    "Đã phân công",
                    "Đổi ca",
                    "Nghỉ",
                    "Đã hủy"
                });
        }
    }
}
