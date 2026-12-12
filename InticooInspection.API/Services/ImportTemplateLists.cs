using ClosedXML.Excel;
using InticooInspection.API.Controllers;

namespace InticooInspection.API.Services;

/// <summary>
/// Đổ danh sách thật của công ty (khách hàng, nhà cung cấp, inspector...) vào sheet ẩn "Lists" của file mẫu import
/// lúc người dùng tải về, rồi gắn dropdown cho cột tương ứng. Dropdown chỉ cảnh báo (Warning) nên vẫn gõ tay được
/// mã/tên khác — importer tự tra theo mã / tên / tên viết tắt.
/// </summary>
public static class ImportTemplateLists
{
    public const string SheetName = "Lists";
    const int MaxDataRow = 1000;

    /// <param name="lists">Tên danh sách → giá trị.</param>
    /// <param name="bindings">(sheet dữ liệu, mã cột, tên danh sách).</param>
    /// <param name="headerRow">Dòng tiêu đề của các sheet dữ liệu.</param>
    public static void Apply(XLWorkbook wb, IReadOnlyDictionary<string, List<string>> lists,
                             IEnumerable<(string Sheet, string Column, string List)> bindings, int headerRow = 1)
    {
        var ws = ImportHelper.FindSheet(wb, SheetName) ?? wb.Worksheets.Add(SheetName);
        ws.Clear();

        var ranges = new Dictionary<string, IXLRange>(StringComparer.OrdinalIgnoreCase);
        int col = 1;
        foreach (var (name, values) in lists)
        {
            ws.Cell(1, col).Value = name;
            ws.Cell(1, col).Style.Font.Bold = true;
            var clean = values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            for (int i = 0; i < clean.Count; i++) ws.Cell(i + 2, col).Value = clean[i];
            if (clean.Count > 0) ranges[name] = ws.Range(2, col, clean.Count + 1, col);
            ws.Column(col).AdjustToContents();
            col++;
        }
        ws.Visibility = XLWorksheetVisibility.Hidden;

        foreach (var (sheetName, column, listName) in bindings)
        {
            if (!ranges.TryGetValue(listName, out var range)) continue;
            var sheet = ImportHelper.FindSheet(wb, sheetName);
            if (sheet == null) continue;
            var map = ImportHelper.ReadHeaderMap(sheet, headerRow);
            if (!map.TryGetValue(column, out var c)) continue;

            var dv = sheet.Range(headerRow + 1, c, MaxDataRow, c).CreateDataValidation();
            dv.List(range, true);
            dv.IgnoreBlanks = true;
            dv.ErrorStyle = XLErrorStyle.Warning;
            dv.ErrorTitle = "Not in list";
            dv.ErrorMessage = "This value is not in the current list. Continue only if the code/name exists in the system.";
        }
    }
}
