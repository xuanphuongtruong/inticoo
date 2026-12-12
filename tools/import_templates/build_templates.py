# -*- coding: utf-8 -*-
"""
Sinh lại các file mẫu Excel import của InticooInspection.API/Templates.

    python tools/import_templates/build_templates.py

Mỗi file gồm:
  - sheet dữ liệu: tiêu đề ĐỎ = bắt buộc (có *), XANH = không bắt buộc, dòng VÀNG = ví dụ (xóa trước khi import),
    dropdown cho các cột có giá trị cố định.
  - sheet phụ nếu có (Cartons của Products, Products của Container Loading Check).
  - sheet "Guide": giải thích từng cột.
Đồng thời ghi Templates/ImportGuide.i18n.json (câu tiếng Anh → [vi, zh, ms]) để API dịch sheet Guide
khi người dùng tải về (ImportTemplateLocalizer). Nhãn tiêu đề cột dịch trong ImportTemplateLocalizer.Labels.

Mã cột (tiêu đề tiếng Anh) phải khớp với ImportHelper.GetStr(..., "Mã") trong các controller.
"""
import io
import json
import os

from openpyxl import Workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
from openpyxl.utils import get_column_letter
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.drawing.image import Image as XLImage
from openpyxl.drawing.spreadsheet_drawing import AnchorMarker, OneCellAnchor
from openpyxl.drawing.xdr import XDRPositiveSize2D
from openpyxl.utils.units import pixels_to_EMU
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "InticooInspection.API", "Templates")

RED = PatternFill("solid", fgColor="C00000")
BLUE = PatternFill("solid", fgColor="1F4E79")
YELLOW = PatternFill("solid", fgColor="FFF2CC")
GREY = PatternFill("solid", fgColor="D9D9D9")
WHITE_BOLD = Font(bold=True, color="FFFFFF")
THIN = Side(style="thin", color="BFBFBF")
BORDER = Border(left=THIN, right=THIN, top=THIN, bottom=THIN)

# Câu cần dịch: en → (vi, zh, ms)
TEXTS = {}


def tr(en, vi, zh, ms):
    TEXTS[en] = [vi, zh, ms]
    return en


# ── Câu chung ───────────────────────────────────────────────────────────────
LEGEND = tr("RED header = Required  |  BLUE header = Optional  |  YELLOW row = Example (delete before import)",
            "Tiêu đề ĐỎ = Bắt buộc  |  Tiêu đề XANH = Không bắt buộc  |  Dòng VÀNG = Ví dụ (xóa trước khi nhập)",
            "红色表头 = 必填  |  蓝色表头 = 选填  |  黄色行 = 示例（导入前请删除）",
            "Tajuk MERAH = Wajib  |  Tajuk BIRU = Pilihan  |  Baris KUNING = Contoh (padam sebelum import)")
G_SHEET = tr("Sheet", "Sheet", "工作表", "Helaian")
G_COLUMN = tr("Column", "Cột", "列", "Lajur")
G_REQUIRED = tr("Required", "Bắt buộc", "必填", "Wajib")
G_DESC = tr("Explanation", "Giải thích", "说明", "Penerangan")
G_VALUES = tr("Allowed values / example", "Giá trị cho phép / ví dụ", "允许值 / 示例", "Nilai dibenarkan / contoh")
YES = tr("Yes", "Có", "是", "Ya")
NOTES_TITLE = tr("Important notes", "Lưu ý quan trọng", "重要注意事项", "Nota penting")
N_HEADER = tr("Do not rename or delete the header row. Columns can be left empty or moved.",
              "Không đổi tên hoặc xóa dòng tiêu đề. Có thể để trống hoặc đổi vị trí cột.",
              "请勿修改或删除表头行。列可以留空或调整顺序。",
              "Jangan tukar nama atau padam baris tajuk. Lajur boleh dibiarkan kosong atau dialih.")
N_EXAMPLE = tr("Delete the yellow example rows before importing, otherwise they are imported as real data.",
               "Xóa các dòng ví dụ màu vàng trước khi import, nếu không chúng sẽ được nhập như dữ liệu thật.",
               "导入前请删除黄色示例行，否则会作为真实数据导入。",
               "Padam baris contoh kuning sebelum import, jika tidak ia diimport sebagai data sebenar.")
N_DATE = tr("Dates: yyyy-MM-dd (e.g. 2026-12-31) or an Excel date cell. Times: HH:mm (e.g. 08:30).",
            "Ngày: yyyy-MM-dd (vd. 2026-12-31) hoặc ô kiểu ngày của Excel. Giờ: HH:mm (vd. 08:30).",
            "日期：yyyy-MM-dd（如 2026-12-31）或 Excel 日期单元格。时间：HH:mm（如 08:30）。",
            "Tarikh: yyyy-MM-dd (cth. 2026-12-31) atau sel tarikh Excel. Masa: HH:mm (cth. 08:30).")
N_DUP = tr("Rows whose code already exists in the system are rejected with an error; existing data is never overwritten.",
           "Dòng có mã đã tồn tại trong hệ thống sẽ bị báo lỗi; dữ liệu cũ không bị ghi đè.",
           "编号已存在于系统中的行会报错；不会覆盖现有数据。",
           "Baris dengan kod yang sudah wujud dalam sistem ditolak; data sedia ada tidak ditimpa.")
N_DROPDOWN = tr("Columns with a dropdown list the current customers / suppliers / inspectors of your company at download time.",
                "Các cột có dropdown liệt kê khách hàng / nhà cung cấp / inspector hiện có của công ty tại thời điểm tải file.",
                "带下拉框的列列出下载时贵公司现有的客户 / 供应商 / 验货员。",
                "Lajur dengan senarai juntai bawah memaparkan pelanggan / pembekal / pemeriksa semasa syarikat anda ketika muat turun.")
N_PHOTO1 = tr("Photos: insert each picture into its own cell in columns Photo1 ... Photo8 of the product row (Insert > Pictures > Place over Cells, then drag it to fit inside the cell). Up to 8 photos per product; Photo1 is the main photo used in inspection reports.",
              "Ảnh: chèn mỗi ảnh vào một ô riêng ở các cột Photo1 ... Photo8 của dòng sản phẩm (Insert > Pictures > Place over Cells, rồi kéo cho nằm gọn trong ô). Tối đa 8 ảnh / sản phẩm; Photo1 là ảnh chính dùng trong báo cáo kiểm hàng.",
              "图片：将每张图片插入产品所在行 Photo1 ... Photo8 列的单独单元格中（插入 > 图片 > 放置在单元格上方，再拖动使其位于单元格内）。每个产品最多 8 张；Photo1 为验货报告使用的主图。",
              "Foto: sisipkan setiap gambar ke dalam selnya sendiri pada lajur Photo1 ... Photo8 baris produk (Insert > Pictures > Place over Cells, kemudian seret supaya muat dalam sel). Maksimum 8 foto setiap produk; Photo1 ialah foto utama dalam laporan pemeriksaan.")
