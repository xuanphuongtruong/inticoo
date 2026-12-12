using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using System.Globalization;

namespace InticooInspection.API.Controllers
{
    public static class ImportHelper
    {
        public static Dictionary<string, int> ReadHeaderMap(IXLWorksheet sheet, int headerRow = 1)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int lastCol = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
            for (int c = 1; c <= lastCol; c++)
            {
                var raw = sheet.Cell(headerRow, c).GetString().Trim();
                if (string.IsNullOrEmpty(raw)) continue;
                var key = raw.TrimEnd('*').Trim();
                if (!map.ContainsKey(key)) map[key] = c;
                if (!map.ContainsKey(raw)) map[raw] = c;
                // Template đã dịch: "Tên công ty* (CompanyName)" → nhận theo mã kỹ thuật trong ngoặc
                var m = System.Text.RegularExpressions.Regex.Match(raw, @"\(([A-Za-z][A-Za-z0-9_]*)\*?\)\s*$");
                if (m.Success && !map.ContainsKey(m.Groups[1].Value)) map[m.Groups[1].Value] = c;
            }
            return map;
        }

        public static string? GetStr(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key)
        {
            int col;
            if (!map.TryGetValue(key, out col) && !map.TryGetValue(key + "*", out col))
                return null;
            var cell = sheet.Cell(rowNum, col);
            if (cell.IsEmpty()) return null;
            var s = cell.GetString().Trim();
            return string.IsNullOrEmpty(s) ? null : s;
        }

        public static DateTime? GetDate(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key)
        {
            int col;
            if (!map.TryGetValue(key, out col) && !map.TryGetValue(key + "*", out col))
                return null;
            var cell = sheet.Cell(rowNum, col);
            if (cell.IsEmpty()) return null;
            if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime();

            var s = cell.GetString().Trim();
            if (string.IsNullOrEmpty(s)) return null;
            string[] formats = { "yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy", "dd-MM-yyyy", "yyyy/MM/dd" };
            if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return dt;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt;
            return null;
        }

        public static int? GetInt(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key)
        {
            int col;
            if (!map.TryGetValue(key, out col) && !map.TryGetValue(key + "*", out col))
                return null;
            var cell = sheet.Cell(rowNum, col);
            if (cell.IsEmpty()) return null;
            if (cell.DataType == XLDataType.Number) return (int)cell.GetDouble();
            if (int.TryParse(cell.GetString().Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var i))
                return i;
            return null;
        }

