using ClosedXML.Excel;

namespace InticooInspection.API.Services;

/// <summary>
/// Dịch file mẫu Excel import theo ngôn ngữ người dùng (en/vi/zh/ms).
/// - Tiêu đề cột: "{nhãn đã dịch}{*} ({MãKỹThuật})" — ImportHelper.ReadHeaderMap đọc mã trong ngoặc,
///   nên file đã dịch vẫn import đúng; file mẫu cũ (chỉ có mã) vẫn dùng được.
/// - Tiếng Anh: trả nguyên file gốc.
/// Thêm cột mới vào template: thêm nhãn vào <see cref="Labels"/> (thiếu nhãn → giữ nguyên mã kỹ thuật).
/// </summary>
public static class ImportTemplateLocalizer
{
    private static readonly string[] Langs = { "vi", "zh", "ms" };

    // Mã cột → [vi, zh, ms]
    private static readonly Dictionary<string, string[]> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CompanyName"]   = new[] { "Tên công ty", "公司名称", "Nama syarikat" },
        ["ShortName"]     = new[] { "Tên viết tắt", "简称", "Nama ringkas" },
        ["BusinessType"]  = new[] { "Loại hình kinh doanh", "业务类型", "Jenis perniagaan" },
        ["Category"]      = new[] { "Danh mục", "类别", "Kategori" },
        ["TaxCode"]       = new[] { "Mã số thuế", "税号", "Kod cukai" },
        ["BusinessRefNo"] = new[] { "Số đăng ký kinh doanh", "营业执照号", "No. pendaftaran perniagaan" },
        ["BusinessRegNo"] = new[] { "Số đăng ký kinh doanh", "营业执照号", "No. pendaftaran perniagaan" },
        ["Phone"]         = new[] { "Điện thoại", "电话", "Telefon" },
        ["PhoneNumber"]   = new[] { "Điện thoại", "电话", "Telefon" },
        ["OfficePhone"]   = new[] { "Điện thoại văn phòng", "办公电话", "Telefon pejabat" },
        ["Website"]       = new[] { "Website", "网站", "Laman web" },
        ["Address1"]      = new[] { "Địa chỉ 1", "地址 1", "Alamat 1" },
        ["Address2"]      = new[] { "Địa chỉ 2", "地址 2", "Alamat 2" },
        ["City"]          = new[] { "Thành phố", "城市", "Bandar" },
        ["State"]         = new[] { "Tỉnh / Bang", "州 / 省", "Negeri / Wilayah" },
        ["Country"]       = new[] { "Quốc gia", "国家", "Negara" },
        ["PostalCode"]    = new[] { "Mã bưu chính", "邮政编码", "Poskod" },
        ["ContactPerson"] = new[] { "Người liên hệ", "联系人", "Nama hubungan" },
        ["ContactName"]   = new[] { "Người liên hệ", "联系人", "Nama hubungan" },
        ["ContactTitle"]  = new[] { "Chức vụ người liên hệ", "联系人职位", "Jawatan hubungan" },
        ["ContactPhone"]  = new[] { "Điện thoại người liên hệ", "联系人电话", "Telefon hubungan" },
        ["ContactEmail"]  = new[] { "Email người liên hệ", "联系人邮箱", "E-mel hubungan" },
        ["Position"]      = new[] { "Chức vụ", "职位", "Jawatan" },
        ["Mobile"]        = new[] { "Di động", "手机", "Telefon bimbit" },
        ["Email"]         = new[] { "Email", "邮箱", "E-mel" },
        ["Notes"]         = new[] { "Ghi chú", "备注", "Catatan" },
        ["Remark"]        = new[] { "Ghi chú", "备注", "Catatan" },
        ["IsActive"]      = new[] { "Hoạt động (TRUE/FALSE)", "启用 (TRUE/FALSE)", "Aktif (TRUE/FALSE)" },
        ["Name"]          = new[] { "Tên nhà cung cấp", "供应商名称", "Nama pembekal" },
        ["Type"]          = new[] { "Loại", "类型", "Jenis" },
        ["Status"]        = new[] { "Trạng thái", "状态", "Status" },
        ["FactoryEvaluationNotes"] = new[] { "Ghi chú đánh giá nhà máy", "工厂评估备注", "Nota penilaian kilang" },
        ["CustomerName"]  = new[] { "Khách hàng (mã/tên)", "客户（编号/名称）", "Pelanggan (kod/nama)" },
        ["VendorName"]    = new[] { "Nhà cung cấp (mã/tên)", "供应商（编号/名称）", "Pembekal (kod/nama)" },
        ["ProductType"]   = new[] { "Loại sản phẩm", "产品类型", "Jenis produk" },
        ["ProductName"]   = new[] { "Tên sản phẩm", "产品名称", "Nama produk" },
        ["ProductCode"]   = new[] { "Mã sản phẩm", "产品编号", "Kod produk" },
        ["ItemNumber"]    = new[] { "Mã hàng", "货号", "Nombor item" },
        ["ProductColor"]  = new[] { "Màu sắc", "颜色", "Warna" },
        ["ProductSize"]   = new[] { "Kích cỡ", "尺码", "Saiz" },
        ["SizeL"]         = new[] { "Dài (L)", "长 (L)", "Panjang (L)" },
        ["SizeW"]         = new[] { "Rộng (W)", "宽 (W)", "Lebar (W)" },
        ["SizeH"]         = new[] { "Cao (H)", "高 (H)", "Tinggi (H)" },
        ["Weight"]        = new[] { "Trọng lượng (kg)", "重量 (kg)", "Berat (kg)" },
        ["PhotoUrl"]      = new[] { "Link ảnh", "图片链接", "Pautan foto" },
        ["EstablishDate"] = new[] { "Ngày tạo (yyyy-MM-dd)", "建立日期 (yyyy-MM-dd)", "Tarikh ditubuhkan (yyyy-MM-dd)" },
        ["InspectorId"]   = new[] { "Mã kiểm hàng viên", "验货员编号", "ID pemeriksa" },
        ["FullName"]      = new[] { "Họ tên", "全名", "Nama penuh" },
        ["UserName"]      = new[] { "Tên đăng nhập", "用户名", "Nama pengguna" },
        ["Password"]      = new[] { "Mật khẩu", "密码", "Kata laluan" },
        ["DateOfBirth"]   = new[] { "Ngày sinh (yyyy-MM-dd)", "出生日期 (yyyy-MM-dd)", "Tarikh lahir (yyyy-MM-dd)" },
        ["Gender"]        = new[] { "Giới tính", "性别", "Jantina" },
        ["Nationality"]   = new[] { "Quốc tịch", "国籍", "Kewarganegaraan" },
        ["IdType"]        = new[] { "Loại giấy tờ", "证件类型", "Jenis pengenalan" },
        ["IdNumber"]      = new[] { "Số giấy tờ", "证件号码", "Nombor pengenalan" },
        ["InspectionStartYear"] = new[] { "Năm bắt đầu kiểm hàng", "开始验货年份", "Tahun mula pemeriksaan" },
        ["Language"]      = new[] { "Ngôn ngữ sử dụng", "掌握语言", "Bahasa" },
        ["CustomerId"]    = new[] { "Mã khách hàng", "客户编号", "ID pelanggan" },
        ["PageAccess"]    = new[] { "Quyền truy cập trang", "页面权限", "Akses halaman" },
        ["Role"]          = new[] { "Vai trò", "角色", "Peranan" },
        // ── Bổ sung 11/2026: ảnh/carton sản phẩm, cột còn thiếu, Container Loading Check ──
        ["Photos"]        = new[] { "Ảnh sản phẩm (chèn ảnh vào dòng)", "产品图片（插入到本行）", "Foto produk (sisip dalam baris)" },
        ["Photo1"]        = new[] { "Ảnh 1 (ảnh chính)", "图片 1（主图）", "Foto 1 (utama)" },
        ["Photo2"]        = new[] { "Ảnh 2", "图片 2", "Foto 2" },
        ["Photo3"]        = new[] { "Ảnh 3", "图片 3", "Foto 3" },
        ["Photo4"]        = new[] { "Ảnh 4", "图片 4", "Foto 4" },
        ["Photo5"]        = new[] { "Ảnh 5", "图片 5", "Foto 5" },
        ["Photo6"]        = new[] { "Ảnh 6", "图片 6", "Foto 6" },
        ["Photo7"]        = new[] { "Ảnh 7", "图片 7", "Foto 7" },
        ["Photo8"]        = new[] { "Ảnh 8", "图片 8", "Foto 8" },
        ["PhotoUrls"]     = new[] { "Link ảnh (nhiều link cách ;)", "图片链接（多个用 ; 分隔）", "Pautan foto (pisah dengan ;)" },
        ["CartonQuantity"] = new[] { "Số carton / sản phẩm", "每件产品箱数", "Bilangan karton" },
        ["CartonVariant"] = new[] { "Loại carton", "纸箱类型", "Jenis karton" },
        ["Description"]   = new[] { "Mô tả", "描述", "Keterangan" },
        ["PackagingQuantity"] = new[] { "Quy cách đóng gói", "包装数量", "Kuantiti pembungkusan" },
        ["ReceiveInspectionReport"] = new[] { "Nhận báo cáo kiểm hàng (TRUE/FALSE)", "接收验货报告 (TRUE/FALSE)", "Terima laporan pemeriksaan (TRUE/FALSE)" },
        ["ReportEmailType"] = new[] { "Email nhận báo cáo (Registered/Alternate)", "报告接收邮箱 (Registered/Alternate)", "E-mel laporan (Registered/Alternate)" },
        ["AlternateReportEmail"] = new[] { "Email nhận báo cáo khác", "备用报告邮箱", "E-mel laporan alternatif" },
        ["Code"]          = new[] { "Mã nhà cung cấp (trống = tự sinh)", "供应商编号（留空自动生成）", "Kod pembekal (kosong = auto)" },
        ["Department"]    = new[] { "Phòng ban", "部门", "Jabatan" },
        ["CustomerIds"]   = new[] { "Khách hàng được xem (mã cách ;)", "可查看客户（编号用 ; 分隔）", "Pelanggan dibenarkan (kod pisah ;)" },
        ["JobRef"]        = new[] { "Mã tham chiếu job", "任务参考号", "Rujukan kerja" },
        ["ContainerNo"]   = new[] { "Số container", "集装箱号", "No. kontena" },
        ["ContainerType"] = new[] { "Loại container", "集装箱类型", "Jenis kontena" },
        ["PoNumber"]      = new[] { "Số PO", "订单号 (PO)", "No. PO" },
        ["PlannedLoadingDate"] = new[] { "Ngày đóng hàng dự kiến (yyyy-MM-dd)", "计划装柜日期 (yyyy-MM-dd)", "Tarikh muatan dirancang (yyyy-MM-dd)" },
        ["PlannedStartTime"] = new[] { "Giờ bắt đầu dự kiến (HH:mm)", "计划开始时间 (HH:mm)", "Masa mula dirancang (HH:mm)" },
        ["PlannedEndTime"]   = new[] { "Giờ kết thúc dự kiến (HH:mm)", "计划结束时间 (HH:mm)", "Masa tamat dirancang (HH:mm)" },
        ["ShipmentReference"] = new[] { "Mã lô hàng", "货运参考号", "Rujukan penghantaran" },
        ["Destination"]   = new[] { "Nơi đến", "目的地", "Destinasi" },
        ["LoadingMethod"] = new[] { "Phương thức xếp hàng", "装柜方式", "Kaedah muatan" },
        ["TruckNo"]       = new[] { "Số xe", "车牌号", "No. lori" },
        ["LoadingLocation"] = new[] { "Nơi xếp hàng", "装柜地点", "Lokasi muatan" },
        ["LoadingAddress"] = new[] { "Địa chỉ xếp hàng", "装柜地址", "Alamat muatan" },
        ["CargoDescription"] = new[] { "Mô tả hàng hóa", "货物描述", "Keterangan kargo" },
        ["Inspector"]     = new[] { "Inspector (mã/tên đăng nhập/email)", "验货员（编号/用户名/邮箱）", "Pemeriksa (ID/nama pengguna/e-mel)" },
        ["InspectionDate"] = new[] { "Ngày kiểm (yyyy-MM-dd)", "验货日期 (yyyy-MM-dd)", "Tarikh pemeriksaan (yyyy-MM-dd)" },
        ["InspectionStartTime"] = new[] { "Giờ bắt đầu kiểm (HH:mm)", "验货开始时间 (HH:mm)", "Masa mula pemeriksaan (HH:mm)" },
        ["InspectionEndTime"]   = new[] { "Giờ kết thúc kiểm (HH:mm)", "验货结束时间 (HH:mm)", "Masa tamat pemeriksaan (HH:mm)" },
        ["JobRemarks"]    = new[] { "Ghi chú job", "任务备注", "Catatan kerja" },
        ["PlannedCartons"] = new[] { "Số carton kế hoạch", "计划箱数", "Karton dirancang" },
        ["PlannedQty"]    = new[] { "Số lượng kế hoạch", "计划数量", "Kuantiti dirancang" },
        ["Unit"]          = new[] { "Đơn vị", "单位", "Unit" },
    };

    // Câu hướng dẫn (sheet Guide, tiêu đề, chú thích): file Templates/ImportGuide.i18n.json do
    // tools/import_templates/build_templates.py sinh cùng lúc với các file mẫu — { "câu tiếng Anh": [vi, zh, ms] }.
    private static readonly Lazy<Dictionary<string, string[]>> GuideTexts = new(LoadGuideTexts);

    private static Dictionary<string, string[]> LoadGuideTexts()
    {
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Templates", "ImportGuide.i18n.json");
            if (!File.Exists(path)) return result;
            var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(path));
            if (data != null)
                foreach (var (k, v) in data)
                    if (v is { Length: 3 }) result[k.Trim()] = v;
        }
        catch { /* thiếu/hỏng file dịch → giữ tiếng Anh */ }
        return result;
    }

    private static bool TryText(string text, int idx, out string translated)
    {
        translated = text;
        if (Texts.TryGetValue(text, out var a)) { translated = a[idx]; return true; }
        if (GuideTexts.Value.TryGetValue(text, out var b)) { translated = b[idx]; return true; }
        return false;
    }

    // Dòng tiêu đề/chú thích của template Inspector (dòng 1-2)
    private static readonly Dictionary<string, string[]> Texts = new()
    {
        ["INSPECTOR IMPORT TEMPLATE"] = new[] { "MẪU NHẬP KIỂM HÀNG VIÊN", "验货员导入模板", "TEMPLAT IMPORT PEMERIKSA" },
        ["RED header = Required  |  BLUE header = Optional  |  YELLOW row = Example (delete before import)"] = new[]
        {
            "Tiêu đề ĐỎ = Bắt buộc  |  Tiêu đề XANH = Không bắt buộc  |  Dòng VÀNG = Ví dụ (xóa trước khi nhập)",
            "红色表头 = 必填  |  蓝色表头 = 选填  |  黄色行 = 示例（导入前请删除）",
            "Tajuk MERAH = Wajib  |  Tajuk BIRU = Pilihan  |  Baris KUNING = Contoh (padam sebelum import)",
        },
    };

    public static string? Normalize(string? lang)
    {
        lang = lang?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(lang)) return null;
        if (lang.Length > 2) lang = lang[..2];
        return Array.IndexOf(Langs, lang) >= 0 ? lang : null;
    }

    /// <summary>Đọc template gốc, dịch tiêu đề cột ở dòng <paramref name="headerRow"/> (và dòng tiêu đề trên đó).</summary>
    public static byte[] Localize(byte[] original, string? lang, int headerRow)
    {
        var l = Normalize(lang);
        if (l == null) return original;   // en / không hỗ trợ → file gốc
        int idx = Array.IndexOf(Langs, l);

        using var input = new MemoryStream(original);
        using var wb = new XLWorkbook(input);

        bool first = true;
        foreach (var ws in wb.Worksheets)
        {
            // Sheet hướng dẫn: dịch từng ô theo câu; cột "Column" là mã cột → hiện kèm nhãn đã dịch
            if (string.Equals(ws.Name, "Guide", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var cell in ws.CellsUsed())
                {
                    var text = cell.GetString().Trim();
                    if (TryText(text, idx, out var tr)) cell.Value = tr;
                    else
                    {
                        var key = text.TrimEnd('*').Trim();
                        if (Labels.TryGetValue(key, out var lb)) cell.Value = $"{lb[idx]} ({text})";
                    }
                }
                continue;
            }
            if (string.Equals(ws.Name, ImportTemplateLists.SheetName, StringComparison.OrdinalIgnoreCase)) continue;

            // Sheet dữ liệu đầu tiên dùng headerRow truyền vào (Inspector = 3), sheet phụ (Cartons, Products) = 1
            int hr = first ? headerRow : 1;
            first = false;

            for (int r = 1; r < hr; r++)
                foreach (var cell in ws.Row(r).CellsUsed())
                    if (TryText(cell.GetString().Trim(), idx, out var tr)) cell.Value = tr;

            var header = ws.Row(hr);
            foreach (var cell in header.CellsUsed())
            {
                var raw = cell.GetString().Trim();
                var key = raw.TrimEnd('*').Trim();
                if (!Labels.TryGetValue(key, out var labels)) continue;
                var star = raw.EndsWith('*') ? "*" : "";
                cell.Value = $"{labels[idx]}{star}\n({key})";
                cell.Style.Alignment.WrapText = true;
            }
            header.Height = Math.Max(header.Height, 32);
        }

        using var output = new MemoryStream();
        wb.SaveAs(output);
        return output.ToArray();
    }
}