N_EXAMPLE_SHEET = tr("Sheets 'Example' and 'Example Cartons' show filled rows (with photos) for reference only; they are not imported. Enter your data in sheets 'Data' and 'Cartons' (rows are already sized for photos).",
                     "Sheet 'Example' và 'Example Cartons' là các dòng mẫu (có ảnh) để tham khảo, KHÔNG được import. Nhập dữ liệu vào sheet 'Data' và 'Cartons' (các dòng đã chỉnh sẵn chiều cao để chèn ảnh).",
                     "“Example”和“Example Cartons”工作表仅为（带图片的）示例行，供参考，不会被导入。请在“Data”和“Cartons”工作表中填写数据（各行已设置好放图片的高度）。",
                     "Helaian 'Example' dan 'Example Cartons' menunjukkan baris contoh (berfoto) sebagai rujukan sahaja; ia tidak diimport. Masukkan data dalam helaian 'Data' dan 'Cartons' (baris sudah dilaraskan untuk foto).")
N_PHOTO2 = tr("Excel 365 'Place in Cell' pictures cannot be read: right-click the picture > Place over Cells. The top-left corner of the picture must be inside the product row.",
              "Ảnh kiểu 'Place in Cell' của Excel 365 không đọc được: chuột phải ảnh > Place over Cells. Góc trên-trái của ảnh phải nằm trong dòng sản phẩm.",
              "无法读取 Excel 365 的“放置在单元格中”图片：右键图片 > 放置在单元格上方。图片左上角必须位于该产品行内。",
              "Gambar 'Place in Cell' Excel 365 tidak dapat dibaca: klik kanan gambar > Place over Cells. Sudut kiri atas gambar mesti berada dalam baris produk.")
N_PHOTO3 = tr("Photos are compressed and uploaded to the server during import. Maximum file size: 100 MB. JPG / PNG / WEBP only.",
              "Ảnh được nén và tải lên server khi import. Dung lượng file tối đa: 100 MB. Chỉ JPG / PNG / WEBP.",
              "导入时图片会被压缩并上传到服务器。文件最大 100 MB。仅支持 JPG / PNG / WEBP。",
              "Foto dimampatkan dan dimuat naik ke pelayan semasa import. Saiz fail maksimum: 100 MB. JPG / PNG / WEBP sahaja.")
N_PHOTO4 = tr("Before inserting photos, turn off Excel's automatic picture compression, otherwise photos shrunk to fit a cell are saved blurred: File > Options > Advanced > Image Size and Quality > tick 'Do not compress images in file'.",
              "Trước khi chèn ảnh, tắt chế độ tự nén ảnh của Excel, nếu không ảnh thu nhỏ cho vừa ô sẽ bị lưu mờ: File > Options > Advanced > Image Size and Quality > tích 'Do not compress images in file'.",
              "插入图片前，请关闭 Excel 的自动压缩图片功能，否则缩小到单元格大小的图片会被保存为模糊图片：文件 > 选项 > 高级 > 图像大小和质量 > 勾选“不压缩文件中的图像”。",
              "Sebelum menyisip foto, matikan pemampatan gambar automatik Excel, jika tidak foto yang dikecilkan mengikut sel akan disimpan kabur: File > Options > Advanced > Image Size and Quality > tandakan 'Do not compress images in file'.")
N_PHOTO5 = tr("Many products with photos: resize photos to about 1000 px on the long side before inserting, and split into several files (e.g. 50 products per file) so each file stays under 100 MB.",
              "Nhiều sản phẩm có ảnh: thu nhỏ ảnh còn khoảng 1000 px cạnh dài trước khi chèn, và chia thành nhiều file (vd. 50 sản phẩm / file) để mỗi file dưới 100 MB.",
              "产品和图片较多时：插入前将图片长边缩小到约 1000 像素，并拆分为多个文件（如每个文件 50 个产品），使每个文件小于 100 MB。",
              "Banyak produk berfoto: kecilkan foto kepada kira-kira 1000 px pada sisi panjang sebelum menyisip, dan bahagikan kepada beberapa fail (cth. 50 produk setiap fail) supaya setiap fail kurang daripada 100 MB.")
N_CARTON = tr("Sheet 'Cartons' (optional): one row per carton, linked to the product by ProductCode. Products without a ProductCode cannot have carton rows.",
              "Sheet 'Cartons' (không bắt buộc): mỗi dòng 1 carton, nối với sản phẩm qua ProductCode. Sản phẩm không có ProductCode thì không nhập carton được.",
              "“Cartons”工作表（选填）：每行一个纸箱，通过 ProductCode 关联产品。没有 ProductCode 的产品无法添加纸箱行。",
              "Helaian 'Cartons' (pilihan): satu baris setiap karton, dipautkan kepada produk melalui ProductCode. Produk tanpa ProductCode tidak boleh ada baris karton.")
N_CLC1 = tr("Sheet 'Jobs': one row per container job. JobRef is any short reference you choose (e.g. J1) to link the rows of sheet 'Products'.",
            "Sheet 'Jobs': mỗi dòng 1 job container. JobRef là mã tạm tùy đặt (vd. J1) để nối với các dòng của sheet 'Products'.",
            "“Jobs”工作表：每行一个集装箱任务。JobRef 为自定义的简短参考号（如 J1），用于关联“Products”工作表中的行。",
            "Helaian 'Jobs': satu baris setiap kerja kontena. JobRef ialah rujukan ringkas pilihan anda (cth. J1) untuk memautkan baris helaian 'Products'.")
N_CLC2 = tr("A job with an Inspector is created as Pending (sent to the inspector); without an Inspector it is saved as Draft. The job number CLC-yyyyMMdd-NNN is generated automatically.",
            "Job có Inspector được tạo ở trạng thái Pending (đã giao inspector); không có Inspector thì lưu Draft. Số job CLC-yyyyMMdd-NNN tự sinh.",
            "填写验货员的任务创建为 Pending（已派给验货员）；未填写则保存为 Draft。任务编号 CLC-yyyyMMdd-NNN 自动生成。",
            "Kerja dengan Pemeriksa dicipta sebagai Pending (dihantar kepada pemeriksa); tanpa Pemeriksa disimpan sebagai Draft. Nombor kerja CLC-yyyyMMdd-NNN dijana automatik.")
N_CLC3 = tr("Only the job request is imported. The 7-point check, seal, loading result and signatures are done by the inspector in the app.",
            "Chỉ nhập phần yêu cầu job. Kiểm 7 điểm, seal, kết quả xếp hàng và chữ ký do inspector thực hiện trên app.",
            "仅导入任务申请。7 点检查、封条、装柜结果和签名由验货员在应用中完成。",
            "Hanya permintaan kerja diimport. Semakan 7 titik, meterai, keputusan muatan dan tandatangan dilakukan oleh pemeriksa dalam aplikasi.")
