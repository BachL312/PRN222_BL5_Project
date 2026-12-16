# SportBooking MVC (.NET 8)

Triển khai các màn **S01–S55** theo `SportsBookingDB.docx`. Khu vực quản lý cơ sở của Owner bắt đầu tại `/Owner/Facilities` và dùng chung phiên đăng nhập của ứng dụng.

## Kiến trúc

```text
SportBooking.Web  →  SportBooking.BLL  →  SportBooking.DAL
Controllers          Services           EF Core, entities
Razor Views          Giá / chính sách    Repository / transaction
Cookie / CSRF        Quyền tài nguyên    SQL Server / schema
```

- **Web** tổ chức điều hướng MVC, nhận form và hiển thị Razor. Mã giao diện Owner nằm trong `Controllers/Owner`, `ViewModels/Owner` và `Views/Owner`. Dashboard Owner làm mới số liệu từ máy chủ qua SignalR.
- **BLL**: đăng ký/đăng nhập, hash mật khẩu, phân quyền theo tài nguyên; giá ưu tiên ngày đặc biệt → tuần → cơ bản; giữ chỗ, cọc, xác minh, check-in, NoShow, gia hạn, dịch vụ, hóa đơn, đổi/hủy/hoàn; xét duyệt, quản trị, audit và cấu hình.
- **DAL**: giữ các model scaffold hiện có trong namespace `SportBooking.Models`, EF mapping và unit of work. Giao dịch dùng mức Serializable cho kiểm tra/ghi lịch và xử lý tiền. `RowVersion` cùng chỉ mục giao dịch tham chiếu duy nhất ngăn cập nhật lặp.
- Thời điểm booking/giao dịch lưu UTC; nhập và hiển thị theo múi giờ Việt Nam. Chính sách và dòng giá được chụp vào từng đơn.
- Worker kiểm tra giữ chỗ hết hạn mỗi 30 giây. Kiểm tra lịch vẫn bỏ qua đơn quá hạn ngay cả trước lần chạy worker kế tiếp.

## Chạy project

Yêu cầu .NET SDK 8 trở lên, runtime ASP.NET Core 8 và SQL Server có quyền tạo database nếu khởi tạo mới.

1. Mở `SportBooking.sln`, đặt `SportBooking.Web` làm startup project.
2. Sửa `ConnectionStrings:SportsBooking` trong `SportBooking.Web/appsettings.Development.json` nếu SQL Server của bạn khác `.\SQLEXPRESS`.
3. Tại thư mục solution, chạy PowerShell:

```powershell
dotnet restore SportBooking.sln
dotnet build SportBooking.sln
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Bootstrap__AdminEmail = 'admin@demo.local'
$env:Bootstrap__AdminPassword = 'DemoAdmin!2026'
dotnet run --project SportBooking.Web --no-launch-profile -- --initialize --seed-demo
Remove-Item Env:Bootstrap__AdminPassword
dotnet run --project SportBooking.Web --launch-profile http
```

Mở **http://localhost:5285**. Nếu đã có database tạo từ `SportsBookingDB_Empty.sql`, dùng database đó và sửa connection string tới đúng server/instance; không chạy lại script tạo bảng. Bản demo `SportsBookingDB` trên `.\SQLEXPRESS` đã được tạo từ EF ở phiên trước khi nhận file SQL gốc, hiện được giữ nguyên, chưa chuyển đổi/xóa. Khởi tạo hiện tại không xóa hoặc tạo lại database có sẵn. `--seed-demo` là tùy chọn, chỉ dùng khi muốn thêm dữ liệu minh họa; bỏ tùy chọn này khi chỉ cần bốn role, sáu môn và Admin do bạn cấu hình. Mật khẩu bootstrap Admin tối thiểu 12 ký tự. Chỉ chạy initializer khi chủ động chuẩn bị database, không tự chạy lúc website khởi động.

