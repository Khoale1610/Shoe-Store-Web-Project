using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using QL_ShopGiay.Models.Entities;

namespace QL_ShopGiay.Models.ViewModels
{
    // 1. ViewModel Thống kê & Dashboard Admin
    public class AdminDashboardViewModel
    {
        public decimal TongDoanhThu { get; set; }
        public decimal DoanhThuHoanThanh { get; set; }
        public int TongDonHang { get; set; }
        public int DonChoXacNhan { get; set; }
        public int DonDangGiao { get; set; }
        public int DonHoanThanh { get; set; }
        public int DonDaHuy { get; set; }
        public int TongSanPham { get; set; }
        public int TongKhachHang { get; set; }
        public int SoBienTheSapHetHang { get; set; }

        // Dữ liệu biểu đồ Chart.js theo ngày (7 ngày gần nhất)
        public List<string> NhanNgay { get; set; } = new();
        public List<decimal> DoanhThuTheoNgay { get; set; } = new();

        // Dữ liệu biểu đồ Chart.js theo tháng (12 tháng)
        public List<string> NhanThang { get; set; } = new();
        public List<decimal> DoanhThuTheoThang { get; set; } = new();

        // Top sản phẩm bán chạy nhất
        public List<TopSellingProductDto> TopSanPhamBanChay { get; set; } = new();

        // Danh sách biến thể sắp hết hàng (SoLuongTon <= 8)
        public List<BienTheSanPham> BienTheSapHetHang { get; set; } = new();

        // Đơn hàng mới nhất
        public List<HoaDon> DonHangMoiNhat { get; set; } = new();
    }

    public class TopSellingProductDto
    {
        public int MaSanPham { get; set; }
        public string TenSanPham { get; set; } = string.Empty;
        public string ThuongHieu { get; set; } = string.Empty;
        public string HinhAnh { get; set; } = string.Empty;
        public string TenDanhMuc { get; set; } = string.Empty;
        public int TongSoLuongBan { get; set; }
        public decimal TongDoanhThu { get; set; }
    }

    // 2. ViewModel Thêm/Sửa Loại sản phẩm (DanhMuc)
    public class CategoryFormViewModel
    {
        public int MaDanhMuc { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên loại sản phẩm (danh mục)")]
        [StringLength(100, ErrorMessage = "Tên loại sản phẩm không vượt quá 100 ký tự")]
        public string TenDanhMuc { get; set; } = string.Empty;

        public int? MaDanhMucCha { get; set; }

        [StringLength(255, ErrorMessage = "Mô tả không vượt quá 255 ký tự")]
        public string? MoTa { get; set; }

        public List<DanhMuc> DanhSachDanhMucCha { get; set; } = new();
    }

