using InticooInspection.Domain.Security;
using InticooInspection.API.Services;
using InticooInspection.Domain.Entities;
using InticooInspection.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using ClosedXML.Excel;
namespace InticooInspection.API.Controllers
{
    [ApiController]
    [Route("api/vendors")]
    public class VendorController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly IWebHostEnvironment _env;

        public VendorController(AppDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        // ─────────────────────────────────────────────────────────────
        // VENDOR CRUD
        // ─────────────────────────────────────────────────────────────

        // GET api/vendors/dropdown
        [HttpGet("dropdown")]
        [AllowAnonymous]
        public async Task<IActionResult> GetDropdown()
        {
            var items = await _db.Vendors
                .Where(v => v.Status == VendorStatus.Active)
                .OrderBy(v => v.Code)
                .Select(v => new { v.Code, v.Name })
                .ToListAsync();
            return Ok(items);
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? search,
            [FromQuery] string? type,
            [FromQuery] string? businessType,
            [FromQuery] string? status,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? category = null,
            [FromQuery] string? country = null,
            [FromQuery] DateTime? dateFrom = null,
            [FromQuery] DateTime? dateTo = null)
        {
            try
            {
                var countries  = (await _db.Vendors.Select(v => v.Country).Where(x => x != null && x != "").Distinct().ToListAsync()).OrderBy(x => x).ToList();
                var categories = (await _db.Vendors.Select(v => v.Category).Where(x => x != null && x != "").ToListAsync())
                                 .SelectMany(x => x!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                 .Distinct().OrderBy(x => x).ToList();
                var businessTypes = (await _db.Vendors.Select(v => v.BusinessType).Where(x => x != null && x != "").ToListAsync())
                                    .SelectMany(x => x!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                    .Distinct().OrderBy(x => x).ToList();
                // Base filter query (no Include needed — we project directly)
                var activeCount   = await _db.Vendors.CountAsync(v => v.Status == VendorStatus.Active);
                var inactiveCount = await _db.Vendors.CountAsync(v => v.Status == VendorStatus.Inactive);
                var allCount      = await _db.Vendors.CountAsync();
                var baseQuery = _db.Vendors.AsQueryable();

                if (!string.IsNullOrWhiteSpace(search))
                    baseQuery = baseQuery.Where(v =>
                        v.Code.Contains(search) ||
                        v.Name.Contains(search) ||
                        (v.ShortName    != null && v.ShortName.Contains(search)) ||
                        (v.TaxCode      != null && v.TaxCode.Contains(search)) ||
                        (v.ContactName  != null && v.ContactName.Contains(search)) ||
                        (v.ContactPhone != null && v.ContactPhone.Contains(search)) ||
                        (v.Category     != null && v.Category.Contains(search)) ||
                        (v.Country      != null && v.Country.Contains(search)));

                if (!string.IsNullOrWhiteSpace(category)) baseQuery = baseQuery.Where(v => v.Category != null && v.Category.Contains(category));
                if (!string.IsNullOrWhiteSpace(country))  baseQuery = baseQuery.Where(v => v.Country == country);
                if (dateFrom.HasValue) baseQuery = baseQuery.Where(v => v.CreatedAt >= dateFrom.Value.Date);
                if (dateTo.HasValue)   baseQuery = baseQuery.Where(v => v.CreatedAt < dateTo.Value.Date.AddDays(1));

                if (!string.IsNullOrWhiteSpace(businessType)) baseQuery = baseQuery.Where(v => v.BusinessType != null && v.BusinessType.Contains(businessType));
                if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<VendorType>(type, out var vType))
                    baseQuery = baseQuery.Where(v => v.Type == vType);

                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<VendorStatus>(status, out var vStatus))
                    baseQuery = baseQuery.Where(v => v.Status == vStatus);

                var total = await baseQuery.CountAsync();

                // Project to anonymous type in SQL — avoids circular refs & lazy load issues
                var projected = await baseQuery
                    .OrderBy(v => v.Code)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(v => new
                    {
                        v.Id, v.Code, v.Name, v.ShortName,
                        v.Type, v.Status, v.Category, v.BusinessType,
                        v.TaxCode, v.BusinessRegNo, v.Phone, v.Website, v.Notes,
                        v.Address1, v.Address2, v.City, v.State, v.Country, v.PostalCode,
                        v.ContactName, v.ContactTitle, v.ContactPhone, v.ContactEmail,
                        v.FactoryEvaluationNotes,
                        v.CompanyAddress, v.BillingAddress, v.AttachmentPath, v.AttachmentName,
                        v.CreatedAt,
                        Attachments = v.Attachments.Select(a => new {
                            a.Id, a.OriginalName, a.ContentType, a.FileSize, a.UploadedAt,
                            a.StoredName
                        }).ToList(),
                        FactoryEvalFileCount = v.FactoryEvalFiles.Count()
                    })
                    .ToListAsync();

                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var items = projected.Select(v => new VendorDto
                {
                    Id             = v.Id,
                    Code           = v.Code,
                    Name           = v.Name,
                    ShortName      = v.ShortName,
                    Type           = (int)v.Type,
                    Status         = (int)v.Status,
                    Category       = v.Category,
                    BusinessType   = v.BusinessType,
                    TaxCode        = v.TaxCode,
                    BusinessRegNo  = v.BusinessRegNo,
                    Phone          = v.Phone,
                    Website        = v.Website,
                    Notes          = v.Notes,
                    Address1       = v.Address1,
                    Address2       = v.Address2,
                    City           = v.City,
                    State          = v.State,
                    Country        = v.Country,
                    PostalCode     = v.PostalCode,
                    ContactName    = v.ContactName,
                    ContactTitle   = v.ContactTitle,
                    ContactPhone   = v.ContactPhone,
                    ContactEmail   = v.ContactEmail,
                    FactoryEvaluationNotes = v.FactoryEvaluationNotes,
                    CompanyAddress = v.CompanyAddress,
                    BillingAddress = v.BillingAddress,
                    AttachmentPath = v.AttachmentPath,
                    AttachmentName = v.AttachmentName,
                    CreatedAt      = v.CreatedAt,
                    Attachments    = v.Attachments.Select(a => new AttachmentDto
                    {
                        Id           = a.Id,
                        OriginalName = a.OriginalName,
                        ContentType  = a.ContentType,
                        FileSize     = a.FileSize,
                        UploadedAt   = a.UploadedAt,
                        DownloadUrl  = $"{baseUrl}{UploadsUrl}/vendors/{v.Id}/{a.StoredName}"
                    }).ToList(),
                    FactoryEvalFileCount = v.FactoryEvalFileCount
                }).ToList();

                return Ok(new { total, page, pageSize, items, activeCount, inactiveCount, allCount, categoryCount = categories.Count, countries, categories, businessTypes });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message, inner = ex.InnerException?.Message });
            }
        }

        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var v = await _db.Vendors
                    .Where(x => x.Id == id)
                    .Select(v => new
                    {
                        v.Id, v.Code, v.Name, v.ShortName,
                        v.Type, v.Status, v.Category, v.BusinessType,
                        v.TaxCode, v.BusinessRegNo, v.Phone, v.Website, v.Notes,
                        v.Address1, v.Address2, v.City, v.State, v.Country, v.PostalCode,
                        v.ContactName, v.ContactTitle, v.ContactPhone, v.ContactEmail,
                        v.FactoryEvaluationNotes,
                        v.CompanyAddress, v.BillingAddress, v.AttachmentPath, v.AttachmentName,
                        v.CreatedAt,
                        Attachments = v.Attachments.Select(a => new {
                            a.Id, a.OriginalName, a.ContentType, a.FileSize, a.UploadedAt,
                            a.StoredName
                        }).ToList()
                    })
                    .FirstOrDefaultAsync();

                var baseUrl = $"{Request.Scheme}://{Request.Host}";

                if (v == null) return NotFound();

                var dto = new VendorDto
                {
                    Id             = v.Id,
                    Code           = v.Code,
                    Name           = v.Name,
                    ShortName      = v.ShortName,
                    Type           = (int)v.Type,
                    Status         = (int)v.Status,
                    Category       = v.Category,
                    BusinessType   = v.BusinessType,
                    TaxCode        = v.TaxCode,
                    BusinessRegNo  = v.BusinessRegNo,
                    Phone          = v.Phone,
                    Website        = v.Website,
                    Notes          = v.Notes,
                    Address1       = v.Address1,
                    Address2       = v.Address2,
                    City           = v.City,
                    State          = v.State,
                    Country        = v.Country,
                    PostalCode     = v.PostalCode,
                    ContactName    = v.ContactName,
                    ContactTitle   = v.ContactTitle,
                    ContactPhone   = v.ContactPhone,
                    ContactEmail   = v.ContactEmail,
                    FactoryEvaluationNotes = v.FactoryEvaluationNotes,
                    CompanyAddress = v.CompanyAddress,
                    BillingAddress = v.BillingAddress,
                    AttachmentPath = v.AttachmentPath,
                    AttachmentName = v.AttachmentName,
                    CreatedAt      = v.CreatedAt,
                    Attachments    = v.Attachments.Select(a => new AttachmentDto
                    {
                        Id           = a.Id,
                        OriginalName = a.OriginalName,
                        ContentType  = a.ContentType,
                        FileSize     = a.FileSize,
                        UploadedAt   = a.UploadedAt,
                        DownloadUrl  = $"{baseUrl}{UploadsUrl}/vendors/{v.Id}/{a.StoredName}"
                    }).ToList()
                };
                return Ok(dto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message, inner = ex.InnerException?.Message });
            }
        }

        [HttpGet("next-code")]
        [AllowAnonymous]
        public async Task<IActionResult> GetNextCode()
        {
            try
            {
                var last = await _db.Vendors
                    .Where(v => v.Code.StartsWith("VP"))
                    .OrderByDescending(v => v.Code)
                    .FirstOrDefaultAsync();
                int next = 100001;
                if (last != null && last.Code.Length > 2)
                    if (int.TryParse(last.Code.Substring(2), out int num)) next = num + 1;
                return Ok(new { code = $"VP{next}" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message, inner = ex.InnerException?.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] VendorRequest request)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create)) is { } denied) return denied;
            if (string.IsNullOrWhiteSpace(request.Name))
                return BadRequest(new { message = "Vendor name is required." });

            if (string.IsNullOrWhiteSpace(request.Code))
            {
                var last = await _db.Vendors
                    .Where(v => v.Code.StartsWith("VP"))
                    .OrderByDescending(v => v.Code)
                    .FirstOrDefaultAsync();
                int next = 100001;
                if (last != null && last.Code.Length > 2)
                    if (int.TryParse(last.Code.Substring(2), out int num)) next = num + 1;
                request.Code = $"VP{next}";
            }

            if (await _db.Vendors.AnyAsync(v => v.Code == request.Code))
                return BadRequest(new { message = "Vendor code already exists." });

            var vendor = MapToVendor(new Vendor { CreatedAt = DateTime.UtcNow }, request);
            _db.Vendors.Add(vendor);
            await _db.SaveChangesAsync();
            return Ok(new { success = true, id = vendor.Id, code = vendor.Code });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] VendorRequest request)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var vendor = await _db.Vendors.FindAsync(id);
            if (vendor == null) return NotFound();
            if (string.IsNullOrWhiteSpace(request.Code))  return BadRequest(new { message = "Vendor code is required." });
            if (string.IsNullOrWhiteSpace(request.Name))  return BadRequest(new { message = "Vendor name is required." });
            if (await _db.Vendors.AnyAsync(v => v.Code == request.Code && v.Id != id))
                return BadRequest(new { message = "Vendor code already exists." });

            MapToVendor(vendor, request);
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Delete)) is { } denied) return denied;
            var vendor = await _db.Vendors
                                  .Include(v => v.Attachments)
                                  .FirstOrDefaultAsync(v => v.Id == id);
            if (vendor == null) return NotFound();

            // Delete all physical files
            foreach (var att in vendor.Attachments)
                DeletePhysicalFile(id, att.StoredName);

            _db.Vendors.Remove(vendor);
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────
        // ATTACHMENTS – multiple files per vendor
        // ─────────────────────────────────────────────────────────────

        /// <summary>Upload one or more files to a vendor.</summary>
        [HttpPost("{id}/attachments")]
        public async Task<IActionResult> UploadAttachments(int id, List<IFormFile> files)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var vendor = await _db.Vendors
                                  .Include(v => v.Attachments)
                                  .FirstOrDefaultAsync(v => v.Id == id);
            if (vendor == null) return NotFound();
            if (files == null || files.Count == 0)
                return BadRequest(new { message = "No files uploaded." });

            var uploads = GetUploadDir(id);
            var added = new List<object>();
            var limits = HttpContext.RequestServices.GetRequiredService<InticooInspection.API.Services.Usage.PlanLimitService>();   // hạn mức dung lượng gói
            await limits.EnsureStorageAsync(files.Sum(f => f.Length));

            foreach (var file in files)
            {
                if (file.Length == 0) continue;

                var storedName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
                var filePath   = Path.Combine(uploads, storedName);
                await using var stream = new FileStream(filePath, FileMode.Create);
                await file.CopyToAsync(stream);
                limits.Track(file.Length);

                var att = new VendorAttachment
                {
                    VendorId     = id,
                    StoredName   = storedName,
                    OriginalName = file.FileName,
                    ContentType  = file.ContentType,
                    FileSize     = file.Length,
                    UploadedAt   = DateTime.UtcNow
                };
                vendor.Attachments.Add(att);
                await _db.SaveChangesAsync();         // get att.Id

                added.Add(new
                {
                    id           = att.Id,
                    originalName = att.OriginalName,
                    contentType  = att.ContentType,
                    fileSize     = att.FileSize,
                    uploadedAt   = att.UploadedAt,
                    downloadUrl  = $"{Request.Scheme}://{Request.Host}{UploadsUrl}/vendors/{id}/{att.StoredName}"
                });
            }

            return Ok(new { success = true, files = added });
        }

        /// <summary>List all attachments for a vendor.</summary>
        [HttpGet("{id}/attachments")]
        [AllowAnonymous]
        public async Task<IActionResult> GetAttachments(int id)
        {
            var atts = await _db.Set<VendorAttachment>()
                                .Where(a => a.VendorId == id)
                                .OrderBy(a => a.UploadedAt)
                                .ToListAsync();

            var result = atts.Select(a => new
            {
                id           = a.Id,
                originalName = a.OriginalName,
                contentType  = a.ContentType,
                fileSize     = a.FileSize,
                uploadedAt   = a.UploadedAt,
                downloadUrl  = $"{Request.Scheme}://{Request.Host}{UploadsUrl}/vendors/{id}/{a.StoredName}"
            });
            return Ok(result);
        }

        /// <summary>Download a single attachment.</summary>
        [HttpGet("{id}/attachments/{attId}/download")]
        [AllowAnonymous]
        public async Task<IActionResult> DownloadAttachment(int id, int attId)
        {
            var att = await _db.Set<VendorAttachment>()
                               .FirstOrDefaultAsync(a => a.Id == attId && a.VendorId == id);
            if (att == null) return NotFound();

            var filePath = Path.Combine(GetUploadDir(id), att.StoredName);
            if (!System.IO.File.Exists(filePath)) return NotFound();

            var bytes = await System.IO.File.ReadAllBytesAsync(filePath);
            return File(bytes, att.ContentType, att.OriginalName);
        }

        /// <summary>Delete a single attachment.</summary>
        [HttpDelete("{id}/attachments/{attId}")]
        public async Task<IActionResult> DeleteAttachment(int id, int attId)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var att = await _db.Set<VendorAttachment>()
                               .FirstOrDefaultAsync(a => a.Id == attId && a.VendorId == id);
            if (att == null) return NotFound();

            DeletePhysicalFile(id, att.StoredName);
            _db.Set<VendorAttachment>().Remove(att);
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────
        // Legacy single-file endpoints (kept for backward compatibility)
        // ─────────────────────────────────────────────────────────────

        [HttpPost("{id}/upload")]
        public async Task<IActionResult> Upload(int id, IFormFile file)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var vendor = await _db.Vendors.FindAsync(id);
            if (vendor == null) return NotFound();
            if (file == null || file.Length == 0) return BadRequest(new { message = "No file uploaded." });

            var uploads   = GetUploadDir(id);
            var fileName  = $"{id}_{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
            var filePath  = Path.Combine(uploads, fileName);
            var limits = HttpContext.RequestServices.GetRequiredService<InticooInspection.API.Services.Usage.PlanLimitService>();   // hạn mức dung lượng gói
            await limits.EnsureStorageAsync(file.Length);
            await using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);
            limits.Track(file.Length);

            vendor.AttachmentPath = $"api/vendors/{id}/download";
            vendor.AttachmentName = file.FileName;
            await _db.SaveChangesAsync();
            return Ok(new { success = true, path = vendor.AttachmentPath, name = vendor.AttachmentName });
        }

        [HttpGet("{id}/download")]
        public async Task<IActionResult> Download(int id)
        {
            var vendor = await _db.Vendors.FindAsync(id);
            if (vendor == null || string.IsNullOrEmpty(vendor.AttachmentName)) return NotFound();

            var uploads = GetUploadDir(id);
            var files   = Directory.GetFiles(uploads, $"{id}_*");
            if (files.Length == 0) return NotFound();

            var filePath    = files[0];
            var ext         = Path.GetExtension(filePath).ToLower();
            var contentType = ext switch
            {
                ".pdf"             => "application/pdf",
                ".jpg" or ".jpeg"  => "image/jpeg",
                ".png"             => "image/png",
                _                  => "application/octet-stream"
            };
            var bytes = await System.IO.File.ReadAllBytesAsync(filePath);
            return File(bytes, contentType, vendor.AttachmentName);
        }

        // ─────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────

        // Mỗi công ty khách (DB riêng) có thư mục upload riêng: uploads/t/{mã}/... (DB gốc giữ uploads/...)
        private InticooInspection.API.Services.Tenancy.TenantContext Tenant =>
            HttpContext.RequestServices.GetRequiredService<InticooInspection.API.Services.Tenancy.TenantContext>();
        private string UploadsUrl => Tenant.UploadsUrl;
        private string UploadsDir => Tenant.UploadsDir(_env.WebRootPath);

        private string GetUploadDir(int vendorId)
        {
            var dir = Path.Combine(UploadsDir, "vendors", vendorId.ToString());
            Directory.CreateDirectory(dir);
            return dir;
        }

        private void DeletePhysicalFile(int vendorId, string storedName)
        {
            var path = Path.Combine(GetUploadDir(vendorId), storedName);
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        }

        private VendorDto ToDto(Vendor v) => new()
        {
            Id             = v.Id,
            Code           = v.Code,
            Name           = v.Name,
            ShortName      = v.ShortName,
            Type           = (int)v.Type,
            Status         = (int)v.Status,
            Category       = v.Category,
            BusinessType   = v.BusinessType,
            TaxCode        = v.TaxCode,
            BusinessRegNo  = v.BusinessRegNo,
            Phone          = v.Phone,
            Website        = v.Website,
            Notes          = v.Notes,
            Address1       = v.Address1,
            Address2       = v.Address2,
            City           = v.City,
            State          = v.State,
            Country        = v.Country,
            PostalCode     = v.PostalCode,
            ContactName    = v.ContactName,
            ContactTitle   = v.ContactTitle,
            ContactPhone   = v.ContactPhone,
            ContactEmail   = v.ContactEmail,
            FactoryEvaluationNotes = v.FactoryEvaluationNotes,
            CompanyAddress = v.CompanyAddress,
            BillingAddress = v.BillingAddress,
            AttachmentPath = v.AttachmentPath,
            AttachmentName = v.AttachmentName,
            CreatedAt      = v.CreatedAt,
            Attachments    = v.Attachments.Select(a => new AttachmentDto
            {
                Id           = a.Id,
                OriginalName = a.OriginalName,
                ContentType  = a.ContentType,
                FileSize     = a.FileSize,
                UploadedAt   = a.UploadedAt,
                DownloadUrl  = $"{UploadsUrl}/vendors/{v.Id}/{a.StoredName}"
            }).ToList()
        };

        private static Vendor MapToVendor(Vendor v, VendorRequest r)
        {
            v.Code           = r.Code;
            v.Name           = r.Name;
            v.ShortName      = r.ShortName;
            v.Type           = (VendorType)r.Type;
            v.Status         = (VendorStatus)r.Status;
            v.Category       = r.Category;
            v.BusinessType   = r.BusinessType;
            v.TaxCode        = r.TaxCode;
            v.BusinessRegNo  = r.BusinessRegNo;
            v.Phone          = r.Phone;
            v.Website        = r.Website;
            v.Notes          = r.Notes;
            v.Address1       = r.Address1;
            v.Address2       = r.Address2;
            v.City           = r.City;
            v.State          = r.State;
            v.Country        = r.Country;
            v.PostalCode     = r.PostalCode;
            v.ContactName    = r.ContactName;
            v.ContactTitle   = r.ContactTitle;
            v.ContactPhone   = r.ContactPhone;
            v.ContactEmail   = r.ContactEmail;
            v.FactoryEvaluationNotes = r.FactoryEvaluationNotes;
            v.CompanyAddress = r.CompanyAddress;
            v.BillingAddress = r.BillingAddress;
            return v;
        }


        // ─────────────────────────────────────────────────────────────
        // FACTORY EVALUATION FILES
        // ─────────────────────────────────────────────────────────────

        [HttpPost("{id}/factory-eval/files")]
        public async Task<IActionResult> UploadFactoryEvalFiles(int id, List<IFormFile> files)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var vendor = await _db.Vendors.Include(v => v.FactoryEvalFiles).FirstOrDefaultAsync(v => v.Id == id);
            if (vendor == null) return NotFound();
            if (files == null || files.Count == 0) return BadRequest(new { message = "No files uploaded." });

            var dir = GetFactoryEvalDir(id);
            var added = new List<object>();
            var limits = HttpContext.RequestServices.GetRequiredService<InticooInspection.API.Services.Usage.PlanLimitService>();   // hạn mức dung lượng gói
            await limits.EnsureStorageAsync(files.Sum(f => f.Length));
            foreach (var file in files)
            {
                if (file.Length == 0) continue;
                var storedName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
                var filePath   = Path.Combine(dir, storedName);
                await using var stream = new FileStream(filePath, FileMode.Create);
                await file.CopyToAsync(stream);
                limits.Track(file.Length);
                var fe = new VendorFactoryEvalFile
                {
                    VendorId     = id,
                    StoredName   = storedName,
                    OriginalName = file.FileName,
                    ContentType  = file.ContentType,
                    FileSize     = file.Length,
                    UploadedAt   = DateTime.UtcNow
                };
                vendor.FactoryEvalFiles.Add(fe);
                await _db.SaveChangesAsync();
                added.Add(new { id = fe.Id, originalName = fe.OriginalName, contentType = fe.ContentType,
                    fileSize = fe.FileSize, uploadedAt = fe.UploadedAt,
                    downloadUrl = $"{Request.Scheme}://{Request.Host}{UploadsUrl}/vendors/{id}/factory-eval/{fe.StoredName}" });
            }
            return Ok(new { success = true, files = added });
        }

        [HttpGet("{id}/factory-eval/files")]
        [AllowAnonymous]
        public async Task<IActionResult> GetFactoryEvalFiles(int id)
        {
            var files = await _db.Set<VendorFactoryEvalFile>()
                .Where(f => f.VendorId == id).OrderBy(f => f.UploadedAt).ToListAsync();
            var result = files.Select(f => new {
                id = f.Id, originalName = f.OriginalName, contentType = f.ContentType,
                fileSize = f.FileSize, uploadedAt = f.UploadedAt,
                downloadUrl = $"{Request.Scheme}://{Request.Host}{UploadsUrl}/vendors/{id}/factory-eval/{f.StoredName}"
            });
            return Ok(result);
        }

        [HttpGet("{id}/factory-eval/files/{fileId}/download")]
        [AllowAnonymous]
        public async Task<IActionResult> DownloadFactoryEvalFile(int id, int fileId)
        {
            var f = await _db.Set<VendorFactoryEvalFile>().FirstOrDefaultAsync(x => x.Id == fileId && x.VendorId == id);
            if (f == null) return NotFound();
            var path = Path.Combine(GetFactoryEvalDir(id), f.StoredName);
            if (!System.IO.File.Exists(path)) return NotFound();
            return File(await System.IO.File.ReadAllBytesAsync(path), f.ContentType, f.OriginalName);
        }

        [HttpDelete("{id}/factory-eval/files/{fileId}")]
        public async Task<IActionResult> DeleteFactoryEvalFile(int id, int fileId)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create), (ModuleKeys.Directory, PermAction.Edit)) is { } denied) return denied;
            var f = await _db.Set<VendorFactoryEvalFile>().FirstOrDefaultAsync(x => x.Id == fileId && x.VendorId == id);
            if (f == null) return NotFound();
            var path = Path.Combine(GetFactoryEvalDir(id), f.StoredName);
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            _db.Set<VendorFactoryEvalFile>().Remove(f);
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        private string GetFactoryEvalDir(int vendorId)
        {
            var dir = Path.Combine(UploadsDir, "vendors", vendorId.ToString(), "factory-eval");
            Directory.CreateDirectory(dir);
            return dir;
        }

        // ─────────────────────────────────────────────────────────────────
        // GET api/vendors/{vendorCode}/review?year=2026&month=4
        // Performance Overview for a vendor
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("{vendorCode}/review")]
        [AllowAnonymous]
        public async Task<IActionResult> GetVendorReview(string vendorCode, [FromQuery] int? year, [FromQuery] int? month)
        {
            try
            {
                var now          = DateTime.UtcNow;
                var targetYear   = year  ?? now.Year;
                var targetMonth  = month ?? now.Month;

                // Find vendor
                var vendor = await _db.Vendors
                    .AsNoTracking()
                    .FirstOrDefaultAsync(v => v.Code == vendorCode);
                if (vendor == null) return NotFound(new { error = "Vendor not found" });

                var allInsp = await QualityStats.LoadAsync(_db,
                    q => q.Where(i => i.VendorId == vendorCode || i.VendorName == vendor.Name));
                var yearInsp  = allInsp.Where(i => i.InspectionDate.Year == targetYear).ToList();
                var monthInsp = yearInsp.Where(i => i.InspectionDate.Month == targetMonth).ToList();

                // CLC cua vendor (khop theo ma hoac ten vendor)
                var clcAll   = await ClcStats.LoadAsync(_db, q => q.Where(c => c.VendorCode == vendorCode || c.VendorName == vendor.Name));
                var clcYear  = clcAll.Where(c => c.Date.Year == targetYear).ToList();
                var clcMonth = clcYear.Where(c => c.Date.Month == targetMonth).ToList();

                // Block thống kê dùng cho cả "This Month" và "Year"
                object Block(List<InspStat> l, List<ClcStat> clc)
                {
                    var done = l.Where(i => i.IsCompleted).ToList();
                    var passRate = QualityStats.PassRate(l);
                    var judged   = l.Count(i => i.Judged);
                    return new
                    {
                        total        = l.Count + clc.Count,
                        reports      = done.Count + clc.Count(c => c.Submitted),   // Total Inspection Report
                        clc          = clc.Count,
                        clcPassed    = clc.Count(c => c.Passed),
                        clcFailed    = clc.Count(c => c.Failed),
                        clcHeld      = clc.Count(c => c.Held),
                        passed       = l.Count(i => i.Passed),
                        failed       = l.Count(i => i.Failed),
                        judged,
                        passRate,
                        failRate     = judged > 0 ? Math.Round(100 - passRate, 1) : 0,
                        critical     = done.Sum(i => i.Critical),
                        major        = done.Sum(i => i.Major),
                        minor        = done.Sum(i => i.Minor),
                        defTotal     = done.Sum(i => i.Defects),
                        aqlSampling  = done.Sum(i => i.SampleSize), // Total AQL Sampling
                        ppt          = l.Count(i => i.Type == InspectionType.PPT),
                        dpi          = l.Count(i => i.Type == InspectionType.DPI),
                        pst          = l.Count(i => i.Type == InspectionType.PST),
                    };
                }

                var monthlyData = Enumerable.Range(1, 12).Select(m => new
                {
                    month = m,
                    ppt   = yearInsp.Count(i => i.InspectionDate.Month == m && i.Type == InspectionType.PPT),
                    dpi   = yearInsp.Count(i => i.InspectionDate.Month == m && i.Type == InspectionType.DPI),
                    pst   = yearInsp.Count(i => i.InspectionDate.Month == m && i.Type == InspectionType.PST),
                    clc   = ClcStats.InMonth(clcYear, m),
                }).ToList();

                // ── Total Shipment Quantity theo sản phẩm × tháng (PST đã hoàn tất) ──
                var pstDone = yearInsp.Where(i => i.IsCompleted && i.Type == InspectionType.PST).ToList();
                var shipmentByProduct = pstDone
                    .GroupBy(i => i.ProductKey)
                    .Select(g => new
                    {
                        productName = g.First().ProductName,
                        productCode = g.First().ItemNumber,
                        months      = Enumerable.Range(1, 12).Select(m => g.Where(i => i.InspectionDate.Month == m).Sum(i => i.ShipmentQty)).ToArray(),
                        total       = g.Sum(i => i.ShipmentQty)
                    })
                    .OrderByDescending(x => x.total).ToList();

                // ── Vendor Monthly Defect Performance ──
                var monthlyDefect = Enumerable.Range(1, 12).Select(m =>
                {
                    var l = yearInsp.Where(i => i.InspectionDate.Month == m && i.IsCompleted).ToList();
                    return new
                    {
                        month       = m,
                        inspections = l.Count,
                        shipmentQty = l.Where(i => i.Type == InspectionType.PST).Sum(i => i.ShipmentQty),
                        aqlQty      = l.Sum(i => i.SampleSize),
                        defectQty   = l.Sum(i => i.Defects),
                        defectRate  = QualityStats.DefectRateAql(l),
                        topDefect   = QualityStats.TopDefect(l)
                    };
                }).ToList();

                // ── Annual Defect Breakdown (F01..F12, + Other nếu có) ──
                var codes = yearInsp.Where(i => i.IsCompleted).SelectMany(i => i.DefectCodes).ToList();
                var annualDefects = DefectCatalog.Codes.Select(c => (c.Code, c.Name))
                    .Concat(codes.Contains(DefectCatalog.OtherCode) ? new[] { (DefectCatalog.OtherCode, "Other") } : Array.Empty<(string, string)>())
                    .Select(c => new
                    {
                        code = c.Item1,
                        name = c.Item2,
                        qty  = codes.Count(x => x == c.Item1),
                        pct  = QualityStats.Pct(codes.Count(x => x == c.Item1), codes.Count)
                    }).ToList();

                // ── CAPA của vendor (Defect Management) ──
                var vCapas = await _db.DefectCapas.AsNoTracking()
                    .Where(c => c.VendorId == vendorCode || c.VendorName == vendor.Name)
                    .Select(c => new { c.OpenDate, c.Status }).ToListAsync();

                // ── Annual Results (5 năm) ──
                var annualResults = QualityStats.AnnualYears(allInsp).Select(yy =>
                {
                    var l        = allInsp.Where(i => i.InspectionDate.Year == yy).ToList();
                    var done     = l.Where(i => i.IsCompleted).ToList();
                    var shipQty  = done.Where(i => i.Type == InspectionType.PST).Sum(i => i.ShipmentQty);
                    double? pass = l.Any(i => i.Judged) ? QualityStats.PassRate(l) : null;
                    // KPI: Defect Rate = Total Defects ÷ Total Shipment Qty × 100
                    double? defR = shipQty > 0 ? QualityStats.Pct(done.Sum(i => i.Defects), shipQty, 2) : null;
                    var issued   = vCapas.Count(c => c.OpenDate.Year == yy);
                    double? capaRate = issued > 0
                        ? QualityStats.Pct(vCapas.Count(c => c.OpenDate.Year == yy && c.Status == DefectCapaService.StatusClosed), issued)
                        : null;
                    var score    = QualityStats.OverallScore(pass, defR, capaRate);
                    return new
                    {
                        year            = yy,
                        shipmentQty     = shipQty,
                        inspections     = l.Count,
                        passRate        = pass,
                        defectRate      = defR,
                        capaClosureRate = capaRate,
                        capaIssued      = issued,
                        overallScore    = score,
                        rating          = l.Any() ? QualityStats.Rating(score) : "—"
                    };
                }).ToList();

                return Ok(new
                {
                    vendorName = vendor.Name,
                    vendorId   = vendor.Code,
                    targetYear, targetMonth,
                    month = Block(monthInsp, clcMonth),
                    year  = Block(yearInsp, clcYear),
                    monthlyData,
                    shipmentByProduct,
                    shipmentMonthTotals = Enumerable.Range(1, 12).Select(m => pstDone.Where(i => i.InspectionDate.Month == m).Sum(i => i.ShipmentQty)).ToArray(),
                    shipmentTotal = pstDone.Sum(i => i.ShipmentQty),
                    monthlyDefect,
                    annualDefects,
                    annualDefectTotal = codes.Count,
                    annualResults,
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // ── Case-insensitive JSON helpers ───────────────────────────────────
        // QcResultJson được lưu với property PascalCase ("CriticalFound"), nên
        // phải tra cứu không phân biệt hoa/thường để đọc đúng dữ liệu đã lưu.
        private static bool TryGetPropertyCI(System.Text.Json.JsonElement element, string name, out System.Text.Json.JsonElement value)
        {
            if (element.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                foreach (var p in element.EnumerateObject())
                {
                    if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = p.Value;
                        return true;
                    }
                }
            }
            value = default;
            return false;
        }

        private static int GetIntCI(System.Text.Json.JsonElement element, string name)
        {
            if (TryGetPropertyCI(element, name, out var v) &&
                v.ValueKind == System.Text.Json.JsonValueKind.Number &&
                v.TryGetInt32(out var n))
            {
                return n;
            }
            return 0;
        }

        // ─────────────────────────────────────────────────────────────────
        // GET api/vendors/template
        // ─────────────────────────────────────────────────────────────────
        [HttpGet("template")]
        [AllowAnonymous]
        public IActionResult DownloadImportTemplate([FromQuery] string? lang)
            => ImportHelper.ServeTemplate(_env, "Vendors_Import_Template.xlsx", lang);

        // ─────────────────────────────────────────────────────────────────
        // POST api/vendors/import
        // ─────────────────────────────────────────────────────────────────
        [HttpPost("import")]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<IActionResult> Import(IFormFile file)
        {
            if (await HttpContext.RequestServices.GetRequiredService<UserAccess>().RequireAsync((ModuleKeys.Directory, PermAction.Create)) is { } denied) return denied;
            var validateError = ImportHelper.ValidateFile(file);
            if (validateError != null) return validateError;

            var rows = new List<VendorImportRow>();
            var errors = new List<ImportRowError>();

            try
            {
                using var stream = file.OpenReadStream();
                using var workbook = new XLWorkbook(stream);
                var sheet = workbook.Worksheets.FirstOrDefault(
                    s => string.Equals(s.Name, "Data", StringComparison.OrdinalIgnoreCase));
                if (sheet == null)
                    return BadRequest(new { success = false, message = "Sheet 'Data' not found." });

                var headerMap = ImportHelper.ReadHeaderMap(sheet, headerRow: 1);
                if (!headerMap.ContainsKey("Name") && !headerMap.ContainsKey("Name*"))
                    return BadRequest(new { success = false, message = "Missing required column: Name" });

                int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
                for (int r = 2; r <= lastRow; r++)
                {
                    var row = ReadVendorRow(sheet, r, headerMap);
                    if (row.IsEmpty()) continue;
                    row.RowNumber = r;
                    rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = $"Failed to read Excel: {ex.Message}" });
            }

            if (rows.Count == 0)
                return BadRequest(new { success = false, message = "No data rows found." });

            var lastV = await _db.Vendors
                .Where(v => v.Code.StartsWith("VP"))
                .OrderByDescending(v => v.Code)
                .FirstOrDefaultAsync();
            int nextNum = 100001;
            if (lastV != null && lastV.Code.Length > 2 && int.TryParse(lastV.Code.Substring(2), out int n))
                nextNum = n + 1;

            var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Trùng tên nhà cung cấp (đã có hoặc lặp trong file) → lỗi dòng, không ghi đè
            var existingNames = new HashSet<string>(await _db.Vendors.Select(v => v.Name).ToListAsync(),
                                                    StringComparer.OrdinalIgnoreCase);
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int created = 0;

            foreach (var row in rows)
            {
                var rowErrs = new List<string>();
                if (string.IsNullOrWhiteSpace(row.Name)) rowErrs.Add("Name is required.");
                else if (existingNames.Contains(row.Name.Trim())) rowErrs.Add($"Vendor '{row.Name}' already exists in system.");
                else if (!seenNames.Add(row.Name.Trim())) rowErrs.Add($"Duplicate Name '{row.Name}' in file.");
                if (!string.IsNullOrEmpty(row.ContactEmail) && !ImportHelper.IsValidEmail(row.ContactEmail))
                    rowErrs.Add("ContactEmail format is invalid.");

                int typeVal = 0, statusVal = 0;
                if (!string.IsNullOrWhiteSpace(row.Type))
                {
                    if (Enum.TryParse(typeof(VendorType), row.Type, true, out var t)) typeVal = (int)t!;
                    else rowErrs.Add($"Type '{row.Type}' is not valid. Allowed: {string.Join(", ", Enum.GetNames(typeof(VendorType)))}");
                }
                if (!string.IsNullOrWhiteSpace(row.Status))
                {
                    if (Enum.TryParse(typeof(VendorStatus), row.Status, true, out var s)) statusVal = (int)s!;
                    else rowErrs.Add($"Status '{row.Status}' is not valid. Allowed: {string.Join(", ", Enum.GetNames(typeof(VendorStatus)))}");
                }

                if (rowErrs.Count > 0)
                {
                    errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.Name, Errors = rowErrs });
                    continue;
                }

                try
                {
                    var code = string.IsNullOrWhiteSpace(row.Code) ? $"VP{nextNum}" : row.Code!.Trim();

                    if (!seenCodes.Add(code))
                    {
                        errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.Name,
                            Errors = new List<string> { $"Duplicate Code '{code}' in file." } });
                        continue;
                    }
                    if (await _db.Vendors.AnyAsync(v => v.Code == code))
                    {
                        errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.Name,
                            Errors = new List<string> { $"Vendor code '{code}' already exists." } });
                        continue;
                    }

                    var vendor = new Vendor
                    {
                        Code           = code,
                        Name           = row.Name!,
                        ShortName      = row.ShortName,
                        Type           = (VendorType)typeVal,
                        Status         = (VendorStatus)statusVal,
                        Category       = row.Category,
                        BusinessType   = NormalizeBusinessTypes(row.BusinessType),
                        TaxCode        = row.TaxCode,
                        BusinessRegNo  = row.BusinessRegNo,
                        Phone          = row.Phone,
                        Website        = row.Website,
                        Notes          = row.Notes,
                        Address1       = row.Address1,
                        Address2       = row.Address2,
                        City           = row.City,
                        State          = row.State,
                        Country        = row.Country,
                        PostalCode     = row.PostalCode,
                        ContactName    = row.ContactName,
                        ContactTitle   = row.ContactTitle,
                        ContactPhone   = row.ContactPhone,
                        ContactEmail   = row.ContactEmail,
                        FactoryEvaluationNotes = row.FactoryEvaluationNotes,
                        CreatedAt      = DateTime.UtcNow,
                    };

                    _db.Vendors.Add(vendor);
                    await _db.SaveChangesAsync();
                    if (string.IsNullOrWhiteSpace(row.Code)) nextNum++;
                    created++;
                }
                catch (Exception ex)
                {
                    errors.Add(new ImportRowError { Row = row.RowNumber, Key = row.Name,
                        Errors = new List<string> { ex.InnerException?.Message ?? ex.Message } });
                }
            }

            return Ok(new { success = errors.Count == 0, totalRows = rows.Count, created, failed = errors.Count, errors });
        }

        // Business Type nhập từ Excel: tách theo , ; /, khớp không phân biệt hoa thường với danh mục hợp lệ, bỏ giá trị lạ
        private static readonly string[] ValidBusinessTypes = { "Manufacturer", "Exporter", "Supplier", "Trading Company", "Other" };
        private static string? NormalizeBusinessTypes(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var picked = raw.Split(new[] { ',', ';', '/', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => ValidBusinessTypes.FirstOrDefault(v => string.Equals(v, x, StringComparison.OrdinalIgnoreCase)))
                .Where(x => x != null).Distinct().ToList();
            return picked.Count == 0 ? null : string.Join(", ", picked);
        }

        private static VendorImportRow ReadVendorRow(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map)
            => new VendorImportRow
            {
                Code           = ImportHelper.GetStr(sheet, rowNum, map, "Code"),
                Name           = ImportHelper.GetStr(sheet, rowNum, map, "Name"),
                ShortName      = ImportHelper.GetStr(sheet, rowNum, map, "ShortName"),
                Type           = ImportHelper.GetStr(sheet, rowNum, map, "Type"),
                Status         = ImportHelper.GetStr(sheet, rowNum, map, "Status"),
                Category       = ImportHelper.GetStr(sheet, rowNum, map, "Category"),
                BusinessType   = ImportHelper.GetStr(sheet, rowNum, map, "BusinessType"),
                TaxCode        = ImportHelper.GetStr(sheet, rowNum, map, "TaxCode"),
                BusinessRegNo  = ImportHelper.GetStr(sheet, rowNum, map, "BusinessRegNo"),
                Phone          = ImportHelper.GetStr(sheet, rowNum, map, "Phone"),
                Website        = ImportHelper.GetStr(sheet, rowNum, map, "Website"),
                Notes          = ImportHelper.GetStr(sheet, rowNum, map, "Notes"),
                Address1       = ImportHelper.GetStr(sheet, rowNum, map, "Address1"),
                Address2       = ImportHelper.GetStr(sheet, rowNum, map, "Address2"),
                City           = ImportHelper.GetStr(sheet, rowNum, map, "City"),
                State          = ImportHelper.GetStr(sheet, rowNum, map, "State"),
                Country        = ImportHelper.GetStr(sheet, rowNum, map, "Country"),
                PostalCode     = ImportHelper.GetStr(sheet, rowNum, map, "PostalCode"),
                ContactName    = ImportHelper.GetStr(sheet, rowNum, map, "ContactName"),
                ContactTitle   = ImportHelper.GetStr(sheet, rowNum, map, "ContactTitle"),
                ContactPhone   = ImportHelper.GetStr(sheet, rowNum, map, "ContactPhone"),
                ContactEmail   = ImportHelper.GetStr(sheet, rowNum, map, "ContactEmail"),
                FactoryEvaluationNotes = ImportHelper.GetStr(sheet, rowNum, map, "FactoryEvaluationNotes"),
            };

        }

    // ─────────────────────────────────────────────────────────────────
    // DTOs / Request models
    // ─────────────────────────────────────────────────────────────────

    public class VendorRequest
    {
        public string  Code           { get; set; } = "";
        public string  Name           { get; set; } = "";
        public string? ShortName      { get; set; }
        public int     Type           { get; set; } = 0;
        public int     Status         { get; set; } = 0;
        public string? Category       { get; set; }
        public string? BusinessType   { get; set; }
        public string? TaxCode        { get; set; }
        public string? BusinessRegNo  { get; set; }
        public string? Phone          { get; set; }
        public string? Website        { get; set; }
        public string? Notes          { get; set; }
        public string? Address1       { get; set; }
        public string? Address2       { get; set; }
        public string? City           { get; set; }
        public string? State          { get; set; }
        public string? Country        { get; set; }
        public string? PostalCode     { get; set; }
        public string? ContactName    { get; set; }
        public string? ContactTitle   { get; set; }
        public string? ContactPhone   { get; set; }
        public string? ContactEmail   { get; set; }
        // Factory Evaluation
        public string? FactoryEvaluationNotes { get; set; }
        // Legacy
        public string? CompanyAddress { get; set; }
        public string? BillingAddress { get; set; }
    }

    public class AttachmentDto
    {
        public int      Id           { get; set; }
        public string   OriginalName { get; set; } = "";
        public string   ContentType  { get; set; } = "";
        public long     FileSize     { get; set; }
        public DateTime UploadedAt   { get; set; }
        public string   DownloadUrl  { get; set; } = "";
    }

    public class VendorDto
    {
        public int              Id             { get; set; }
        public string           Code           { get; set; } = "";
        public string           Name           { get; set; } = "";
        public string?          ShortName      { get; set; }
        public int              Type           { get; set; }
        public int              Status         { get; set; }
        public string?          Category       { get; set; }
        public string?          BusinessType   { get; set; }
        public string?          TaxCode        { get; set; }
        public string?          BusinessRegNo  { get; set; }
        public string?          Phone          { get; set; }
        public string?          Website        { get; set; }
        public string?          Notes          { get; set; }
        public string?          Address1       { get; set; }
        public string?          Address2       { get; set; }
        public string?          City           { get; set; }
        public string?          State          { get; set; }
        public string?          Country        { get; set; }
        public string?          PostalCode     { get; set; }
        public string?          ContactName    { get; set; }
        public string?          ContactTitle   { get; set; }
        public string?          ContactPhone   { get; set; }
        public string?          ContactEmail   { get; set; }
        public string?          FactoryEvaluationNotes { get; set; }
        public string?          CompanyAddress { get; set; }
        public string?          BillingAddress { get; set; }
        public string?          AttachmentPath { get; set; }
        public string?          AttachmentName { get; set; }
        public DateTime         CreatedAt      { get; set; }
        public List<AttachmentDto> Attachments       { get; set; } = new();
        public int                 FactoryEvalFileCount { get; set; }
    }

    public class VendorImportRow
    {
        public string? BusinessType  { get; set; }
        public int     RowNumber     { get; set; }
        public string? Code          { get; set; }
        public string? Name          { get; set; }
        public string? ShortName     { get; set; }
        public string? Type          { get; set; }
        public string? Status        { get; set; }
        public string? Category      { get; set; }
        public string? TaxCode       { get; set; }
        public string? BusinessRegNo { get; set; }
        public string? Phone         { get; set; }
        public string? Website       { get; set; }
        public string? Notes         { get; set; }
        public string? Address1      { get; set; }
        public string? Address2      { get; set; }
        public string? City          { get; set; }
        public string? State         { get; set; }
        public string? Country       { get; set; }
        public string? PostalCode    { get; set; }
        public string? ContactName   { get; set; }
        public string? ContactTitle  { get; set; }
        public string? ContactPhone  { get; set; }
        public string? ContactEmail  { get; set; }
        public string? FactoryEvaluationNotes { get; set; }
        public bool IsEmpty() =>
            string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Code) &&
            string.IsNullOrWhiteSpace(TaxCode) && string.IsNullOrWhiteSpace(ContactEmail);
    }

}
