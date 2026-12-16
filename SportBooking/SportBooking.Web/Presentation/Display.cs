using System.Globalization;
using SportBooking.BLL;

namespace SportBooking.Web.Presentation;

public static class Display
{
    public static string Money(decimal amount) => amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";

    public static string Time(DateTime utc) => VietnamTime.Local(utc).ToString("dd/MM/yyyy HH:mm");
    public static IReadOnlyDictionary<string, string> Statuses { get; } =
        new Dictionary<string, string>
        {
            ["PendingDeposit"] = "Chờ cọc",
            ["PendingVerification"] = "Chờ xác minh",
            ["Confirmed"] = "Đã xác nhận",
            ["CheckedIn"] = "Đang sử dụng",
            ["AwaitingPayment"] = "Chờ thanh toán",
            ["Completed"] = "Hoàn thành",
            ["Cancelled"] = "Đã hủy",
            ["Expired"] = "Hết hạn",
            ["NoShow"] = "Không đến",
            ["Pending"] = "Chờ xử lý",
            ["Approved"] = "Đã duyệt",
            ["Rejected"] = "Từ chối",
            ["Active"] = "Hoạt động",
            ["Inactive"] = "Ngừng hoạt động",
            ["Suspended"] = "Đình chỉ",
            ["Resolved"] = "Đã xử lý"
        }.AsReadOnly();

    public static string Status(string status) => Statuses.GetValueOrDefault(status, status);
}
