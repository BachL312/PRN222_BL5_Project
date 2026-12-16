using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportBooking.DAL;
using SportBooking.Models;

namespace SportBooking.BLL;

public sealed class BookingService(Repository repository, AccessService access)
{
    private static readonly string[] BeforeArrival = ["PendingDeposit", "PendingVerification", "Confirmed"];

    private static DateTime HoldDeadline(DateTime start, int minutes)
    {
        var deadline = DateTime.UtcNow.AddMinutes(minutes);
        return deadline < start ? deadline : start;
    }

    private static FacilityPolicy Snapshot(Booking booking) => JsonSerializer.Deserialize<FacilityPolicy>(booking.PolicySnapshot)
        ?? throw new BusinessException("Không đọc được chính sách của đơn.");

    public static decimal NetReceived(Booking b) => b.Payments.Where(p => p.Status == "Confirmed")
        .Sum(p => p.PaymentType == "Refund" ? -p.Amount : p.Amount);

    public static decimal Total(Booking b) => b.CourtAmount + b.ExtensionAmount + b.ServiceAmount;

    private void Change(Booking b, string status, int? userId, string? reason = null)
    {
        if (b.Status != status)
        {
            b.BookingStatusHistories.Add(new BookingStatusHistory
            {
                OldStatus = b.Status,
                NewStatus = status,
                ChangedBy = userId,
                Reason = reason,
                ChangedAt = DateTime.UtcNow
            });
        }

        b.Status = status;
        b.UpdatedAt = DateTime.UtcNow;
        if (userId is int actor)
        {
            access.Audit(actor, status, "Booking", b.BookingId, b.FacilityId, reason);
        }
    }

    public async Task ExpireAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expired = await repository.Query<Booking>().Include(b => b.Payments)
            .Where(b => (b.Status == "PendingDeposit" || b.Status == "PendingVerification") && b.HoldExpiresAt <= now).ToListAsync(ct);
        foreach (var b in expired)
        {
            Change(b, "Expired", null, "Hết thời gian giữ lịch hoặc xác minh.");
            foreach (var p in b.Payments.Where(p => p.Status == "Pending"))
            {
                p.Status = "Rejected";
            }
        }

