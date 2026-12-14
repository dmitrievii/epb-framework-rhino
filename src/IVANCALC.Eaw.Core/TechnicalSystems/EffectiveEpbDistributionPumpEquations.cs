using System;
using System.Collections.Generic;

namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>
/// Stage 7.2R3: single dimensional operators shared by national distribution
/// and pump procedures; national parameter selection remains at the native
/// caller. Never book a second electrical or thermal flow here.
///
/// EN 15316-3:2017 section 6.4.3 Eq.(7) and 6.4.5 Eq.(20)-(23);
/// ÖNORM H 5058-1:2025 Eq.(34)-(39),(55)-(60);
/// ÖNORM H 5056-1:2025 Eq.(29),(34),(67)-(68),(226)-(229),(243),(245),(256).
/// The source documents DO NOT establish universal equality of their national
/// coefficients, controls or method selection; this kernel only merges identical
/// physical and dimensionally auditable operations.
/// </summary>
public static class EffectiveEpbDistributionPumpEquations
{
    public sealed record OperationTrace(string Id, string GeneralClause, string NationalClause,
        string Owner, string EffectiveResolution, bool FullNationalEquivalenceProven);

    public static IReadOnlyList<OperationTrace> Trace { get; } = Array.AsReadOnly(new[] {
        new OperationTrace("PIPE_UA_ZONE", "EN 15316-3:2017 §6.4.3 (7)",
            "H 5056-1:2025 (29),(34),(67)-(68)","DISTRIBUTION_PIPE",
            "Shared physical UA and elapsed-time operator; national temperatures, corrections and catalog remain national",false),
        new OperationTrace("PUMP_HYDRAULIC_POWER", "EN 15316-3:2017 (20)",
            "H 5058-1:2025 (38)-(39)", "DISTRIBUTION_PUMP",
            "Identical pressure*flow power after explicit Pa/m3s versus kPa/m3h conversion",true),
        new OperationTrace("PUMP_HYDRAULIC_ENERGY", "EN 15316-3:2017 (22)",
            "H 5058-1:2025 (36)-(37)","DISTRIBUTION_PUMP",
            "Shared hydraulic power*time*load*correction; national hydraulic correction separately authored",false),
        new OperationTrace("PUMP_ELECTRICAL_ENERGY", "EN 15316-3:2017 (23)",
            "H 5058-1:2025 (34)-(35); H 5056-1:2025 (243)","DISTRIBUTION_PUMP",
            "One electric receipt from hydraulic demand and validated expenditure factor, or rated power and time",false),
        new OperationTrace("PUMP_EFFORT_AND_REFERENCE", "EN 15316-3:2017 (24)-(28)",
            "H 5058-1:2025 (55)-(60)","DISTRIBUTION_PUMP",
            "National control/EEI/default clauses remain national; only shared scalar operations are executable here",false),
        new OperationTrace("NATIONAL_AUX_CATALOG_POWER", "EN 15316-3:2017 §6.4.5 product-data fallback",
            "H 5056-1:2025 (226)-(227),(229),(245)","DISTRIBUTION_PUMP",
            "National area coefficients apply once to physical rated power * operating time",false),
    });

    private static void NonNegative(double x, string n) {
        if (!double.IsFinite(x) || x < 0) throw new ArgumentOutOfRangeException(n);
    }
    private static void Positive(double x, string n) {
        if (!double.IsFinite(x) || x <= 0) throw new ArgumentOutOfRangeException(n);
    }
    private static double Finite(double x) => double.IsFinite(x) ? x :
        throw new InvalidOperationException("EN15316-STAGE72R3-NONFINITE_RESULT");

