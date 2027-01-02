using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056SolarDhwCircuit(string CylinderId, string RegisterId, SurfaceOrientation Plane,
    double Aperture, double Litres, int Coverage, double Inside, double Outside, double LinearLoss, double PumpWatts, bool ColdShutdownOnFullDisplacement)
{
    public static string CylinderFor(string zone) => zone + ":solar-dhw-cylinder";

    public H5056RenewableAllocationDiagnostic.SolarYear Resolve(ClimateResult climate, Func<int,double> inlet)
    {
        var horizontal = climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre;
        if (!(horizontal.AnnualSum > 0)) throw new InvalidOperationException("Solar pump calendar requires annual irradiation.");
        var plane = climate.GetSurface(Plane.SurfaceId).MonthlyIrradiationKWhPerSquareMetre;
        // H 5056-1 Tables 46, 50, 51, 60. DHW only has no heating-period allocation.
        return H5056RenewableAllocationDiagnostic.Solar(new(Plane.SurfaceId.Value,CylinderId,RegisterId,
            H5056RenewableAllocationDiagnostic.Collector.Selective,Aperture,Litres,
            H5056RenewableAllocationDiagnostic.SolarService.DhwOnly,
            H5056RenewableAllocationDiagnostic.SolarBuilding.SmallOrDecentralizedRow,
            H5056RenewableAllocationDiagnostic.SolarTank.Mixed,null,null,Coverage),
            Enumerable.Range(0,12).Select(i => new H5056RenewableAllocationDiagnostic.SolarMonth(
                i+1,false,plane[i],1,H5056RenewableAllocationDiagnostic.IrradiationBasis.UnshadedPlane,
                0,inlet(i),LinearLoss*(30*Inside+37*Outside)*horizontal[i]/horizontal.AnnualSum)).ToArray());
    }
}

/// <summary>
/// Source-transcribed constants and deterministic calculation helpers for the H 5056-2:2025
/// special renewable/fuel-cell validation equipment. No H 5056-2 output target is consumed here.
/// </summary>
public static class H5056RenewableSpecialRoutes
{
    public static readonly ElementId South45SurfaceId = new("H5056_SPECIAL_SOUTH_45_TILT45");
    public static readonly SurfaceOrientation South45Surface = new(South45SurfaceId, 180.0, 45.0);

    // H 5056-1 Tables 49/54, terrain/horizon angle 10 degrees.
    public static IReadOnlyList<double> MonthlyHorizonFactors { get; } =
        new[] { 0.92, 0.99, 1.00, 1.00, 1.00, 1.00, 1.00, 1.00, 1.00, 0.99, 0.96, 0.89 };

    // H 5056-1 Table 51, prescribed monthly x values for the simplified collector route.
    public static IReadOnlyList<double> MonthlySolarOperatingPointX { get; } =
        new[] { 0.140, 0.130, 0.115, 0.105, 0.100, 0.095, 0.090, 0.090, 0.095, 0.110, 0.125, 0.140 };

    public const string SolarInterpretationProfileId =
        "AT2025-H5056-SOLAR-COMB34-PHASE5.5-EQ25-EQ160-177-EQ257-v2";
    public const string PvInterpretationProfileId =
        "AT2025-H5056-PV-PHASE5.7-EQ197-222-THREE-PART-XMAX-v2";
    public const string BatterySourceGapProfileId =
        "AT2025-H5056-PV-BATTERY-BINARY-PRESENCE-SOURCE-GAP-v1";
    public const string FuelCellInterpretationProfileId =
        "AT2025-H5056-FUELCELL-TABLE68-BIVALENT-CARRIER-SPLIT-v1";

    public static bool RequiresSouth45Surface(H5056HeatingDhwPreset preset) => preset is
        H5056HeatingDhwPreset.EfhSolarThermalWoodChip or
        H5056HeatingDhwPreset.EfhPvDirectElectric or
        H5056HeatingDhwPreset.EfhPvDirectElectricBattery or
        H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or
        H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion;