| Vai trò demo | Email | Mật khẩu |
|---|---|---|
| Admin + Customer | admin@demo.local | DemoAdmin!2026 |
| Owner + Customer | owner@demo.local | DemoOwner!2026 |
| Staff (chỉ cơ sở demo) | staff@demo.local | DemoStaff!2026 |
| Customer | customer@demo.local | DemoCustomer!2026 |

Dữ liệu ngân hàng demo là giả, phục vụ kiểm thử. Với môi trường thật, cấu hình tài khoản nhận tiền của cơ sở và tài khoản người dùng riêng. Thanh toán trong phạm vi tài liệu là **chuyển khoản/tiền mặt trực tiếp cho cơ sở rồi xác minh thủ công**.

## Màn hình và luồng

| Phạm vi | Điểm vào |
|---|---|
| S01 | `/` |
| S02–S04 | `/Courts`, `/Courts/Facility/{id}`, `/Courts/Details/{id}` |
| S05–S08 | `/Account/Register`, `/Account/Login`, `/Account/Profile`, `/Account/Password` |
| S09–S14 | `/Bookings/Create?courtId={id}`, xem giá → xác nhận; `/Bookings`, `/Bookings/Details/{id}`, `/Bookings/Cancel/{id}`, `/Bookings/Reschedule/{id}` |
| S15–S17 | `/Applications`, `/Applications/Create`, `/Applications/Details/{id}`; bổ sung hồ sơ bị từ chối rồi gửi lại |
| S18 | `/Complaints`, `/Complaints/Create`; nội dung phản hồi hiển thị trên danh sách của khách |
| S19–S28 | `/Operations` với bộ lọc cơ sở, mã/SĐT, trạng thái, lịch ngày; `/Operations/Create`; tất cả thao tác vận hành trong chi tiết đơn |
| S29–S43 | `/Owner/Facilities`, hồ sơ, sân, bảo trì, giá, chính sách, nhân sự, dịch vụ và báo cáo của cơ sở |
| S44–S46 | `/Admin`, `/Admin/Users`, `/Admin/UserDetails/{id}` |
| S47–S50 | `/Admin/Applications`, `/Admin/Application/{id}`, `/Admin/Facilities`, `/Admin/Facility/{id}` |
| S51–S55 | `/Admin/Categories`, `/Admin/Complaints`, `/Admin/Complaint/{id}`, `/Admin/Audit`, `/Admin/Settings` |

Khách đặt sân → chờ cọc → gửi tham chiếu chuyển khoản → cơ sở xác minh → xác nhận → check-in → thêm dịch vụ/gia hạn → check-out → thu đủ → hoàn thành. Mọi thao tác thay đổi dữ liệu dùng POST và antiforgery token. Staff phải còn phân công Active tại đúng cơ sở; kiểm tra lại tại BLL. Admin không mặc nhiên được vận hành/xem đơn của cơ sở khác.

Hủy trước check-in: server tính hoàn theo chính sách của đơn. Cơ sở chủ động hủy hoàn 100%. Hoàn được ghi nhận **sau khi cơ sở xác nhận đã trả tiền**, tham chiếu từng khoản nhận gốc; chặn vượt số còn có thể hoàn. Khi đổi lịch chỉ đổi trong cùng cơ sở; giữ lịch cũ đến khi giao dịch thành công. Chênh lệch thiếu thu khi chốt hóa đơn; khoản dư có thể hoàn từ chi tiết đơn. Mỗi khoản thu/hoàn phải có mã giao dịch hoặc mã phiếu duy nhất, kể cả tiền mặt.

## Database

`database/schema.sql` là **bản sao nguyên vẹn của `SportsBookingDB_Empty.sql` người dùng cung cấp**, gồm 20 bảng, các CHECK constraint, khóa ngoại và chỉ mục gốc. Script này chỉ dành cho database trống và chủ động dừng nếu database đã có đối tượng. Đây là schema chuẩn của project, không sinh lại từ EF.