    /// <summary>Physical heat-flow magnitude: UA[W/K] * ΔT[K] = W.</summary>
    public static double PipeZoneHeatFlowW(double temperatureDifferenceKelvin, params double[] equivalentConductancesWattsPerKelvin)
    {
        NonNegative(temperatureDifferenceKelvin,nameof(temperatureDifferenceKelvin));
        ArgumentNullException.ThrowIfNull(equivalentConductancesWattsPerKelvin);
        double ua=0;
        foreach(var c in equivalentConductancesWattsPerKelvin) {
            NonNegative(c,nameof(equivalentConductancesWattsPerKelvin)); ua=Finite(ua+c);
        }
        return Finite(ua*temperatureDifferenceKelvin);
    }

    /// <summary>EN 15316-3 Eq.(7), signed (heat enters/escapes fluid) depending on ΔT.
    /// Ψ[W/(mK)]*(L+Lequiv)[m]*ΔT[K]*hours/1000 = kWh.</summary>
    public static double PipeSegmentSignedEnergyKwh(double psiWattsPerMetreKelvin,
        double lengthMetres, double equivalentLengthMetres, double fluidMinusAmbientKelvin, double hours)
    {
        NonNegative(psiWattsPerMetreKelvin,nameof(psiWattsPerMetreKelvin));
        NonNegative(lengthMetres,nameof(lengthMetres));
        NonNegative(equivalentLengthMetres,nameof(equivalentLengthMetres));
        if(!double.IsFinite(fluidMinusAmbientKelvin))throw new ArgumentOutOfRangeException(nameof(fluidMinusAmbientKelvin));
        NonNegative(hours,nameof(hours));
        return Finite(psiWattsPerMetreKelvin*Finite(lengthMetres+equivalentLengthMetres)*fluidMinusAmbientKelvin*hours/1000.0);
    }

    /// <summary>Physical electrical work at specified rated power; energy is booked externally.</summary>
    public static double PumpRatedEnergyKwh(double powerKw,double hours) {
        NonNegative(powerKw,nameof(powerKw));NonNegative(hours,nameof(hours));return Finite(powerKw*hours);
    }
    public static double PumpRatedEnergyFromNationalAreaCatalogKwh(double floorAreaM2,
        double interceptWatts, double slopeWattsPerM2,double nationalMultiplier,double hours) {
        NonNegative(floorAreaM2,nameof(floorAreaM2));
        NonNegative(interceptWatts,nameof(interceptWatts));
        NonNegative(slopeWattsPerM2,nameof(slopeWattsPerM2));
        NonNegative(nationalMultiplier,nameof(nationalMultiplier));
        NonNegative(hours,nameof(hours));
        return PumpRatedEnergyKwh(Finite(nationalMultiplier*Finite(interceptWatts+slopeWattsPerM2*floorAreaM2))/1000.0,hours);
    }