        public static decimal? GetDecimal(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key)
        {
            int col;
            if (!map.TryGetValue(key, out col) && !map.TryGetValue(key + "*", out col))
                return null;
            var cell = sheet.Cell(rowNum, col);
            if (cell.IsEmpty()) return null;
            if (cell.DataType == XLDataType.Number) return (decimal)cell.GetDouble();
            if (decimal.TryParse(cell.GetString().Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
                return d;
            return null;
        }

        public static bool? GetBool(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key)
        {
            int col;
            if (!map.TryGetValue(key, out col) && !map.TryGetValue(key + "*", out col))
                return null;
            var cell = sheet.Cell(rowNum, col);
            if (cell.IsEmpty()) return null;
            if (cell.DataType == XLDataType.Boolean) return cell.GetBoolean();
            var s = cell.GetString().Trim().ToUpperInvariant();
            return s switch
            {
                "TRUE" or "1" or "YES" or "Y" or "ACTIVE"   => true,
                "FALSE" or "0" or "NO" or "N" or "INACTIVE" => false,
                _ => (bool?)null
            };
        }

        /// <summary>Giờ "HH:mm": nhận ô kiểu giờ/ngày-giờ của Excel, số thập phân (phần của ngày) hoặc chữ "8:30".
        /// Sai định dạng → <paramref name="invalid"/> = true.</summary>
        public static string? GetTime(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key, out bool invalid)
        {
            invalid = false;
            int col;
            if (!map.TryGetValue(key, out col) && !map.TryGetValue(key + "*", out col)) return null;
            var cell = sheet.Cell(rowNum, col);
            if (cell.IsEmpty()) return null;
            TimeSpan? t = cell.DataType switch
            {
                XLDataType.TimeSpan => cell.GetTimeSpan(),
                XLDataType.DateTime => cell.GetDateTime().TimeOfDay,
                XLDataType.Number   => TimeSpan.FromDays(cell.GetDouble() % 1),
                _ => TimeSpan.TryParse(cell.GetString().Trim(), CultureInfo.InvariantCulture, out var ts) ? ts : null,
            };
            if (t == null || t.Value < TimeSpan.Zero || t.Value >= TimeSpan.FromDays(1)) { invalid = true; return null; }
            var r = TimeSpan.FromMinutes(Math.Round(t.Value.TotalMinutes));
            return $"{(int)r.TotalHours % 24:D2}:{r.Minutes:D2}";
        }

        /// <summary>Tách 1 ô thành danh sách (ngăn bằng ; , xuống dòng) — dùng cho nhiều link ảnh, nhiều mã khách...</summary>
        public static List<string> GetList(IXLWorksheet sheet, int rowNum, Dictionary<string, int> map, string key,
                                           params char[] separators)
        {
            var s = GetStr(sheet, rowNum, map, key);
            if (s == null) return new List<string>();
            if (separators.Length == 0) separators = new[] { ';', ',', '\n', '\r' };
            return s.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Ảnh chèn trong sheet, nhóm theo dòng của ô góc trên-trái (Excel: Insert → Pictures → Place over Cells).
        /// Ảnh kiểu "Place in Cell" (Excel 365) không phải drawing nên ClosedXML không thấy.
        /// </summary>
        public static Dictionary<int, List<ClosedXML.Excel.Drawings.IXLPicture>> ReadPicturesByRow(IXLWorksheet sheet)
        {
            var result = new Dictionary<int, List<ClosedXML.Excel.Drawings.IXLPicture>>();
            foreach (var pic in sheet.Pictures)
            {
                var row = pic.TopLeftCell?.Address.RowNumber ?? 0;
                if (row <= 0) continue;
                if (!result.TryGetValue(row, out var list)) result[row] = list = new();
                list.Add(pic);
            }
            foreach (var list in result.Values)
                list.Sort((a, b) => (a.TopLeftCell.Address.ColumnNumber, a.Left).CompareTo((b.TopLeftCell.Address.ColumnNumber, b.Left)));
            return result;
        }

        /// <summary>Sheet theo tên (không phân biệt hoa thường), null nếu không có.</summary>
        public static IXLWorksheet? FindSheet(XLWorkbook wb, string name)
            => wb.Worksheets.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        public static bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            try { var _ = new System.Net.Mail.MailAddress(email); return true; }
            catch { return false; }
        }

        /// <param name="lang">Ngôn ngữ người dùng (en/vi/zh/ms) — dịch tiêu đề cột, xem ImportTemplateLocalizer.</param>
        /// <param name="headerRow">Dòng tiêu đề cột của template (Inspector = 3, còn lại = 1).</param>
        /// <param name="enrich">Bổ sung lúc tải (vd. đổ danh sách khách/nhà cung cấp thật vào sheet Lists + dropdown).</param>
        public static IActionResult ServeTemplate(IWebHostEnvironment env, string fileName, string? lang = null, int headerRow = 1,
                                                  Action<XLWorkbook>? enrich = null)
        {
            // Ưu tiên Templates/ đi kèm bản build API; fallback wwwroot/templates (cách cũ)
            var path = Path.Combine(AppContext.BaseDirectory, "Templates", fileName);
            if (!System.IO.File.Exists(path))
                path = Path.Combine(env.WebRootPath ?? "wwwroot", "templates", fileName);
            if (!System.IO.File.Exists(path))
                return new NotFoundObjectResult(new { success = false, message = $"Template '{fileName}' not found." });

            var bytes = InticooInspection.API.Services.ImportTemplateLocalizer.Localize(
                System.IO.File.ReadAllBytes(path), lang, headerRow);
            if (enrich != null)
            {
                using var input = new MemoryStream(bytes);
                using var wb = new XLWorkbook(input);
                enrich(wb);
                using var output = new MemoryStream();
                wb.SaveAs(output);
                bytes = output.ToArray();
            }
            return new FileContentResult(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
            {
                FileDownloadName = fileName
            };
        }

        public static IActionResult? ValidateFile(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return new BadRequestObjectResult(new { success = false, message = "No file uploaded." });
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext != ".xlsx" && ext != ".xlsm")
                return new BadRequestObjectResult(new { success = false, message = "Only .xlsx or .xlsm files are allowed." });
            return null;
        }
    }

    // DTO chung cho error response - dùng cho cả 4 controller
    public class ImportRowError
    {
        public int          Row    { get; set; }
        public string?      Key    { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
