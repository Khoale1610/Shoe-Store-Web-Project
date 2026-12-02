using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QL_ShopGiay.Data;
using QL_ShopGiay.Helpers;
using QL_ShopGiay.Models.Entities;
using QL_ShopGiay.Models.ViewModels;

namespace QL_ShopGiay.Controllers
{
    [AdminAuthorize]
    public class AdminController : Controller
    {
        private readonly ShopGiayDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly PasswordHasher<QuanTriVien> _adminHasher = new();

        public AdminController(ShopGiayDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        private async Task<QuanTriVien?> GetCurrentAdminAsync()
        {
            var adminId = HttpContext.Session.GetInt32("AdminId");
            if (!adminId.HasValue)
            {
                return null;
            }

            return await _context.QuanTriViens.FirstOrDefaultAsync(q => q.MaAdmin == adminId.Value);
        }

        private async Task<bool> IsCurrentSuperAdminAsync()
        {
            var currentAdmin = await GetCurrentAdminAsync();
            return currentAdmin != null
                && currentAdmin.TrangThai
                && string.Equals(currentAdmin.VaiTro, "SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        // =====================================================================
        // 5. THỐNG KÊ DOANH THU & TỔNG QUAN (DASHBOARD)
        // =====================================================================
        public async Task<IActionResult> Index()
        {
            var vm = await BuildDashboardViewModelAsync();
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Revenue()
        {
            var vm = await BuildDashboardViewModelAsync();
            return View("Index", vm);
        }

        private async Task<AdminDashboardViewModel> BuildDashboardViewModelAsync()
        {
            var allOrders = await _context.HoaDons
                .Include(h => h.KhachHang)
                .Include(h => h.KhuyenMai)
                .Include(h => h.QuanTriVien)
                .Include(h => h.ChiTietHoaDons)
                .OrderByDescending(h => h.NgayLap)
                .ToListAsync();

            var validOrders = allOrders.Where(h => h.TrangThai != "Đã hủy").ToList();

            var lowStockVariants = await _context.BienTheSanPhams
                .Include(b => b.SanPham)
                .Include(b => b.MauSac)
                .Include(b => b.KichCo)
                .Where(b => b.SoLuongTon <= 8)
                .OrderBy(b => b.SoLuongTon)
                .Take(10)
                .ToListAsync();

            var totalLowStockCount = await _context.BienTheSanPhams.CountAsync(b => b.SoLuongTon <= 8);

            // Tính doanh thu 7 ngày gần nhất (phục vụ biểu đồ theo ngày)
            var today = DateTime.Today;
            var nhanNgay = new List<string>();
            var doanhThuNgay = new List<decimal>();

            for (int i = 6; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                nhanNgay.Add(date.ToString("dd/MM"));
                var rev = validOrders
                    .Where(h => h.NgayLap.Date == date)
                    .Sum(h => h.TongTien);
                doanhThuNgay.Add(rev);
            }

            // Tính doanh thu 12 tháng trong năm hiện tại (phục vụ biểu đồ theo tháng)
            int currentYear = today.Year;
            var nhanThang = new List<string>();
            var doanhThuThang = new List<decimal>();

            for (int m = 1; m <= 12; m++)
            {
                nhanThang.Add($"Tháng {m}");
                var revMonth = validOrders
                    .Where(h => h.NgayLap.Year == currentYear && h.NgayLap.Month == m)
                    .Sum(h => h.TongTien);
                doanhThuThang.Add(revMonth);
            }

            // Tính Top sản phẩm bán chạy nhất từ ChiTietHoaDon
            var orderDetails = await _context.ChiTietHoaDons
                .Include(ct => ct.HoaDon)
                .Include(ct => ct.BienTheSanPham)
                    .ThenInclude(b => b!.SanPham)
                        .ThenInclude(s => s!.DanhMuc)
                .Where(ct => ct.HoaDon != null && ct.HoaDon.TrangThai != "Đã hủy" && ct.BienTheSanPham != null && ct.BienTheSanPham.SanPham != null)
                .ToListAsync();

            var topProducts = orderDetails
                .GroupBy(ct => ct.BienTheSanPham!.SanPham!)
                .Select(g => new TopSellingProductDto
                {
                    MaSanPham = g.Key.MaSanPham,
                    TenSanPham = g.Key.TenSanPham,
                    ThuongHieu = g.Key.ThuongHieu ?? "StrideLab",
                    HinhAnh = g.Key.HinhAnh ?? "",
                    TenDanhMuc = g.Key.DanhMuc?.TenDanhMuc ?? "",
                    TongSoLuongBan = g.Sum(x => x.SoLuong),
                    TongDoanhThu = g.Sum(x => x.SoLuong * x.DonGia)
                })
                .OrderByDescending(x => x.TongSoLuongBan)
                .ThenByDescending(x => x.TongDoanhThu)
                .Take(6)
                .ToList();

            return new AdminDashboardViewModel
            {
                TongDoanhThu = validOrders.Sum(h => h.TongTien),
                DoanhThuHoanThanh = allOrders.Where(h => h.TrangThai == "Hoàn thành").Sum(h => h.TongTien),
                TongDonHang = allOrders.Count,
                DonChoXacNhan = allOrders.Count(h => h.TrangThai == "Chờ xác nhận"),
                DonDangGiao = allOrders.Count(h => h.TrangThai == "Đang giao"),
                DonHoanThanh = allOrders.Count(h => h.TrangThai == "Hoàn thành"),
                DonDaHuy = allOrders.Count(h => h.TrangThai == "Đã hủy"),
                TongSanPham = await _context.SanPhams.CountAsync(),
                TongKhachHang = await _context.KhachHangs.CountAsync(),
                SoBienTheSapHetHang = totalLowStockCount,
                NhanNgay = nhanNgay,
                DoanhThuTheoNgay = doanhThuNgay,
                NhanThang = nhanThang,
                DoanhThuTheoThang = doanhThuThang,
                TopSanPhamBanChay = topProducts,
                BienTheSapHetHang = lowStockVariants,
                DonHangMoiNhat = allOrders.Take(8).ToList()
            };
        }

        // =====================================================================
        // 1. QUẢN LÝ LOẠI SẢN PHẨM (CATEGORIES)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            var categories = await _context.DanhMucs
                .Include(d => d.DanhMucCha)
                .Include(d => d.DanhMucCons)
                .Include(d => d.SanPhams)
                .OrderBy(d => d.MaDanhMucCha ?? d.MaDanhMuc)
                .ThenBy(d => d.MaDanhMucCha.HasValue ? 1 : 0)
                .ThenBy(d => d.MaDanhMuc)
                .ToListAsync();

            return View(categories);
        }

        [HttpGet]
        public async Task<IActionResult> CreateCategory()
        {
            var vm = new CategoryFormViewModel
            {
                DanhSachDanhMucCha = await _context.DanhMucs
                    .Where(d => d.MaDanhMucCha == null)
                    .OrderBy(d => d.MaDanhMuc)
                    .ToListAsync()
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(CategoryFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.DanhSachDanhMucCha = await _context.DanhMucs
                    .Where(d => d.MaDanhMucCha == null)
                    .OrderBy(d => d.MaDanhMuc)
                    .ToListAsync();
                return View(model);
            }

            var dm = new DanhMuc
            {
                TenDanhMuc = model.TenDanhMuc.Trim(),
                MaDanhMucCha = model.MaDanhMucCha,
                MoTa = model.MoTa?.Trim()
            };

            _context.DanhMucs.Add(dm);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã thêm loại sản phẩm mới: {dm.TenDanhMuc}";
            return RedirectToAction(nameof(Categories));
        }

        [HttpGet]
        public async Task<IActionResult> EditCategory(int id)
        {
            var dm = await _context.DanhMucs.FindAsync(id);
            if (dm == null)
            {
                return NotFound();
            }

            var vm = new CategoryFormViewModel
            {
                MaDanhMuc = dm.MaDanhMuc,
                TenDanhMuc = dm.TenDanhMuc,
                MaDanhMucCha = dm.MaDanhMucCha,
                MoTa = dm.MoTa,
                DanhSachDanhMucCha = await _context.DanhMucs
                    .Where(d => d.MaDanhMucCha == null && d.MaDanhMuc != id)
                    .OrderBy(d => d.MaDanhMuc)
                    .ToListAsync()
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(CategoryFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.DanhSachDanhMucCha = await _context.DanhMucs
                    .Where(d => d.MaDanhMucCha == null && d.MaDanhMuc != model.MaDanhMuc)
                    .OrderBy(d => d.MaDanhMuc)
                    .ToListAsync();
                return View(model);
            }

            var dm = await _context.DanhMucs.FindAsync(model.MaDanhMuc);
            if (dm == null)
            {
                return NotFound();
            }

            if (model.MaDanhMucCha == dm.MaDanhMuc)
            {
                ModelState.AddModelError("MaDanhMucCha", "Không thể chọn chính danh mục này làm danh mục cha.");
                model.DanhSachDanhMucCha = await _context.DanhMucs
                    .Where(d => d.MaDanhMucCha == null && d.MaDanhMuc != model.MaDanhMuc)
                    .OrderBy(d => d.MaDanhMuc)
                    .ToListAsync();
                return View(model);
            }

            dm.TenDanhMuc = model.TenDanhMuc.Trim();
            dm.MaDanhMucCha = model.MaDanhMucCha;
            dm.MoTa = model.MoTa?.Trim();

            await _context.SaveChangesAsync();
            TempData["ToastSuccess"] = $"Đã cập nhật loại sản phẩm: {dm.TenDanhMuc}";
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var dm = await _context.DanhMucs
                .Include(d => d.SanPhams)
                .Include(d => d.DanhMucCons)
                .FirstOrDefaultAsync(d => d.MaDanhMuc == id);

            if (dm == null)
            {
                TempData["ToastWarning"] = "Không tìm thấy loại sản phẩm cần xóa.";
                return RedirectToAction(nameof(Categories));
            }

            // Kiểm tra ràng buộc 1: Loại sản phẩm đang chứa sản phẩm
            if (dm.SanPhams.Any())
            {
                TempData["ToastWarning"] = $"Không thể xóa loại '{dm.TenDanhMuc}' vì đang chứa {dm.SanPhams.Count} sản phẩm! Vui lòng chuyển hoặc xóa các sản phẩm thuộc loại này trước.";
                return RedirectToAction(nameof(Categories));
            }

            // Kiểm tra ràng buộc 2: Danh mục cha đang chứa danh mục con
            if (dm.DanhMucCons.Any())
            {
                TempData["ToastWarning"] = $"Không thể xóa danh mục cha '{dm.TenDanhMuc}' vì đang chứa {dm.DanhMucCons.Count} danh mục con trực thuộc!";
                return RedirectToAction(nameof(Categories));
            }

            _context.DanhMucs.Remove(dm);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã xóa loại sản phẩm '{dm.TenDanhMuc}' thành công.";
            return RedirectToAction(nameof(Categories));
        }

        // =====================================================================
        // 2. QUẢN LÝ SẢN PHẨM (PRODUCTS)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> Products(string? tuKhoa, int? maDanhMuc, int page = 1)
        {
            const int pageSize = 8;

            var query = _context.SanPhams
                .Include(s => s.DanhMuc)
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.MauSac)
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.KichCo)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var kw = tuKhoa.Trim();
                query = query.Where(s => s.TenSanPham.Contains(kw) || (s.ThuongHieu != null && s.ThuongHieu.Contains(kw)));
            }

            if (maDanhMuc.HasValue && maDanhMuc.Value > 0)
            {
                query = query.Where(s => s.MaDanhMuc == maDanhMuc.Value || (s.DanhMuc != null && s.DanhMuc.MaDanhMucCha == maDanhMuc.Value));
            }

            int totalItems = await query.CountAsync();
            int totalPages = totalItems <= 0 ? 1 : (int)Math.Ceiling((double)totalItems / pageSize);
            page = Math.Clamp(page, 1, totalPages);

            var products = totalItems == 0
                ? new List<SanPham>()
                : await query
                    .OrderByDescending(s => s.MaSanPham)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

            var vm = new AdminProductListViewModel
            {
                Products = products,
                DanhSachDanhMuc = await _context.DanhMucs.OrderBy(d => d.MaDanhMuc).ToListAsync(),
                TuKhoa = tuKhoa,
                MaDanhMuc = maDanhMuc,
                Pagination = new AdminPaginationViewModel
                {
                    ActionName = nameof(Products),
                    CurrentPage = page,
                    PageSize = pageSize,
                    TotalItems = totalItems,
                    ItemLabel = "sản phẩm",
                    RouteValues = new Dictionary<string, string?>
                    {
                        ["tuKhoa"] = tuKhoa,
                        ["maDanhMuc"] = maDanhMuc?.ToString()
                    }
                }
            };

            return View(vm);
        }

        private async Task PopulateProductFormLookupsAsync(ProductFormViewModel vm)
        {
            vm.DanhSachDanhMuc = await _context.DanhMucs
                .Include(d => d.DanhMucCha)
                .OrderBy(d => d.MaDanhMucCha ?? d.MaDanhMuc)
                .ThenBy(d => d.MaDanhMuc)
                .ToListAsync();

            vm.TatCaKichCo = await _context.KichCos.OrderBy(k => k.MaKichCo).ToListAsync();
            vm.TatCaMauSac = await _context.MauSacs.OrderBy(m => m.MaMau).ToListAsync();
        }

        [HttpGet]
        public async Task<IActionResult> CreateProduct()
        {
            var vm = new ProductFormViewModel
            {
                GioiTinh = "Unisex",
                TrangThaiHang = "ConHang",
                NhanNoiBatList = new List<string> { "Moi" },
                SelectedSizeIds = new List<int> { 4, 5, 6, 7 }, // Mặc định chọn sẵn Size 39, 40, 41, 42
                SelectedColorIds = new List<int> { 1, 2 }       // Mặc định chọn sẵn Đen, Trắng
            };
            await PopulateProductFormLookupsAsync(vm);
            var colorMap = vm.TatCaMauSac.ToDictionary(m => m.MaMau);
            vm.ColorImages = vm.SelectedColorIds
                .Where(id => colorMap.ContainsKey(id))
                .Select(id => new ColorImageInputViewModel
                {
                    MaMau = id,
                    TenMau = colorMap[id].TenMau,
                    MaHex = colorMap[id].MaHex ?? "#111827"
                })
                .ToList();
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProduct(ProductFormViewModel model)
        {
            if (model.HinhAnhFile == null && string.IsNullOrWhiteSpace(model.HinhAnhHienTai))
            {
                ModelState.AddModelError("HinhAnhFile", "Vui lòng chọn file hình ảnh sản phẩm để tải lên.");
            }

            if (model.SelectedSizeIds == null || !model.SelectedSizeIds.Any())
            {
                ModelState.AddModelError("SelectedSizeIds", "Vui lòng tích chọn ít nhất 1 Kích cỡ (Size giày).");
            }

            if (model.SelectedColorIds == null || !model.SelectedColorIds.Any())
            {
                ModelState.AddModelError("SelectedColorIds", "Vui lòng tích chọn ít nhất 1 Màu sắc cho sản phẩm.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateProductFormLookupsAsync(model);
                var colorMapErr = model.TatCaMauSac.ToDictionary(m => m.MaMau);
                foreach (var ci in model.ColorImages)
                {
                    if (colorMapErr.TryGetValue(ci.MaMau, out var mau))
                    {
                        ci.TenMau = mau.TenMau;
                        ci.MaHex = mau.MaHex ?? "#111827";
                    }
                }
                return View(model);
            }

            string imagePath = model.HinhAnhHienTai ?? "/uploads/products/default-shoe.jpg";

            // Xử lý Upload file ảnh vào wwwroot/uploads/products
            if (model.HinhAnhFile != null && model.HinhAnhFile.Length > 0)
            {
                imagePath = await SaveUploadedImageAsync(model.HinhAnhFile);
            }

            // Xử lý ảnh riêng theo từng Màu sắc (nếu có upload hoặc nhập URL)
            var colorImageMap = new Dictionary<int, string?>();
            if (model.ColorImages != null)
            {
                foreach (var ci in model.ColorImages)
                {
                    if (ci.HinhAnhFile != null && ci.HinhAnhFile.Length > 0)
                    {
                        colorImageMap[ci.MaMau] = await SaveUploadedImageAsync(ci.HinhAnhFile);
                    }
                    else if (!string.IsNullOrWhiteSpace(ci.HinhAnh))
                    {
                        colorImageMap[ci.MaMau] = ci.HinhAnh.Trim();
                    }
                }
            }

            var nhanNoiBat = model.NhanNoiBatList != null && model.NhanNoiBatList.Any()
                ? string.Join(",", model.NhanNoiBatList)
                : null;

            var sanPham = new SanPham
            {
                TenSanPham = model.TenSanPham.Trim(),
                MaDanhMuc = model.MaDanhMuc,
                ThuongHieu = model.ThuongHieu.Trim(),
                GiaGoc = model.GiaGoc,
                HinhAnh = imagePath,
                GioiTinh = model.GioiTinh,
                NhanNoiBat = nhanNoiBat,
                MoTa = model.MoTa?.Trim(),
                NgayTao = DateTime.Now
            };

            _context.SanPhams.Add(sanPham);
            await _context.SaveChangesAsync();

            // Tạo các biến thể (BienTheSanPham) từ Checkbox Kích cỡ & Màu sắc
            int stockPerVariant = model.TrangThaiHang == "HetHang" ? 0 : Math.Max(0, model.SoLuongTonMoiBienThe);
            foreach (var colorId in model.SelectedColorIds!.Distinct())
            {
                string? variantImage = colorImageMap.TryGetValue(colorId, out var cImg) && !string.IsNullOrWhiteSpace(cImg)
                    ? cImg
                    : imagePath;

                foreach (var sizeId in model.SelectedSizeIds!.Distinct())
                {
                    var bt = new BienTheSanPham
                    {
                        MaSanPham = sanPham.MaSanPham,
                        MaMau = colorId,
                        MaKichCo = sizeId,
                        SoLuongTon = stockPerVariant,
                        GiaBan = model.GiaBanMacDinh,
                        MaSKU = $"SP{sanPham.MaSanPham}-M{colorId}-S{sizeId}",
                        HinhAnh = variantImage
                    };
                    _context.BienTheSanPhams.Add(bt);
                }
            }

            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã thêm sản phẩm '{sanPham.TenSanPham}' cùng các biến thể Size/Màu thành công!";
            return RedirectToAction(nameof(Products));
        }

        [HttpGet]
        public async Task<IActionResult> EditProduct(int id)
        {
            var sp = await _context.SanPhams
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.MauSac)
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.KichCo)
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.ChiTietHoaDons)
                .FirstOrDefaultAsync(s => s.MaSanPham == id);

            if (sp == null)
            {
                return NotFound();
            }

            var existingSizes = sp.BienTheSanPhams.Select(b => b.MaKichCo).Distinct().ToList();
            var existingColors = sp.BienTheSanPhams.Select(b => b.MaMau).Distinct().ToList();
            var avgStock = sp.BienTheSanPhams.Any() ? (int)Math.Round(sp.BienTheSanPhams.Average(b => b.SoLuongTon)) : 10;
            var minPrice = sp.BienTheSanPhams.Any() ? sp.BienTheSanPhams.Min(b => b.GiaBan) : sp.GiaGoc;

            var vm = new ProductFormViewModel
            {
                MaSanPham = sp.MaSanPham,
                TenSanPham = sp.TenSanPham,
                MaDanhMuc = sp.MaDanhMuc,
                ThuongHieu = sp.ThuongHieu ?? "Nike",
                GiaGoc = sp.GiaGoc,
                GiaBanMacDinh = minPrice,
                SoLuongTonMoiBienThe = avgStock,
                HinhAnhHienTai = sp.HinhAnh,
                GioiTinh = sp.GioiTinh ?? "Unisex",
                TrangThaiHang = sp.TongTonKho > 0 ? "ConHang" : "HetHang",
                NhanNoiBatList = !string.IsNullOrWhiteSpace(sp.NhanNoiBat)
                    ? sp.NhanNoiBat.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList()
                    : new List<string>(),
                SelectedSizeIds = existingSizes,
                SelectedColorIds = existingColors,
                MoTa = sp.MoTa,
                BienThes = sp.BienTheSanPhams
                    .OrderBy(b => b.MaMau)
                    .ThenBy(b => b.MaKichCo)
                    .Select(b => new ProductVariantEditViewModel
                    {
                        MaBienThe = b.MaBienThe,
                        MaMau = b.MaMau,
                        TenMau = b.MauSac?.TenMau ?? $"Màu #{b.MaMau}",
                        MaHex = b.MauSac?.MaHex ?? "#111827",
                        MaKichCo = b.MaKichCo,
                        SoKichCo = b.KichCo?.SoKichCo ?? b.MaKichCo.ToString(),
                        MaSKU = b.MaSKU,
                        GiaBan = b.GiaBan,
                        SoLuongTon = b.SoLuongTon,
                        HinhAnh = b.HinhAnh,
                        DaCoHoaDon = b.ChiTietHoaDons != null && b.ChiTietHoaDons.Any()
                    })
                    .ToList()
            };

            await PopulateProductFormLookupsAsync(vm);
            var colorLookup = vm.TatCaMauSac.ToDictionary(m => m.MaMau);
            vm.ColorImages = existingColors
                .OrderBy(cId => cId)
                .Select(cId =>
                {
                    colorLookup.TryGetValue(cId, out var mau);
                    var firstColorImg = sp.BienTheSanPhams
                        .Where(b => b.MaMau == cId && !string.IsNullOrWhiteSpace(b.HinhAnh))
                        .Select(b => b.HinhAnh)
                        .FirstOrDefault();
                    return new ColorImageInputViewModel
                    {
                        MaMau = cId,
                        TenMau = mau?.TenMau ?? $"Màu #{cId}",
                        MaHex = mau?.MaHex ?? "#111827",
                        HinhAnh = firstColorImg
                    };
                })
                .ToList();

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct(ProductFormViewModel model)
        {
            if (model.SelectedSizeIds == null || !model.SelectedSizeIds.Any())
            {
                ModelState.AddModelError("SelectedSizeIds", "Vui lòng tích chọn ít nhất 1 Kích cỡ (Size giày).");
            }

            if (model.SelectedColorIds == null || !model.SelectedColorIds.Any())
            {
                ModelState.AddModelError("SelectedColorIds", "Vui lòng tích chọn ít nhất 1 Màu sắc cho sản phẩm.");
            }

            var selectedSizes = (model.SelectedSizeIds ?? new List<int>()).Distinct().ToHashSet();
            var selectedColors = (model.SelectedColorIds ?? new List<int>()).Distinct().ToHashSet();

            var sp = await _context.SanPhams
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.ChiTietHoaDons)
                .FirstOrDefaultAsync(s => s.MaSanPham == model.MaSanPham);

            if (sp == null)
            {
                return NotFound();
            }

            // Lọc & kiểm tra hợp lệ các biến thể được gửi lên từ bảng chi tiết
            var submittedVariants = new Dictionary<(int MaMau, int MaKichCo), ProductVariantEditViewModel>();
            if (model.BienThes != null)
            {
                for (int i = 0; i < model.BienThes.Count; i++)
                {
                    var item = model.BienThes[i];
                    if (!selectedColors.Contains(item.MaMau) || !selectedSizes.Contains(item.MaKichCo))
                    {
                        continue;
                    }

                    if (item.GiaBan < 10000 || item.GiaBan > 100000000)
                    {
                        ModelState.AddModelError($"BienThes[{i}].GiaBan", $"Giá bán cho biến thể (Màu #{item.MaMau} - Size #{item.MaKichCo}) phải từ 10,000₫ đến 100,000,000₫.");
                    }

                    if (item.SoLuongTon < 0 || item.SoLuongTon > 100000)
                    {
                        ModelState.AddModelError($"BienThes[{i}].SoLuongTon", $"Số lượng tồn kho cho biến thể phải từ 0 đến 100,000.");
                    }

                    var normalizedSku = string.IsNullOrWhiteSpace(item.MaSKU)
                        ? $"SP{sp.MaSanPham}-M{item.MaMau}-S{item.MaKichCo}"
                        : item.MaSKU.Trim();
                    item.MaSKU = normalizedSku;

                    submittedVariants[(item.MaMau, item.MaKichCo)] = item;
                }
            }

            // Kiểm tra trùng lặp Mã SKU giữa các biến thể đang giữ/thêm mới và trong toàn bộ CSDL
            var fallbackStock = model.TrangThaiHang == "HetHang" ? 0 : Math.Max(0, model.SoLuongTonMoiBienThe);
            var targetSkus = new Dictionary<string, (int MaMau, int MaKichCo)>(StringComparer.OrdinalIgnoreCase);

            foreach (var colorId in selectedColors)
            {
                foreach (var sizeId in selectedSizes)
                {
                    string sku = submittedVariants.TryGetValue((colorId, sizeId), out var row) && !string.IsNullOrWhiteSpace(row.MaSKU)
                        ? row.MaSKU!
                        : $"SP{sp.MaSanPham}-M{colorId}-S{sizeId}";

                    if (!targetSkus.TryAdd(sku, (colorId, sizeId)))
                    {
                        ModelState.AddModelError("", $"Mã SKU '{sku}' đang bị trùng lặp giữa hai biến thể trong sản phẩm này.");
                    }
                }
            }

            if (targetSkus.Any())
            {
                var skuList = targetSkus.Keys.ToList();
                // Các biến thể cũ đã bỏ chọn nhưng vẫn giữ lại do có ChiTietHoaDon
                var retainedInactiveSkus = sp.BienTheSanPhams
                    .Where(b => !(selectedColors.Contains(b.MaMau) && selectedSizes.Contains(b.MaKichCo))
                                && b.ChiTietHoaDons != null && b.ChiTietHoaDons.Any()
                                && !string.IsNullOrWhiteSpace(b.MaSKU))
                    .Select(b => b.MaSKU!)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var sku in skuList)
                {
                    if (retainedInactiveSkus.Contains(sku))
                    {
                        ModelState.AddModelError("", $"Mã SKU '{sku}' đang thuộc một biến thể cũ có lịch sử hóa đơn của sản phẩm này.");
                    }
                }

                var externalDuplicateSkus = await _context.BienTheSanPhams
                    .Where(b => b.MaSanPham != sp.MaSanPham && b.MaSKU != null && skuList.Contains(b.MaSKU))
                    .Select(b => b.MaSKU!)
                    .ToListAsync();

                foreach (var dupSku in externalDuplicateSkus)
                {
                    ModelState.AddModelError("", $"Mã SKU '{dupSku}' đã tồn tại ở một sản phẩm khác trong hệ thống.");
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateProductFormLookupsAsync(model);
                var colorMap = model.TatCaMauSac.ToDictionary(m => m.MaMau);
                var sizeMap = model.TatCaKichCo.ToDictionary(k => k.MaKichCo);

                if (model.BienThes == null || !model.BienThes.Any())
                {
                    model.BienThes = new List<ProductVariantEditViewModel>();
                    foreach (var colorId in selectedColors.OrderBy(x => x))
                    {
                        foreach (var sizeId in selectedSizes.OrderBy(x => x))
                        {
                            var existing = sp.BienTheSanPhams.FirstOrDefault(b => b.MaMau == colorId && b.MaKichCo == sizeId);
                            colorMap.TryGetValue(colorId, out var mau);
                            sizeMap.TryGetValue(sizeId, out var kc);
                            model.BienThes.Add(new ProductVariantEditViewModel
                            {
                                MaBienThe = existing?.MaBienThe ?? 0,
                                MaMau = colorId,
                                TenMau = mau?.TenMau ?? $"Màu #{colorId}",
                                MaHex = mau?.MaHex ?? "#111827",
                                MaKichCo = sizeId,
                                SoKichCo = kc?.SoKichCo ?? sizeId.ToString(),
                                MaSKU = existing?.MaSKU ?? $"SP{sp.MaSanPham}-M{colorId}-S{sizeId}",
                                GiaBan = existing?.GiaBan ?? model.GiaBanMacDinh,
                                SoLuongTon = existing?.SoLuongTon ?? fallbackStock,
                                DaCoHoaDon = existing?.ChiTietHoaDons != null && existing.ChiTietHoaDons.Any()
                            });
                        }
                    }
                }
                else
                {
                    foreach (var bt in model.BienThes)
                    {
                        if (colorMap.TryGetValue(bt.MaMau, out var mau))
                        {
                            bt.TenMau = mau.TenMau;
                            bt.MaHex = mau.MaHex ?? "#111827";
                        }
                        if (sizeMap.TryGetValue(bt.MaKichCo, out var kc))
                        {
                            bt.SoKichCo = kc.SoKichCo;
                        }
                    }
                }

                if (model.ColorImages != null)
                {
                    foreach (var ci in model.ColorImages)
                    {
                        if (colorMap.TryGetValue(ci.MaMau, out var mau))
                        {
                            ci.TenMau = mau.TenMau;
                            ci.MaHex = mau.MaHex ?? "#111827";
                        }
                    }
                }

                return View(model);
            }

            // Nếu có upload ảnh mới thì lưu file mới vào wwwroot/uploads/products
            if (model.HinhAnhFile != null && model.HinhAnhFile.Length > 0)
            {
                sp.HinhAnh = await SaveUploadedImageAsync(model.HinhAnhFile);
            }
            else if (!string.IsNullOrWhiteSpace(model.HinhAnhHienTai))
            {
                sp.HinhAnh = model.HinhAnhHienTai.Trim();
            }

            // Xử lý ảnh upload hoặc URL theo từng Màu sắc (áp dụng cho các biến thể cùng màu)
            var colorUploadedImages = new Dictionary<int, string>();
            var colorUrlImages = new Dictionary<int, string>();
            if (model.ColorImages != null)
            {
                foreach (var ci in model.ColorImages)
                {
                    if (!selectedColors.Contains(ci.MaMau)) continue;

                    if (ci.HinhAnhFile != null && ci.HinhAnhFile.Length > 0)
                    {
                        colorUploadedImages[ci.MaMau] = await SaveUploadedImageAsync(ci.HinhAnhFile);
                    }
                    else if (!string.IsNullOrWhiteSpace(ci.HinhAnh))
                    {
                        colorUrlImages[ci.MaMau] = ci.HinhAnh.Trim();
                    }
                }
            }

            // Xử lý upload file ảnh riêng cho từng biến thể nếu có
            var variantUploadedImages = new Dictionary<(int MaMau, int MaKichCo), string>();
            foreach (var kv in submittedVariants)
            {
                if (kv.Value.HinhAnhFile != null && kv.Value.HinhAnhFile.Length > 0)
                {
                    variantUploadedImages[kv.Key] = await SaveUploadedImageAsync(kv.Value.HinhAnhFile);
                }
            }

            string? ResolveVariantImage(int colorId, int sizeId, ProductVariantEditViewModel? submittedRow)
            {
                if (variantUploadedImages.TryGetValue((colorId, sizeId), out var varFileImg))
                {
                    return varFileImg;
                }
                if (colorUploadedImages.TryGetValue(colorId, out var colFileImg))
                {
                    return colFileImg;
                }
                if (submittedRow != null && !string.IsNullOrWhiteSpace(submittedRow.HinhAnh))
                {
                    return submittedRow.HinhAnh.Trim();
                }
                if (colorUrlImages.TryGetValue(colorId, out var colUrlImg))
                {
                    return colUrlImg;
                }
                return null;
            }

            sp.TenSanPham = model.TenSanPham.Trim();
            sp.MaDanhMuc = model.MaDanhMuc;
            sp.ThuongHieu = model.ThuongHieu.Trim();
            sp.GiaGoc = model.GiaGoc;
            sp.GioiTinh = model.GioiTinh;
            sp.NhanNoiBat = model.NhanNoiBatList != null && model.NhanNoiBatList.Any()
                ? string.Join(",", model.NhanNoiBatList)
                : null;
            sp.MoTa = model.MoTa?.Trim();

            int activeVariantCount = 0;

            // Cập nhật hoặc xóa các biến thể hiện có (ưu tiên giá bán, tồn kho & hình ảnh riêng từng biến thể)
            foreach (var existingBt in sp.BienTheSanPhams.ToList())
            {
                bool keep = selectedColors.Contains(existingBt.MaMau) && selectedSizes.Contains(existingBt.MaKichCo);
                if (keep)
                {
                    if (submittedVariants.TryGetValue((existingBt.MaMau, existingBt.MaKichCo), out var row))
                    {
                        existingBt.GiaBan = row.GiaBan;
                        existingBt.SoLuongTon = row.SoLuongTon;
                        existingBt.MaSKU = string.IsNullOrWhiteSpace(row.MaSKU)
                            ? $"SP{sp.MaSanPham}-M{existingBt.MaMau}-S{existingBt.MaKichCo}"
                            : row.MaSKU.Trim();
                        existingBt.HinhAnh = ResolveVariantImage(existingBt.MaMau, existingBt.MaKichCo, row);
                    }
                    else
                    {
                        existingBt.GiaBan = model.GiaBanMacDinh;
                        existingBt.SoLuongTon = fallbackStock;
                        existingBt.HinhAnh = ResolveVariantImage(existingBt.MaMau, existingBt.MaKichCo, null) ?? existingBt.HinhAnh;
                    }
                    activeVariantCount++;
                }
                else
                {
                    // Nếu biến thể chưa từng phát sinh trong ChiTietHoaDon thì xóa, nếu đã có trong hóa đơn thì đặt tồn kho = 0
                    if (existingBt.ChiTietHoaDons == null || !existingBt.ChiTietHoaDons.Any())
                    {
                        _context.BienTheSanPhams.Remove(existingBt);
                    }
                    else
                    {
                        existingBt.SoLuongTon = 0;
                    }
                }
            }

            // Thêm mới các tổ hợp Màu x Size chưa có
            foreach (var colorId in selectedColors.OrderBy(x => x))
            {
                foreach (var sizeId in selectedSizes.OrderBy(x => x))
                {
                    bool exists = sp.BienTheSanPhams.Any(b => b.MaMau == colorId && b.MaKichCo == sizeId);
                    if (!exists)
                    {
                        bool hasSubmitted = submittedVariants.TryGetValue((colorId, sizeId), out var row);
                        _context.BienTheSanPhams.Add(new BienTheSanPham
                        {
                            MaSanPham = sp.MaSanPham,
                            MaMau = colorId,
                            MaKichCo = sizeId,
                            GiaBan = hasSubmitted ? row!.GiaBan : model.GiaBanMacDinh,
                            SoLuongTon = hasSubmitted ? row!.SoLuongTon : fallbackStock,
                            MaSKU = hasSubmitted && !string.IsNullOrWhiteSpace(row!.MaSKU)
                                ? row.MaSKU.Trim()
                                : $"SP{sp.MaSanPham}-M{colorId}-S{sizeId}",
                            HinhAnh = ResolveVariantImage(colorId, sizeId, row)
                        });
                        activeVariantCount++;
                    }
                }
            }

            await _context.SaveChangesAsync();
            TempData["ToastSuccess"] = $"Đã cập nhật sản phẩm '{sp.TenSanPham}' cùng {activeVariantCount} biến thể thành công!";
            return RedirectToAction(nameof(Products));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var sp = await _context.SanPhams
                .Include(s => s.BienTheSanPhams)
                    .ThenInclude(b => b.ChiTietHoaDons)
                .FirstOrDefaultAsync(s => s.MaSanPham == id);

            if (sp == null)
            {
                TempData["ToastWarning"] = "Không tìm thấy sản phẩm cần xóa.";
                return RedirectToAction(nameof(Products));
            }

            bool hasOrderHistory = sp.BienTheSanPhams.Any(b => b.ChiTietHoaDons != null && b.ChiTietHoaDons.Any());
            if (hasOrderHistory)
            {
                TempData["ToastWarning"] = $"Không thể xóa sản phẩm '{sp.TenSanPham}' vì đã có lịch sử giao dịch trong Hóa đơn khách hàng! Bạn có thể Sửa trạng thái thành 'Tạm hết hàng'.";
                return RedirectToAction(nameof(Products));
            }

            _context.SanPhams.Remove(sp);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã xóa sản phẩm '{sp.TenSanPham}' khỏi hệ thống.";
            return RedirectToAction(nameof(Products));
        }

        private async Task<string> SaveUploadedImageAsync(IFormFile file)
        {
            var uploadFolder = Path.Combine(_env.WebRootPath, "uploads", "products");
            if (!Directory.Exists(uploadFolder))
            {
                Directory.CreateDirectory(uploadFolder);
            }

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext))
            {
                ext = ".jpg";
            }

