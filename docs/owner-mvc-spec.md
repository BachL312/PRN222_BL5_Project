# Đặc tả triển khai khu vực Owner trong SportBooking

Tài liệu này dùng để giao việc và nghiệm thu từng nhóm khi một người triển khai các màn **S29–S43**. Tất cả các nhóm dùng chung quy chuẩn MVC, phân quyền, xử lý dữ liệu và cách kiểm tra dưới đây.

Nguồn nghiệp vụ là mục 3–5 của `SportsBookingDB.docx`. Dự án dùng ASP.NET Core MVC trên .NET 8, EF Core 8 và SQL Server. [SportBooking.Web](../SportBooking/SportBooking.Web/SportBooking.Web.csproj) chứa controller và Razor View. [AppDbContext](../SportBooking/SportBooking.DAL/Models/AppDbContext.cs) thuộc DAL.

## 1. Phạm vi và thứ tự triển khai

| Nhóm | Màn hình | Kết quả bàn giao |
|---|---|---|
| 0 | Nền dùng chung | Xác thực chung, kết nối dữ liệu, định tuyến và kiểm tra quyền Owner theo cơ sở |
| 1 | S29–S30 | Chọn cơ sở, sửa hồ sơ và điều khiển mở bán |
| 2 | S31–S32 | Danh sách, bộ lọc, form sân và quản lý ảnh |
| 3 | S33 | Xem, thêm, sửa và hủy lịch bảo trì |
| 4 | S34–S35 | Danh sách, lịch áp dụng và form quy tắc giá |
| 5 | S36 | Form chính sách đặt sân, cọc và hủy |
| 6 | S37–S38 | Danh sách nhân viên, cấp tài khoản và quản lý phân công |
| 7 | S39–S40 | Danh mục và form dịch vụ |
| 8 | S42–S43 | Báo cáo tài chính và sử dụng sân |
| 9 | S41 | Dashboard tổng hợp dùng lại kết quả báo cáo |

Làm từng nhóm theo thứ tự trên. Hoàn thành một luồng từ giao diện tới SQL Server trước khi chuyển nhóm. Cài màn mở bán trong nhóm 1, rồi hoàn tất kiểm thử mở bán ngay khi nhóm 2 tạo được sân hoạt động có giá hợp lệ. Làm hai báo cáo chi tiết trước dashboard.

Các luồng đặt sân, vận hành đơn, thu tiền và hoàn tiền cung cấp dữ liệu cho các màn Owner trong tài liệu này.

## 2. Quy chuẩn dùng chung

### Tổ chức MVC

- Trong `SportBooking.Web`, đặt controller ở `Controllers/Owner`, ViewModel ở `ViewModels/Owner` và Razor View ở `Views/Owner`. Route của khu vực Owner và đường dẫn tìm Razor View được cấu hình trong [Program.cs](../SportBooking/SportBooking.Web/Program.cs). Ưu tiên bổ sung vào file đang phụ trách chức năng.
- Giữ entity và ánh xạ EF trong `SportBooking.DAL/Models`. Đặt dữ liệu nhập từ form và bộ lọc của màn hình trong `ViewModels`. Tái sử dụng kiểu dữ liệu hiện có phù hợp với form, bộ lọc và báo cáo. Khi lưu form, chỉ nhận các trường được phép sửa, nạp entity theo phạm vi cơ sở rồi gán từng trường được phép.
- Controller nhận yêu cầu, kiểm tra quyền và điều phối truy vấn hoặc cập nhật. S41–S43 tái sử dụng logic tính báo cáo. Razor View hiển thị dữ liệu và phản hồi từ controller bằng Tag Helpers, layout và Bootstrap có sẵn.
- Danh sách cơ sở tại `/Owner/Facilities` là điểm vào của Owner. Dùng tham số `id` trên route khi màn thao tác trực tiếp trên một cơ sở. Nếu `id` là mã tài nguyên con, truyền `facilityId` rõ ràng. Dùng layout hoặc menu điều hướng chung cho các màn Owner và hiển thị tên cơ sở đang thao tác.
- Đặt tên mã nguồn theo nghiệp vụ bằng tiếng Anh, ví dụ `FacilitiesController` và `CourtEditViewModel`. Dùng tiếng Việt cho nhãn, lỗi và trạng thái trên giao diện. Giữ nguyên giá trị trạng thái trong SQL.