N_INSPECTOR_ROW = tr("Header is on row 3. Rows 1-2 are titles and can be left as they are.",
                     "Tiêu đề cột ở dòng 3. Dòng 1-2 là tiêu đề chung, để nguyên.",
                     "表头位于第 3 行。第 1-2 行为标题，保持不变即可。",
                     "Tajuk lajur pada baris 3. Baris 1-2 ialah tajuk, biarkan seperti asal.")

# ── Giải thích từng cột: mã → (en, vi, zh, ms) ─────────────────────────────
D = {}


def col(code, en, vi, zh, ms):
    D[code] = tr(en, vi, zh, ms)


col("CustomerName", "Customer code (e.g. CP000001), company name or short name. Must already exist in Customers.",
    "Mã khách hàng (vd. CP000001), tên công ty hoặc tên viết tắt. Phải có sẵn trong danh mục Khách hàng.",
    "客户编号（如 CP000001）、公司名称或简称。必须已存在于客户列表中。",
    "Kod pelanggan (cth. CP000001), nama syarikat atau nama ringkas. Mesti sudah wujud dalam Pelanggan.")
col("VendorName", "Supplier / factory code, name or short name. Must already exist in Vendors.",
    "Mã, tên hoặc tên viết tắt của nhà cung cấp / nhà máy. Phải có sẵn trong danh mục Nhà cung cấp.",
    "供应商 / 工厂编号、名称或简称。必须已存在于供应商列表中。",
    "Kod, nama atau nama ringkas pembekal / kilang. Mesti sudah wujud dalam Pembekal.")
col("Category", "Category (free text, use the same values as in the app).",
    "Danh mục (nhập chữ, dùng đúng giá trị như trên app).",
    "类别（自由填写，请使用与应用中相同的值）。",
    "Kategori (teks bebas, guna nilai yang sama seperti dalam aplikasi).")
col("ProductType", "Product type, e.g. Chair, Table, Shirt.", "Loại sản phẩm, vd. Chair, Table, Shirt.",
    "产品类型，如 Chair、Table、Shirt。", "Jenis produk, cth. Chair, Table, Shirt.")
col("ProductName", "Product name.", "Tên sản phẩm.", "产品名称。", "Nama produk.")
col("ProductCode", "Product code. Leave empty to generate PI000001, PI000002... Must not exist yet.",
    "Mã sản phẩm. Để trống sẽ tự sinh PI000001, PI000002... Không được trùng mã đã có.",
    "产品编号。留空则自动生成 PI000001、PI000002……不得与已有编号重复。",
    "Kod produk. Biarkan kosong untuk jana PI000001, PI000002... Tidak boleh sudah wujud.")
col("ItemNumber", "Customer item number.", "Mã hàng của khách.", "客户货号。", "Nombor item pelanggan.")
col("ProductColor", "Color.", "Màu sắc.", "颜色。", "Warna.")
col("ProductSize", "Size label, e.g. M, Large.", "Kích cỡ, vd. M, Large.", "尺码，如 M、Large。", "Saiz, cth. M, Large.")
col("SizeL", "Length in mm (number).", "Chiều dài, mm (số).", "长度，毫米（数字）。", "Panjang dalam mm (nombor).")
col("SizeW", "Width in mm (number).", "Chiều rộng, mm (số).", "宽度，毫米（数字）。", "Lebar dalam mm (nombor).")
col("SizeH", "Height in mm (number).", "Chiều cao, mm (số).", "高度，毫米（数字）。", "Tinggi dalam mm (nombor).")
col("Weight", "Weight in kg (number).", "Trọng lượng, kg (số).", "重量，千克（数字）。", "Berat dalam kg (nombor).")
col("CartonQuantity", "Number of cartons per product (number).", "Số carton của 1 sản phẩm (số).",
    "每件产品的箱数（数字）。", "Bilangan karton bagi setiap produk (nombor).")
col("Photo1", "Main photo (used in inspection reports). Insert the picture into this cell.",
    "Ảnh chính (dùng trong báo cáo kiểm hàng). Chèn ảnh vào ô này.",
    "主图（用于验货报告）。将图片插入此单元格。",
    "Foto utama (digunakan dalam laporan pemeriksaan). Sisipkan gambar ke sel ini.")
for _k in range(2, 9):
    D[f"Photo{_k}"] = tr("Additional photo. Insert the picture into this cell (optional).",
                         "Ảnh phụ. Chèn ảnh vào ô này (không bắt buộc).",
                         "附加图片。将图片插入此单元格（选填）。",
                         "Foto tambahan. Sisipkan gambar ke sel ini (pilihan).")
col("Photos", "Insert the product photos into this cell (Place over Cells). The cell text is ignored.",
    "Chèn ảnh sản phẩm vào ô này (Place over Cells). Chữ trong ô không được dùng.",
    "将产品图片插入此单元格（放置在单元格上方）。单元格文字会被忽略。",
    "Sisipkan foto produk ke sel ini (Place over Cells). Teks dalam sel diabaikan.")
col("PhotoUrls", "Photo links already on the internet, separated by ; (used together with inserted photos).",
    "Link ảnh có sẵn trên mạng, cách nhau bằng ; (dùng cùng ảnh chèn).",
    "已在网上的图片链接，用 ; 分隔（与插入的图片一起使用）。",
    "Pautan foto yang sudah ada di internet, dipisah dengan ; (digunakan bersama foto disisip).")
col("Remark", "Remark.", "Ghi chú.", "备注。", "Catatan.")
col("IsActive", "TRUE = active, FALSE = inactive. Empty = TRUE.", "TRUE = đang dùng, FALSE = ngưng. Để trống = TRUE.",
    "TRUE = 启用，FALSE = 停用。留空 = TRUE。", "TRUE = aktif, FALSE = tidak aktif. Kosong = TRUE.")
col("EstablishDate", "Establish date (yyyy-MM-dd).", "Ngày tạo (yyyy-MM-dd).", "建立日期（yyyy-MM-dd）。",
    "Tarikh ditubuhkan (yyyy-MM-dd).")
col("CartonVariant", "Carton name, e.g. Carton A.", "Tên carton, vd. Carton A.", "纸箱名称，如 Carton A。",
    "Nama karton, cth. Carton A.")
col("Description", "Description.", "Mô tả.", "描述。", "Keterangan.")
col("PackagingQuantity", "Packing, e.g. 2pcs/ctn.", "Quy cách đóng gói, vd. 2pcs/ctn.", "包装方式，如 2pcs/ctn。",
    "Pembungkusan, cth. 2pcs/ctn.")