        if (expired.Count > 0)
        {
            await repository.SaveAsync(ct);
        }
    }

    private async Task<BookingQuote> QuoteInternalAsync(BookingInput input, long? except = null, FacilityPolicy? savedPolicy = null)
    {
        AccountService.Validate(input);
        var court = await repository.Query<Court>().Include(x => x.Facility).ThenInclude(x => x.FacilityPolicy)
            .Include(x => x.Category).Include(x => x.CourtPricingRules).AsSplitQuery().SingleOrDefaultAsync(x => x.CourtId == input.CourtId)
            ?? throw new BusinessException("Không tìm thấy sân.");
        if (court.Status != "Active" || court.Facility.Status != "Active" || !court.Category.IsActive)
        {
            throw new BusinessException("Sân hoặc cơ sở đang ngừng nhận đặt chỗ.");
        }

        var p = savedPolicy ?? court.Facility.FacilityPolicy ?? throw new BusinessException("Cơ sở chưa có chính sách đặt sân.");
        var start = VietnamTime.Utc(input.Start);
        var end = VietnamTime.Utc(input.End);
        var duration = (input.End - input.Start).TotalMinutes;
        if (p.SlotMinutes <= 0 || start <= DateTime.UtcNow || input.Start.Date != input.End.Date ||
            input.Start.Date > VietnamTime.Now.Date.AddDays(p.MaxAdvanceDays) || duration < p.MinBookingMinutes || duration > p.MaxBookingMinutes ||
            input.Start.TimeOfDay.Ticks % (p.SlotMinutes * TimeSpan.TicksPerMinute) != 0 || input.End.TimeOfDay.Ticks % (p.SlotMinutes * TimeSpan.TicksPerMinute) != 0 ||
            input.Start.Second != 0 || input.End.Second != 0)
        {
            throw new BusinessException($"Chọn giờ trong tương lai, cùng ngày, theo bước {p.SlotMinutes} phút; thời lượng {p.MinBookingMinutes}–{p.MaxBookingMinutes} phút và đặt trước tối đa {p.MaxAdvanceDays} ngày.");
        }

        if (TimeOnly.FromDateTime(input.Start) < court.Facility.OpeningTime || TimeOnly.FromDateTime(input.End) > court.Facility.ClosingTime)
        {
            throw new BusinessException("Khung giờ nằm ngoài giờ mở cửa.");
        }

        await RequireAvailableAsync(court.CourtId, start, end, except);
        var lines = PricingEngine.Calculate(court, start, end);
        var total = lines.Sum(x => x.Amount);
        return new(court, p, lines, total, Math.Round(total * p.DepositPercent / 100m, 2, MidpointRounding.AwayFromZero));
    }

    private async Task RequireAvailableAsync(int courtId, DateTime start, DateTime end, long? except = null)
    {
        var now = DateTime.UtcNow;
        if (await repository.Query<CourtMaintenanceSchedule>().AnyAsync(m => m.CourtId == courtId && (m.Status == "Scheduled" || m.Status == "InProgress") && m.StartDateTime < end && m.EndDateTime > start) ||
            await repository.Query<Booking>().AnyAsync(b => b.CourtId == courtId && b.BookingId != except && b.StartDateTime < end && b.EndDateTime > start &&
                (b.Status == "Confirmed" || b.Status == "CheckedIn" || (b.Status == "PendingDeposit" || b.Status == "PendingVerification") && b.HoldExpiresAt > now)))
        {
            throw new BusinessException("Khung giờ đã có người đặt hoặc đang bảo trì. Vui lòng chọn giờ khác.");
        }
    }

    public Task<BookingQuote> QuoteAsync(BookingInput input) => QuoteInternalAsync(input);

    public async Task<long> CreateAsync(int actor, BookingInput input, bool walkIn)
    {
        await using var tx = await repository.TransactionAsync();
        var quote = await QuoteInternalAsync(input);
        var user = await repository.Query<User>().Include(u => u.UserRoleUsers).ThenInclude(r => r.Role).SingleAsync(u => u.UserId == actor && u.Status == "Active");
        if (!walkIn && !user.UserRoleUsers.Any(r => r.Role.RoleName == "Customer"))
        {
            throw new BusinessException("Tài khoản cần quyền Customer để tự đặt sân.");
        }

        var customerName = user.FullName;
        var customerPhone = user.PhoneNumber;
        if (walkIn)
        {
            await access.RequireOperatorAsync(actor, quote.Court.FacilityId);
            if (string.IsNullOrWhiteSpace(input.CustomerName) || string.IsNullOrWhiteSpace(input.CustomerPhone))
            {
                throw new BusinessException("Nhập tên và số điện thoại khách.");
            }

            customerName = input.CustomerName.Trim();
            customerPhone = input.CustomerPhone.Trim();
        }

        var p = quote.Policy;
        var b = new Booking
        {
            BookingCode = "BK" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant(),
            CourtId = input.CourtId,
            FacilityId = quote.Court.FacilityId,
            CustomerId = walkIn ? null : actor,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            BookingSource = walkIn ? "WalkIn" : "Online",
            StartDateTime = VietnamTime.Utc(input.Start),
            EndDateTime = VietnamTime.Utc(input.End),
            CourtAmount = quote.Total,
            DepositPercent = p.DepositPercent,
            DepositRequired = quote.Deposit,
            PolicySnapshot = JsonSerializer.Serialize(new FacilityPolicy
            {
                DepositPercent = p.DepositPercent,
                MinBookingMinutes = p.MinBookingMinutes,
                MaxBookingMinutes = p.MaxBookingMinutes,
                SlotMinutes = p.SlotMinutes,
                MaxAdvanceDays = p.MaxAdvanceDays,
                HoldMinutes = p.HoldMinutes,
                VerificationMinutes = p.VerificationMinutes,
                FreeCancelHours = p.FreeCancelHours,
                PartialCancelHours = p.PartialCancelHours,
                PartialRefundPercent = p.PartialRefundPercent,
                NoShowMinutes = p.NoShowMinutes,
                EarlyCheckInMinutes = p.EarlyCheckInMinutes
            }),
            Status = quote.Deposit > 0 ? "PendingDeposit" : "Confirmed",
            CreatedBy = actor,
            CreatedAt = DateTime.UtcNow,
            Note = input.Note,
            HoldExpiresAt = quote.Deposit > 0 ? HoldDeadline(VietnamTime.Utc(input.Start), p.HoldMinutes) : null,
            BookingPriceDetails = quote.Lines
        };
        b.BookingStatusHistories.Add(new BookingStatusHistory { NewStatus = b.Status, ChangedBy = actor, ChangedAt = DateTime.UtcNow, Reason = "Tạo đơn" });
        repository.Add(b);
        await repository.SaveAsync();
        access.Audit(actor, "Create", "Booking", b.BookingId, b.FacilityId);
        await repository.SaveAsync();
        await tx.CommitAsync();
        return b.BookingId;
    }

    private async Task<Booking> LoadAsync(int actor, long id, bool operation = false)
    {
        var b = await repository.Query<Booking>().Include(x => x.Court).ThenInclude(x => x.CourtPricingRules)
            .Include(x => x.Facility).Include(x => x.Payments).Include(x => x.BookingPriceDetails)
            .Include(x => x.BookingServices).Include(x => x.BookingStatusHistories).AsSplitQuery().SingleOrDefaultAsync(x => x.BookingId == id)
            ?? throw new BusinessException("Không tìm thấy đơn.");
        if (operation)
        {
            await access.RequireOperatorAsync(actor, b.FacilityId);
        }
        else if (b.CustomerId != actor && !await access.CanOperateAsync(actor, b.FacilityId))
        {
            throw new BusinessException("Bạn không có quyền xem đơn này.");
        }

        return b;
    }

    public async Task<BookingDetails> DetailsAsync(int actor, long id)
    {
        await ExpireAsync();
        var b = await LoadAsync(actor, id);
        var op = await access.CanOperateAsync(actor, b.FacilityId);
        var net = NetReceived(b);
        var refund = b.Status == "Cancelled" ? Math.Max(0, net - b.CancellationFee) :
            Math.Round(Math.Max(0, net) * PricingEngine.RefundPercent(Snapshot(b), b.StartDateTime, DateTime.UtcNow, false) / 100m, 2);
        return new(b, op, net, Math.Max(0, Total(b) - net), refund,
            op ? await repository.Query<Service>().AsNoTracking().Where(s => s.FacilityId == b.FacilityId && s.IsActive).ToListAsync() : []);
    }

    public Task<List<Booking>> HistoryAsync(int actor, string? status) => repository.Query<Booking>().AsNoTracking().Include(b => b.Court)
        .Where(b => b.CustomerId == actor && (status == null || b.Status == status)).OrderByDescending(b => b.CreatedAt).ToListAsync();

    public async Task<OperationsPage> OperationsAsync(int actor, int? facilityId, DateOnly? day, string? query, string? status, bool calendar)
    {
        await ExpireAsync();
        var facilities = await access.Facilities(actor).AsNoTracking().OrderBy(f => f.FacilityName).ToListAsync();
        var ids = facilities.Select(f => f.FacilityId).ToList();
        if (facilityId.HasValue && !ids.Contains(facilityId.Value))
        {
            throw new BusinessException("Không có quyền tại cơ sở này.");
        }

        var date = day ?? DateOnly.FromDateTime(VietnamTime.Now);
        var start = VietnamTime.Utc(date.ToDateTime(TimeOnly.MinValue));
        var end = start.AddDays(1);
        var q = repository.Query<Booking>().AsNoTracking().Include(b => b.Court).Where(b => ids.Contains(b.FacilityId));
        if (facilityId.HasValue)
        {
            q = q.Where(b => b.FacilityId == facilityId);
        }

        if (calendar)
        {
            q = q.Where(b => b.StartDateTime < end && b.EndDateTime > start);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            q = q.Where(b => b.BookingCode.Contains(query) || b.CustomerPhone.Contains(query));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            q = q.Where(b => b.Status == status);
        }

        return new(facilities, await q.OrderByDescending(b => b.StartDateTime).Take(200).ToListAsync(), facilityId, date, query, status);
    }

    public async Task SubmitDepositAsync(int actor, PaymentInput input)
    {
        AccountService.Validate(input);
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, input.BookingId);
        if (b.CustomerId != actor || b.Status != "PendingDeposit" || b.HoldExpiresAt <= DateTime.UtcNow)
        {
            throw new BusinessException("Đơn không còn nhận báo chuyển cọc.");
        }

        if (input.Method != "BankTransfer" || string.IsNullOrWhiteSpace(input.Reference))
        {
            throw new BusinessException("Nhập mã tham chiếu chuyển khoản.");
        }

        if (b.Payments.Any(p => p.Status == "Pending"))
        {
            throw new BusinessException("Đã có giao dịch chờ xác minh.");
        }

        await RequireUniqueReferenceAsync(input.Reference);
        var payment = NewPayment(b, actor, "Deposit", b.DepositRequired, input.Method, input.Reference, input.ProofUrl);
        b.Payments.Add(payment);
        b.HoldExpiresAt = HoldDeadline(b.StartDateTime, Snapshot(b).VerificationMinutes);
        Change(b, "PendingVerification", actor);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    private static Payment NewPayment(Booking b, int actor, string type, decimal amount, string method, string? reference = null, string? proof = null) => new()
    {
        PaymentCode = "PM" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant(),
        PaymentType = type,
        Amount = amount,
        PaymentMethod = method,
        Status = "Pending",
        TransactionReference = reference,
        ProofImageUrl = proof,
        CreatedBy = actor,
        CreatedAt = DateTime.UtcNow,
        RecipientBankName = b.Facility.BankName,
        RecipientAccountNumber = b.Facility.BankAccountNumber,
        RecipientAccountName = b.Facility.BankAccountName
    };

    public async Task VerifyDepositAsync(int actor, long id, long paymentId, bool accept)
    {
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, id, true);
        var p = b.Payments.SingleOrDefault(p => p.PaymentId == paymentId && p.PaymentType == "Deposit" && p.Status == "Pending")
            ?? throw new BusinessException("Giao dịch đã xử lý hoặc không tồn tại.");
        if (b.Status != "PendingVerification" || b.HoldExpiresAt <= DateTime.UtcNow)
        {
            throw new BusinessException("Đơn đã hết thời gian xác minh.");
        }

        if (accept)
        {
            await RequireUniqueReferenceAsync(p.TransactionReference);
        }

        p.Status = accept ? "Confirmed" : "Rejected";
        if (accept)
        {
            p.ConfirmedBy = actor;
            p.OccurredAt = p.ConfirmedAt = DateTime.UtcNow;
            b.HoldExpiresAt = null;
            Change(b, "Confirmed", actor);
        }
        else
        {
            p.ConfirmedBy = null;
            p.ConfirmedAt = null;
            b.HoldExpiresAt = HoldDeadline(b.StartDateTime, Snapshot(b).HoldMinutes);
            Change(b, "PendingDeposit", actor, "Cọc bị từ chối; khách kiểm tra lại giao dịch.");
        }

        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task OperateAsync(int actor, long id, string action)
    {
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, id, true);
        var p = Snapshot(b);
        var now = DateTime.UtcNow;
        switch (action)
        {
            case "CheckIn":
                if (b.Status != "Confirmed" || now < b.StartDateTime.AddMinutes(-p.EarlyCheckInMinutes) || now >= b.EndDateTime)
                {
                    throw new BusinessException("Chưa đến giờ check-in hoặc đơn không hợp lệ.");
                }

                if (now < b.StartDateTime)
                {
                    await RequireAvailableAsync(b.CourtId, now, b.StartDateTime, id);
                }

                b.ActualCheckIn = now;
                Change(b, "CheckedIn", actor);
                break;
            case "NoShow":
                if (b.Status != "Confirmed" || now < b.StartDateTime.AddMinutes(p.NoShowMinutes))
                {
                    throw new BusinessException("Chưa đủ thời gian chờ khách.");
                }

                Change(b, "NoShow", actor);
                break;
            case "CheckOut":
                if (b.Status != "CheckedIn")
                {
                    throw new BusinessException("Chỉ check-out đơn đang sử dụng.");
                }

                b.ActualCheckOut = now;
                Change(b, "AwaitingPayment", actor);
                if (NetReceived(b) >= Total(b))
                {
                    Change(b, "Completed", actor);
                }

                break;
            default: throw new BusinessException("Thao tác không hợp lệ.");
        }

        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task ExtendAsync(int actor, long id, DateTime newEnd)
    {
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, id, true);
        var p = Snapshot(b);
        var end = VietnamTime.Utc(newEnd);
        var localStart = VietnamTime.Local(b.StartDateTime);
        if (b.Status != "CheckedIn" || end <= b.EndDateTime || newEnd.Date != localStart.Date ||
            (end - b.StartDateTime).TotalMinutes > p.MaxBookingMinutes || newEnd.TimeOfDay.Ticks % (p.SlotMinutes * TimeSpan.TicksPerMinute) != 0 || newEnd.Second != 0 ||
            TimeOnly.FromDateTime(newEnd) > b.Facility.ClosingTime)
        {
            throw new BusinessException("Thời gian gia hạn không phù hợp chính sách hoặc trạng thái đơn.");
        }

        await RequireAvailableAsync(b.CourtId, b.EndDateTime, end, id);
        var lines = PricingEngine.Calculate(b.Court, b.EndDateTime, end, "Extension");
        foreach (var line in lines)
        {
            b.BookingPriceDetails.Add(line);
        }

        b.ExtensionAmount += lines.Sum(x => x.Amount);
        b.EndDateTime = end;
        b.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, "Extend", "Booking", id, b.FacilityId);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task SetServiceAsync(int actor, long id, int serviceId, int quantity, long? lineId)
    {
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, id, true);
        if (b.Status != "CheckedIn" || quantity < 0 || quantity > 10000)
        {
            throw new BusinessException("Chỉ sửa dịch vụ khi khách đang sử dụng; số lượng tối đa 10.000.");
        }

        var line = lineId.HasValue ? b.BookingServices.SingleOrDefault(x => x.BookingServiceId == lineId) : null;
        if (lineId.HasValue && line == null)
        {
            throw new BusinessException("Không tìm thấy dịch vụ trong đơn.");
        }

        if (line != null)
        {
            if (quantity == 0)
            {
                b.BookingServices.Remove(line);
                repository.Remove(line);
            }
            else
            {
                line.Quantity = quantity;
            }
        }
        else
        {
            if (quantity <= 0)
            {
                throw new BusinessException("Số lượng phải lớn hơn 0.");
            }

            var service = await repository.Query<Service>().SingleOrDefaultAsync(x => x.ServiceId == serviceId && x.FacilityId == b.FacilityId && x.IsActive)
                            ?? throw new BusinessException("Dịch vụ không hoạt động tại cơ sở này.");
            b.BookingServices.Add(new SportBooking.Models.BookingService
            {
                ServiceId = service.ServiceId,
                FacilityId = b.FacilityId,
                ServiceName = service.ServiceName,
                ServiceType = service.ServiceType,
                Quantity = quantity,
                UnitPrice = service.UnitPrice,
                AddedBy = actor,
                AddedAt = DateTime.UtcNow
            });
        }
        b.ServiceAmount = b.BookingServices.Sum(x => x.Quantity * x.UnitPrice);
        b.UpdatedAt = DateTime.UtcNow;
        access.Audit(actor, "Service", "Booking", id, b.FacilityId);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task CollectAsync(int actor, PaymentInput input)
    {
        AccountService.Validate(input);
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, input.BookingId, true);
        if (input.Method is not ("Cash" or "BankTransfer"))
        {
            throw new BusinessException("Chọn tiền mặt hoặc chuyển khoản.");
        }

        if (b.Status is not ("PendingDeposit" or "AwaitingPayment"))
        {
            throw new BusinessException("Đơn chưa đến bước thu tiền.");
        }

        if (b.Status == "PendingDeposit" && (b.HoldExpiresAt <= DateTime.UtcNow || input.Amount != b.DepositRequired))
        {
            throw new BusinessException("Thu đúng số cọc trong thời gian giữ lịch.");
        }

        if (input.Amount > Total(b) - NetReceived(b))
        {
            throw new BusinessException("Số tiền vượt quá số còn phải thu.");
        }

        await RequireUniqueReferenceAsync(input.Reference);
        var p = NewPayment(b, actor, b.Status == "PendingDeposit" ? "Deposit" : "FinalPayment", input.Amount, input.Method, input.Reference);
        p.Status = "Confirmed";
        p.ConfirmedBy = actor;
        p.ConfirmedAt = p.OccurredAt = DateTime.UtcNow;
        b.Payments.Add(p);
        if (b.Status == "PendingDeposit")
        {
            b.HoldExpiresAt = null;
            Change(b, "Confirmed", actor);
        }
        else if (NetReceived(b) >= Total(b))
        {
            Change(b, "Completed", actor);
        }

        access.Audit(actor, "Collect", "Booking", b.BookingId, b.FacilityId);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    private async Task RequireUniqueReferenceAsync(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new BusinessException("Nhập mã giao dịch hoặc mã phiếu thu/hoàn duy nhất.");
        }

        if (await repository.Query<Payment>().AnyAsync(p => p.TransactionReference == reference && p.Status == "Confirmed"))
        {
            throw new BusinessException("Mã giao dịch đã được ghi nhận.");
        }
    }

    public async Task CancelAsync(int actor, long id, string reason, bool asOperator)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            throw new BusinessException("Nhập lý do hủy tối đa 500 ký tự.");
        }

        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, id, asOperator);
        if (!asOperator && b.CustomerId != actor)
        {
            throw new BusinessException("Đây không phải đơn của bạn.");
        }

        if (!BeforeArrival.Contains(b.Status) || !asOperator && b.StartDateTime <= DateTime.UtcNow)
        {
            throw new BusinessException("Đơn không còn cho phép hủy trước check-in.");
        }

        var net = Math.Max(0, NetReceived(b));
        var percent = PricingEngine.RefundPercent(Snapshot(b), b.StartDateTime, DateTime.UtcNow, asOperator);
        b.CancellationFee = net - Math.Round(net * percent / 100m, 2);
        b.CancelReason = reason;
        b.CancelledAt = DateTime.UtcNow;
        b.CancelledBy = actor;
        foreach (var p in b.Payments.Where(x => x.Status == "Pending"))
        {
            p.Status = "Rejected";
        }

        Change(b, "Cancelled", actor, reason);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task RescheduleAsync(int actor, long id, BookingInput input, bool asOperator)
    {
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, id, asOperator);
        if (!asOperator && b.CustomerId != actor)
        {
            throw new BusinessException("Đây không phải đơn của bạn.");
        }

        if (b.Status != "Confirmed" || b.StartDateTime <= DateTime.UtcNow)
        {
            throw new BusinessException("Chỉ đổi lịch đơn đã xác nhận trước giờ bắt đầu.");
        }

        var quote = await QuoteInternalAsync(input, id, Snapshot(b));
        if (quote.Court.FacilityId != b.FacilityId)
        {
            throw new BusinessException("Chỉ đổi sân trong cùng cơ sở.");
        }

        foreach (var line in b.BookingPriceDetails.ToList())
        {
            repository.Remove(line);
        }

        await repository.SaveAsync();
        await repository.RelocateAsync(id, input.CourtId, VietnamTime.Utc(input.Start), VietnamTime.Utc(input.End), quote.Total, quote.Deposit);
        b = await LoadAsync(actor, id, asOperator);
        foreach (var line in quote.Lines)
        {
            b.BookingPriceDetails.Add(line);
        }
        // A surplus is refundable against its original receipt; a deficit is collected at checkout.
        Change(b, "Confirmed", actor, "Đổi sân/khung giờ; tính lại tiền sân.");
        await repository.SaveAsync();
        await tx.CommitAsync();
    }

    public async Task RefundAsync(int actor, PaymentInput input)
    {
        AccountService.Validate(input);
        await using var tx = await repository.TransactionAsync();
        var b = await LoadAsync(actor, input.BookingId, true);
        if (input.Method is not ("Cash" or "BankTransfer"))
        {
            throw new BusinessException("Phương thức hoàn không hợp lệ.");
        }

        var original = b.Payments.SingleOrDefault(p => p.PaymentId == input.RelatedPaymentId && p.Status == "Confirmed" && p.PaymentType != "Refund")
                    ?? throw new BusinessException("Chọn giao dịch gốc đã nhận tiền trong cùng đơn.");
        var available = original.Amount - b.Payments.Where(p => p.RelatedPaymentId == original.PaymentId && p.PaymentType == "Refund" && p.Status == "Confirmed").Sum(p => p.Amount);
        var refundable = b.Status switch
        {
            "Cancelled" => NetReceived(b) - b.CancellationFee,
            "Confirmed" or "Completed" => NetReceived(b) - Total(b),
            _ => 0m
        };
        if (input.Amount > available || input.Amount > refundable)
        {
            throw new BusinessException("Số hoàn vượt giới hạn của đơn hoặc giao dịch gốc.");
        }

        await RequireUniqueReferenceAsync(input.Reference);
        var p = NewPayment(b, actor, "Refund", input.Amount, input.Method, input.Reference);
        p.RelatedPaymentId = original.PaymentId;
        p.Status = "Confirmed";
        p.ConfirmedBy = actor;
        p.ConfirmedAt = p.OccurredAt = DateTime.UtcNow;
        b.Payments.Add(p);
        access.Audit(actor, "RefundConfirmed", "Booking", b.BookingId, b.FacilityId);
        await repository.SaveAsync();
        await tx.CommitAsync();
    }
}