### Quyền truy cập

- Lấy `UserId` từ phiên xác thực. Tài khoản phải ở trạng thái `Active` và có vai trò `Owner`. Khi dùng cookie, kiểm tra tài khoản và quyền còn hiệu lực để áp dụng thay đổi từ hệ thống quản trị.
- Mọi truy vấn GET và POST có `facilityId` đều giới hạn bằng `Facilities.FacilityId` và `Facilities.OwnerId`. Khi thao tác tài nguyên con, kiểm tra thêm quan hệ của tài nguyên với cơ sở. Ví dụ sửa ảnh phải xác nhận cả ảnh thuộc sân và sân thuộc cơ sở của Owner.
- Yêu cầu chưa xác thực chuyển đến trang đăng nhập chung. Tài khoản sai vai trò nhận phản hồi từ chối. ID cơ sở hoặc tài nguyên con nằm ngoài phạm vi được xử lý như tài nguyên không tìm thấy. Áp dụng cùng quy tắc cho trang báo cáo và bộ lọc sân.
- Dùng POST và anti-forgery token cho mọi thao tác thay đổi dữ liệu. Dùng redirect sau khi lưu thành công. Khi dữ liệu sai, trả lại form với dữ liệu đã nhập, các lựa chọn và lỗi tương ứng.

### Dữ liệu và xử lý lỗi

- Đăng ký `AppDbContext` qua dependency injection, lấy chuỗi kết nối từ cấu hình. Tái sử dụng schema và quan hệ EF đang có. Khi cần chỉnh ánh xạ EF, kiểm tra ràng buộc thật của SQL Server trước.
- Kiểm tra `ModelState`, các ràng buộc dữ liệu nghiệp vụ, khóa ngoại, độ dài và tính duy nhất phía máy chủ. Chuẩn hóa các trường văn bản trước khi kiểm tra. Thông báo cho người dùng bằng ngôn ngữ nghiệp vụ khi trùng mã hoặc bản ghi đã thay đổi.
- Dùng truy vấn bất đồng bộ. Dùng `AsNoTracking()` hoặc chiếu thẳng sang ViewModel cho dữ liệu chỉ đọc. Lọc theo cơ sở, ngày và sân ở SQL trước khi tải dữ liệu báo cáo.
- Kiểm tra và ghi trong cùng thao tác nguyên tử khi một hành động sửa nhiều bản ghi hoặc phụ thuộc vào dữ liệu có thể thay đổi đồng thời. Với giá và bảo trì, bảo vệ cả bước kiểm tra trùng lẫn bước lưu để hai yêu cầu đồng thời vẫn giữ đúng quy tắc.
- Dùng `AuditLogs` cho các thay đổi quản trị trong khu vực Owner. Ghi người thao tác, cơ sở, hành động và tài nguyên. Lưu dữ liệu trước và sau dưới dạng JSON khi cần truy vết, với trường nhạy cảm đã được loại bỏ hoặc che.
- Dùng `decimal` cho tiền và bám kiểu cột hiện có. Mốc thời điểm lưu UTC và hiển thị theo giờ Việt Nam. Giờ mở cửa, giờ áp dụng giá và ngày đặc biệt là giờ và ngày địa phương. Dùng chung quy ước khoảng thời gian `[bắt đầu, kết thúc)` khi so trùng.

### Giao diện và kiểm tra

- Trang danh sách có tiêu đề, bộ lọc khi có yêu cầu, nút thao tác và thông báo khi chưa có dữ liệu. Giữ bộ lọc sau khi tìm kiếm. Bảng cần đọc được trên màn hình hẹp.
- Form hiển thị tên trường, dữ liệu hợp lệ đã nhập và lỗi cạnh trường nếu có. Nút lưu, quay lại và thao tác đổi trạng thái phải có nhãn rõ ràng.
- Trước khi bàn giao một nhóm, build dự án bằng `dotnet build SportBooking.slnx`. Chạy luồng chính trên SQL Server, ít nhất một trường hợp nhập sai và một trường hợp truy cập khác cơ sở. Với thao tác ghi, tải lại trang để kiểm tra dữ liệu đã được lưu đúng.

