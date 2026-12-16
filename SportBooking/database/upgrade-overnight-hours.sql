SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.CK_Courts_HoursPair', N'C') IS NULL
BEGIN
    IF COL_LENGTH(N'dbo.Courts', N'OpeningTime') IS NULL
        ALTER TABLE dbo.Courts ADD OpeningTime TIME(0) NULL;
    IF COL_LENGTH(N'dbo.Courts', N'ClosingTime') IS NULL
        ALTER TABLE dbo.Courts ADD ClosingTime TIME(0) NULL;

    IF OBJECT_ID(N'dbo.CK_Facilities_Hours', N'C') IS NOT NULL
        ALTER TABLE dbo.Facilities DROP CONSTRAINT CK_Facilities_Hours;

    IF OBJECT_ID(N'dbo.CK_Courts_OperatingHours', N'C') IS NULL
    BEGIN
        ALTER TABLE dbo.CourtPricingRules DROP CONSTRAINT CK_PricingRules_Hours, CK_PricingRules_Type;
        ALTER TABLE dbo.CourtPricingRules WITH CHECK ADD
            CONSTRAINT CK_PricingRules_Hours CHECK (StartTime <> EndTime),
            CONSTRAINT CK_PricingRules_Type CHECK (
                (RuleType = 'Weekly' AND DayOfWeek IS NOT NULL AND DayOfWeek BETWEEN 0 AND 7 AND SpecialDate IS NULL)
                OR (RuleType = 'SpecialDate' AND DayOfWeek IS NULL AND SpecialDate IS NOT NULL
                    AND SpecialDate >= EffectiveFrom AND (EffectiveTo IS NULL OR SpecialDate <= EffectiveTo)));
    END
    ELSE
        ALTER TABLE dbo.Courts DROP CONSTRAINT CK_Courts_OperatingHours;

    ALTER TABLE dbo.Bookings DROP CONSTRAINT CK_Bookings_Time;
    ALTER TABLE dbo.Bookings WITH CHECK ADD CONSTRAINT CK_Bookings_Time CHECK (
        StartDateTime < EndDateTime AND DATEDIFF_BIG(SECOND, StartDateTime, EndDateTime) <= 86400);

    EXEC(N'ALTER TABLE dbo.Courts WITH CHECK ADD CONSTRAINT CK_Courts_HoursPair CHECK (
        (OpeningTime IS NULL AND ClosingTime IS NULL)
        OR (OpeningTime IS NOT NULL AND ClosingTime IS NOT NULL));');
END;

COMMIT TRANSACTION;
