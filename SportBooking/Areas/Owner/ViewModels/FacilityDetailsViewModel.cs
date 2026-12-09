namespace SportBooking.Areas.Owner.ViewModels;

public sealed record FacilityDetailsViewModel(
    int FacilityId,
    string FacilityCode,
    string FacilityName,
    string Status,
    string? SuspensionReason,
    string? CoverImageUrl,
    bool HasSellableCourt,
    FacilityProfileViewModel Profile);

public sealed record FacilityListItemViewModel(
    int FacilityId,
    string FacilityCode,
    string FacilityName,
    string Address,
    string Ward,
    string Province,
    string Status);
