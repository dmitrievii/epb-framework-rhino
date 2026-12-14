namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Typed resolver boundary for H 5050-1 section 9.1.2/9.2.2. The uploaded AT2025 corpus and
/// OIB-Richtlinie 6:2025 publish annual 2026-2035 factors but no twelve monthly factor rows.
/// Therefore this resolver is deliberately fail-visible: it wires the monthly calculation path while
/// returning constant annual rows until an externally licensed monthly dataset is supplied.
/// </summary>
public static class H5050MonthlyConversionFactorCatalog
{
    public const string ProfileId =
        "AT2025-H5050-MONTHLY-CONVERSION-FACTORS-EXTERNAL-SOURCE-GAP-v1";
    public const bool SourceInputsClosed = false;
    public const string SourceNote =
        "H 5050-1 Eq.(97)-(111)/(130)-(144) defines monthly-factor aggregation but does not publish the twelve factor rows; OIB-Richtlinie 6:2025 section 7 publishes annual factors only. Constant annual rows are used as an explicit non-accepted fallback, not as a numerical H 5050-2 compatibility fit.";

    // Explicit AP-compatible profile. This is not a replacement for the source-open
    // national resolver, and is never selected by a validation case or a target.
    public const string Ap2025ElectricitySource = "ArchiPHYSIK 26.4DD table 164 primEnFakt_CO2; AUT_EA_2025 / STROM_mon; 12 stored monthly rows; nonstatutory AP authority";
    public static H5050ConversionFactorProfile ResolveAp2025Electricity() => new(
        H5050EnergyCarrier.Electricity, Array.AsReadOnly(new H5050ConversionFactors[] {
            new(1.58,0.69,0.89,118,Ap2025ElectricitySource+"; month 01; offset 0x1fa50680"),
            new(1.54,0.62,0.92,105,Ap2025ElectricitySource+"; month 02; offset 0x1fa50800"),
            new(1.51,0.56,0.95,96,Ap2025ElectricitySource+"; month 03; offset 0x1fa50980"),
            new(1.37,0.33,1.04,58,Ap2025ElectricitySource+"; month 04; offset 0x1fa50b00"),
            new(1.21,0.05,1.16,10,Ap2025ElectricitySource+"; month 05; offset 0x1fa50c80"),
            new(1.20,0.08,1.12,13,Ap2025ElectricitySource+"; month 06; offset 0x1fa50e00"),
            new(1.33,0.26,1.07,47,Ap2025ElectricitySource+"; month 07; offset 0x1fa50f80"),
            new(1.31,0.22,1.09,37,Ap2025ElectricitySource+"; month 08; offset 0x1fa51100"),
            new(1.41,0.39,1.02,69,Ap2025ElectricitySource+"; month 09; offset 0x1fa51280"),
            new(1.51,0.56,0.95,97,Ap2025ElectricitySource+"; month 10; offset 0x1fa51400"),
            new(1.51,0.56,0.95,96,Ap2025ElectricitySource+"; month 11; offset 0x1fa51580"),
            new(1.57,0.64,0.93,109,Ap2025ElectricitySource+"; month 12; offset 0x1fa51700"),
        }), Ap2025ElectricitySource);
    public static bool IsAp2025Electricity(H5050ConversionFactorProfile? profile)
    {
        var expected=ResolveAp2025Electricity();
        return profile is not null && profile.Carrier==expected.Carrier && profile.Source==expected.Source &&
            profile.MonthlyFactors is not null && profile.MonthlyFactors.SequenceEqual(expected.MonthlyFactors);
    }

    /// <summary>Validate and freeze independently declared monthly rows. This is input
    /// admission, not confirmation that the source has national statutory authority.
    /// Missing carriers never fall back to annual factors. District cooling remains
    /// governed by H5050DistrictCoolingConversionGate.</summary>
    public static Func<H5050EnergyCarrier, H5050ConversionFactorProfile> CreateExternalResolver(
        IReadOnlyList<H5050ConversionFactorProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        if (profiles.Count == 0) throw new ArgumentException("No external monthly factor profiles.", nameof(profiles));
        var frozen = new Dictionary<H5050EnergyCarrier,H5050ConversionFactorProfile>();
        static bool Sourced(string? s) => !string.IsNullOrWhiteSpace(s) &&
            !s.Contains(ProfileId,StringComparison.Ordinal) &&
            !string.Equals(s.Trim(),H5050ConversionFactorCatalog.Source,StringComparison.Ordinal);
        foreach (var profile in profiles)
        {
            if (profile is null || !Enum.IsDefined(profile.Carrier) ||
                profile.Carrier == H5050EnergyCarrier.DistrictCoolingUnrated ||
                !Sourced(profile.Source) || profile.MonthlyFactors is null || profile.MonthlyFactors.Count != 12)
                throw new ArgumentException("Invalid external monthly conversion-factor profile.", nameof(profiles));
            var rows = profile.MonthlyFactors.ToArray();
            foreach (var f in rows)
                if (f is null || !Sourced(f.Source) ||
                    !new[]{f.PrimaryTotal,f.PrimaryNonRenewable,f.PrimaryRenewable,f.CarbonDioxideEquivalentGramsPerKilowattHour}.All(x=>double.IsFinite(x)&&x>=0) ||
                    !double.IsFinite(f.PrimaryNonRenewable+f.PrimaryRenewable) ||
                    Math.Abs(f.PrimaryTotal-f.PrimaryNonRenewable-f.PrimaryRenewable)>1e-8+1e-10*Math.Max(f.PrimaryTotal,f.PrimaryNonRenewable+f.PrimaryRenewable))
                    throw new ArgumentException("Invalid or unsourced external monthly conversion-factor row.", nameof(profiles));
            if (!frozen.TryAdd(profile.Carrier,profile with {MonthlyFactors=Array.AsReadOnly(rows)}))
                throw new ArgumentException("Duplicate external monthly conversion-factor carrier.", nameof(profiles));
        }
        return carrier => frozen.TryGetValue(carrier,out var profile) ? profile :
            throw new InvalidOperationException("H5050-MONTHLY-FACTOR-HOLD: missing independently sourced monthly factor for "+carrier);
    }

    public static H5050ConversionFactorProfile Resolve(H5050EnergyCarrier carrier)
    {
        var annual = H5050ConversionFactorCatalog.Resolve(carrier);
        return new H5050ConversionFactorProfile(
            carrier,
            Enumerable.Repeat(annual, 12).ToArray(),
            $"{ProfileId}; {SourceNote}");
    }
}