            var uniqueName = $"shoe_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}"[..28] + ext.ToLowerInvariant();
            var filePath = Path.Combine(uploadFolder, uniqueName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return $"/uploads/products/{uniqueName}";
        }

        // =====================================================================
        // 3. QUẢN LÝ ĐƠN HÀNG (ORDERS)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> Orders(string? trangThai, string? tuKhoa, int page = 1)
        {
            const int pageSize = 8;

            var statusCounts = await _context.HoaDons
                .GroupBy(h => h.TrangThai)
                .Select(g => new { TrangThai = g.Key, Count = g.Count() })
                .ToListAsync();

            var query = _context.HoaDons
                .Include(h => h.KhachHang)
                .Include(h => h.QuanTriVien)
                .Include(h => h.KhuyenMai)
                .Include(h => h.ChiTietHoaDons)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(h => h.TrangThai == trangThai);
            }

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var kw = tuKhoa.Trim();
                query = query.Where(h =>
                    h.TenNguoiNhan.Contains(kw) ||
                    h.SDTNguoiNhan.Contains(kw) ||
                    h.MaHoaDon.ToString() == kw);
            }

            int totalItems = await query.CountAsync();
            int totalPages = totalItems <= 0 ? 1 : (int)Math.Ceiling((double)totalItems / pageSize);
            page = Math.Clamp(page, 1, totalPages);

