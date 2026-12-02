using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QL_ShopGiay.Data;
using QL_ShopGiay.Models.Entities;
using QL_ShopGiay.Models.ViewModels;

namespace QL_ShopGiay.Controllers
{
    public class AccountController : Controller
    {
        private readonly ShopGiayDbContext _context;
        private readonly PasswordHasher<KhachHang> _customerHasher = new();
        private readonly PasswordHasher<QuanTriVien> _adminHasher = new();

        public AccountController(ShopGiayDbContext context)
        {
            _context = context;
        }

        // --- HỖ TRỢ XÁC THỰC MẬT KHẨU (PASSWORD HASHER + TƯƠNG THÍCH DỮ LIỆU CŨ) ---
        private bool VerifyCustomerPassword(KhachHang khachHang, string plainPassword)
        {
            if (string.IsNullOrEmpty(khachHang.MatKhau)) return false;

            if (khachHang.MatKhau == plainPassword)
            {
                khachHang.MatKhau = _customerHasher.HashPassword(khachHang, plainPassword);
                return true;
            }

            try
            {
                var result = _customerHasher.VerifyHashedPassword(khachHang, khachHang.MatKhau, plainPassword);
                if (result == PasswordVerificationResult.Success)
                {
                    return true;
                }

                if (result == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    khachHang.MatKhau = _customerHasher.HashPassword(khachHang, plainPassword);
                    return true;
                }
            }
            catch (FormatException)
            {
                return false;
            }

            return false;
        }

        private bool VerifyAdminPassword(QuanTriVien admin, string plainPassword)
        {
            if (string.IsNullOrEmpty(admin.MatKhau)) return false;

            if (admin.MatKhau == plainPassword)
            {
                admin.MatKhau = _adminHasher.HashPassword(admin, plainPassword);
                return true;
            }

            try
            {
                var result = _adminHasher.VerifyHashedPassword(admin, admin.MatKhau, plainPassword);
                if (result == PasswordVerificationResult.Success)
                {
                    return true;
                }

                if (result == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    admin.MatKhau = _adminHasher.HashPassword(admin, plainPassword);
                    return true;
                }
            }
            catch (FormatException)
            {
                return false;
            }

            return false;
        }

        private ProfilePageViewModel BuildProfileViewModel(
            KhachHang khachHang,
            ChangePasswordViewModel? changePassword = null,
            ProfileUpdateViewModel? profile = null)
        {
            return new ProfilePageViewModel
            {
                Profile = profile ?? new ProfileUpdateViewModel
                {
                    HoTen = khachHang.HoTen,
                    SoDienThoai = khachHang.SoDienThoai,
                    DiaChi = khachHang.DiaChi,
                    Email = khachHang.Email
                },
                ChangePassword = changePassword ?? new ChangePasswordViewModel()
            };
        }

        // Đăng ký tài khoản Khách hàng - GET
        [HttpGet]
        public IActionResult Register()
        {
            if (HttpContext.Session.GetInt32("CustomerId").HasValue)
            {
                return RedirectToAction("Index", "Home");
            }
            return View(new RegisterViewModel());
        }

        // Đăng ký tài khoản Khách hàng - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var normalizedEmail = model.Email.Trim().ToLower();
            var emailExists = await _context.KhachHangs.AnyAsync(k => k.Email.ToLower() == normalizedEmail);
            if (emailExists)
            {
                ModelState.AddModelError("Email", "Địa chỉ Email này đã được đăng ký. Vui lòng sử dụng Email khác hoặc Đăng nhập.");
                return View(model);
            }

            var phoneExists = await _context.KhachHangs.AnyAsync(k => k.SoDienThoai == model.SoDienThoai.Trim());
            if (phoneExists)
            {
                ModelState.AddModelError("SoDienThoai", "Số điện thoại này đã được liên kết với một tài khoản khác.");
                return View(model);
            }

            var khachHang = new KhachHang
            {
                HoTen = model.HoTen.Trim(),
                Email = normalizedEmail,
                SoDienThoai = model.SoDienThoai.Trim(),
                DiaChi = model.DiaChi.Trim(),
                NgayTao = DateTime.Now
            };
            khachHang.MatKhau = _customerHasher.HashPassword(khachHang, model.MatKhau);

            _context.KhachHangs.Add(khachHang);
            await _context.SaveChangesAsync();

            HttpContext.Session.SetInt32("CustomerId", khachHang.MaKhachHang);
            HttpContext.Session.SetString("CustomerName", khachHang.HoTen);
            HttpContext.Session.SetString("CustomerEmail", khachHang.Email);
            HttpContext.Session.SetString("UserRole", "KhachHang");
            HttpContext.Session.SetString("Role", "customer");

            TempData["ToastSuccess"] = $"Chào mừng {khachHang.HoTen}! Đăng ký tài khoản thành công.";
            return RedirectToAction("Index", "Home");
        }