# Customers
col("CompanyName", "Company name. Must not exist yet. The customer code CP000001... is generated automatically.",
    "Tên công ty. Không được trùng tên đã có. Mã khách CP000001... tự sinh.",
    "公司名称。不得与已有名称重复。客户编号 CP000001…… 自动生成。",
    "Nama syarikat. Tidak boleh sudah wujud. Kod pelanggan CP000001... dijana automatik.")
col("ShortName", "Short name.", "Tên viết tắt.", "简称。", "Nama ringkas.")
col("BusinessType", "Business type; several values separated by commas.", "Loại hình kinh doanh; nhiều giá trị cách nhau bằng dấu phẩy.",
    "业务类型；多个值用逗号分隔。", "Jenis perniagaan; beberapa nilai dipisah dengan koma.")
col("TaxCode", "Tax code.", "Mã số thuế.", "税号。", "Kod cukai.")
col("BusinessRefNo", "Business registration number.", "Số đăng ký kinh doanh.", "营业执照号。", "No. pendaftaran perniagaan.")
col("BusinessRegNo", "Business registration number.", "Số đăng ký kinh doanh.", "营业执照号。", "No. pendaftaran perniagaan.")
col("Phone", "Main phone.", "Điện thoại chính.", "主电话。", "Telefon utama.")
col("OfficePhone", "Office phone.", "Điện thoại văn phòng.", "办公电话。", "Telefon pejabat.")
col("Website", "Website.", "Website.", "网站。", "Laman web.")
col("Address1", "Address line 1.", "Địa chỉ dòng 1.", "地址第 1 行。", "Alamat baris 1.")
col("Address2", "Address line 2.", "Địa chỉ dòng 2.", "地址第 2 行。", "Alamat baris 2.")
col("City", "City.", "Thành phố.", "城市。", "Bandar.")
col("State", "State / province.", "Tỉnh / bang.", "州 / 省。", "Negeri / wilayah.")
col("Country", "Country.", "Quốc gia.", "国家。", "Negara.")
col("PostalCode", "Postal / ZIP code.", "Mã bưu chính.", "邮政编码。", "Poskod.")
col("ContactPerson", "Contact name.", "Người liên hệ.", "联系人。", "Nama hubungan.")
col("Position", "Title / position.", "Chức vụ.", "职位。", "Jawatan.")
col("Mobile", "Mobile.", "Di động.", "手机。", "Telefon bimbit.")
col("Email", "Email.", "Email.", "邮箱。", "E-mel.")
col("Notes", "Notes.", "Ghi chú.", "备注。", "Catatan.")
col("ReceiveInspectionReport", "Send inspection reports to this customer: TRUE / FALSE. Empty = TRUE.",
    "Gửi báo cáo kiểm hàng cho khách này: TRUE / FALSE. Để trống = TRUE.",
    "向该客户发送验货报告：TRUE / FALSE。留空 = TRUE。",
    "Hantar laporan pemeriksaan kepada pelanggan ini: TRUE / FALSE. Kosong = TRUE.")
col("ReportEmailType", "Registered = send to Email above; Alternate = send to AlternateReportEmail. Empty = Registered.",
    "Registered = gửi về Email ở trên; Alternate = gửi về AlternateReportEmail. Để trống = Registered.",
    "Registered = 发送到上面的邮箱；Alternate = 发送到 AlternateReportEmail。留空 = Registered。",
    "Registered = hantar ke E-mel di atas; Alternate = hantar ke AlternateReportEmail. Kosong = Registered.")
col("AlternateReportEmail", "Report email, required when ReportEmailType = Alternate.",
    "Email nhận báo cáo, bắt buộc khi ReportEmailType = Alternate.",
    "报告接收邮箱，ReportEmailType = Alternate 时必填。",
    "E-mel laporan, wajib jika ReportEmailType = Alternate.")
# Vendors
col("Code", "Supplier code. Leave empty to generate automatically. Must not exist yet.",
    "Mã nhà cung cấp. Để trống sẽ tự sinh. Không được trùng mã đã có.",
    "供应商编号。留空则自动生成。不得与已有编号重复。",
    "Kod pembekal. Biarkan kosong untuk dijana automatik. Tidak boleh sudah wujud.")
col("Name", "Supplier / factory name.", "Tên nhà cung cấp / nhà máy.", "供应商 / 工厂名称。", "Nama pembekal / kilang.")
col("Type", "Supplier type.", "Loại nhà cung cấp.", "供应商类型。", "Jenis pembekal.")
col("Status", "Status. Empty = Active.", "Trạng thái. Để trống = Active.", "状态。留空 = Active。", "Status. Kosong = Active.")
col("ContactName", "Contact name.", "Người liên hệ.", "联系人。", "Nama hubungan.")
col("ContactTitle", "Contact title.", "Chức vụ người liên hệ.", "联系人职位。", "Jawatan hubungan.")
col("ContactPhone", "Contact mobile.", "Di động người liên hệ.", "联系人手机。", "Telefon bimbit hubungan.")
col("ContactEmail", "Contact email.", "Email người liên hệ.", "联系人邮箱。", "E-mel hubungan.")
col("FactoryEvaluationNotes", "Factory evaluation notes.", "Ghi chú đánh giá nhà máy.", "工厂评估备注。", "Nota penilaian kilang.")
# Inspectors
col("InspectorId", "Inspector code, e.g. IP10001. Must not exist yet.", "Mã inspector, vd. IP10001. Không được trùng.",
    "验货员编号，如 IP10001。不得重复。", "ID pemeriksa, cth. IP10001. Tidak boleh sudah wujud.")
col("FullName", "Full name.", "Họ tên.", "全名。", "Nama penuh.")
col("UserName", "Login name. Empty = Email.", "Tên đăng nhập. Để trống = Email.", "登录名。留空 = 邮箱。",
    "Nama log masuk. Kosong = E-mel.")
col("Password", "Initial password, at least 6 characters.", "Mật khẩu ban đầu, tối thiểu 6 ký tự.",
    "初始密码，至少 6 个字符。", "Kata laluan awal, sekurang-kurangnya 6 aksara.")
col("PhoneNumber", "Phone.", "Điện thoại.", "电话。", "Telefon.")
col("DateOfBirth", "Date of birth (yyyy-MM-dd).", "Ngày sinh (yyyy-MM-dd).", "出生日期（yyyy-MM-dd）。",
    "Tarikh lahir (yyyy-MM-dd).")
col("Gender", "Gender.", "Giới tính.", "性别。", "Jantina.")
col("Nationality", "Nationality.", "Quốc tịch.", "国籍。", "Kewarganegaraan.")
col("IdType", "ID document type.", "Loại giấy tờ.", "证件类型。", "Jenis pengenalan.")
col("IdNumber", "ID document number.", "Số giấy tờ.", "证件号码。", "Nombor pengenalan.")
col("InspectionStartYear", "Year the inspector started inspecting (number).", "Năm bắt đầu làm kiểm hàng (số).",
    "开始从事验货的年份（数字）。", "Tahun mula membuat pemeriksaan (nombor).")