Initializer nhập script gốc khi database được cấu hình còn trống. Khi chạy `--initialize`, phần mở rộng ở `SportBooking.DAL/SchemaScripts.cs` tạo `WebsiteSettings` cho S55, chỉ mục chống tham chiếu thanh toán trùng và ba view `View_BookingPaymentSummary`, `View_FacilityDailyCashFlow`, `View_FacilityDailyRevenue`. Dòng tiền dựa trên giao dịch đã xác nhận và doanh thu dựa trên đơn Completed, nhóm theo ngày Việt Nam.

Với database hiện có theo schema gốc, chạy lại `--initialize` hoặc chạy `database/upgrade-overnight-hours.sql` trên đúng database trước khi sử dụng bản mới. Script giữ dữ liệu hiện có, bổ sung giờ riêng cho sân và hỗ trợ giá cả tuần, lịch mở 24/24 và đơn qua đêm.

Chủ cơ sở dán liên kết cho ảnh bìa và ảnh sân. Đường dẫn trực tiếp hiển thị ảnh trong trang. Liên kết chia sẻ Google Drive mở trang xem ảnh trên Drive. SQL Server lưu đường dẫn cho ảnh mới.

Các đường dẫn `/media/images/{id}` đã tạo từ bản trước vẫn dùng được khi tệp tương ứng nằm trong `SportBooking.Web/App_Data/legacy-images`, với tên là mã ảnh bỏ dấu gạch ngang và đuôi `.jpg`, `.png` hoặc `.webp`. Giữ thư mục này khi chuyển môi trường nếu còn dùng các đường dẫn cũ.

`Bookings.CustomerId` cho phép null cho khách tại quầy theo SQL gốc. EF ánh xạ khiếu nại qua BookingId; khóa ngoại kết hợp trong SQL gốc vẫn bảo đảm đơn thuộc đúng khách/cơ sở. Đổi sân cập nhật khóa kết hợp và dòng giá trong cùng transaction. BLL dùng đúng `FinalPayment`, `Sale`/`Rental`, metadata xác nhận thanh toán, audit JSON và thời hạn giữ lịch không vượt giờ bắt đầu theo CHECK constraint.

Xem bản script gốc được nhúng vào DAL (không sinh từ model):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project SportBooking.Web --no-launch-profile -- --schema
```

## Kiểm tra

```powershell
dotnet build SportBooking.sln
dotnet run --project tests/SportBooking.Checks
dotnet run --project tests/SportBooking.Checks -- --integration
# Khi website demo đang chạy:
& ([scriptblock]::Create([IO.File]::ReadAllText((Join-Path (Get-Location) 'tests/http-smoke.ps1'))))
```

Integration checks tạo database `SportBooking_Checks_<mã ngẫu nhiên>` trên SQL Express **trực tiếp từ script SQL gốc, giữ toàn bộ CHECK constraint**, kiểm tra nghiệp vụ và tự xóa đúng database vừa tạo. Cần quyền SQL Server cho thao tác này. HTTP smoke dùng tài khoản demo, tạo một đơn demo rồi hủy/hoàn và gửi một khiếu nại demo để kiểm tra các form; chạy trên dữ liệu demo mới khởi tạo. Kết quả 37 trang HTTP ở phiên trước được kiểm tra trên DB demo EF; kiểm thử tương thích schema gốc dùng integration checks.

Đã kiểm tra build không warning/error, giá phân đoạn/ưu tiên/chồng lấn, hạn hủy, đặt trùng và đặt đồng thời, phân quyền đơn/Staff, bảo trì, giữ chỗ hết hạn, đặt tại quầy không tài khoản, đổi sân có khóa kết hợp, cọc lặp, giới hạn thu/hoàn, check-in/dịch vụ/check-out, gia hạn/NoShow, duyệt cấp Owner, khiếu nại và cấu hình. HTTP smoke kiểm tra 37 trang, các form chính, lỗi CSRF 400 và quyền Admin 403. Chưa kiểm tra hình ảnh giao diện bằng trình duyệt tự động vì browser host không khả dụng trong phiên này.