## 3. Chi tiết theo nhóm

### Nhóm 0 · Nền dùng chung

- Đăng ký `AppDbContext` qua DI, dùng cấu hình kết nối theo môi trường và loại bỏ phần cấu hình kết nối cố định ghi đè cấu hình đã cấp.
- Dùng luồng đăng nhập chung của dự án khi tích hợp khu vực Owner. Các màn Owner lấy `UserId` và vai trò từ phiên đã xác thực. Khi cấp tài khoản Staff ở S38, dùng cơ chế băm mật khẩu của dự án.
- Dùng route của Area và bố cục dùng chung cho các màn Owner. Cài cách kiểm tra cơ sở dùng chung cho các controller để S29–S43 dùng cùng quy tắc truy cập.
- Dữ liệu thử cần hai Owner với hai cơ sở đã được duyệt tương ứng, vai trò Owner và Staff, danh mục môn đang hoạt động. Cơ sở tham chiếu hồ sơ đã duyệt đúng chủ sở hữu theo khóa ngoại của schema.

**Nghiệm thu.** Owner đăng nhập và mở được danh sách cơ sở. Tài khoản khác vai trò bị từ chối. Với hai Owner, thử tráo `facilityId` trên URL và POST để kiểm tra phạm vi dữ liệu.

### Nhóm 1 · Cơ sở · S29–S30

**Dữ liệu.** `Facilities`, `Courts`. Thông tin duyệt là dữ liệu tham chiếu từ `OwnerApplications`.

- **S29** hiển thị mã, tên, địa chỉ và trạng thái của cơ sở thuộc Owner. Chọn một cơ sở để vào S30 và các mục cấu hình của cơ sở đó.
- **S30** hiển thị và sửa tên, mô tả, địa chỉ, tỉnh/thành, phường/xã, điện thoại, email, ảnh bìa, giờ mở cửa và thông tin nhận tiền. Hai giờ giống nhau nghĩa là mở 24/24. Giờ đóng sớm hơn giờ mở thuộc ngày hôm sau. Bộ ba tên ngân hàng, số tài khoản và tên chủ tài khoản phải có đủ hoặc để trống cả ba.
- Owner có thể chuyển `Approved` hoặc `Inactive` sang `Active` khi có sân hoạt động với giá hợp lệ. Giá cơ bản dương là giá dự phòng của sân. Có thể chuyển `Active` sang `Inactive` để ngừng mở bán. Hiển thị lý do nếu cơ sở bị `Suspended`. Quyền đình chỉ và khôi phục thuộc Admin.
- Tách form hồ sơ và thao tác đổi trạng thái. Khi cơ sở còn `Active`, áp dụng cùng điều kiện mở bán nếu sửa hoặc ngừng sân cuối cùng đủ điều kiện. Owner có thể ngừng mở bán cơ sở trước khi thực hiện thay đổi đó.

**Nghiệm thu.** Chọn được cơ sở, sửa và tải lại đúng hồ sơ. Kiểm tra thiếu thông tin ngân hàng, giờ sai, cơ sở chưa có sân hợp lệ, mở bán thành công và chuyển trạng thái khi cơ sở bị đình chỉ.

### Nhóm 2 · Sân và ảnh · S31–S32

**Dữ liệu.** `Courts`, `SportCategories`, `CourtImages`.

