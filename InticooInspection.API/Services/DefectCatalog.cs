namespace InticooInspection.API.Services
{
    /// <summary>
    /// Danh mục mã lỗi F01–F20 dùng cho thống kê Top Defect / Annual Defect Breakdown.
    /// Defect mới chọn mã ngay trên màn QC; defect cũ (chỉ có remark tự do) được suy ra theo từ khóa.
    /// Danh sách phải khớp với InticooInspection.Client.Shared.DefectCodes.
    /// </summary>
    public static class DefectCatalog
    {
        public const string OtherCode = "OTH";

        public static readonly (string Code, string Name)[] Codes =
        {
            ("F01", "Scratch / Surface Damage"),
            ("F02", "Dent / Deformation"),
            ("F03", "Crack / Breakage"),
            ("F04", "Colour Variation / Appearance Defect"),
            ("F05", "Poor Finish / Coating Defect"),
            ("F06", "Material Defect"),
            ("F07", "Loose Hardware / Component"),
            ("F08", "Missing Parts / Accessories"),
            ("F09", "Assembly Error"),
            ("F10", "Instability / Functional Defect"),
            ("F11", "Dimension / Weight Out of Specification"),
            ("F12", "Packaging Damage / Packing Defect"),
            ("F13", "Rust / Corrosion / Oxidation"),
            ("F14", "Sharp Edge / Burr / Safety Hazard"),
            ("F15", "Stain / Dirt / Contamination"),
            ("F16", "Mould / Mildew / Moisture Damage"),
            ("F17", "Poor Welding / Joint / Adhesion Defect"),
            ("F18", "Incorrect Product / Material / Component"),
            ("F19", "Incorrect / Label / Marking / Instructions"),
            ("F20", "Other Defects"),
        };

        // Thứ tự quan trọng: từ khóa cụ thể đứng trước từ khóa chung ("damage")
        static readonly (string Code, string[] Keywords)[] Rules =
        {
            ("F19", new[] { "label", "marking", "shipping mark", "instruction", "manual" }),
            ("F12", new[] { "packag", "packing", "carton", "box" }),
            ("F13", new[] { "rust", "corros", "oxid" }),
            ("F16", new[] { "mould", "mold", "mildew", "moisture" }),
            ("F14", new[] { "sharp", "burr", "safety" }),
            ("F17", new[] { "weld", "adhesion", "delamin" }),
            ("F15", new[] { "stain", "dirt", "dirty", "contamin" }),
            ("F01", new[] { "scratch", "scuff", "abrasion" }),
            ("F02", new[] { "dent", "deform", "warp", "bent", "bend" }),
            ("F03", new[] { "crack", "break", "broken", "split", "chip" }),
            ("F04", new[] { "colour", "color", "shade", "discolo" }),
            ("F05", new[] { "finish", "coating", "paint", "rough", "glue", "spot", "bubble", "lacquer", "sanding" }),
            ("F06", new[] { "material", "fingerjoint", "finger joint", "knot", "wood", "fabric", "leather" }),
            ("F07", new[] { "loose", "screw", "bolt", "hardware", "nut" }),
            ("F08", new[] { "missing" }),
            ("F09", new[] { "assembl", "gap", "align", "misalign", "uneven" }),
            ("F10", new[] { "function", "wobbl", "unstable", "drawer", "hinge", "mechanism" }),
            ("F11", new[] { "dimension", "size", "weight", "oos", "out of spec" }),
            ("F18", new[] { "wrong", "incorrect" }),   // sau các mã cụ thể: "wrong colour" vẫn về F04
            ("F01", new[] { "damage", "surface" }),
        };

        public static string Name(string? code) =>
            Codes.FirstOrDefault(c => c.Code == code).Name ?? "Other";

        public static string Label(string? code) =>
            code == null || code == OtherCode ? "Other" : $"{code} {Name(code)}";

        /// <summary>Mã lỗi của 1 defect: ưu tiên mã đã chọn, nếu không suy từ remark.</summary>
        public static string Resolve(string? defectCode, string? remark)
        {
            if (!string.IsNullOrWhiteSpace(defectCode) && Codes.Any(c => c.Code == defectCode)) return defectCode!;
            var r = (remark ?? "").ToLowerInvariant();
            if (r.Length > 0)
                foreach (var (code, kws) in Rules)
                    if (kws.Any(k => r.Contains(k))) return code;
            return OtherCode;
        }
    }
}
