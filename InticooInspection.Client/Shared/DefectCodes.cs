namespace InticooInspection.Client.Shared
{
    /// <summary>Mã lỗi F01–F20 (khớp InticooInspection.API.Services.DefectCatalog).</summary>
    public static class DefectCodes
    {
        public static readonly (string Code, string Name)[] All =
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

        /// <summary>Tên lỗi theo ngôn ngữ đang chọn (key "Opt.{tên tiếng Anh}"); giá trị lưu DB vẫn là tên tiếng Anh.</summary>
        public static string LocalName(string name) => InticooInspection.Client.Services.LanguageService.Tr("Opt." + name, name);

        public static string Label(string? code)
        {
            var m = All.FirstOrDefault(c => c.Code == code);
            return m.Code == null ? "" : $"{m.Code} {LocalName(m.Name)}";
        }
    }
}