- **S31** liệt kê sân theo cơ sở và lọc theo môn, trạng thái. Hiển thị mã, tên, môn, giá cơ bản và trạng thái.
- **S32** thêm và sửa mã sân, tên, môn, mô tả, mặt sân, kích thước, trong nhà/ngoài trời, sức chứa nếu có, giá cơ bản và trạng thái `Active`, `Inactive`, `Maintenance`. Mã duy nhất trong cơ sở, giá cơ bản lớn hơn 0, sức chứa nếu nhập phải lớn hơn 0. Chọn môn đang hoạt động cho sân mới hoặc khi đổi môn.
- Nhập cả hai giờ để dùng lịch riêng cho sân hoặc để trống cả hai để kế thừa giờ của cơ sở. Hai giờ giống nhau nghĩa là mở 24/24. Giờ đóng sớm hơn giờ mở thuộc ngày hôm sau.
- Quản lý nhiều ảnh của một sân, thứ tự hiển thị và tối đa một ảnh chính. Lưu đường dẫn HTTP/HTTPS. Liên kết chia sẻ Google Drive mở ảnh trên Drive. Hỗ trợ thêm, sửa, bỏ ảnh và đổi ảnh chính. Cập nhật ảnh chính nhất quán trong một giao dịch và đáp ứng chỉ mục duy nhất có lọc của SQL Server.
- SQL Server và `AppDbContext` hỗ trợ nhiều ảnh mỗi sân qua `Court.CourtImages`. Khóa ngoại gắn ảnh với sân và chỉ mục có điều kiện giới hạn mỗi sân có tối đa một ảnh chính.
- Dùng trạng thái để ngừng sử dụng một sân đã có dữ liệu nghiệp vụ.

**Nghiệm thu.** Thêm được sân, lọc theo môn và trạng thái, phát hiện mã trùng trong cơ sở. Một sân lưu được hai ảnh, đổi ảnh chính thành công và truy vấn trả về đúng thứ tự.

### Nhóm 3 · Lịch bảo trì · S33

**Dữ liệu.** `CourtMaintenanceSchedules`, `Courts`, `Bookings`.

- Hiển thị lịch theo sân và khoảng ngày. Cho phép tạo, sửa và hủy lịch `Scheduled`. Hiển thị các lịch `InProgress`, `Completed` và `Cancelled` đã có. Hủy bằng cách đổi trạng thái để giữ lịch sử.
- Nhập thời gian theo giờ Việt Nam và đổi sang UTC khi lưu. Bắt buộc có lý do và giờ bắt đầu nhỏ hơn giờ kết thúc.
- Kiểm tra trùng trên cùng sân với lịch bảo trì `Scheduled` hoặc `InProgress`, đơn `Confirmed` hoặc `CheckedIn`, và đơn `PendingDeposit` hoặc `PendingVerification` còn hạn giữ chỗ. Loại trừ chính lịch đang sửa. Hai khoảng trùng khi `startA < endB && endA > startB`.
- Báo rõ khung giờ xung đột để Owner chọn lại. Giữ nguyên đơn hiện hữu khi thao tác bảo trì không hợp lệ.

**Nghiệm thu.** Tạo, sửa và hủy được lịch. Kiểm tra lịch liền kề, lịch bị trùng, đơn giữ chỗ còn hạn, đơn giữ chỗ hết hạn và truy cập sân của cơ sở khác.

### Nhóm 4 · Quy tắc giá · S34–S35

**Dữ liệu.** `CourtPricingRules`, `Courts`.

- **S34** liệt kê quy tắc và lịch áp dụng theo sân. Hiển thị loại, ngày hoặc thứ, khung giờ, mốc hiệu lực, giá theo giờ và trạng thái.
- **S35** thêm và sửa hai loại `Weekly` và `SpecialDate`. `Weekly` dùng thứ từ 0 đến 6 theo quy ước Chủ nhật là 0, hoặc 7 cho cả tuần. `SpecialDate` dùng ngày cụ thể. Hai kiểu lưu các trường đúng theo ràng buộc SQL và xóa giá trị của trường không áp dụng khi đổi loại.
- Giá theo giờ lớn hơn 0. Giờ kết thúc phải khác giờ bắt đầu và thuộc hôm sau nếu sớm hơn. Kiểm tra ngày trong tuần, ngày đặc biệt và hiệu lực theo ngày bắt đầu khung giờ. Ngày kết thúc hiệu lực được tính bao gồm và ngày đặc biệt phải nằm trong khoảng hiệu lực.
- Thứ tự áp dụng là ngày đặc biệt, giá theo tuần, rồi giá cơ bản. Chặn các khung giá cùng loại đang hoạt động chồng lấn trên cùng sân, kể cả phần kéo dài sang hôm sau. Loại trừ chính bản ghi đang sửa.