col("Language", "Languages, separated by commas.", "Ngôn ngữ sử dụng, cách nhau bằng dấu phẩy.", "掌握语言，用逗号分隔。",
    "Bahasa, dipisah dengan koma.")
col("CustomerId", "Customer code, only for Role = Customer.", "Mã khách hàng, chỉ dùng khi Role = Customer.",
    "客户编号，仅当 Role = Customer 时使用。", "Kod pelanggan, hanya untuk Role = Customer.")
col("CustomerIds", "Customers this user may see, codes separated by ; (empty = all).",
    "Các khách hàng người dùng được xem, mã cách nhau bằng ; (để trống = tất cả).",
    "该用户可查看的客户，编号用 ; 分隔（留空 = 全部）。",
    "Pelanggan yang boleh dilihat pengguna ini, kod dipisah dengan ; (kosong = semua).")
col("PageAccess", "Pages the user can open, separated by commas.", "Các trang được mở, cách nhau bằng dấu phẩy.",
    "可访问的页面，用逗号分隔。", "Halaman yang boleh dibuka, dipisah dengan koma.")
col("Department", "Department.", "Phòng ban.", "部门。", "Jabatan.")
col("Role", "User role.", "Vai trò người dùng.", "用户角色。", "Peranan pengguna.")
# Container Loading Check
col("JobRef", "Your own reference for the job (e.g. J1); must be unique in the file.",
    "Mã tham chiếu tự đặt cho job (vd. J1); không trùng trong file.",
    "自定义的任务参考号（如 J1）；文件内不得重复。",
    "Rujukan anda sendiri untuk kerja (cth. J1); mesti unik dalam fail.")
col("ContainerNo", "Container number.", "Số container.", "集装箱号。", "Nombor kontena.")
col("ContainerType", "Container type.", "Loại container.", "集装箱类型。", "Jenis kontena.")
col("PoNumber", "PO number.", "Số PO.", "订单号（PO）。", "Nombor PO.")
col("ShipmentReference", "Shipment / booking reference.", "Mã lô hàng / booking.", "货运 / 订舱参考号。",
    "Rujukan penghantaran / tempahan.")
col("Destination", "Destination.", "Nơi đến.", "目的地。", "Destinasi.")
col("PlannedLoadingDate", "Planned loading date (yyyy-MM-dd).", "Ngày đóng hàng dự kiến (yyyy-MM-dd).",
    "计划装柜日期（yyyy-MM-dd）。", "Tarikh muatan dirancang (yyyy-MM-dd).")
col("PlannedStartTime", "Planned start time (HH:mm).", "Giờ bắt đầu dự kiến (HH:mm).", "计划开始时间（HH:mm）。",
    "Masa mula dirancang (HH:mm).")
col("PlannedEndTime", "Planned end time (HH:mm).", "Giờ kết thúc dự kiến (HH:mm).", "计划结束时间（HH:mm）。",
    "Masa tamat dirancang (HH:mm).")
col("LoadingMethod", "Loading method.", "Phương thức xếp hàng.", "装柜方式。", "Kaedah muatan.")
col("TruckNo", "Truck number.", "Số xe.", "车牌号。", "Nombor lori.")
col("LoadingLocation", "Loading location.", "Nơi xếp hàng.", "装柜地点。", "Lokasi muatan.")
col("LoadingAddress", "Loading address. Empty = factory address.", "Địa chỉ xếp hàng. Để trống = địa chỉ nhà máy.",
    "装柜地址。留空 = 工厂地址。", "Alamat muatan. Kosong = alamat kilang.")
col("CargoDescription", "Cargo description.", "Mô tả hàng hóa.", "货物描述。", "Keterangan kargo.")
col("Inspector", "Inspector code (IP10001), login name or email. Empty = Draft job.",
    "Mã inspector (IP10001), tên đăng nhập hoặc email. Để trống = job nháp (Draft).",
    "验货员编号（IP10001）、登录名或邮箱。留空 = 草稿任务（Draft）。",
    "ID pemeriksa (IP10001), nama log masuk atau e-mel. Kosong = kerja Draft.")
col("InspectionDate", "Inspection date (yyyy-MM-dd). Empty = planned loading date.",
    "Ngày kiểm (yyyy-MM-dd). Để trống = ngày đóng hàng dự kiến.",
    "验货日期（yyyy-MM-dd）。留空 = 计划装柜日期。",
    "Tarikh pemeriksaan (yyyy-MM-dd). Kosong = tarikh muatan dirancang.")
col("InspectionStartTime", "Inspection start time (HH:mm).", "Giờ bắt đầu kiểm (HH:mm).", "验货开始时间（HH:mm）。",
    "Masa mula pemeriksaan (HH:mm).")
col("InspectionEndTime", "Inspection end time (HH:mm).", "Giờ kết thúc kiểm (HH:mm).", "验货结束时间（HH:mm）。",
    "Masa tamat pemeriksaan (HH:mm).")
col("JobRemarks", "Remarks for the inspector.", "Ghi chú cho inspector.", "给验货员的备注。", "Catatan untuk pemeriksa.")
col("PlannedCartons", "Planned number of cartons (whole number).", "Số carton kế hoạch (số nguyên).", "计划箱数（整数）。",
    "Bilangan karton dirancang (nombor bulat).")
col("PlannedQty", "Planned quantity (whole number).", "Số lượng kế hoạch (số nguyên).", "计划数量（整数）。",
    "Kuantiti dirancang (nombor bulat).")
col("Unit", "Unit. Empty = pcs.", "Đơn vị. Để trống = pcs.", "单位。留空 = pcs。", "Unit. Kosong = pcs.")
D["CLC.ProductCode"] = tr("Product code / item number of the line.", "Mã sản phẩm / mã hàng của dòng.",
                          "该行的产品编号 / 货号。", "Kod produk / nombor item baris.")
D["CLC.Description"] = tr("Description. Empty = product name found by ProductCode.",
                          "Mô tả. Để trống = lấy tên sản phẩm theo ProductCode.",
                          "描述。留空 = 按 ProductCode 查找的产品名称。",
                          "Keterangan. Kosong = nama produk mengikut ProductCode.")
D["Cartons.ProductCode"] = tr("ProductCode of a product in sheet Data.", "ProductCode của một sản phẩm trong sheet Data.",
                              "Data 工作表中某个产品的 ProductCode。", "ProductCode bagi produk dalam helaian Data.")

