namespace SportBooking.BLL.Owner;

public sealed record FacilityDetails(
    int FacilityId,
    string FacilityCode,
    string FacilityName,
    string Status,
    string? SuspensionReason,
    string? CoverImageUrl,
    bool HasSellableCourt,
    FacilityProfileInput Profile);

public sealed record FacilityListItem(
    int FacilityId,
    string FacilityCode,
    string FacilityName,
    string Address,
    string Ward,
    string Province,
    string Status);
