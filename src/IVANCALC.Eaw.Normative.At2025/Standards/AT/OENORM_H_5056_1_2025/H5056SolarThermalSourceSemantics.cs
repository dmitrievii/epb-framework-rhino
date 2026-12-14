namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Phase 5.5 source-semantics boundary for the H 5056-2 Table-49 solar-thermal example.
/// Part-2 target residuals never select an irradiation plane, storage connection, cap allocation,
/// or auxiliary-energy equation in this policy.
/// </summary>
public static class H5056SolarThermalSourceSemantics
{
    public const string CollectorPipeHeatEmissionReconciliationProfileId =
        "AT2025-H5056-SOLAR-PIPE-QRO-020-SOURCE-GAP-RECONCILIATION-v1";
    public const string HeatingPeriodCapProportionalReconciliationProfileId =
        "AT2025-H5056-SOLAR-20PCT-HEATING-PERIOD-PROPORTIONAL-RECONCILIATION-v1";
    public const string HeatingStorageSolarRegisterReconciliationProfileId =
        "AT2025-H5056-SOLAR-HEATING-STORAGE-BASE-CONNECTIONS-NO-UNPRINTED-REGISTER-v1";
    public const string Part2ClimateRowSemanticMappingProfileId =
        "AT2025-H5056-PART2-TABLE50-RK-SK-SEMANTIC-MAPPING-v1";

    // H 5056-2 Table 49 does not print a separate collector-pipe insulation row.  The existing
    // 0.20 W/(m K) value is retained only as an explicit, source-open reconciliation.
    public const double ReconciledCollectorPipeHeatEmissionWattsPerMetreKelvin = 0.20;

    public static bool Applies(H5056HeatingDhwPreset preset) =>
        preset == H5056HeatingDhwPreset.EfhSolarThermalWoodChip;

    public static bool ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset preset) => true;

    public static bool SourceSemanticsClosedForPreset(H5056HeatingDhwPreset preset) => !Applies(preset);

    public static IReadOnlyList<string> OpenFindingIdsForPreset(H5056HeatingDhwPreset preset) =>
        Applies(preset)
            ? new[] { "AUD-H5056-022", "AUD-H5056-023", "AT25-REQ-13", "NAQ-H5056-015" }
            : Array.Empty<string>();

    /// <summary>
    /// H 5056-1 section 10.1 defines only the aggregate 20% heating-period maximum; it does not
    /// prescribe a monthly curtailment distribution.  Proportional scaling is therefore explicit
    /// reconciliation and never a source-exact rule.
    /// </summary>
    public static double ProportionalHeatingPeriodCapScale(double heatingPeriodNeedKilowattHours, double heatingPeriodSolarNetKilowattHours)
    {
        if (!double.IsFinite(heatingPeriodNeedKilowattHours) || heatingPeriodNeedKilowattHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(heatingPeriodNeedKilowattHours));
        if (!double.IsFinite(heatingPeriodSolarNetKilowattHours) || heatingPeriodSolarNetKilowattHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(heatingPeriodSolarNetKilowattHours));
        if (heatingPeriodSolarNetKilowattHours <= 0.0) return 1.0;
        var cap = 0.20 * heatingPeriodNeedKilowattHours;
        return heatingPeriodSolarNetKilowattHours > cap ? cap / heatingPeriodSolarNetKilowattHours : 1.0;
    }
}