    /// <summary>Pa*m3/s = W; divide by 1000 for kW. H 5058 Eq.(38)/(39).</summary>
    public static double HydraulicPowerKwFromPaM3s(double pressurePa,double flowM3s) {
        NonNegative(pressurePa,nameof(pressurePa));NonNegative(flowM3s,nameof(flowM3s));
        return Finite(pressurePa*flowM3s/1000.0);
    }
    /// <summary>EN 15316-3 Eq.(20), kPa*m3/h/3600 -> kW;
    /// exactly equivalent to Pa*m3/s/1000.</summary>
    public static double HydraulicPowerKwFromKpaM3h(double pressureKpa,double flowM3h) {
        NonNegative(pressureKpa,nameof(pressureKpa));NonNegative(flowM3h,nameof(flowM3h));
        return HydraulicPowerKwFromPaM3s(Finite(pressureKpa*1000.0),flowM3h/3600.0);
    }
    /// <summary>ÖNORM H 5058 Eq.(43)/(44) dimensionally interpreted with
    /// design capacity [kJ/s] / (cp [kJ/(kg K)] * rho [kg/m3] * ΔT[K]) = m3/s.
    /// This does not silently substitute EN 15316-3 national fluid properties.</summary>
    public static double DesignVolumeFlowM3s(double coolingCapacityKw,
        double temperatureSpreadK, double specificHeatKjPerKgK,double densityKgPerM3) {
        NonNegative(coolingCapacityKw,nameof(coolingCapacityKw));
        Positive(temperatureSpreadK,nameof(temperatureSpreadK));
        Positive(specificHeatKjPerKgK,nameof(specificHeatKjPerKgK));
        Positive(densityKgPerM3,nameof(densityKgPerM3));
        return Finite(coolingCapacityKw/Finite(Finite(temperatureSpreadK*specificHeatKjPerKgK)*densityKgPerM3));
    }
    /// <summary>EN 15316-3 Eq.(22); H 5058 Eq.(36)/(37).</summary>
    public static double HydraulicEnergyKwh(double hydraulicPowerKw,double hours,
        double partLoad,double correction) {
        NonNegative(hydraulicPowerKw,nameof(hydraulicPowerKw));
        NonNegative(hours,nameof(hours));NonNegative(partLoad,nameof(partLoad));
        Positive(correction,nameof(correction));
        return Finite(Finite(Finite(hydraulicPowerKw*hours)*partLoad)*correction);
    }
    /// <summary>EN 15316-3 Eq.(23); H 5058 Eq.(34)/(35).</summary>
    public static double PumpElectricityKwh(double hydraulicEnergyKwh,double expenditureFactor) {
        NonNegative(hydraulicEnergyKwh,nameof(hydraulicEnergyKwh));
        NonNegative(expenditureFactor,nameof(expenditureFactor));
        return Finite(hydraulicEnergyKwh*expenditureFactor);
    }
    /// <summary>H 5058 Eq.(55)/(56), national coefficient resolver, NOT a
    /// substitution for the EN Eq.(24) EEI method.</summary>
    public static double AustrianPumpEffortFactor(double pumpEfficiencyFactor,
        double cp1,double cp2,double partLoad) {
        Positive(pumpEfficiencyFactor,nameof(pumpEfficiencyFactor));
        NonNegative(cp1,nameof(cp1));NonNegative(cp2,nameof(cp2));Positive(partLoad,nameof(partLoad));
        return Finite(pumpEfficiencyFactor*Finite(cp1+cp2/partLoad));
    }
    public static double PumpKnownEfficiencyFactor(double electricalKw,double hydraulicKw) {
        NonNegative(electricalKw,nameof(electricalKw));Positive(hydraulicKw,nameof(hydraulicKw));
        return Finite(electricalKw/hydraulicKw);
    }
    /// <summary>ÖNORM H 5058 Eq.(59)/(60); national fallback, not EN Eq.(27) without national qualification.</summary>
    public static double AustrianDefaultPumpEfficiencyFactor(double hydraulicKw,double adaptation,double building) {
        Positive(hydraulicKw,nameof(hydraulicKw));Positive(adaptation,nameof(adaptation));Positive(building,nameof(building));
        return Finite(Finite(1.25+Math.Sqrt(0.2/hydraulicKw))*adaptation*building);
    }
    /// <summary>EN 15316-3 Eq.(32)-(35). Explicitly signed heat-flux
    /// in conditioned zone; no extra heat or electricity is booked here.</summary>
    public static (double ZoneHeatKwh, double FluidHeatKwh) RecoverablePumpHeatKwh(
        double electricKwh,double zoneRecoverableFraction,bool cooling) {
        NonNegative(electricKwh,nameof(electricKwh));
        if (!double.IsFinite(zoneRecoverableFraction)||zoneRecoverableFraction<0||zoneRecoverableFraction>1)
            throw new ArgumentOutOfRangeException(nameof(zoneRecoverableFraction));
        var zone = Finite(electricKwh*zoneRecoverableFraction*(cooling?-1.0:1.0));
        var fluid = Finite(electricKwh*(1.0-zoneRecoverableFraction)*(cooling?-1.0:1.0));
        return (zone,fluid);
    }
}