**Nghiệm thu.** Lưu được hai loại giá. Từ chối hai quy tắc tuần có ngày và giờ giao nhau, hoặc hai quy tắc ngày đặc biệt cùng ngày có giờ giao nhau. Cho phép khung giờ liền kề và cho phép giá đặc biệt phủ lên khung tuần do khác mức ưu tiên.

### Nhóm 5 · Chính sách đặt sân · S36

**Dữ liệu.** `FacilityPolicies`, `Facilities`.

- Hiển thị và cập nhật một chính sách theo cơ sở. Nếu cơ sở đã duyệt chưa có bản ghi, hiển thị giá trị mặc định ở form và tạo chính sách khi lưu lần đầu.
- Form gồm bước đặt, thời lượng tối thiểu và tối đa, số ngày đặt trước, phần trăm cọc, thời gian giữ và xác minh cọc, mốc hủy miễn phí và hoàn một phần, tỷ lệ hoàn một phần, check-in sớm và NoShow.
- Bước đặt theo SQL là 30 hoặc 60 phút. Thời lượng tối thiểu dương, tối đa không quá 1.440 phút, cả hai là bội số của bước đặt và tối đa lớn hơn hoặc bằng tối thiểu. Tỷ lệ nằm trong khoảng 0–100. Thời gian giữ và xác minh phải dương. Mốc hủy miễn phí lớn hơn hoặc bằng mốc hoàn một phần. Các cửa sổ còn lại từ 0 trở lên.
- Giá trị khởi tạo theo schema gồm bước 30 phút, thời lượng 60–360 phút, đặt trước tối đa 30 ngày, cọc 30%, giữ và xác minh 30 phút, hủy miễn phí trước 24 giờ, hoàn 50% từ mốc 6 giờ, check-in sớm 15 phút và NoShow sau 30 phút. Thay đổi chính sách áp dụng cho đơn mới. Đơn hiện hữu dùng `Bookings.PolicySnapshot`.

**Nghiệm thu.** Lưu và tải lại được chính sách. Thử các mức 0%, 100%, thời lượng không chia hết và các mốc hủy ngược thứ tự. Kiểm tra dữ liệu `PolicySnapshot` của đơn cũ sau khi cập nhật.

### Nhóm 6 · Nhân viên · S37–S38

**Dữ liệu.** `FacilityStaffs`, `Users`, `Roles`, `UserRoles`.

- **S37** liệt kê tên, email, mã nhân viên, vị trí và trạng thái phân công tại cơ sở. Xem được phân công `Active`, `Suspended` và `Resigned` hiện hữu.
- **S38** tạo tài khoản mới rồi phân công, hoặc phân công tài khoản hiện có theo email. Với tài khoản mới, lưu mật khẩu đã băm. Với tài khoản hiện có, giữ thông tin đăng nhập của người dùng. Bảo đảm có vai trò Staff và lưu quan hệ `FacilityStaffs` trong cùng giao dịch.
- Cho phép sửa mã nhân viên và vị trí trên từng phân công. Mã nhân viên và cặp nhân viên–cơ sở phải duy nhất theo ràng buộc SQL. Đã có phân công thì đưa người dùng về bản ghi hiện có để chỉnh sửa.
- Khóa và mở quyền tại cơ sở qua `FacilityStaffs.Status` với hai trạng thái `Suspended` và `Active`. Quyền Staff trong nghiệp vụ cơ sở dựa trên phân công `Active` tại cơ sở tương ứng.

**Nghiệm thu.** Tạo được Staff với mật khẩu đã băm. Gán được tài khoản có sẵn. Phát hiện phân công trùng. Với một Staff được gán ở hai cơ sở, khóa ở một nơi và xác nhận phân công ở nơi còn lại giữ hiệu lực.

### Nhóm 7 · Dịch vụ · S39–S40

**Dữ liệu.** `Services`, `BookingServices`.