    public static IReadOnlyList<SurfaceOrientation> EnsureSouth45Surface(
        IEnumerable<SurfaceOrientation> existing,
        IEnumerable<H5056HeatingDhwDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(definitions);
        var result = existing.ToList();
        foreach (var d in definitions)
            if (d.SolarDhwCircuit is { } circuit && result.All(x => x.SurfaceId != circuit.Plane.SurfaceId))
                result.Add(circuit.Plane);
        if (definitions.Any(x => RequiresSouth45Surface(x.Preset)) &&
            result.All(x => x.SurfaceId != South45SurfaceId))
            result.Add(South45Surface);
        return result;
    }

    public static double South45Irradiation(ClimateResult climate, int month)
    {
        ArgumentNullException.ThrowIfNull(climate);
        if (month is < 0 or > 11) throw new ArgumentOutOfRangeException(nameof(month));
        return climate.GetSurface(South45SurfaceId).MonthlyIrradiationKWhPerSquareMetre[month];
    }

    /// <summary>H 5056-1 Eq. (176)/(177), Tables 49-51, vacuum collector.</summary>
    public static double SolarGrossYield(ClimateResult climate, int month, double apertureAreaSquareMetres)
    {
        if (!double.IsFinite(apertureAreaSquareMetres) || apertureAreaSquareMetres < 0.0)
            throw new ArgumentOutOfRangeException(nameof(apertureAreaSquareMetres));
        return global::IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorGrossKWh(
            apertureAreaSquareMetres, South45Irradiation(climate, month), MonthlyHorizonFactors[month],
            0.77, 1.9, MonthlySolarOperatingPointX[month]);
    }

    private static double HorizontalGlobalRuntimeHours(ClimateResult climate, int month)
    {
        ArgumentNullException.ThrowIfNull(climate);
        if (month is < 0 or > 11) throw new ArgumentOutOfRangeException(nameof(month));
        var annual = climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.AnnualSum;
        if (annual <= 0.0) return 0.0;
        return 1500.0 * climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[month] / annual;
    }

