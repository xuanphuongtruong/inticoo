using InticooInspection.Domain.Security;
using InticooInspection.API.Services;
using InticooInspection.Domain.Entities;
using InticooInspection.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using ClosedXML.Excel;
using InticooInspection.API.Helpers;
using Microsoft.AspNetCore.Hosting;
namespace InticooInspection.API.Controllers
{
    [ApiController]
    [Route("api/products")]
    public class ProductController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly AzureBlobService _blobService;

        public ProductController(AppDbContext db, AzureBlobService blobService)
        {
            _db          = db;
            _blobService = blobService;
        }

        // ── GET api/products ──────────────────────────────────────────
        [HttpGet]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? search,
            [FromQuery] string? category,
            [FromQuery] string? vendorId,
            [FromQuery] int page     = 1,
            [FromQuery] int pageSize = 50)
        {
            try
            {
                var query = _db.Products
                               .Include(p => p.Customer)
                               .Include(p => p.Vendor)
                               .Include(p => p.References.OrderBy(r => r.SortOrder))
                               .AsQueryable();

                if (!string.IsNullOrWhiteSpace(search))
                    query = query.Where(p =>
                        p.ProductName.Contains(search) ||
                        (p.ProductCode  != null && p.ProductCode.Contains(search))  ||
                        (p.ItemNumber   != null && p.ItemNumber.Contains(search))   ||
                        (p.Customer     != null && p.Customer.CompanyName.Contains(search)) ||
                        (p.Vendor       != null && p.Vendor.Name.Contains(search)));

                if (!string.IsNullOrWhiteSpace(category))
                    query = query.Where(p => p.Category == category);

                if (!string.IsNullOrWhiteSpace(vendorId))
                    query = query.Where(p => p.Vendor != null && p.Vendor.Code == vendorId);

                var total = await query.CountAsync();
                var items = await query
                    .OrderBy(p => p.Id)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(p => new ProductDto
                    {
                        Id           = p.Id,
                        CustomerId   = p.Customer != null ? p.Customer.CustomerId   : "",
                        CustomerName = p.Customer != null ? p.Customer.CompanyName  : "",
                        VendorId     = p.Vendor   != null ? p.Vendor.Code           : "",
                        VendorName   = p.Vendor   != null ? p.Vendor.Name           : "",
                        Category     = p.Category    ?? "",
                        ProductType  = p.ProductType ?? "",
                        ProductName  = p.ProductName,
                        ProductCode  = p.ProductCode  ?? "",
                        ItemNumber   = p.ItemNumber   ?? "",
                        ProductColor = p.ProductColor ?? "",
                        ProductSize  = p.ProductSize  ?? "",
                        SizeL        = p.SizeL,
                        SizeW        = p.SizeW,
                        SizeH        = p.SizeH,
                        Weight       = p.Weight,
                        PhotoUrl     = p.PhotoUrl     ?? "",
                        PhotoUrlsJson = p.PhotoUrlsJson,
                        Remark       = p.Remark       ?? "",
                        IsActive      = p.IsActive,
                        EstablishDate = p.EstablishDate,
                        CreatedAt    = p.CreatedAt,
                        UpdatedAt    = p.UpdatedAt,
                        CartonQuantity = p.CartonQuantity,
                        Cartons      = p.Cartons.OrderBy(c => c.SortOrder).Select(c => new ProductCartonDto
                        {
                            Id = c.Id, SortOrder = c.SortOrder, CartonVariant = c.CartonVariant ?? "",
                            Description = c.Description ?? "", PackagingQuantity = c.PackagingQuantity ?? "",
                            SizeL = c.SizeL, SizeW = c.SizeW, SizeH = c.SizeH, Weight = c.Weight
                        }).ToList(),
                        References   = p.References.OrderBy(r => r.SortOrder).Select(r => new ProductReferenceDto
                        {
                            Id        = r.Id,
                            SortOrder = r.SortOrder,
                            Name      = r.Name,
                            FileUrl   = r.FileUrl,
                            FileName  = r.FileName
                        }).ToList()
                    })
                    .ToListAsync();

                return Ok(new { total, page, pageSize, items });
            }
            catch (Exception ex)
            {
                // Log toàn bộ chain lỗi (InnerException có thông tin DB cụ thể)
                var errors = new List<string>();
                var e = ex;
                while (e != null) { errors.Add($"{e.GetType().Name}: {e.Message}"); e = e.InnerException; }
                return StatusCode(500, new
                {
                    error = "Failed to load products.",
                    details = errors,
                    hint = "Most likely cause: missing DB migration for ProductCategories/ProductReferences tables, or missing columns EstablishDate/IsActive. Run: dotnet ef database update"
                });
            }
        }

        // ── GET api/products/nextcode ─────────────────────────────────
        [HttpGet("nextcode")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> GetNextCode()
        {
            var codes = await _db.Products
                .Where(p => p.ProductCode != null && p.ProductCode.StartsWith("PI"))
                .Select(p => p.ProductCode!)
                .ToListAsync();

            int max = 0;
            foreach (var code in codes)
            {
                var numPart = code.Substring(2);
                if (int.TryParse(numPart, out int n) && n > max)
                    max = n;
            }

            var nextCode = $"PI{(max + 1):D6}";
            return Ok(new { code = nextCode });
        }

        // ── GET api/products/dropdown ─────────────────────────────────
        [HttpGet("dropdown")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> GetDropdown()
        {
            var items = await _db.Products
                .Include(p => p.Customer)
                .Include(p => p.Vendor)
                .OrderBy(p => p.ProductCode)
                .Select(p => new
                {
                    id          = p.Id,
                    productCode = p.ProductCode  ?? "",
                    productName = p.ProductName,
                    itemNumber  = p.ItemNumber   ?? "",
                    productType = p.ProductType  ?? "",
                    category    = p.Category     ?? "",
                    sizeL       = p.SizeL,
                    sizeW       = p.SizeW,
                    sizeH       = p.SizeH,
                    weight      = p.Weight,
                    photoUrl    = p.PhotoUrl     ?? "",
                    photoUrls   = ParsePhotoUrls(p.PhotoUrlsJson, p.PhotoUrl),
                    customerId  = p.Customer != null ? p.Customer.CustomerId : "",
                    vendorId    = p.Vendor   != null ? p.Vendor.Code         : "",
                    cartonQuantity = p.CartonQuantity,
                    cartons     = p.Cartons.OrderBy(c => c.SortOrder).Select(c => new
                    {
                        cartonVariant     = c.CartonVariant ?? "",
                        description       = c.Description ?? "",
                        packagingQuantity = c.PackagingQuantity ?? "",
                        sizeL = c.SizeL, sizeW = c.SizeW, sizeH = c.SizeH, weight = c.Weight
                    }).ToList()
                })
                .ToListAsync();
            return Ok(items);
        }

        // ── GET api/products/{id} ─────────────────────────────────────
        [HttpGet("{id}")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> GetById(int id)
        {
            var p = await _db.Products
                             .Include(x => x.Customer)
                             .Include(x => x.Vendor)
                             .Include(x => x.References.OrderBy(r => r.SortOrder))
                             .Include(x => x.Cartons)
                             .FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();
            return Ok(new ProductDto
            {
                Id           = p.Id,
                CustomerId   = p.Customer?.CustomerId   ?? "",
                CustomerName = p.Customer?.CompanyName  ?? "",
                VendorId     = p.Vendor?.Code           ?? "",
                VendorName   = p.Vendor?.Name           ?? "",
                Category     = p.Category    ?? "",
                ProductType  = p.ProductType ?? "",
                ProductName  = p.ProductName,
                ProductCode  = p.ProductCode  ?? "",
                ItemNumber   = p.ItemNumber   ?? "",
                ProductColor = p.ProductColor ?? "",
                ProductSize  = p.ProductSize  ?? "",
                SizeL        = p.SizeL,
                SizeW        = p.SizeW,
                SizeH        = p.SizeH,
                Weight       = p.Weight,
                PhotoUrl     = p.PhotoUrl     ?? "",
                PhotoUrlsJson = p.PhotoUrlsJson,
                Remark       = p.Remark       ?? "",
                IsActive      = p.IsActive,
                EstablishDate = p.EstablishDate,
                CreatedAt    = p.CreatedAt,
                UpdatedAt    = p.UpdatedAt,
                CartonQuantity = p.CartonQuantity,
                Cartons      = p.Cartons.OrderBy(c => c.SortOrder).Select(c => new ProductCartonDto
                {
                    Id = c.Id, SortOrder = c.SortOrder, CartonVariant = c.CartonVariant ?? "",
                    Description = c.Description ?? "", PackagingQuantity = c.PackagingQuantity ?? "",
                    SizeL = c.SizeL, SizeW = c.SizeW, SizeH = c.SizeH, Weight = c.Weight
                }).ToList(),
                References   = p.References.OrderBy(r => r.SortOrder).Select(r => new ProductReferenceDto
                {
                    Id        = r.Id,
                    SortOrder = r.SortOrder,
                    Name      = r.Name,
                    FileUrl   = r.FileUrl,
                    FileName  = r.FileName
                }).ToList()
            });
        }

        // ── POST api/products ─────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ProductRequest req)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create)) is { } denied) return denied;
            if (string.IsNullOrWhiteSpace(req.ProductName))
                return BadRequest(new { message = "Product name is required." });

            var customer = await _db.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == req.CustomerId);
            var vendor = await _db.Vendors
                .FirstOrDefaultAsync(v => v.Code == req.VendorId);

            var product = new Product
            {
                CustomerId    = customer?.Id,
                VendorId      = vendor?.Id,
                Category      = req.Category,
                ProductType   = req.ProductType,
                ProductName   = req.ProductName,
                ProductCode   = req.ProductCode,
                ItemNumber    = req.ItemNumber,
                ProductColor  = req.ProductColor,
                ProductSize   = req.ProductSize,
                SizeL         = req.SizeL,
                SizeW         = req.SizeW,
                SizeH         = req.SizeH,
                Weight        = req.Weight,
                PhotoUrl      = req.PhotoUrl,
                PhotoUrlsJson = SerializePhotoUrls(req.PhotoUrls),
                Remark        = req.Remark,
                IsActive      = req.IsActive,
                EstablishDate = req.EstablishDate,
                CartonQuantity = req.CartonQuantity,
                CreatedAt     = DateTime.UtcNow,
                UpdatedAt     = DateTime.UtcNow,
                Cartons       = BuildCartons(req.Cartons)
            };

            _db.Products.Add(product);
            await _db.SaveChangesAsync();

            var refs = req.References
                .Where(r => !string.IsNullOrWhiteSpace(r.Name) || !string.IsNullOrWhiteSpace(r.FileUrl))
                .Select((r, i) => new ProductReference
                {
                    ProductId = product.Id,
                    SortOrder = r.SortOrder > 0 ? r.SortOrder : i + 1,
                    Name      = r.Name,
                    FileUrl   = r.FileUrl,
                    FileName  = r.FileName
                }).ToList();

            if (refs.Any())
            {
                _db.ProductReferences.AddRange(refs);
                await _db.SaveChangesAsync();
            }

            return Ok(new { success = true, id = product.Id });
        }

        // ── PUT api/products/{id} ─────────────────────────────────────
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] ProductRequest req)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.JobRequest, PermAction.Create), (ModuleKeys.JobRequest, PermAction.Edit), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            if (string.IsNullOrWhiteSpace(req.ProductName))
                return BadRequest(new { message = "Product name is required." });

            var customer = await _db.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == req.CustomerId);
            var vendor = await _db.Vendors
                .FirstOrDefaultAsync(v => v.Code == req.VendorId);

            product.CustomerId    = customer?.Id;
            product.VendorId      = vendor?.Id;
            product.Category      = req.Category;
            product.ProductType   = req.ProductType;
            product.ProductName   = req.ProductName;
            product.ProductCode   = req.ProductCode;
            product.ItemNumber    = req.ItemNumber;
            product.ProductColor  = req.ProductColor;
            product.ProductSize   = req.ProductSize;
            product.SizeL         = req.SizeL;
            product.SizeW         = req.SizeW;
            product.SizeH         = req.SizeH;
            product.Weight        = req.Weight;
            product.Remark        = req.Remark;
            product.IsActive      = req.IsActive;
            product.EstablishDate = req.EstablishDate;
            product.CartonQuantity = req.CartonQuantity;
            product.UpdatedAt     = DateTime.UtcNow;

            var oldCartons = await _db.ProductCartons.Where(c => c.ProductId == id).ToListAsync();
            _db.ProductCartons.RemoveRange(oldCartons);
            foreach (var c in BuildCartons(req.Cartons))
            {
                c.ProductId = id;
                _db.ProductCartons.Add(c);
            }

            if (req.PhotoUrls != null)
            {
                // Danh sách ảnh là nguồn chính: PhotoUrl = ảnh được chọn dùng trong báo cáo (mặc định ảnh đầu tiên)
                var list = req.PhotoUrls.Where(u => !string.IsNullOrWhiteSpace(u)).Take(8).ToList();
                product.PhotoUrlsJson = SerializePhotoUrls(list);
                product.PhotoUrl = !string.IsNullOrWhiteSpace(req.PhotoUrl) && list.Contains(req.PhotoUrl)
                    ? req.PhotoUrl
                    : list.FirstOrDefault();
            }
            else if (!string.IsNullOrWhiteSpace(req.PhotoUrl))
                product.PhotoUrl = req.PhotoUrl;

            var oldRefs = await _db.ProductReferences
                .Where(r => r.ProductId == id)
                .ToListAsync();
            _db.ProductReferences.RemoveRange(oldRefs);

            var newRefs = req.References
                .Where(r => !string.IsNullOrWhiteSpace(r.Name) || !string.IsNullOrWhiteSpace(r.FileUrl))
                .Select((r, i) => new ProductReference
                {
                    ProductId = id,
                    SortOrder = r.SortOrder > 0 ? r.SortOrder : i + 1,
                    Name      = r.Name,
                    FileUrl   = r.FileUrl,
                    FileName  = r.FileName
                }).ToList();

            if (newRefs.Any())
                _db.ProductReferences.AddRange(newRefs);

            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        static List<ProductCarton> BuildCartons(List<ProductCartonDto>? rows) =>
            (rows ?? new())
                .Where(c => !string.IsNullOrWhiteSpace(c.CartonVariant) || !string.IsNullOrWhiteSpace(c.Description)
                         || c.SizeL > 0 || c.SizeW > 0 || c.SizeH > 0 || c.Weight > 0)
                .Select((c, i) => new ProductCarton
                {
                    SortOrder         = i + 1,
                    CartonVariant     = c.CartonVariant?.Trim(),
                    Description       = c.Description?.Trim(),
                    PackagingQuantity = c.PackagingQuantity?.Trim(),
                    SizeL = c.SizeL, SizeW = c.SizeW, SizeH = c.SizeH, Weight = c.Weight
                }).ToList();

        // ── DELETE api/products/{id} ──────────────────────────────────
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Delete)) is { } denied) return denied;
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        internal static List<string> ParsePhotoUrls(string? json, string? mainUrl)
        {
            List<string>? list = null;
            if (!string.IsNullOrWhiteSpace(json))
            {
                try { list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json); } catch { }
            }
            list ??= new List<string>();
            // Dữ liệu cũ chỉ có PhotoUrl → coi như danh sách 1 ảnh
            if (list.Count == 0 && !string.IsNullOrWhiteSpace(mainUrl)) list.Add(mainUrl);
            return list;
        }

        static string? SerializePhotoUrls(List<string>? urls)
        {
            var list = (urls ?? new()).Where(u => !string.IsNullOrWhiteSpace(u)).Take(8).ToList();
            return list.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(list);
        }

        // ── POST api/products/{id}/photo ──────────────────────────────
        // ✅ Đã sửa: upload lên Azure Blob Storage thay vì lưu local
        [HttpPost("{id}/photo")]
        public async Task<IActionResult> UploadPhoto(int id, IFormFile file)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file uploaded." });

            var allowedTypes = new[] { "image/jpeg", "image/png", "image/webp", "image/gif" };
            if (!allowedTypes.Contains(file.ContentType.ToLower()))
                return BadRequest(new { message = "Only image files are allowed (jpg, png, webp)." });

            if (file.Length > 5 * 1024 * 1024)
                return BadRequest(new { message = "File size must be under 5MB." });

            // ✅ Upload lên Azure Blob Storage
            var fileName = $"{id}_{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
            await using var stream = file.OpenReadStream();
            var url = await _blobService.UploadAsync("products", fileName, stream, file.ContentType);

            product.PhotoUrl  = url;
            product.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return Ok(new { success = true, photoUrl = url });
        }

        // ── GET api/products/categories ───────────────────────────────
        [HttpGet("categories")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> GetCategories()
        {
            var cats = await _db.Products
                .Where(p => p.Category != null)
                .Select(p => p.Category!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();
            return Ok(cats);
        }

        // ── GET api/products/productcategories ────────────────────────
        [HttpGet("productcategories")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> GetProductCategories()
        {
            try
            {
                var cats = await _db.ProductCategories
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.SortOrder)
                    .ThenBy(c => c.Name)
                    .Select(c => new { c.Id, c.Name })
                    .ToListAsync();
                return Ok(cats);
            }
            catch (Exception ex)
            {
                var errors = new List<string>();
                var e = ex;
                while (e != null) { errors.Add($"{e.GetType().Name}: {e.Message}"); e = e.InnerException; }
                return StatusCode(500, new
                {
                    error = "Failed to load product categories.",
                    details = errors,
                    hint = "Table 'ProductCategories' may not exist. Run: dotnet ef database update"
                });
            }
        }

        // ── POST api/products/{id}/references/upload ──────────────────
        // ✅ Đã sửa: upload lên Azure Blob Storage thay vì lưu local
        [HttpPost("{id}/references/upload")]
        public async Task<IActionResult> UploadReferenceFile(int id, IFormFile file)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file uploaded." });

            if (file.Length > 20 * 1024 * 1024)
                return BadRequest(new { message = "File size must be under 20MB." });

            // ✅ Upload lên Azure Blob Storage
            var ext      = Path.GetExtension(file.FileName);
            var fileName = $"{id}_{Guid.NewGuid()}{ext}";
            await using var stream = file.OpenReadStream();
            var url = await _blobService.UploadAsync("references", fileName, stream, file.ContentType);

            return Ok(new
            {
                success  = true,
                fileUrl  = url,
                fileName = file.FileName
            });
        }
    
        // ─────────────────────────────────────────────────────────────────
        // GET api/products/template
        // Đổ danh sách khách hàng / nhà cung cấp hiện có vào sheet Lists → dropdown cho 2 cột bắt buộc
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("template")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public async Task<IActionResult> DownloadImportTemplate([FromServices] IWebHostEnvironment env,
            [FromServices] UserAccess access, [FromQuery] string? lang)
        {
            var ctx = await access.GetAsync();
            if (ctx == null) return ImportHelper.ServeTemplate(env, "Products_Import_Template.xlsx", lang);

            var custQ = _db.Customers.Where(c => c.IsActive);
            if (ctx.CustomerScope != null) custQ = custQ.Where(c => ctx.CustomerScope.Contains(c.CustomerId));
            var customers = await custQ.OrderBy(c => c.CompanyName).Select(c => c.CompanyName).ToListAsync();
            var vendors = await _db.Vendors.Where(v => v.Status == VendorStatus.Active)
                .OrderBy(v => v.Name).Select(v => v.Name).ToListAsync();

            return ImportHelper.ServeTemplate(env, "Products_Import_Template.xlsx", lang, enrich: wb =>
                ImportTemplateLists.Apply(wb,
                    new Dictionary<string, List<string>> { ["Customers"] = customers, ["Vendors"] = vendors },
                    new[] { ("Data", "CustomerName", "Customers"), ("Data", "VendorName", "Vendors") }));
        }

        const int MaxPhotosPerProduct = 8;

        // ─────────────────────────────────────────────────────────────────
        // POST api/products/import
        // ⭐ Resolve CustomerName / VendorName → FK ID theo 3 cách:
        //    1. Code/CustomerId  2. Full name  3. ShortName
        // ⭐ Ảnh: mỗi ảnh chèn nổi trên 1 ô (Place over Cells) ở cột Photo1..Photo8 của dòng, tối đa 8, sắp trái → phải;
        //    ảnh đầu (Photo1) = ảnh dùng trong báo cáo. Ảnh nhúng được nén + upload như api/upload/photo.
        //    (Vẫn nhận cột link PhotoUrls/PhotoUrl của file mẫu cũ.)
        // ⭐ Sheet Cartons (tuỳ chọn): nối theo ProductCode.
        // ⭐ ProductCode trống → tự sinh PIxxxxxx; trùng mã đã có / trùng trong file → lỗi dòng.
        // ─────────────────────────────────────────────────────────────────
        [HttpPost("import")]
        [RequestSizeLimit(100 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 100 * 1024 * 1024)]
        public async Task<IActionResult> Import(IFormFile file)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create)) is { } denied) return denied;
            var validateError = ImportHelper.ValidateFile(file);
            if (validateError != null) return validateError;

            var rows = new List<ProductImportRow>();
            var errors = new List<ImportRowError>();
            var warnings = new List<string>();
            var cartonsByCode = new Dictionary<string, List<ProductCartonDto>>(StringComparer.OrdinalIgnoreCase);

            // Giữ workbook mở tới cuối vì ảnh nhúng đọc từ stream của workbook
            using var stream = file.OpenReadStream();
            XLWorkbook workbook;
            try { workbook = new XLWorkbook(stream); }
            catch (Exception ex) { return BadRequest(new { success = false, message = $"Failed to read Excel: {ex.Message}" }); }

            using (workbook)
            {
                try
                {
                    var sheet = ImportHelper.FindSheet(workbook, "Data");
                    if (sheet == null)
                        return BadRequest(new { success = false, message = "Sheet 'Data' not found." });

                    var headerMap = ImportHelper.ReadHeaderMap(sheet, headerRow: 1);
                    string[] required = { "CustomerName", "VendorName", "ProductName" };
                    var missing = required.Where(h => !headerMap.ContainsKey(h) && !headerMap.ContainsKey(h + "*")).ToList();
                    if (missing.Count > 0)
                        return BadRequest(new { success = false, message = $"Missing required columns: {string.Join(", ", missing)}" });

                    var pictures = ImportHelper.ReadPicturesByRow(sheet);
                    // Mẫu hiện tại: mỗi ảnh nằm trong 1 ô của cột Photo1..Photo8 (mẫu cũ: cột Photos)
                    var photoCols = new HashSet<int>(Enumerable.Range(1, MaxPhotosPerProduct)
                        .Select(k => headerMap.TryGetValue($"Photo{k}", out var c) ? c : 0)
                        .Append(headerMap.TryGetValue("Photos", out var pc) ? pc : 0).Where(c => c > 0));
                    int lastRow = Math.Max(sheet.LastRowUsed()?.RowNumber() ?? 0, pictures.Keys.DefaultIfEmpty(0).Max());
                    for (int r = 2; r <= lastRow; r++)
                    {
                        var row = ReadProductRow(sheet, r, headerMap);
                        if (pictures.TryGetValue(r, out var pics))
                        {
                            row.Pictures = pics;
                            if (photoCols.Count > 0 && pics.Any(p => !photoCols.Contains(p.TopLeftCell.Address.ColumnNumber)))
                                warnings.Add($"Row {r}: a photo is outside columns Photo1-Photo8; it was still imported in left-to-right order.");
                        }
                        if (row.IsEmpty())
                        {
                            if (row.Pictures.Count > 0)
                                warnings.Add($"Row {r}: photos found on an empty row were ignored (move the photo into a product row).");
                            continue;
                        }
                        row.RowNumber = r;
                        rows.Add(row);
                    }

                    var cartonSheet = ImportHelper.FindSheet(workbook, "Cartons");
                    if (cartonSheet != null)
                    {
                        var cmap = ImportHelper.ReadHeaderMap(cartonSheet, headerRow: 1);
                        int cLast = cartonSheet.LastRowUsed()?.RowNumber() ?? 0;
                        for (int r = 2; r <= cLast; r++)
                        {
                            var code = ImportHelper.GetStr(cartonSheet, r, cmap, "ProductCode");
                            var c = new ProductCartonDto
                            {
                                CartonVariant     = ImportHelper.GetStr(cartonSheet, r, cmap, "CartonVariant"),
                                Description       = ImportHelper.GetStr(cartonSheet, r, cmap, "Description"),
                                PackagingQuantity = ImportHelper.GetStr(cartonSheet, r, cmap, "PackagingQuantity"),
                                SizeL  = ImportHelper.GetDecimal(cartonSheet, r, cmap, "SizeL"),
                                SizeW  = ImportHelper.GetDecimal(cartonSheet, r, cmap, "SizeW"),
                                SizeH  = ImportHelper.GetDecimal(cartonSheet, r, cmap, "SizeH"),
                                Weight = ImportHelper.GetDecimal(cartonSheet, r, cmap, "Weight"),
                            };
                            bool blank = c.CartonVariant == null && c.Description == null && c.PackagingQuantity == null
                                      && c.SizeL == null && c.SizeW == null && c.SizeH == null && c.Weight == null;
                            if (code == null) { if (!blank) warnings.Add($"Cartons row {r}: ProductCode is empty, row ignored."); continue; }
                            if (blank) continue;
                            if (!cartonsByCode.TryGetValue(code, out var list)) cartonsByCode[code] = list = new();
                            list.Add(c);
                        }
                    }
                }
                catch (Exception ex)
                {
                    return BadRequest(new { success = false, message = $"Failed to read Excel: {ex.Message}" });
                }

                if (rows.Count == 0)
                    return BadRequest(new { success = false, message = "No data rows found." });

                // Pre-load Customer/Vendor để resolve nhanh (tránh N+1)
                var customers = await _db.Customers
                    .Select(c => new { c.Id, c.CustomerId, c.CompanyName, c.ShortName }).ToListAsync();
                var vendors = await _db.Vendors
                    .Select(v => new { v.Id, v.Code, v.Name, v.ShortName }).ToListAsync();

                var custByCode  = customers.Where(c => !string.IsNullOrEmpty(c.CustomerId))
                    .GroupBy(c => c.CustomerId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var custByName  = customers.GroupBy(c => c.CompanyName, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var custByShort = customers.Where(c => !string.IsNullOrEmpty(c.ShortName))
                    .GroupBy(c => c.ShortName!, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var vendByCode  = vendors.Where(v => !string.IsNullOrEmpty(v.Code))
                    .GroupBy(v => v.Code, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var vendByName  = vendors.GroupBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var vendByShort = vendors.Where(v => !string.IsNullOrEmpty(v.ShortName))
                    .GroupBy(v => v.ShortName!, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                // Mã sản phẩm đã có + số tự sinh PIxxxxxx tiếp theo (cùng quy tắc api/products/nextcode)
                var existingCodes = new HashSet<string>(
                    await _db.Products.Where(p => p.ProductCode != null).Select(p => p.ProductCode!).ToListAsync(),
                    StringComparer.OrdinalIgnoreCase);
                int nextPi = existingCodes.Where(c => c.StartsWith("PI", StringComparison.OrdinalIgnoreCase))
                    .Select(c => int.TryParse(c[2..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
                var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                int created = 0, photosUploaded = 0;
                var usedCartonCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var row in rows)
                {
                    var rowErrs = new List<string>();
                    if (string.IsNullOrWhiteSpace(row.ProductName))  rowErrs.Add("ProductName is required.");
                    if (string.IsNullOrWhiteSpace(row.CustomerName)) rowErrs.Add("CustomerName is required.");
                    if (string.IsNullOrWhiteSpace(row.VendorName))   rowErrs.Add("VendorName is required.");

                    int? customerFkId = null;
                    if (!string.IsNullOrWhiteSpace(row.CustomerName))
                    {
                        var key = row.CustomerName.Trim();
                        if (custByCode.TryGetValue(key, out var c1))      customerFkId = c1.Id;
                        else if (custByName.TryGetValue(key, out var c2)) customerFkId = c2.Id;
                        else if (custByShort.TryGetValue(key, out var c3)) customerFkId = c3.Id;
                        else rowErrs.Add($"Customer '{key}' not found (tried CustomerId / CompanyName / ShortName).");
                    }

                    int? vendorFkId = null;
                    if (!string.IsNullOrWhiteSpace(row.VendorName))
                    {
                        var key = row.VendorName.Trim();
                        if (vendByCode.TryGetValue(key, out var v1))      vendorFkId = v1.Id;
                        else if (vendByName.TryGetValue(key, out var v2)) vendorFkId = v2.Id;
                        else if (vendByShort.TryGetValue(key, out var v3)) vendorFkId = v3.Id;
                        else rowErrs.Add($"Vendor '{key}' not found (tried Code / Name / ShortName).");
                    }

                    var code = row.ProductCode?.Trim();
                    if (!string.IsNullOrEmpty(code))
                    {
                        if (existingCodes.Contains(code)) rowErrs.Add($"ProductCode '{code}' already exists in system.");
                        else if (!seenCodes.Add(code))    rowErrs.Add($"Duplicate ProductCode '{code}' in file.");
                    }

                    var links = row.PhotoUrls.Where(u => Uri.TryCreate(u, UriKind.Absolute, out var uri)
                                                         && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)).ToList();
                    foreach (var bad in row.PhotoUrls.Except(links)) rowErrs.Add($"Photo link '{bad}' is not a valid http(s) URL.");
                    if (row.Pictures.Count + links.Count > MaxPhotosPerProduct)
                        rowErrs.Add($"Too many photos ({row.Pictures.Count + links.Count}); maximum is {MaxPhotosPerProduct} per product.");

                    if (rowErrs.Count > 0)
                    {
                        errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.ProductName, Errors = rowErrs });
                        continue;
                    }

                    if (string.IsNullOrEmpty(code))
                    {
                        do code = $"PI{nextPi++:D6}"; while (existingCodes.Contains(code) || seenCodes.Contains(code));
                        seenCodes.Add(code);
                    }

                    // Upload ảnh nhúng chỉ khi dòng hợp lệ (tránh rác trên server)
                    var photoUrls = new List<string>();
                    var uploadedNames = new List<string>();
                    var photoErrs = new List<string>();
                    int picNo = 0;
                    foreach (var pic in row.Pictures)
                    {
                        picNo++;
                        try
                        {
                            pic.ImageStream.Position = 0;
                            var (compressed, ext) = await ImageCompressor.CompressAsync(pic.ImageStream);
                            await using (compressed)
                            {
                                var name = $"{SafeName(code)}_{picNo}_{Guid.NewGuid():N}{ext}";
                                var url = await _blobService.UploadAsync("photos", name, compressed, "image/jpeg");
                                uploadedNames.Add(name);
                                photoUrls.Add(url);
                            }
                        }
                        catch (SixLabors.ImageSharp.ImageFormatException)
                        {
                            photoErrs.Add($"Photo #{picNo} is not a JPG / PNG / WEBP image.");
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            photoErrs.Add($"Photo #{picNo} upload failed: {ex.InnerException?.Message ?? ex.Message}");
                        }
                    }
                    if (photoErrs.Count > 0)
                    {
                        // Dòng lỗi ảnh → không tạo sản phẩm, xoá các ảnh của dòng đã lỡ upload
                        foreach (var n in uploadedNames) await _blobService.DeleteAsync("photos", n);
                        errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.ProductName, Errors = photoErrs });
                        continue;
                    }
                    photoUrls.AddRange(links);

                    try
                    {
                        cartonsByCode.TryGetValue(code, out var cartonRows);
                        if (cartonRows != null) usedCartonCodes.Add(code);
                        var product = new Product
                        {
                            CustomerId    = customerFkId,
                            VendorId      = vendorFkId,
                            Category      = row.Category,
                            ProductType   = row.ProductType,
                            ProductName   = row.ProductName!,
                            ProductCode   = code,
                            ItemNumber    = row.ItemNumber,
                            ProductColor  = row.ProductColor,
                            ProductSize   = row.ProductSize,
                            SizeL         = row.SizeL,
                            SizeW         = row.SizeW,
                            SizeH         = row.SizeH,
                            Weight        = row.Weight,
                            CartonQuantity = row.CartonQuantity,
                            PhotoUrl      = photoUrls.FirstOrDefault(),
                            PhotoUrlsJson = SerializePhotoUrls(photoUrls),
                            Remark        = row.Remark,
                            IsActive      = row.IsActive ?? true,
                            EstablishDate = row.EstablishDate,
                            CreatedAt     = DateTime.UtcNow,
                            Cartons       = BuildCartons(cartonRows),
                        };
                        _db.Products.Add(product);
                        await _db.SaveChangesAsync();
                        existingCodes.Add(code);
                        created++;
                        photosUploaded += row.Pictures.Count;
                    }
                    catch (Exception ex)
                    {
                        _db.ChangeTracker.Clear();
                        foreach (var n in uploadedNames) await _blobService.DeleteAsync("photos", n);
                        errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.ProductName,
                            Errors = new List<string> { ex.InnerException?.Message ?? ex.Message } });
                    }
                }

                foreach (var orphan in cartonsByCode.Keys.Where(k => !usedCartonCodes.Contains(k)))
                    if (!rows.Any(r => string.Equals(r.ProductCode?.Trim(), orphan, StringComparison.OrdinalIgnoreCase)))
                        warnings.Add($"Cartons: ProductCode '{orphan}' is not in sheet Data, its carton rows were ignored.");

                return Ok(new { success = errors.Count == 0, totalRows = rows.Count, created, failed = errors.Count,
                                photosUploaded, warnings, errors });
            }
        }

        static string SafeName(string s)
        {
            var clean = new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
            return clean.Length > 40 ? clean[..40] : clean;
        }

        static readonly char[] PhotoUrlSeparators = { ';', (char)10, (char)13 };

        private static ProductImportRow ReadProductRow(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map)
        {
            var row = new ProductImportRow
            {
                CustomerName  = ImportHelper.GetStr(sheet, rowNum, map, "CustomerName"),
                VendorName    = ImportHelper.GetStr(sheet, rowNum, map, "VendorName"),
                Category      = ImportHelper.GetStr(sheet, rowNum, map, "Category"),
                ProductType   = ImportHelper.GetStr(sheet, rowNum, map, "ProductType"),
                ProductName   = ImportHelper.GetStr(sheet, rowNum, map, "ProductName"),
                ProductCode   = ImportHelper.GetStr(sheet, rowNum, map, "ProductCode"),
                ItemNumber    = ImportHelper.GetStr(sheet, rowNum, map, "ItemNumber"),
                ProductColor  = ImportHelper.GetStr(sheet, rowNum, map, "ProductColor"),
                ProductSize   = ImportHelper.GetStr(sheet, rowNum, map, "ProductSize"),
                SizeL         = ImportHelper.GetDecimal(sheet, rowNum, map, "SizeL"),
                SizeW         = ImportHelper.GetDecimal(sheet, rowNum, map, "SizeW"),
                SizeH         = ImportHelper.GetDecimal(sheet, rowNum, map, "SizeH"),
                Weight        = ImportHelper.GetDecimal(sheet, rowNum, map, "Weight"),
                CartonQuantity = ImportHelper.GetInt(sheet, rowNum, map, "CartonQuantity"),
                Remark        = ImportHelper.GetStr(sheet, rowNum, map, "Remark"),
                IsActive      = ImportHelper.GetBool(sheet, rowNum, map, "IsActive"),
                EstablishDate = ImportHelper.GetDate(sheet, rowNum, map, "EstablishDate"),
            };
            // Cột mới PhotoUrls (nhiều link) + cột cũ PhotoUrl (1 link) của file mẫu trước.
            // Link ảnh chỉ tách theo ; và xuống dòng (URL có thể chứa dấu phẩy)
            row.PhotoUrls = ImportHelper.GetList(sheet, rowNum, map, "PhotoUrls", PhotoUrlSeparators)
                .Concat(ImportHelper.GetList(sheet, rowNum, map, "PhotoUrl", PhotoUrlSeparators))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return row;
        }

        }

    // ── DTOs ─────────────────────────────────────────────────────────
    public class ProductDto
    {
        public int     Id           { get; set; }
        public string  CustomerId   { get; set; } = "";
        public string  CustomerName { get; set; } = "";
        public string  VendorId     { get; set; } = "";
        public string  VendorName   { get; set; } = "";
        public string  Category     { get; set; } = "";
        public string  ProductType  { get; set; } = "";
        public string  ProductName  { get; set; } = "";
        public string  ProductCode  { get; set; } = "";
        public string  ItemNumber   { get; set; } = "";
        public string  ProductColor { get; set; } = "";
        public string  ProductSize  { get; set; } = "";
        public decimal? SizeL       { get; set; }
        public decimal? SizeW       { get; set; }
        public decimal? SizeH       { get; set; }
        public decimal? Weight      { get; set; }
        public string  PhotoUrl     { get; set; } = "";
        [System.Text.Json.Serialization.JsonIgnore]
        public string? PhotoUrlsJson { get; set; }
        public List<string> PhotoUrls => ProductController.ParsePhotoUrls(PhotoUrlsJson, PhotoUrl);
        public string  Remark       { get; set; } = "";
        public bool    IsActive      { get; set; } = true;
        public DateTime? EstablishDate { get; set; }
        public DateTime CreatedAt    { get; set; }
        public DateTime? UpdatedAt   { get; set; }
        public int?    CartonQuantity { get; set; }
        public List<ProductCartonDto>    Cartons    { get; set; } = new();
        public List<ProductReferenceDto> References { get; set; } = new();
    }

    public class ProductCartonDto
    {
        public int      Id                { get; set; }
        public int      SortOrder         { get; set; }
        public string?  CartonVariant     { get; set; } = "";
        public string?  Description       { get; set; } = "";
        public string?  PackagingQuantity { get; set; } = "";
        public decimal? SizeL             { get; set; }
        public decimal? SizeW             { get; set; }
        public decimal? SizeH             { get; set; }
        public decimal? Weight            { get; set; }
    }

    public class ProductRequest
    {
        public string   CustomerId    { get; set; } = "";
        public string   VendorId      { get; set; } = "";
        public string?  Category      { get; set; }
        public string?  ProductType   { get; set; }
        public string   ProductName   { get; set; } = "";
        public string?  ProductCode   { get; set; }
        public string?  ItemNumber    { get; set; }
        public string?  ProductColor  { get; set; }
        public string?  ProductSize   { get; set; }
        public decimal? SizeL         { get; set; }
        public decimal? SizeW         { get; set; }
        public decimal? SizeH         { get; set; }
        public decimal? Weight        { get; set; }
        public string?  PhotoUrl      { get; set; }
        public List<string>? PhotoUrls { get; set; }
        public string?  Remark        { get; set; }
        public bool     IsActive      { get; set; } = true;
        public DateTime? EstablishDate { get; set; }
        public int?     CartonQuantity { get; set; }
        public List<ProductCartonDto>        Cartons    { get; set; } = new();
        public List<ProductReferenceRequest> References { get; set; } = new();
    }

    public class ProductReferenceDto
    {
        public int     Id        { get; set; }
        public int     SortOrder { get; set; }
        public string  Name      { get; set; } = "";
        public string? FileUrl   { get; set; }
        public string? FileName  { get; set; }
    }

    public class ProductReferenceRequest
    {
        public int     SortOrder { get; set; }
        public string  Name      { get; set; } = "";
        public string? FileUrl   { get; set; }
        public string? FileName  { get; set; }
    }

    public class ProductImportRow
    {
        public int       RowNumber     { get; set; }
        public string?   CustomerName  { get; set; }
        public string?   VendorName    { get; set; }
        public string?   Category      { get; set; }
        public string?   ProductType   { get; set; }
        public string?   ProductName   { get; set; }
        public string?   ProductCode   { get; set; }
        public string?   ItemNumber    { get; set; }
        public string?   ProductColor  { get; set; }
        public string?   ProductSize   { get; set; }
        public decimal?  SizeL         { get; set; }
        public decimal?  SizeW         { get; set; }
        public decimal?  SizeH         { get; set; }
        public decimal?  Weight        { get; set; }
        public int?      CartonQuantity { get; set; }
        public List<string> PhotoUrls { get; set; } = new();
        public List<ClosedXML.Excel.Drawings.IXLPicture> Pictures { get; set; } = new();
        public string?   Remark        { get; set; }
        public bool?     IsActive      { get; set; }
        public DateTime? EstablishDate { get; set; }
        public bool IsEmpty() =>
            string.IsNullOrWhiteSpace(ProductName) && string.IsNullOrWhiteSpace(CustomerName) &&
            string.IsNullOrWhiteSpace(VendorName) && string.IsNullOrWhiteSpace(ProductCode) &&
            string.IsNullOrWhiteSpace(ItemNumber);
    }

}