- **S39** hiển thị danh mục dịch vụ theo cơ sở, gồm mã, tên, loại, đơn vị, giá và trạng thái. Lọc theo loại hoặc trạng thái khi cần tra cứu.
- **S40** thêm hoặc sửa mã, tên, loại `Sale` hoặc `Rental`, đơn vị, giá, mô tả, URL ảnh và trạng thái. Mã duy nhất trong cơ sở, giá từ 0 trở lên. Ngừng cung cấp bằng `IsActive`.
- Khi đổi giá danh mục, các dòng sử dụng đã phát sinh tiếp tục lấy đơn giá từ `BookingServices.UnitPrice`.

**Nghiệm thu.** Tạo và sửa được hai loại dịch vụ. Xử lý đúng giá 0, giá âm và mã trùng. Ngừng cung cấp được dịch vụ và đối chiếu đơn giá trên một dòng đã phát sinh.

### Nhóm 8 · Báo cáo chi tiết · S42–S43

**Dữ liệu.** `Bookings`, `Payments`, `Courts`, `Facilities`, `CourtMaintenanceSchedules`. Lọc theo cơ sở, khoảng ngày và sân. Chuyển khoảng ngày nhập theo giờ Việt Nam thành UTC, lấy từ đầu ngày bắt đầu đến trước đầu ngày sau ngày kết thúc. Giao diện hiển thị ngày địa phương.

SQL Server cục bộ hiện có các bảng nghiệp vụ và chưa có ba view báo cáo đề cập trong tài liệu gốc. Truy vấn từ các bảng trên qua EF Core để các màn báo cáo chạy được với schema đang có. Các định nghĩa về ngày ghi nhận và tỷ lệ sử dụng dưới đây là quy ước triển khai của đặc tả này.

**S42 · Doanh thu và dòng tiền**

| Chỉ số | Cách tính |
|---|---|
| Doanh thu | Tổng `CourtAmount + ExtensionAmount + ServiceAmount` của đơn `Completed`, theo ngày địa phương của `ActualCheckOut`. |
| Tiền vào | Tổng giao dịch `Confirmed` loại `Deposit` và `FinalPayment`, theo ngày địa phương của `OccurredAt`. |
| Tiền hoàn | Tổng giao dịch `Confirmed` loại `Refund`, theo ngày địa phương của `OccurredAt`. |
| Dòng tiền ròng | Tiền vào trừ tiền hoàn. |

Quy về sân qua `Payments.BookingId → Bookings.CourtId`. Hiển thị tổng và chi tiết theo ngày hoặc sân. Tổng hợp doanh thu và dòng tiền riêng trước khi ghép kết quả để một đơn có nhiều giao dịch vẫn chỉ được tính doanh thu một lần.

**S43 · Lượt đặt, tỷ lệ sử dụng và giờ cao điểm**

- Lượt đặt là số đơn theo ngày địa phương của `StartDateTime`. Hiển thị phân rã trạng thái để phân biệt đơn hủy, hết hạn và đơn thực sự sử dụng.
- Số phút sử dụng lấy khoảng thực tế từ check-in đến check-out của các đơn `CheckedIn`, `AwaitingPayment` hoặc `Completed`. Với đơn đang sử dụng, lấy đến thời điểm tính báo cáo. Cắt khoảng sử dụng theo giờ khả dụng trong kỳ và gộp phần giao nhau trên cùng sân để tránh tính hai lần.
- Số phút khả dụng là giờ mở cửa của các sân trong phạm vi lọc, tính từ khi sân được tạo, trừ phần lịch bảo trì chưa hủy giao với giờ mở cửa. Gộp các khoảng bảo trì giao nhau trước khi trừ. Đây là ước tính dựa trên giờ hoạt động hiện tại của từng sân. Hiển thị cách tính này ở báo cáo.
- Tỷ lệ sử dụng bằng số phút sử dụng chia số phút khả dụng nhân 100. Khi không có phút khả dụng, hiển thị trạng thái không có dữ liệu tính tỷ lệ. Giờ cao điểm xếp theo tổng phút sử dụng trong từng khung giờ địa phương và chia đúng số phút khi một đơn đi qua nhiều khung giờ.
- Cả hai báo cáo chấp nhận lọc sân đã ngừng hoạt động để xem lịch sử. Thông báo khi kỳ lọc không hợp lệ hoặc không có dữ liệu. Giữ bộ lọc hiện tại trên trang.