        // Đăng nhập (Phân quyền chuyển hướng Admin / Khách hàng) - GET
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        // Đăng nhập (Phân quyền chuyển hướng Admin / Khách hàng) - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var input = model.TaiKhoan.Trim();
            var password = model.MatKhau;

            // 1. Kiểm tra bảng QuanTriVien (Admin / Nhân viên)
            var admin = await _context.QuanTriViens
                .FirstOrDefaultAsync(a => a.TenDangNhap == input || (a.Email != null && a.Email == input));

            if (admin != null && VerifyAdminPassword(admin, password))
            {
                if (!admin.TrangThai)
                {
                    ModelState.AddModelError("", "Tài khoản Quản trị viên này hiện đang bị khóa.");
                    return View(model);
                }

                await _context.SaveChangesAsync();

                HttpContext.Session.Remove("CustomerId");
                HttpContext.Session.Remove("CustomerName");
                HttpContext.Session.SetInt32("AdminId", admin.MaAdmin);
                HttpContext.Session.SetString("AdminName", admin.HoTen);
                HttpContext.Session.SetString("AdminUsername", admin.TenDangNhap);
                HttpContext.Session.SetString("UserRole", admin.VaiTro);
                HttpContext.Session.SetString("Role", "admin");

                TempData["ToastSuccess"] = $"Đăng nhập thành công vào Hệ thống Quản trị ({admin.VaiTro}): {admin.HoTen}";
                return RedirectToAction("Index", "Admin");
            }

            // 2. Kiểm tra bảng KhachHang
            var khachHang = await _context.KhachHangs
                .FirstOrDefaultAsync(k => k.Email.ToLower() == input.ToLower() || k.SoDienThoai == input);

            if (khachHang != null && VerifyCustomerPassword(khachHang, password))
            {
                await _context.SaveChangesAsync();

                HttpContext.Session.Remove("AdminId");
                HttpContext.Session.Remove("AdminName");
                HttpContext.Session.SetInt32("CustomerId", khachHang.MaKhachHang);
                HttpContext.Session.SetString("CustomerName", khachHang.HoTen);
                HttpContext.Session.SetString("CustomerEmail", khachHang.Email);
                HttpContext.Session.SetString("UserRole", "KhachHang");
                HttpContext.Session.SetString("Role", "customer");

                TempData["ToastSuccess"] = $"Xin chào {khachHang.HoTen}! Chúc bạn mua sắm vui vẻ.";

                if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                {
                    return Redirect(model.ReturnUrl);
                }
                return RedirectToAction("Index", "Home");
            }