            var orders = totalItems == 0
                ? new List<HoaDon>()
                : await query
                    .OrderByDescending(h => h.NgayLap)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

            var vm = new AdminOrderListViewModel
            {
                Orders = orders,
                TrangThai = trangThai,
                TuKhoa = tuKhoa,
                TotalAllOrders = statusCounts.Sum(x => x.Count),
                CountChoXacNhan = statusCounts.FirstOrDefault(x => x.TrangThai == "Chờ xác nhận")?.Count ?? 0,
                CountDangGiao = statusCounts.FirstOrDefault(x => x.TrangThai == "Đang giao")?.Count ?? 0,
                CountHoanThanh = statusCounts.FirstOrDefault(x => x.TrangThai == "Hoàn thành")?.Count ?? 0,
                CountDaHuy = statusCounts.FirstOrDefault(x => x.TrangThai == "Đã hủy")?.Count ?? 0,
                Pagination = new AdminPaginationViewModel
                {
                    ActionName = nameof(Orders),
                    CurrentPage = page,
                    PageSize = pageSize,
                    TotalItems = totalItems,
                    ItemLabel = "đơn hàng",
                    RouteValues = new Dictionary<string, string?>
                    {
                        ["trangThai"] = trangThai,
                        ["tuKhoa"] = tuKhoa
                    }
                }
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> OrderDetail(int id)
        {
            var hoaDon = await _context.HoaDons
                .Include(h => h.KhachHang)
                .Include(h => h.QuanTriVien)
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
                .FirstOrDefaultAsync(h => h.MaHoaDon == id);

            if (hoaDon == null)
            {
                return NotFound();
            }

            return View(hoaDon);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(
            int maHoaDon,
            string trangThaiMoi,
            string? returnToDetail,
            string? trangThaiFilter = null,
            string? tuKhoa = null,
            int? page = null)
        {
            var hoaDon = await _context.HoaDons
                .Include(h => h.ChiTietHoaDons)
                    .ThenInclude(ct => ct.BienTheSanPham)
                .FirstOrDefaultAsync(h => h.MaHoaDon == maHoaDon);

            if (hoaDon == null)
            {
                TempData["ToastWarning"] = "Không tìm thấy đơn hàng cần cập nhật.";
                return RedirectToAction(nameof(Orders), new { trangThai = trangThaiFilter, tuKhoa, page });
            }

            var trangThaiCu = hoaDon.TrangThai;

            // Nếu chuyển sang "Đã hủy" từ trạng thái khác, hoàn trả lại số lượng tồn kho cho biến thể
            if (trangThaiMoi == "Đã hủy" && trangThaiCu != "Đã hủy")
            {
                foreach (var ct in hoaDon.ChiTietHoaDons)
                {
                    if (ct.BienTheSanPham != null)
                    {
                        ct.BienTheSanPham.SoLuongTon += ct.SoLuong;
                    }
                }
            }
            // Nếu khôi phục đơn từ "Đã hủy" sang trạng thái hoạt động, trừ lại tồn kho
            else if (trangThaiCu == "Đã hủy" && trangThaiMoi != "Đã hủy")
            {
                foreach (var ct in hoaDon.ChiTietHoaDons)
                {
                    if (ct.BienTheSanPham != null)
                    {
                        ct.BienTheSanPham.SoLuongTon = Math.Max(0, ct.BienTheSanPham.SoLuongTon - ct.SoLuong);
                    }
                }
            }

            hoaDon.TrangThai = trangThaiMoi;
            hoaDon.MaAdmin = HttpContext.Session.GetInt32("AdminId");

            await _context.SaveChangesAsync();
            TempData["ToastSuccess"] = $"Đã cập nhật trạng thái đơn hàng #{hoaDon.MaHoaDon} thành '{trangThaiMoi}'!";

            if (!string.IsNullOrEmpty(returnToDetail))
            {
                return RedirectToAction(nameof(OrderDetail), new { id = maHoaDon });
            }
            return RedirectToAction(nameof(Orders), new { trangThai = trangThaiFilter, tuKhoa, page });
        }

        // =====================================================================
        // 4. QUẢN LÝ KHUYẾN MÃI (PROMOTIONS)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> Promotions()
        {
            var promos = await _context.KhuyenMais
                .Include(k => k.HoaDons)
                .OrderByDescending(k => k.MaKM)
                .ToListAsync();

            return View(promos);
        }

        [HttpGet]
        public IActionResult CreatePromotion()
        {
            return View(new PromotionFormViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePromotion(PromotionFormViewModel model)
        {
            if (model.NgayKetThuc < model.NgayBatDau)
            {
                ModelState.AddModelError("NgayKetThuc", "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");
            }

            var normalizedCode = model.MaCode?.Trim().ToUpperInvariant() ?? "";
            if (await _context.KhuyenMais.AnyAsync(k => k.MaCode.ToUpper() == normalizedCode))
            {
                ModelState.AddModelError("MaCode", $"Mã khuyến mãi '{normalizedCode}' đã tồn tại trong hệ thống.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var km = new KhuyenMai
            {
                MaCode = normalizedCode,
                TenChuongTrinh = model.TenChuongTrinh.Trim(),
                PhanTramGiam = model.PhanTramGiam,
                NgayBatDau = model.NgayBatDau,
                NgayKetThuc = model.NgayKetThuc,
                TrangThai = model.TrangThai
            };

            _context.KhuyenMais.Add(km);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã tạo mã khuyến mãi '{km.MaCode}' (-{km.PhanTramGiam}%) thành công!";
            return RedirectToAction(nameof(Promotions));
        }

        [HttpGet]
        public async Task<IActionResult> EditPromotion(int id)
        {
            var km = await _context.KhuyenMais.FindAsync(id);
            if (km == null)
            {
                return NotFound();
            }

            var vm = new PromotionFormViewModel
            {
                MaKM = km.MaKM,
                MaCode = km.MaCode,
                TenChuongTrinh = km.TenChuongTrinh,
                PhanTramGiam = km.PhanTramGiam,
                NgayBatDau = km.NgayBatDau,
                NgayKetThuc = km.NgayKetThuc,
                TrangThai = km.TrangThai
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPromotion(PromotionFormViewModel model)
        {
            if (model.NgayKetThuc < model.NgayBatDau)
            {
                ModelState.AddModelError("NgayKetThuc", "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");
            }

            var normalizedCode = model.MaCode?.Trim().ToUpperInvariant() ?? "";
            if (await _context.KhuyenMais.AnyAsync(k => k.MaCode.ToUpper() == normalizedCode && k.MaKM != model.MaKM))
            {
                ModelState.AddModelError("MaCode", $"Mã khuyến mãi '{normalizedCode}' đã được sử dụng bởi chương trình khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var km = await _context.KhuyenMais.FindAsync(model.MaKM);
            if (km == null)
            {
                return NotFound();
            }

            km.MaCode = normalizedCode;
            km.TenChuongTrinh = model.TenChuongTrinh.Trim();
            km.PhanTramGiam = model.PhanTramGiam;
            km.NgayBatDau = model.NgayBatDau;
            km.NgayKetThuc = model.NgayKetThuc;
            km.TrangThai = model.TrangThai;

            await _context.SaveChangesAsync();
            TempData["ToastSuccess"] = $"Đã cập nhật mã khuyến mãi '{km.MaCode}' thành công!";
            return RedirectToAction(nameof(Promotions));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePromotion(int id)
        {
            var km = await _context.KhuyenMais
                .Include(k => k.HoaDons)
                .FirstOrDefaultAsync(k => k.MaKM == id);

            if (km == null)
            {
                TempData["ToastWarning"] = "Không tìm thấy mã khuyến mãi cần xóa.";
                return RedirectToAction(nameof(Promotions));
            }

            if (km.HoaDons.Any())
            {
                km.TrangThai = false;
                await _context.SaveChangesAsync();
                TempData["ToastWarning"] = $"Mã '{km.MaCode}' đã được áp dụng trong {km.HoaDons.Count} hóa đơn nên không thể xóa vĩnh viễn. Hệ thống đã chuyển sang trạng thái Ngừng kích hoạt.";
                return RedirectToAction(nameof(Promotions));
            }

            _context.KhuyenMais.Remove(km);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã xóa mã khuyến mãi '{km.MaCode}' thành công!";
            return RedirectToAction(nameof(Promotions));
        }

        // =====================================================================
        // 6. QUẢN LÝ KHÁCH HÀNG (CUSTOMERS)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> Customers(string? tuKhoa, int page = 1)
        {
            const int pageSize = 10;

            var query = _context.KhachHangs.AsQueryable();

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var kw = tuKhoa.Trim();
                query = query.Where(k =>
                    k.HoTen.Contains(kw) ||
                    k.Email.Contains(kw) ||
                    k.SoDienThoai.Contains(kw) ||
                    (k.DiaChi != null && k.DiaChi.Contains(kw)) ||
                    k.MaKhachHang.ToString() == kw);
            }

            int totalItems = await query.CountAsync();
            int totalPages = totalItems <= 0 ? 1 : (int)Math.Ceiling((double)totalItems / pageSize);
            page = Math.Clamp(page, 1, totalPages);

            var customers = totalItems == 0
                ? new List<CustomerListItemViewModel>()
                : await query
                    .OrderByDescending(k => k.NgayTao)
                    .ThenByDescending(k => k.MaKhachHang)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(k => new CustomerListItemViewModel
                    {
                        MaKhachHang = k.MaKhachHang,
                        HoTen = k.HoTen,
                        Email = k.Email,
                        SoDienThoai = k.SoDienThoai,
                        DiaChi = k.DiaChi,
                        NgayTao = k.NgayTao,
                        TongSoDon = k.HoaDons.Count(),
                        SoDonHoanThanh = k.HoaDons.Count(h => h.TrangThai == "Hoàn thành"),
                        SoDonDaHuy = k.HoaDons.Count(h => h.TrangThai == "Đã hủy"),
                        TongChiTieu = k.HoaDons
                            .Where(h => h.TrangThai != "Đã hủy")
                            .Sum(h => (decimal?)h.TongTien) ?? 0m,
                        NgayDatGanNhat = k.HoaDons
                            .OrderByDescending(h => h.NgayLap)
                            .Select(h => (DateTime?)h.NgayLap)
                            .FirstOrDefault()
                    })
                    .ToListAsync();

            var vm = new AdminCustomerListViewModel
            {
                Customers = customers,
                TuKhoa = tuKhoa,
                TongKhachHangHeThong = await _context.KhachHangs.CountAsync(),
                TongDonTuKhachThanhVien = await _context.HoaDons.CountAsync(h => h.MaKhachHang != null),
                TongChiTieuHeThong = await _context.HoaDons
                    .Where(h => h.MaKhachHang != null && h.TrangThai != "Đã hủy")
                    .SumAsync(h => (decimal?)h.TongTien) ?? 0m,
                Pagination = new AdminPaginationViewModel
                {
                    ActionName = nameof(Customers),
                    CurrentPage = page,
                    PageSize = pageSize,
                    TotalItems = totalItems,
                    ItemLabel = "khách hàng",
                    RouteValues = new Dictionary<string, string?>
                    {
                        ["tuKhoa"] = tuKhoa
                    }
                }
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> CustomerDetail(int id)
        {
            var kh = await _context.KhachHangs
                .Include(k => k.HoaDons)
                    .ThenInclude(h => h.KhuyenMai)
                .Include(k => k.HoaDons)
                    .ThenInclude(h => h.ChiTietHoaDons)
                .FirstOrDefaultAsync(k => k.MaKhachHang == id);

            if (kh == null)
            {
                return NotFound();
            }

            var orders = kh.HoaDons
                .OrderByDescending(h => h.NgayLap)
                .ToList();

            var vm = new CustomerDetailViewModel
            {
                KhachHang = kh,
                TongSoDon = orders.Count,
                SoDonHoanThanh = orders.Count(h => h.TrangThai == "Hoàn thành"),
                SoDonDaHuy = orders.Count(h => h.TrangThai == "Đã hủy"),
                TongChiTieu = orders.Where(h => h.TrangThai != "Đã hủy").Sum(h => h.TongTien),
                LichSuDonHang = orders
            };

            return View(vm);
        }

        // =====================================================================
        // 7. QUẢN LÝ NHÂN VIÊN & PHÂN QUYỀN (STAFF / QUANTRIVIEN)
        // =====================================================================
        [HttpGet]
        public async Task<IActionResult> Staff(string? tuKhoa, string? vaiTro)
        {
            var currentAdmin = await GetCurrentAdminAsync();
            bool isSuperAdmin = currentAdmin != null
                && currentAdmin.TrangThai
                && string.Equals(currentAdmin.VaiTro, "SuperAdmin", StringComparison.OrdinalIgnoreCase);

            var allAdmins = _context.QuanTriViens.AsQueryable();

            int tongTaiKhoan = await allAdmins.CountAsync();
            int soSuperAdmin = await allAdmins.CountAsync(q => q.VaiTro == "SuperAdmin");
            int soNhanVien = await allAdmins.CountAsync(q => q.VaiTro == "NhanVien");
            int soDangHoatDong = await allAdmins.CountAsync(q => q.TrangThai);
            int soBiKhoa = await allAdmins.CountAsync(q => !q.TrangThai);

            var query = _context.QuanTriViens.AsQueryable();

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var kw = tuKhoa.Trim();
                query = query.Where(q =>
                    q.TenDangNhap.Contains(kw) ||
                    q.HoTen.Contains(kw) ||
                    (q.Email != null && q.Email.Contains(kw)) ||
                    (q.SoDienThoai != null && q.SoDienThoai.Contains(kw)));
            }

            if (!string.IsNullOrWhiteSpace(vaiTro))
            {
                query = query.Where(q => q.VaiTro == vaiTro);
            }

            var staffMembers = await query
                .OrderBy(q => q.VaiTro == "SuperAdmin" ? 0 : 1)
                .ThenBy(q => q.MaAdmin)
                .Select(q => new StaffListItemViewModel
                {
                    MaAdmin = q.MaAdmin,
                    TenDangNhap = q.TenDangNhap,
                    HoTen = q.HoTen,
                    Email = q.Email,
                    SoDienThoai = q.SoDienThoai,
                    VaiTro = q.VaiTro,
                    TrangThai = q.TrangThai,
                    NgayTao = q.NgayTao,
                    SoDonDaDuyet = q.HoaDons.Count()
                })
                .ToListAsync();

            var vm = new AdminStaffListViewModel
            {
                StaffMembers = staffMembers,
                IsCurrentSuperAdmin = isSuperAdmin,
                CurrentAdminId = currentAdmin?.MaAdmin ?? 0,
                TuKhoa = tuKhoa,
                VaiTroFilter = vaiTro,
                TongTaiKhoan = tongTaiKhoan,
                SoSuperAdmin = soSuperAdmin,
                SoNhanVien = soNhanVien,
                SoDangHoatDong = soDangHoatDong,
                SoBiKhoa = soBiKhoa
            };

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> CreateStaff()
        {
            if (!await IsCurrentSuperAdminAsync())
            {
                TempData["ToastWarning"] = "Truy cập bị từ chối! Chỉ tài khoản SuperAdmin mới có quyền thêm nhân viên mới.";
                return RedirectToAction(nameof(Staff));
            }

            return View(new CreateStaffViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStaff(CreateStaffViewModel model)
        {
            if (!await IsCurrentSuperAdminAsync())
            {
                TempData["ToastWarning"] = "Truy cập bị từ chối! Chỉ tài khoản SuperAdmin mới có quyền thêm nhân viên mới.";
                return RedirectToAction(nameof(Staff));
            }

            var normalizedUsername = model.TenDangNhap?.Trim() ?? string.Empty;
            var normalizedEmail = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();

            if (!string.IsNullOrEmpty(normalizedUsername) &&
                await _context.QuanTriViens.AnyAsync(q => q.TenDangNhap.ToLower() == normalizedUsername.ToLower()))
            {
                ModelState.AddModelError(nameof(model.TenDangNhap), $"Tên đăng nhập '{normalizedUsername}' đã tồn tại trên hệ thống.");
            }

            if (!string.IsNullOrEmpty(normalizedEmail) &&
                await _context.QuanTriViens.AnyAsync(q => q.Email != null && q.Email.ToLower() == normalizedEmail.ToLower()))
            {
                ModelState.AddModelError(nameof(model.Email), $"Email '{normalizedEmail}' đã được sử dụng bởi một tài khoản quản trị khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var staff = new QuanTriVien
            {
                TenDangNhap = normalizedUsername,
                HoTen = model.HoTen.Trim(),
                Email = normalizedEmail,
                SoDienThoai = string.IsNullOrWhiteSpace(model.SoDienThoai) ? null : model.SoDienThoai.Trim(),
                VaiTro = "NhanVien",
                TrangThai = model.TrangThai,
                NgayTao = DateTime.Now
            };
            staff.MatKhau = _adminHasher.HashPassword(staff, model.MatKhau);

            _context.QuanTriViens.Add(staff);
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = $"Đã thêm tài khoản nhân viên '{staff.HoTen}' (@{staff.TenDangNhap}) thành công!";
            return RedirectToAction(nameof(Staff));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStaffStatus(int id)
        {
            var currentAdmin = await GetCurrentAdminAsync();
            if (currentAdmin == null || !currentAdmin.TrangThai || !string.Equals(currentAdmin.VaiTro, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ToastWarning"] = "Truy cập bị từ chối! Chỉ tài khoản SuperAdmin mới có quyền khóa hoặc mở khóa nhân viên.";
                return RedirectToAction(nameof(Staff));
            }

            var target = await _context.QuanTriViens.FindAsync(id);
            if (target == null)
            {
                TempData["ToastWarning"] = "Không tìm thấy tài khoản nhân viên cần cập nhật.";
                return RedirectToAction(nameof(Staff));
            }

            if (target.MaAdmin == currentAdmin.MaAdmin || !string.Equals(target.VaiTro, "NhanVien", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ToastWarning"] = "Không thể khóa hoặc mở khóa tài khoản SuperAdmin! Chỉ được phép thao tác trên tài khoản NhanVien.";
                return RedirectToAction(nameof(Staff));
            }

            target.TrangThai = !target.TrangThai;
            await _context.SaveChangesAsync();

            TempData["ToastSuccess"] = target.TrangThai
                ? $"Đã mở khóa tài khoản nhân viên '{target.HoTen}' (@{target.TenDangNhap})."
                : $"Đã khóa tài khoản nhân viên '{target.HoTen}' (@{target.TenDangNhap}).";

            return RedirectToAction(nameof(Staff));
        }
    }
}