**Nghiệm thu.**

- Dùng một đơn hoàn thành có tổng hóa đơn 300.000 đ, cọc đã xác nhận 100.000 đ, thanh toán cuối đã xác nhận 200.000 đ, và hoàn đã xác nhận 20.000 đ. Khi cả bốn mốc xuất hiện trong cùng kỳ, doanh thu là 300.000 đ và dòng tiền ròng là 280.000 đ. Đưa khoản hoàn sang ngày khác để kiểm tra cách phân nhóm theo ngày. Thêm một giao dịch `Pending` để kiểm tra bộ lọc xác nhận.
- Dùng một sân mở 06:00–08:00, bảo trì 07:00–07:30, và có 30 phút sử dụng thực tế 06:30–07:00. Khi lọc đúng sân và ngày này, kết quả là 90 phút khả dụng, tỷ lệ khoảng 33,33% và 06:00–07:00 là khung cao điểm.
- Kiểm tra dữ liệu gần nửa đêm giờ Việt Nam, ngày đầu và cuối kỳ, mẫu số bằng 0, chế độ xem tất cả sân và bộ lọc với sân thuộc cơ sở khác.

### Nhóm 9 · Dashboard · S41

**Dữ liệu.** Kết quả tổng hợp từ báo cáo nhóm 8.

- Hiển thị tên cơ sở và kỳ dữ liệu, tổng doanh thu, dòng tiền ròng, lượt đặt, tỷ lệ sử dụng và khung giờ cao điểm khi có dữ liệu.
- Dùng lại kết quả tính của S42–S43. Liên kết đến hai báo cáo chi tiết và truyền cùng cơ sở, kỳ và sân nếu có bộ lọc.
- Dùng chung cách biểu diễn số tiền, thời gian, kỳ lọc và trạng thái chưa có dữ liệu.

**Nghiệm thu.** Các chỉ số khớp báo cáo chi tiết với cùng bộ lọc. Từ dashboard đi tới đúng dữ liệu của cơ sở. Trang vẫn hiển thị trạng thái rõ ràng khi cơ sở chưa có đơn hoặc giao dịch.

## 4. Mẫu yêu cầu code từng nhóm

Thay phần trong ngoặc vuông bằng nhóm cần làm. Gửi kèm đường dẫn tới tài liệu này.

> Hãy triển khai **nhóm [số và tên]**, gồm **[mã màn hình]**, trong dự án SportBooking. Đọc `docs/owner-mvc-spec.md` và dùng quy chuẩn chung ở mục 2, nghiệp vụ và tiêu chí nghiệm thu của nhóm ở mục 3.
>
> Ưu tiên cập nhật controller, model và view đang phụ trách chức năng. Thêm controller Owner vào `Controllers/Owner` và Razor View vào `Views/Owner` trong `SportBooking.Web`. Triển khai luồng hoàn chỉnh từ route và giao diện đến đọc hoặc ghi SQL Server. Áp dụng kiểm tra quyền cơ sở cho mọi đường dẫn và thao tác liên quan.
>
> Build, kiểm tra luồng chính, trường hợp dữ liệu sai và trường hợp khác cơ sở. Khi bàn giao, liệt kê màn hình đã làm, đường dẫn để mở, kết quả kiểm tra và các quyết định hoặc hạn chế kỹ thuật còn ảnh hưởng đến nhóm.

## 5. Các quyết định cần giữ nhất quán khi yêu cầu code

- Việc dùng URL ảnh cho bản đầu, cách đánh số thứ trong tuần và định nghĩa báo cáo ở nhóm 8 là quy ước được chọn cho đợt triển khai này.
- Cơ sở dữ liệu cục bộ tại thời điểm lập đặc tả đã có bốn vai trò nhưng chưa có bản ghi `Users` và `Facilities`. Chuẩn bị dữ liệu thử riêng cho kiểm tra quyền và báo cáo.
- Khi thay đổi một quy tắc đã dùng ở nhiều màn, cập nhật chỗ xử lý dùng chung và mục nghiệp vụ tương ứng trong tài liệu này để các yêu cầu code sau có cùng căn cứ.