    // 3. ViewModel Thêm/Sửa Sản phẩm (SanPham + BienTheSanPham)
    public class ProductFormViewModel
    {
        public int MaSanPham { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên giày")]
        [StringLength(150, ErrorMessage = "Tên giày không vượt quá 150 ký tự")]
        public string TenSanPham { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn loại sản phẩm (danh mục)")]
        public int MaDanhMuc { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên thương hiệu")]
        [StringLength(50)]
        public string ThuongHieu { get; set; } = "Nike";

        [Required(ErrorMessage = "Vui lòng nhập giá gốc niêm yết")]
        [Range(10000, 100000000, ErrorMessage = "Giá gốc phải từ 10,000₫ trở lên")]
        public decimal GiaGoc { get; set; } = 2500000;

        [Required(ErrorMessage = "Vui lòng nhập giá bán thực tế cho các biến thể")]
        [Range(10000, 100000000, ErrorMessage = "Giá bán phải từ 10,000₫ trở lên")]
        public decimal GiaBanMacDinh { get; set; } = 2290000;

        [Range(0, 10000, ErrorMessage = "Số lượng tồn kho phải từ 0 đến 10,000")]
        public int SoLuongTonMoiBienThe { get; set; } = 15;

        // Upload file ảnh hoặc giữ đường dẫn ảnh hiện tại
        public IFormFile? HinhAnhFile { get; set; }
        public string? HinhAnhHienTai { get; set; }

        // Radio Button 1: Giới tính (Nam / Nữ / Unisex)
        [Required(ErrorMessage = "Vui lòng chọn giới tính")]
        public string GioiTinh { get; set; } = "Unisex";

        // Radio Button 2: Trạng thái hàng hóa (ConHang / HetHang)
        public string TrangThaiHang { get; set; } = "ConHang";

        // Checkbox 1: Nhãn nổi bật (Moi, BanChay, GiamGia)
        public List<string> NhanNoiBatList { get; set; } = new();

        // Checkbox 2: Chọn nhiều Kích cỡ Size giày (36..44)
        public List<int> SelectedSizeIds { get; set; } = new();

        // Checkbox 3: Chọn nhiều Màu sắc giày
        public List<int> SelectedColorIds { get; set; } = new();

        public string? MoTa { get; set; }

        // Dữ liệu nạp cho Dropdown & Checkbox trên form
        public List<DanhMuc> DanhSachDanhMuc { get; set; } = new();
        public List<KichCo> TatCaKichCo { get; set; } = new();
        public List<MauSac> TatCaMauSac { get; set; } = new();

        // Danh sách biến thể chi tiết (chỉnh sửa riêng Giá bán, Tồn kho & Hình ảnh từng tổ hợp Màu x Size)
        public List<ProductVariantEditViewModel> BienThes { get; set; } = new();

        // Ảnh riêng theo từng Màu sắc (áp dụng nhanh cho tất cả Size cùng màu)
        public List<ColorImageInputViewModel> ColorImages { get; set; } = new();
    }

    public class ColorImageInputViewModel
    {
        public int MaMau { get; set; }
        public string TenMau { get; set; } = string.Empty;
        public string MaHex { get; set; } = "#111827";
        public string? HinhAnh { get; set; }
        public IFormFile? HinhAnhFile { get; set; }
    }

    public class ProductVariantEditViewModel
    {
        public int MaBienThe { get; set; }
        public int MaMau { get; set; }
        public string TenMau { get; set; } = string.Empty;
        public string MaHex { get; set; } = "#111827";
        public int MaKichCo { get; set; }
        public string SoKichCo { get; set; } = string.Empty;

        [StringLength(100, ErrorMessage = "Mã SKU không vượt quá 100 ký tự")]
        public string? MaSKU { get; set; }

        [Range(10000, 100000000, ErrorMessage = "Giá bán biến thể phải từ 10,000₫ đến 100,000,000₫")]
        public decimal GiaBan { get; set; }

        [Range(0, 100000, ErrorMessage = "Tồn kho biến thể phải từ 0 đến 100,000")]
        public int SoLuongTon { get; set; }

        public string? HinhAnh { get; set; }
        public IFormFile? HinhAnhFile { get; set; }

        public bool DaCoHoaDon { get; set; }
    }

    // 4. ViewModel Thêm/Sửa Khuyến mãi (KhuyenMai)
    public class PromotionFormViewModel
    {
        public int MaKM { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã Code giảm giá (VD: SUMMER25)")]
        [StringLength(30, MinimumLength = 3, ErrorMessage = "Mã Code phải từ 3 đến 30 ký tự")]
        [RegularExpression(@"^[A-Za-z0-9_]+$", ErrorMessage = "Mã Code chỉ gồm chữ cái không dấu và chữ số, không chứa khoảng trắng")]
        public string MaCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên chương trình khuyến mãi")]
        [StringLength(100)]
        public string TenChuongTrinh { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập phần trăm giảm giá")]
        [Range(1, 100, ErrorMessage = "Phần trăm giảm giá phải nằm trong khoảng từ 1% đến 100%")]
        public int PhanTramGiam { get; set; } = 10;

        [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu")]
        public DateTime NgayBatDau { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Vui lòng chọn ngày kết thúc")]
        public DateTime NgayKetThuc { get; set; } = DateTime.Today.AddMonths(3);

        public bool TrangThai { get; set; } = true;
    }

    // 5. ViewModel Phân trang dùng chung cho Admin
    public class AdminPaginationViewModel
    {
        public string ActionName { get; set; } = string.Empty;
        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 8;
        public int TotalItems { get; set; }
        public int TotalPages => TotalItems <= 0 ? 1 : (int)Math.Ceiling((double)TotalItems / PageSize);
        public string ItemLabel { get; set; } = "mục";
        public Dictionary<string, string?> RouteValues { get; set; } = new();
    }

    // 6. ViewModel Danh sách Sản phẩm có phân trang
    public class AdminProductListViewModel
    {
        public List<SanPham> Products { get; set; } = new();
        public List<DanhMuc> DanhSachDanhMuc { get; set; } = new();
        public string? TuKhoa { get; set; }
        public int? MaDanhMuc { get; set; }
        public AdminPaginationViewModel Pagination { get; set; } = new();
    }

    // 7. ViewModel Danh sách Đơn hàng có phân trang & đếm trạng thái
    public class AdminOrderListViewModel
    {
        public List<HoaDon> Orders { get; set; } = new();
        public string? TrangThai { get; set; }
        public string? TuKhoa { get; set; }
        public int TotalAllOrders { get; set; }
        public int CountChoXacNhan { get; set; }
        public int CountDangGiao { get; set; }
        public int CountHoanThanh { get; set; }
        public int CountDaHuy { get; set; }
        public AdminPaginationViewModel Pagination { get; set; } = new();
    }

    // 8. ViewModel Quản lý Khách hàng
    public class CustomerListItemViewModel
    {
        public int MaKhachHang { get; set; }
        public string HoTen { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public string? DiaChi { get; set; }
        public DateTime NgayTao { get; set; }
        public int TongSoDon { get; set; }
        public int SoDonHoanThanh { get; set; }
        public int SoDonDaHuy { get; set; }
        public decimal TongChiTieu { get; set; }
        public DateTime? NgayDatGanNhat { get; set; }
    }

    public class AdminCustomerListViewModel
    {
        public List<CustomerListItemViewModel> Customers { get; set; } = new();
        public string? TuKhoa { get; set; }
        public int TongKhachHangHeThong { get; set; }
        public int TongDonTuKhachThanhVien { get; set; }
        public decimal TongChiTieuHeThong { get; set; }
        public AdminPaginationViewModel Pagination { get; set; } = new();
    }

    public class CustomerDetailViewModel
    {
        public KhachHang KhachHang { get; set; } = null!;
        public int TongSoDon { get; set; }
        public int SoDonHoanThanh { get; set; }
        public int SoDonDaHuy { get; set; }
        public decimal TongChiTieu { get; set; }
        public List<HoaDon> LichSuDonHang { get; set; } = new();
    }

    // 9. ViewModel Quản lý Nhân viên & Phân quyền (QuanTriVien)
    public class StaffListItemViewModel
    {
        public int MaAdmin { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? SoDienThoai { get; set; }
        public string VaiTro { get; set; } = "NhanVien";
        public bool TrangThai { get; set; }
        public DateTime NgayTao { get; set; }
        public int SoDonDaDuyet { get; set; }
    }

    public class AdminStaffListViewModel
    {
        public List<StaffListItemViewModel> StaffMembers { get; set; } = new();
        public bool IsCurrentSuperAdmin { get; set; }
        public int CurrentAdminId { get; set; }
        public string? TuKhoa { get; set; }
        public string? VaiTroFilter { get; set; }
        public int TongTaiKhoan { get; set; }
        public int SoSuperAdmin { get; set; }
        public int SoNhanVien { get; set; }
        public int SoDangHoatDong { get; set; }
        public int SoBiKhoa { get; set; }
    }

    public class CreateStaffViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Tên đăng nhập phải từ 3 đến 50 ký tự")]
        [RegularExpression(@"^[A-Za-z0-9_.-]+$", ErrorMessage = "Tên đăng nhập chỉ gồm chữ cái không dấu, số và ký tự _, ., -")]
        public string TenDangNhap { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự")]
        [DataType(DataType.Password)]
        public string MatKhau { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu")]
        [Compare(nameof(MatKhau), ErrorMessage = "Mật khẩu xác nhận không khớp")]
        [DataType(DataType.Password)]
        public string XacNhanMatKhau { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập họ và tên nhân viên")]
        [StringLength(100, ErrorMessage = "Họ tên không vượt quá 100 ký tự")]
        public string HoTen { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        [StringLength(100, ErrorMessage = "Email không vượt quá 100 ký tự")]
        public string? Email { get; set; }

        [StringLength(15, ErrorMessage = "Số điện thoại không vượt quá 15 ký tự")]
        [RegularExpression(@"^(0|\+84)[0-9]{8,12}$", ErrorMessage = "Số điện thoại không hợp lệ")]
        public string? SoDienThoai { get; set; }

        public bool TrangThai { get; set; } = true;
    }
}