# Giá trị cố định (dropdown) — khớp với API / Client
BOOL = ["TRUE", "FALSE"]
VENDOR_TYPES = ["Material", "Accessory", "Service", "Logistics", "Manufacturing"]
VENDOR_STATUS = ["Active", "Inactive", "Suspended"]
GENDERS = ["Male", "Female", "Other"]
ID_TYPES = ["ID", "Passport"]
ROLES = ["Admin", "Inspector", "Customer", "Manager", "QAQCManager", "Vendor", "Management"]
REPORT_EMAIL = ["Registered", "Alternate"]
CONTAINER_TYPES = ["20'GP", "40'GP", "40'HQ", "45'HQ"]            # ClcOptions.ContainerTypes
LOADING_METHODS = ["Pallet + Floor Loading", "Floor Loading", "Pallet Loading", "Slip Sheet"]
LOADING_LOCATIONS = ["Factory", "Warehouse", "Port / CY", "Other"]


class Sheet:
    def __init__(self, name, columns, examples, header_row=1, widths=None, guide_keys=None, title=None, row_height=None,
                 blank_rows=0, images=None, in_guide=True):
        """columns: list of (code, required, values|None).
        blank_rows: số dòng trống kẻ sẵn khung + chiều cao (sheet nhập liệu không có dòng ví dụ).
        images: {chỉ số dòng ví dụ: {mã cột: bytes ảnh}} — ảnh nằm gọn trong ô của dòng ví dụ.
        in_guide: liệt kê cột của sheet này trong Guide."""
        self.name, self.columns, self.examples = name, columns, examples
        self.header_row, self.widths = header_row, widths or {}
        self.guide_keys = guide_keys or {}
        self.title, self.row_height = title, row_height
        self.blank_rows, self.images, self.in_guide = blank_rows, images or {}, in_guide


def write_sheet(wb, s):
    ws = wb.create_sheet(s.name)
    hr = s.header_row
    if s.title:
        ws.cell(1, 1, s.title).font = Font(bold=True, size=14, color="1F4E79")
    if hr > 1:
        ws.cell(hr - 1, 1, LEGEND).font = Font(italic=True, color="595959")
    for i, (code, req, values) in enumerate(s.columns, start=1):
        c = ws.cell(hr, i, code + ("*" if req else ""))
        c.fill = RED if req else BLUE
        c.font = WHITE_BOLD
        c.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
        c.border = BORDER
        ws.column_dimensions[get_column_letter(i)].width = s.widths.get(code, max(14, len(code) + 4))
        if values:
            dv = DataValidation(type="list", formula1='"' + ",".join(values) + '"', allow_blank=True,
                                showErrorMessage=True, errorStyle="warning")
            dv.add(f"{get_column_letter(i)}{hr + 1}:{get_column_letter(i)}1000")
            ws.add_data_validation(dv)
    ws.row_dimensions[hr].height = 32
    for r, ex in enumerate(s.examples, start=hr + 1):
        for i, (code, _, _) in enumerate(s.columns, start=1):
            c = ws.cell(r, i, ex.get(code))
            c.fill = YELLOW
            c.border = BORDER
        if s.row_height:
            ws.row_dimensions[r].height = s.row_height
    for r in range(hr + 1 + len(s.examples), hr + 1 + len(s.examples) + s.blank_rows):
        for i in range(1, len(s.columns) + 1):
            ws.cell(r, i).border = BORDER
        if s.row_height:
            ws.row_dimensions[r].height = s.row_height
    # Ảnh mẫu đặt gọn trong ô (cách mép 4px) của dòng ví dụ
    codes = [c[0] for c in s.columns]
    for ex_idx, imgs in s.images.items():
        for code, data in imgs.items():
            col = codes.index(code)
            img = XLImage(io.BytesIO(data))
            col_px = int(s.widths.get(code, 14) * 7 + 5)
            row_px = int((s.row_height or 15) * 96 / 72)
            img.width, img.height = col_px - 10, row_px - 10
            img.anchor = OneCellAnchor(
                _from=AnchorMarker(col=col, colOff=pixels_to_EMU(4), row=hr + ex_idx, rowOff=pixels_to_EMU(4)),
                ext=XDRPositiveSize2D(pixels_to_EMU(img.width), pixels_to_EMU(img.height)))
            ws.add_image(img)
    ws.freeze_panes = ws.cell(hr + 1, 1)
    return ws


def write_guide(wb, sheets, notes):
    ws = wb.create_sheet("Guide")
    ws.cell(1, 1, NOTES_TITLE).font = Font(bold=True, size=13, color="1F4E79")
    r = 2
    for n in notes:
        c = ws.cell(r, 1, n)
        c.alignment = Alignment(wrap_text=True, vertical="top")
        ws.merge_cells(start_row=r, start_column=1, end_row=r, end_column=5)
        ws.row_dimensions[r].height = 32
        r += 1
    r += 1
    for i, h in enumerate([G_SHEET, G_COLUMN, G_REQUIRED, G_DESC, G_VALUES], start=1):
        c = ws.cell(r, i, h)
        c.fill, c.font, c.border = GREY, Font(bold=True), BORDER
    r += 1
    for s in sheets:
        if not s.in_guide:
            continue
        for code, req, values in s.columns:
            key = s.guide_keys.get(code, code)
            ex = next((e.get(code) for e in s.examples if e.get(code) not in (None, "")), None)
            cells = [s.name, code, YES if req else "", D.get(key, ""),
                     ", ".join(values) if values else ("" if ex is None else str(ex))]
            for i, v in enumerate(cells, start=1):
                c = ws.cell(r, i, v)
                c.border = BORDER
                c.alignment = Alignment(wrap_text=True, vertical="top")
            r += 1
    for letter, w in zip("ABCDE", (12, 26, 10, 70, 38)):
        ws.column_dimensions[letter].width = w


def build(file_name, sheets, notes):
    wb = Workbook()
    wb.remove(wb.active)
    for s in sheets:
        write_sheet(wb, s)
    write_guide(wb, sheets, notes)
    path = os.path.join(OUT, file_name)
    wb.save(path)
    print("OK", path)


# ═══ Products ═══════════════════════════════════════════════════════════════
PHOTO_COLS = [f"Photo{k}" for k in range(1, 9)]


def sample_photo(label, color):
    """Ảnh mẫu nhỏ minh hoạ ảnh nằm trong ô."""
    im = Image.new("RGB", (240, 180), color)
    d = ImageDraw.Draw(im)
    d.rectangle([60, 45, 180, 150], outline="white", width=6)
    d.line([60, 150, 40, 175], fill="white", width=5)
    d.line([180, 150, 200, 175], fill="white", width=5)
    try:
        f = ImageFont.truetype("arial.ttf", 22)
    except OSError:
        f = ImageFont.load_default()
    d.text((10, 8), label, fill="white", font=f)
    bio = io.BytesIO(); im.save(bio, "JPEG", quality=85)
    return bio.getvalue()


