namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Source status for the combined space-heating/DHW heat-exchanger rating Pkom,WT.</summary>
public enum H5056CombinedHeatExchangerPowerSourceStatus
{
    NotApplicable,
    SourceExactCombinedExchangerUsesDhwPower,
}

public static class H5056CombinedHeatExchangerPowerProfiles
{
    public const string CombinedExchangerUsesDhwPower =
        "AT2025-H5056-COMBINED-TERTIARY-PKOMWT-EQUALS-PTWWT-v1";
}

/// <summary>
/// Per-system power contract. H 5056-1 section 8.5.7 states that for combined
/// operation with a heat exchanger only the DHW design load is to be used
/// (Pkom = PTW,WT). PTW,WT is resolved by Eq. (43) for the storage row.
/// </summary>
public sealed record H5056CombinedHeatExchangerPowerResolution(
    double HeatingTransferPowerPerSystemKilowatts,
    double DhwTransferPowerPerSystemKilowatts,
    double CombinedTransferPowerPerSystemKilowatts,
    H5056CombinedHeatExchangerPowerSourceStatus SourceStatus,
    string InterpretationProfileId,
    string Source)
{
    public double IdentityDeltaKilowatts =>
        CombinedTransferPowerPerSystemKilowatts - DhwTransferPowerPerSystemKilowatts;
}

public static class H5056CombinedHeatExchangerPowerResolver
{
    public static H5056CombinedHeatExchangerPowerResolution ResolveSourceExactDhwPower(
        int systemUnitCount,
        double referenceFloorAreaSquareMetres,
        double dailyDhwWhPerSquareMetre)
    {
        if (systemUnitCount <= 0) throw new ArgumentOutOfRangeException(nameof(systemUnitCount));
        if (!double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaSquareMetres));

        var bfPerSystem = referenceFloorAreaSquareMetres / systemUnitCount;
        var dhwPerSystem = H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(
            bfPerSystem, dailyDhwWhPerSquareMetre);
        if (!double.IsFinite(dhwPerSystem) || dhwPerSystem <= 0.0)
            throw new InvalidOperationException(
                $"EAW-H5056-PKOMWT-001: non-positive source-exact PTW,WT={dhwPerSystem}.");

        return new H5056CombinedHeatExchangerPowerResolution(
            0.0,
            dhwPerSystem,
            dhwPerSystem,
            H5056CombinedHeatExchangerPowerSourceStatus.SourceExactCombinedExchangerUsesDhwPower,
            H5056CombinedHeatExchangerPowerProfiles.CombinedExchangerUsesDhwPower,
            "H 5056-1:2025 section 8.5.7: for combined operation by heat exchanger only the DHW design load is used (Pkom = PTW,WT); PTW,WT by Eq.(43). H 5056-2:2025 section 5.2.17 Eq.(3)." );
    }
}
