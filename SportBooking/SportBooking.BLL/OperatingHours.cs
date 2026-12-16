using SportBooking.Models;

namespace SportBooking.BLL;

public readonly record struct OperatingHours(TimeOnly Opening, TimeOnly Closing)
{
    public bool OpenAllDay => Opening == Closing;
    public bool Overnight => Closing < Opening;

    public static OperatingHours For(Court court) =>
        new(court.OpeningTime ?? court.Facility.OpeningTime, court.ClosingTime ?? court.Facility.ClosingTime);

    public bool Contains(DateTime start, DateTime end)
    {
        if (end <= start)
        {
            return false;
        }
        if (OpenAllDay)
        {
            return true;
        }

        var from = TimeOnly.FromDateTime(start);
        var to = TimeOnly.FromDateTime(end);
        return (end.Date - start.Date).Days switch
        {
            0 when Overnight => from >= Opening || to <= Closing,
            0 => from >= Opening && to <= Closing,
            1 => Overnight && from >= Opening && to <= Closing,
            _ => false
        };
    }

    // Portions of a calendar day during which the court is open.
    public IEnumerable<(long From, long To)> DailyWindows()
    {
        if (OpenAllDay)
        {
            yield return (0, TimeSpan.TicksPerDay);
            yield break;
        }

        if (Overnight && Closing > TimeOnly.MinValue)
        {
            yield return (0, Closing.Ticks);
        }

        yield return (Opening.Ticks, Overnight ? TimeSpan.TicksPerDay : Closing.Ticks);
    }

    public override string ToString() => OpenAllDay ? "Mở 24/24" :
        $"{Opening:HH:mm}–{Closing:HH:mm}" + (Overnight ? " hôm sau" : "");
}