_COLORS = ["#1F4E79", "#2E7D32", "#8E24AA", "#C62828", "#EF6C00", "#00838F", "#5D4037", "#455A64"]
PRODUCT_COLUMNS = [
    ("CustomerName", True, None), ("VendorName", True, None), ("Category", False, None),
    ("ProductType", False, None), ("ProductName", True, None), ("ProductCode", False, None),
    ("ItemNumber", False, None), ("ProductColor", False, None), ("ProductSize", False, None),
    ("SizeL", False, None), ("SizeW", False, None), ("SizeH", False, None), ("Weight", False, None),
    ("CartonQuantity", False, None),
] + [(c, False, None) for c in PHOTO_COLS] + [
    ("Remark", False, None), ("IsActive", False, BOOL), ("EstablishDate", False, None),
]
PRODUCT_WIDTHS = dict({"ProductName": 28, "Remark": 22}, **{c: 17 for c in PHOTO_COLS})
products = Sheet("Data", PRODUCT_COLUMNS, [], widths=PRODUCT_WIDTHS, row_height=80, blank_rows=300)
products_example = Sheet("Example", PRODUCT_COLUMNS, [
    dict(CustomerName="CP000001", VendorName="V0001", Category="Furniture", ProductType="Chair",
         ProductName="Executive Office Chair", ProductCode="PI900001", ItemNumber="ITEM-001", ProductColor="Black",
         ProductSize="Large", SizeL=650, SizeW=600, SizeH=1100, Weight=15.5, CartonQuantity=2,
         Remark="Assembly required", IsActive="TRUE", EstablishDate="2026-03-15"),
    dict(CustomerName="CP000002", VendorName="V0002", Category="Apparel", ProductType="Shirt",
         ProductName="Men's Polo Shirt", ProductCode="", ItemNumber="POLO-M-BLUE", ProductColor="Blue", ProductSize="M",
         SizeL=300, SizeW=250, SizeH=20, Weight=0.25, CartonQuantity=1,
         Remark="Cotton 100%", IsActive="TRUE", EstablishDate="2026-05-01"),
], widths=PRODUCT_WIDTHS, row_height=80, in_guide=False, images={
    0: {c: sample_photo(c + (" (main)" if k == 0 else ""), _COLORS[k]) for k, c in enumerate(PHOTO_COLS)},
    1: {c: sample_photo(c + (" (main)" if k == 0 else ""), _COLORS[(k + 3) % 8]) for k, c in enumerate(PHOTO_COLS[:3])},
})
CARTON_COLUMNS = [
    ("ProductCode", True, None), ("CartonVariant", False, None), ("Description", False, None),
    ("PackagingQuantity", False, None), ("SizeL", False, None), ("SizeW", False, None),
    ("SizeH", False, None), ("Weight", False, None),
]
cartons = Sheet("Cartons", CARTON_COLUMNS, [], guide_keys={"ProductCode": "Cartons.ProductCode"}, blank_rows=100)
cartons_example = Sheet("Example Cartons", CARTON_COLUMNS, [
    dict(ProductCode="PI900001", CartonVariant="Carton A", Description="Seat + back", PackagingQuantity="1pc/ctn",
         SizeL=700, SizeW=650, SizeH=500, Weight=10.2),
    dict(ProductCode="PI900001", CartonVariant="Carton B", Description="Base + wheels", PackagingQuantity="1pc/ctn",
         SizeL=650, SizeW=650, SizeH=200, Weight=6.1),
], in_guide=False)
build("Products_Import_Template.xlsx", [products, cartons, products_example, cartons_example],
      [N_HEADER, N_EXAMPLE_SHEET, N_PHOTO1, N_PHOTO2, N_PHOTO4, N_PHOTO3, N_PHOTO5, N_CARTON, N_DATE, N_DUP, N_DROPDOWN])

# ═══ Customers ══════════════════════════════════════════════════════════════
customers = Sheet("Data", [
    ("CompanyName", True, None), ("ShortName", False, None), ("BusinessType", False, None), ("Category", False, None),
    ("TaxCode", False, None), ("BusinessRefNo", False, None), ("Phone", False, None), ("OfficePhone", False, None),
    ("Website", False, None), ("Address1", False, None), ("Address2", False, None), ("City", False, None),
    ("State", False, None), ("Country", False, None), ("PostalCode", False, None), ("ContactPerson", False, None),
    ("Position", False, None), ("Mobile", False, None), ("Email", False, None),
    ("ReceiveInspectionReport", False, BOOL), ("ReportEmailType", False, REPORT_EMAIL),
    ("AlternateReportEmail", False, None), ("Notes", False, None), ("IsActive", False, BOOL),
], [
    dict(CompanyName="ABC Trading Co., Ltd.", ShortName="ABC", BusinessType="Importer", Category="Furniture",
         TaxCode="0312345678", BusinessRefNo="BR-2024-001", Phone="+84 28 1234 5678", OfficePhone="+84 28 1234 5679",
         Website="https://abc.com", Address1="123 Nguyen Trai", Address2="Ward 5", City="Ho Chi Minh City",
         State="HCM", Country="Vietnam", PostalCode="700000", ContactPerson="Nguyen Van A",
         Position="Purchasing Manager", Mobile="+84 912 345 678", Email="a.nguyen@abc.com",
         ReceiveInspectionReport="TRUE", ReportEmailType="Registered", Notes="VIP customer", IsActive="TRUE"),
    dict(CompanyName="XYZ Garment JSC", ShortName="XYZ", BusinessType="Trading Company", Category="Apparel",
         TaxCode="0398765432", Phone="+84 24 9876 5432", Address1="45 Le Loi", City="Hanoi", State="HN",
         Country="Vietnam", PostalCode="100000", ContactPerson="Tran Thi B", Position="Director",
         Mobile="+84 987 654 321", Email="b.tran@xyz.vn", ReceiveInspectionReport="TRUE",
         ReportEmailType="Alternate", AlternateReportEmail="qc@xyz.vn", IsActive="TRUE"),
], widths={"CompanyName": 28, "Email": 24, "AlternateReportEmail": 24})
build("Customers_Import_Template.xlsx", [customers], [N_HEADER, N_EXAMPLE, N_DUP])

