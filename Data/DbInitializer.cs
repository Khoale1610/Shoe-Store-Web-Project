using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace QL_ShopGiay.Data
{
    public static class DbInitializer
    {
        /// <summary>
        /// Tự động kiểm tra và khởi tạo Database QL_ShopGiay + nạp toàn bộ dữ liệu mẫu từ file database.sql
        /// khi người khác clone dự án từ GitHub về máy và chạy lần đầu.
        /// </summary>
        public static void Initialize(IServiceProvider serviceProvider, IWebHostEnvironment env)
        {
            using var scope = serviceProvider.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
            var context = scope.ServiceProvider.GetRequiredService<ShopGiayDbContext>();

            try
            {
                bool needsSeed = false;

                if (!context.Database.CanConnect())
                {
                    logger.LogInformation("Chưa tìm thấy CSDL QL_ShopGiay. Đang tự động khởi tạo từ database.sql...");
                    needsSeed = true;
                }
                else
                {
                    try
                    {
                        // Kiểm tra bảng SanPham đã có dữ liệu chưa hoặc có bị lỗi font không
                        bool hasProducts = context.SanPhams.Any();
                        bool hasGarbledText = context.DanhMucs.Any(d => d.TenDanhMuc.Contains("Ã") || d.TenDanhMuc.Contains("á»"));
                        if (!hasProducts || hasGarbledText)
                        {
                            needsSeed = true;
                        }
                    }
                    catch
                    {
                        // Bảng chưa tồn tại trong DB
                        needsSeed = true;
                    }
                }

                if (!needsSeed)
                {
                    EnsureVariantImagesSchemaAndSeed(context, logger);
                    return;
                }

                // Tìm file database.sql tại thư mục gốc của dự án
                var sqlFilePath = Path.Combine(env.ContentRootPath, "database.sql");
                if (!File.Exists(sqlFilePath))
                {
                    logger.LogWarning("Không tìm thấy file database.sql tại: {Path}", sqlFilePath);
                    return;
                }

                var connString = config.GetConnectionString("DefaultConnection");
                if (string.IsNullOrWhiteSpace(connString))
                {
                    return;
                }

                // Kết nối vào nhánh 'master' để có thể chạy lệnh CREATE DATABASE QL_ShopGiay
                var builder = new SqlConnectionStringBuilder(connString)
                {
                    InitialCatalog = "master"
                };

                var script = File.ReadAllText(sqlFilePath, Encoding.UTF8);

                // Tách các câu lệnh theo từ khóa GO (chuẩn SQL Server Management Studio)
                var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

                using var connection = new SqlConnection(builder.ConnectionString);
                connection.Open();

                foreach (var batch in batches)
                {
                    var trimmed = batch.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed))
                    {
                        continue;
                    }

                    using var cmd = new SqlCommand(trimmed, connection)
                    {
                        CommandTimeout = 120
                    };
                    cmd.ExecuteNonQuery();
                }

                logger.LogInformation("Đã tự động tạo Database QL_ShopGiay và nạp đầy đủ 14 đôi giày, 75 biến thể, 14 danh mục, 4 mã giảm giá thành công!");
                EnsureVariantImagesSchemaAndSeed(context, logger);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi tự động khởi tạo CSDL QL_ShopGiay từ database.sql.");
            }
        }

        /// <summary>
        /// Đảm bảo cột HinhAnh tồn tại trên bảng BienTheSanPham cho cả DB đã tạo từ trước,
        /// đồng thời gán ảnh mẫu theo màu sắc nếu chưa có biến thể nào có ảnh riêng.
        /// </summary>
        private static void EnsureVariantImagesSchemaAndSeed(ShopGiayDbContext context, ILogger logger)
        {
            try
            {
                context.Database.ExecuteSqlRaw(@"
                    IF COL_LENGTH('dbo.BienTheSanPham', 'HinhAnh') IS NULL
                    BEGIN
                        ALTER TABLE dbo.BienTheSanPham ADD HinhAnh NVARCHAR(MAX) NULL;
                    END
                ");

                if (context.BienTheSanPhams.Any(b => b.HinhAnh != null && b.HinhAnh != ""))
                {
                    return;
                }

                var colorImageMap = new Dictionary<int, string>
                {
                    [1] = "https://images.unsplash.com/photo-1549298916-b41d501d3772?auto=format&fit=crop&w=900&q=80",
                    [2] = "https://images.unsplash.com/photo-1608231387042-66d1773070a5?auto=format&fit=crop&w=900&q=80",
                    [3] = "https://images.unsplash.com/photo-1542291026-7eec264c27ff?auto=format&fit=crop&w=900&q=80",
                    [4] = "https://images.unsplash.com/photo-1579338559194-a162d19bf842?auto=format&fit=crop&w=900&q=80",
                    [5] = "https://images.unsplash.com/photo-1552346154-21d32810aba3?auto=format&fit=crop&w=900&q=80",
                    [6] = "https://images.unsplash.com/photo-1539185441755-769473a23570?auto=format&fit=crop&w=900&q=80",
                    [7] = "https://images.unsplash.com/photo-1606107557195-0e29a4b5b4aa?auto=format&fit=crop&w=900&q=80",
                    [8] = "https://images.unsplash.com/photo-1595950653106-6c9ebd614d3a?auto=format&fit=crop&w=900&q=80"
                };

                var products = context.SanPhams
                    .Include(s => s.BienTheSanPhams)
                    .ToList();

                foreach (var sp in products)
                {
                    if (!sp.BienTheSanPhams.Any()) continue;

                    var firstVariantColorId = sp.BienTheSanPhams
                        .OrderBy(b => b.MaBienThe)
                        .Select(b => b.MaMau)
                        .First();

                    foreach (var bt in sp.BienTheSanPhams)
                    {
                        if (bt.MaMau == firstVariantColorId && !string.IsNullOrWhiteSpace(sp.HinhAnh))
                        {
                            bt.HinhAnh = sp.HinhAnh;
                        }
                        else if (colorImageMap.TryGetValue(bt.MaMau, out var img))
                        {
                            bt.HinhAnh = img;
                        }
                        else
                        {
                            bt.HinhAnh = sp.HinhAnh;
                        }
                    }
                }

                context.SaveChanges();
                logger.LogInformation("Đã bổ sung cột HinhAnh cho BienTheSanPham và gán ảnh mẫu theo màu sắc.");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không thể tự động cập nhật HinhAnh cho BienTheSanPham.");
            }
        }
    }
}