    /// <summary>
    /// H 5056-1 Eq. (173)-(175), Tables 47/48.  The printed irradiation ratio is I_S/I_S,ges,
    /// i.e. monthly horizontal global irradiation.  The S45 collector plane belongs to Eq. (176)/(177)
    /// gross-yield calculation and is deliberately not reused here.
    /// </summary>
    public static double SolarPipeLoss(
        ClimateResult climate,
        int month,
        double referenceFloorAreaSquareMetres,
        double pipeHeatEmissionWattsPerMetreKelvin = H5056SolarThermalSourceSemantics.ReconciledCollectorPipeHeatEmissionWattsPerMetreKelvin)
    {
        if (!double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaSquareMetres));
        if (!double.IsFinite(pipeHeatEmissionWattsPerMetreKelvin) || pipeHeatEmissionWattsPerMetreKelvin < 0.0)
            throw new ArgumentOutOfRangeException(nameof(pipeHeatEmissionWattsPerMetreKelvin));
        var monthlyRuntime = HorizontalGlobalRuntimeHours(climate, month);
        var heatedLength = 10.0 + 0.05 * referenceFloorAreaSquareMetres;
        var unheatedLength = 2.0 + 0.018 * referenceFloorAreaSquareMetres;
        var equivalentPower = 30.0 * heatedLength * pipeHeatEmissionWattsPerMetreKelvin
            + 37.0 * unheatedLength * pipeHeatEmissionWattsPerMetreKelvin;
        return equivalentPower * monthlyRuntime / 1000.0;
    }

    /// <summary>
    /// H 5056-1 Eq. (25): recoverable collector-pipe loss inside the heated envelope.
    /// It is materialized only for heating-period months by the full-system balance.
    /// </summary>
    public static double SolarRecoverableHeatedPipeLoss(
        ClimateResult climate,
        int month,
        double referenceFloorAreaSquareMetres,
        double pipeHeatEmissionWattsPerMetreKelvin = H5056SolarThermalSourceSemantics.ReconciledCollectorPipeHeatEmissionWattsPerMetreKelvin)
    {
        if (!double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaSquareMetres));
        if (!double.IsFinite(pipeHeatEmissionWattsPerMetreKelvin) || pipeHeatEmissionWattsPerMetreKelvin < 0.0)
            throw new ArgumentOutOfRangeException(nameof(pipeHeatEmissionWattsPerMetreKelvin));
        var monthlyRuntime = HorizontalGlobalRuntimeHours(climate, month);
        var heatedLength = 10.0 + 0.05 * referenceFloorAreaSquareMetres;
        var heatedEquivalentPower = 30.0 * heatedLength * pipeHeatEmissionWattsPerMetreKelvin;
        return heatedEquivalentPower * monthlyRuntime / 1000.0;
    }

    // Previously validated REF5W collector-loop convention. Recoverable
    // pipe heat and the net yield share the same operating hours and geometry.
    // The collector-plane timebase and outdoor pipe temperature remain
    // conditional source choices, separate from the printed horizontal route.
    public readonly record struct CollectorLoopMonth(double RuntimeHours,double GrossKwh,double PipeLossKwh,double ConditionedPipeLossKwh)
    {
        public double AvailableKwh=>Math.Max(0,.95*GrossKwh-PipeLossKwh);
    }
    public static CollectorLoopMonth ComparisonCollectorLoop(ClimateResult climate,int month,
        double referenceArea,double grossKwh)
    {
        var annual=Enumerable.Range(0,12).Sum(i=>South45Irradiation(climate,i));
        var irradiation=South45Irradiation(climate,month);
        if(!double.IsFinite(referenceArea)||referenceArea<=0||!double.IsFinite(grossKwh)||grossKwh<0||
           !double.IsFinite(annual)||annual<=0||!double.IsFinite(irradiation)||irradiation<0)
            throw new InvalidOperationException("Incomplete solar collector loop operating inputs.");
        var hours=1500*irradiation/annual;
        var conditioned=30*(10+.05*referenceArea)*.24*hours/1000;
        var outside=(50-(20+climate.MonthlyOutdoorTemperatureCelsius[month])/2)*(2+.018*referenceArea)*.24*hours/1000;
        if(!double.IsFinite(outside)||outside<0)throw new InvalidOperationException("Invalid collector pipe temperature boundary.");
        return new(hours,grossKwh,conditioned+outside,conditioned);
    }

    public sealed record CollectorAuxiliaryMonth(int Month,double TotalKwh,double HeatingKwh,double WaterKwh)
    {
        public double ResidualKwh=>TotalKwh-HeatingKwh-WaterKwh;
    }
    public sealed record CollectorServiceMonth(int Month,double RuntimeHours,double GrossKwh,double PipeLossKwh,
        double RecoverablePipeKwh,double AvailableKwh,double HeatingNeedKwh,double WaterNeedKwh,
        double HeatingKwh,double WaterKwh,double UnusedKwh)
    {
        public double ResidualKwh=>AvailableKwh-HeatingKwh-WaterKwh-UnusedKwh;
    }

    /// <summary>H 5056-1 Eq. (160), fixed solar-control efficiency eta_R=0.95.</summary>
    public static double SolarNetYield(ClimateResult climate, int month, double area, double referenceFloorAreaSquareMetres) =>
        global::IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorNetToStorageKWh(
            SolarGrossYield(climate, month, area), 0.95,
            SolarPipeLoss(climate, month, referenceFloorAreaSquareMetres));

    /// <summary>H 5056-1 Eq. (200), Table 53 unventilated modules and Table 54 horizon factors.</summary>
    public static double PvGrossYield(ClimateResult climate, int month, double peakPowerKilowatts)
    {
        if (!double.IsFinite(peakPowerKilowatts) || peakPowerKilowatts < 0.0)
            throw new ArgumentOutOfRangeException(nameof(peakPowerKilowatts));
        return global::IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(
            South45Irradiation(climate, month) * MonthlyHorizonFactors[month], peakPowerKilowatts, 0.76, 1.0);
    }

    /// <summary>H 5056-1 Table 68 and Eq. (328),(330),(332), fuel cell at 1.20 kW thermal nominal power.</summary>
    public static (double OverallEfficiency, double ElectricalEfficiency, double ThermalEfficiency)
        FuelCellTable68Efficiencies(double nominalThermalPowerKilowatts = 1.20)
    {
        if (!double.IsFinite(nominalThermalPowerKilowatts) || nominalThermalPowerKilowatts <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(nominalThermalPowerKilowatts));
        var overall = (80.0 + 1.5 * Math.Log10(nominalThermalPowerKilowatts)) / 100.0;
        var electrical = overall * 36.4 / 100.0;
        return (overall, electrical, overall - electrical);
    }
}