# ═══ Vendors ════════════════════════════════════════════════════════════════
vendors = Sheet("Data", [
    ("Code", False, None), ("Name", True, None), ("ShortName", False, None), ("Type", False, VENDOR_TYPES),
    ("Status", False, VENDOR_STATUS), ("Category", False, None), ("BusinessType", False, None),
    ("TaxCode", False, None), ("BusinessRegNo", False, None), ("Phone", False, None), ("Website", False, None),
    ("Address1", False, None), ("Address2", False, None), ("City", False, None), ("State", False, None),
    ("Country", False, None), ("PostalCode", False, None), ("ContactName", False, None),
    ("ContactTitle", False, None), ("ContactPhone", False, None), ("ContactEmail", False, None),
    ("Notes", False, None), ("FactoryEvaluationNotes", False, None),
], [
    dict(Code="", Name="Alpha Furniture Factory", ShortName="Alpha", Type="Manufacturing", Status="Active",
         Category="Furniture", BusinessType="Manufacturer, Exporter", TaxCode="0311122233",
         BusinessRegNo="BRN-2023-010", Phone="+84 28 3333 4444", Website="https://alpha.com",
         Address1="88 Tran Hung Dao", City="Ho Chi Minh City", State="HCM", Country="Vietnam",
         PostalCode="700000", ContactName="Le Van C", ContactTitle="Sales Manager", ContactPhone="+84 909 111 222",
         ContactEmail="c.le@alpha.com", Notes="Reliable partner", FactoryEvaluationNotes="Audited 2026-06"),
    dict(Code="", Name="Beta Packaging Co.", ShortName="Beta", Type="Material", Status="Active", Category="Packaging",
         BusinessType="Supplier", TaxCode="0322233344", Phone="+84 24 4444 5555", Address1="12 Giai Phong",
         City="Hanoi", State="HN", Country="Vietnam", PostalCode="100000", ContactName="Pham Thi D",
         ContactTitle="Operations Lead", ContactPhone="+84 988 777 666", ContactEmail="d.pham@beta.vn"),
], widths={"Name": 28, "BusinessType": 24, "ContactEmail": 24})
build("Vendors_Import_Template.xlsx", [vendors], [N_HEADER, N_EXAMPLE, N_DUP])

# ═══ Inspectors (tiêu đề ở dòng 3 — UserController đọc headerRow: 3) ════════
inspectors = Sheet("Inspectors", [
    ("InspectorId", True, None), ("FullName", True, None), ("ShortName", False, None), ("Email", True, None),
    ("UserName", False, None), ("Password", True, None), ("Role", True, ROLES), ("PhoneNumber", False, None),
    ("Mobile", False, None), ("DateOfBirth", False, None), ("Gender", False, GENDERS),
    ("Nationality", False, None), ("IdType", False, ID_TYPES), ("IdNumber", False, None), ("Category", False, None),
    ("InspectionStartYear", False, None), ("Language", False, None), ("Department", False, None),
    ("Position", False, None), ("Address1", False, None), ("Address2", False, None), ("City", False, None),
    ("State", False, None), ("Country", False, None), ("PostalCode", False, None), ("CustomerId", False, None),
    ("CustomerIds", False, None), ("PageAccess", False, None), ("IsActive", False, BOOL),
], [
    dict(InspectorId="IP10001", FullName="John Smith", ShortName="JS", Email="john.smith@example.com",
         UserName="john.smith", Password="Abc@12345", Role="Inspector", PhoneNumber="+84901234567",
         Mobile="0901234567", DateOfBirth="1990-05-15", Gender="Male", Nationality="Vietnamese", IdType="ID",
         IdNumber="012345678901", Category="Senior", InspectionStartYear=2018, Language="English,Vietnamese",
         Department="QC", Position="Senior Inspector", Address1="123 Nguyen Trai Street", City="Bien Hoa",
         State="Dong Nai", Country="Vietnam", PostalCode="810000", PageAccess="Dashboard,Inspections",
         IsActive="TRUE"),
], header_row=3, title=tr("INSPECTOR IMPORT TEMPLATE", "MẪU NHẬP KIỂM HÀNG VIÊN", "验货员导入模板",
                          "TEMPLAT IMPORT PEMERIKSA"),
    widths={"FullName": 22, "Email": 26, "Language": 22, "PageAccess": 24})
build("Inspector_Import_Template.xlsx", [inspectors], [N_INSPECTOR_ROW, N_HEADER, N_EXAMPLE, N_DATE, N_DUP])

# ═══ Container Loading Check ═════════════════════════════════════════════════
jobs = Sheet("Jobs", [
    ("JobRef", True, None), ("CustomerName", True, None), ("VendorName", True, None), ("ContainerNo", True, None),
    ("ContainerType", True, CONTAINER_TYPES), ("PoNumber", True, None), ("PlannedLoadingDate", True, None),
    ("PlannedStartTime", False, None), ("PlannedEndTime", False, None), ("ShipmentReference", False, None),
    ("Destination", False, None), ("LoadingMethod", False, LOADING_METHODS), ("TruckNo", False, None),
    ("LoadingLocation", False, LOADING_LOCATIONS), ("LoadingAddress", False, None),
    ("CargoDescription", False, None), ("Inspector", False, None), ("InspectionDate", False, None),
    ("InspectionStartTime", False, None), ("InspectionEndTime", False, None), ("JobRemarks", False, None),
], [
    dict(JobRef="J1", CustomerName="CP000001", VendorName="V0001", ContainerNo="MSCU1234567", ContainerType="40'HQ",
         PoNumber="PO-2026-001", PlannedLoadingDate="2026-12-15", PlannedStartTime="08:00", PlannedEndTime="12:00",
         ShipmentReference="BK-778899", Destination="Los Angeles, USA", LoadingMethod="Floor Loading",
         TruckNo="51C-123.45", LoadingLocation="Factory", CargoDescription="Office chairs",
         Inspector="IP10001", InspectionDate="2026-12-15", InspectionStartTime="07:30", InspectionEndTime="12:30",
         JobRemarks="Check seal photo"),
    dict(JobRef="J2", CustomerName="CP000002", VendorName="V0002", ContainerNo="TGHU7654321", ContainerType="20'GP",
         PoNumber="PO-2026-002", PlannedLoadingDate="2026-12-18", Destination="Hamburg, Germany",
         LoadingLocation="Warehouse"),
], widths={"CustomerName": 18, "VendorName": 18, "LoadingAddress": 28, "CargoDescription": 24, "JobRemarks": 24})
clc_products = Sheet("Products", [
    ("JobRef", True, None), ("ProductCode", True, None), ("Description", False, None),
    ("PlannedCartons", False, None), ("PlannedQty", False, None), ("Unit", False, None),
], [
    dict(JobRef="J1", ProductCode="PI900001", Description="Executive Office Chair", PlannedCartons=200,
         PlannedQty=100, Unit="pcs"),
    dict(JobRef="J2", ProductCode="POLO-M-BLUE", PlannedCartons=50, PlannedQty=1200, Unit="pcs"),
], guide_keys={"ProductCode": "CLC.ProductCode", "Description": "CLC.Description"},
    widths={"Description": 30})
build("ClcJobs_Import_Template.xlsx", [jobs, clc_products],
      [N_CLC1, N_CLC2, N_CLC3, N_HEADER, N_EXAMPLE, N_DATE, N_DROPDOWN])

# ── File dịch cho sheet Guide ──────────────────────────────────────────────
with open(os.path.join(OUT, "ImportGuide.i18n.json"), "w", encoding="utf-8") as f:
    json.dump(TEXTS, f, ensure_ascii=False, indent=1, sort_keys=True)
print("OK ImportGuide.i18n.json:", len(TEXTS), "texts")