            ModelState.AddModelError("", "Tài khoản hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại!");
            return View(model);
        }

        // Đăng xuất
        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Remove("CustomerId");
            HttpContext.Session.Remove("CustomerName");
            HttpContext.Session.Remove("CustomerEmail");
            HttpContext.Session.Remove("AdminId");
            HttpContext.Session.Remove("AdminName");
            HttpContext.Session.Remove("AdminUsername");
            HttpContext.Session.Remove("UserRole");
            HttpContext.Session.Remove("Role");

            TempData["ToastSuccess"] = "Bạn đã đăng xuất khỏi hệ thống.";
            return RedirectToAction("Index", "Home");
        }

        // Hồ sơ cá nhân & Đổi mật khẩu - GET
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var customerId = HttpContext.Session.GetInt32("CustomerId");
            if (!customerId.HasValue)
            {
                TempData["ToastWarning"] = "Vui lòng đăng nhập để xem hồ sơ cá nhân.";
                return RedirectToAction("Login", new { returnUrl = "/Account/Profile" });
            }

            var khachHang = await _context.KhachHangs.FindAsync(customerId.Value);
            if (khachHang == null)
            {
                return RedirectToAction("Login");
            }

            return View(BuildProfileViewModel(khachHang));
        }

        // Cập nhật Họ tên, Số điện thoại, Địa chỉ nhận hàng mặc định - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile([Bind(Prefix = "Profile")] ProfileUpdateViewModel model)
        {
            var customerId = HttpContext.Session.GetInt32("CustomerId");
            if (!customerId.HasValue)
            {
                TempData["ToastWarning"] = "Vui lòng đăng nhập để cập nhật hồ sơ.";
                return RedirectToAction("Login", new { returnUrl = "/Account/Profile" });
            }

            var khachHang = await _context.KhachHangs.FindAsync(customerId.Value);
            if (khachHang == null)
            {
                return RedirectToAction("Login");
            }

            if (!ModelState.IsValid)
            {
                model.Email = khachHang.Email;
                return View("Profile", BuildProfileViewModel(khachHang, profile: model));
            }

            var trimmedPhone = model.SoDienThoai.Trim();
            var phoneExists = await _context.KhachHangs
                .AnyAsync(k => k.SoDienThoai == trimmedPhone && k.MaKhachHang != khachHang.MaKhachHang);
            if (phoneExists)
            {
                ModelState.AddModelError("Profile.SoDienThoai", "Số điện thoại này đã được liên kết với một tài khoản khác.");
                model.Email = khachHang.Email;
                return View("Profile", BuildProfileViewModel(khachHang, profile: model));
            }

            khachHang.HoTen = model.HoTen.Trim();
            khachHang.SoDienThoai = trimmedPhone;
            khachHang.DiaChi = model.DiaChi.Trim();

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("CustomerName", khachHang.HoTen);
            TempData["ToastSuccess"] = "Cập nhật thông tin hồ sơ thành công.";
            return RedirectToAction(nameof(Profile));
        }

        // Đổi mật khẩu khách hàng - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword([Bind(Prefix = "ChangePassword")] ChangePasswordViewModel model)
        {
            var customerId = HttpContext.Session.GetInt32("CustomerId");
            if (!customerId.HasValue)
            {
                TempData["ToastWarning"] = "Vui lòng đăng nhập để đổi mật khẩu.";
                return RedirectToAction("Login", new { returnUrl = "/Account/Profile" });
            }

            var khachHang = await _context.KhachHangs.FindAsync(customerId.Value);
            if (khachHang == null)
            {
                return RedirectToAction("Login");
            }

            if (!ModelState.IsValid)
            {
                return View("Profile", BuildProfileViewModel(khachHang, changePassword: model));
            }

            if (!VerifyCustomerPassword(khachHang, model.CurrentPassword))
            {
                ModelState.AddModelError("ChangePassword.CurrentPassword", "Mật khẩu hiện tại không chính xác.");
                return View("Profile", BuildProfileViewModel(khachHang, changePassword: model));
            }

            khachHang.MatKhau = _customerHasher.HashPassword(khachHang, model.NewPassword);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = "Đổi mật khẩu thành công.";
            return RedirectToAction(nameof(Profile));
        }

        // Lịch sử đơn hàng của Khách hàng
        [HttpGet]
        public async Task<IActionResult> Orders()
        {
            var customerId = HttpContext.Session.GetInt32("CustomerId");
            if (!customerId.HasValue)
            {
                TempData["ToastWarning"] = "Vui lòng đăng nhập để xem lịch sử đơn hàng của bạn.";
                return RedirectToAction("Login", new { returnUrl = "/Account/Orders" });
            }

            var orders = await _context.HoaDons
                .Include(h => h.KhuyenMai)
                .Include(h => h.ChiTietHoaDons)
                    .ThenInclude(ct => ct.BienTheSanPham)
                        .ThenInclude(b => b!.SanPham)
                .Include(h => h.ChiTietHoaDons)
                    .ThenInclude(ct => ct.BienTheSanPham)
                        .ThenInclude(b => b!.MauSac)
                .Include(h => h.ChiTietHoaDons)
                    .ThenInclude(ct => ct.BienTheSanPham)
                        .ThenInclude(b => b!.KichCo)
                .Where(h => h.MaKhachHang == customerId.Value)
                .OrderByDescending(h => h.NgayLap)
                .ToListAsync();

            return View(orders);
        }

        // Khách hàng tự Hủy đơn hàng khi đang "Chờ xác nhận"
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var customerId = HttpContext.Session.GetInt32("CustomerId");
            if (!customerId.HasValue)
            {
                TempData["ToastWarning"] = "Vui lòng đăng nhập để thực hiện thao tác này.";
                return RedirectToAction("Login", new { returnUrl = "/Account/Orders" });
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var hoaDon = await _context.HoaDons
                    .Include(h => h.ChiTietHoaDons)
                        .ThenInclude(ct => ct.BienTheSanPham)
                    .FirstOrDefaultAsync(h => h.MaHoaDon == id && h.MaKhachHang == customerId.Value);

                if (hoaDon == null)
                {
                    TempData["ToastError"] = "Không tìm thấy đơn hàng hoặc bạn không có quyền hủy đơn hàng này.";
                    return RedirectToAction(nameof(Orders));
                }

                if (!string.Equals(hoaDon.TrangThai?.Trim(), "Chờ xác nhận", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["ToastError"] = $"Chỉ có thể hủy đơn hàng ở trạng thái 'Chờ xác nhận' (hiện tại: '{hoaDon.TrangThai}').";
                    return RedirectToAction(nameof(Orders));
                }

                hoaDon.TrangThai = "Đã hủy";

                foreach (var chiTiet in hoaDon.ChiTietHoaDons)
                {
                    if (chiTiet.BienTheSanPham != null)
                    {
                        chiTiet.BienTheSanPham.SoLuongTon += chiTiet.SoLuong;
                    }
                    else
                    {
                        var bienThe = await _context.BienTheSanPhams.FindAsync(chiTiet.MaBienThe);
                        if (bienThe != null)
                        {
                            bienThe.SoLuongTon += chiTiet.SoLuong;
                        }
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["ToastSuccess"] = $"Đã hủy đơn hàng #{hoaDon.MaHoaDon} và hoàn lại số lượng tồn kho.";
            }
            catch
            {
                await transaction.RollbackAsync();
                TempData["ToastError"] = "Đã xảy ra lỗi khi hủy đơn hàng. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Orders));
        }
    }
}