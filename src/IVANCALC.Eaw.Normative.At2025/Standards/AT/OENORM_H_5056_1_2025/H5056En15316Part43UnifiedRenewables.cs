using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Stage 6C.3: Austrian national selection, product-data provenance and
/// *one* renewable source per physical device/time step. National H 5056-1:2025
/// section 10.1 explicitly allows EN 15316-4-3 detailed or time-step procedures,
/// as well as an admissibility-restricted simplified monthly procedure.
/// This adapter never turns absent collector, hydraulic or storage data into zeros.
/// </summary>
public static class H5056En15316Part43UnifiedRenewables
{
    public enum CollectorKind { Simple, HighSelective, VacuumTube }
    public enum PvMounting { IntegratedUnventilated, RoofMountedModeratelyVentilated, StronglyVentilatedOrFreeStanding }
    public enum RenewableMethod { H5056SimplifiedMonthly, En15316Part43Method1, En15316Part43Method2, En15316Part43Method3, En15316Part43Pv4, En15316Part43Pv5, En15316Part43Pv6 }
    public enum EnergyBoundary { CollectorToStorageInlet, UsefulSolarHeatAfterStorage, PvGrossBeforeNationalUseExport }

    public sealed record CollectorNationalData(double Eta0, double A1Wm2K, string Evidence);
    public sealed record PvNationalData(double PerformanceFactor, string Evidence);
    public sealed record RenewableMonth(
        string DeviceId, int MonthIndex, RenewableMethod Method, EnergyBoundary Boundary,
        double EnergyKWh, double ElectricAuxiliaryKWh, double SourceOwnedStorageLossKWh,
        bool SourceIncludesStorageLoss, string Evidence, string PostingBoundary,
        string Service = "UNALLOCATED");

    public static CollectorNationalData CollectorTable50(CollectorKind type) => type switch
    {
        CollectorKind.Simple => new(.80, 4.1, "STANDARD:AT-H5056-1:2025/TABLE50/SIMPLE"),
        CollectorKind.HighSelective => new(.80, 3.5, "STANDARD:AT-H5056-1:2025/TABLE50/HIGH-SELECTIVE"),
        CollectorKind.VacuumTube => new(.77, 1.9, "STANDARD:AT-H5056-1:2025/TABLE50/VACUUM-TUBE"),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static PvNationalData PvTable53(PvMounting mounting) => mounting switch
    {
        PvMounting.IntegratedUnventilated => new(.76, "STANDARD:AT-H5056-1:2025/TABLE53/INTEGRATED"),
        PvMounting.RoofMountedModeratelyVentilated => new(.80, "STANDARD:AT-H5056-1:2025/TABLE53/ROOF-MOUNTED"),
        PvMounting.StronglyVentilatedOrFreeStanding => new(.82, "STANDARD:AT-H5056-1:2025/TABLE53/FREE-STANDING"),
        _ => throw new ArgumentOutOfRangeException(nameof(mounting))
    };

    /// <summary>
    /// EN 15316-4-3:2017 6.2.4.7.2 stipulates f_perf=1.0 for a PV array
    /// whose rear surface is free. That is NOT the Austrian Table53 0.82.
    /// The same physical equation is used, with explicit compliance context.
    /// </summary>
    public static PvNationalData EnPvMethod6FreeRearCoefficient() =>
        new(1.0, "STANDARD:EN15316-4-3:2017/6.2.4.7.2/FREE-REAR");

    public static double PvGrossKWh(double effectivePlaneIrradiationKWhM2, double peakKW,
        PvNationalData coefficient) =>
        En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(
            effectivePlaneIrradiationKWhM2, peakKW,
            (coefficient ?? throw new ArgumentNullException(nameof(coefficient))).PerformanceFactor, 1.0);

    /// <summary>
    /// H 5056-1 section 10.1(c), eqs. (160), (176)-(177). The explicit
    /// simplified-method admissibility decision must be supplied by the caller.
    /// No automatic application of the 20% / 5% *simplified-only* cap to EN
    /// Methods 1-3. The solar output here is BEFORE storage losses.
    /// </summary>
    public static RenewableMonth SimplifiedMonthly(
        string deviceId, int monthIndex, CollectorKind kind, double apertureAreaM2,
        double unshadedPlaneIrradiationKWhM2, double horizonFactor, double operatingPoint,
        double collectorPipeLossKWh, bool simplifiedMethodEligible)
    {
        if (!simplifiedMethodEligible)
            throw new InvalidOperationException("EN43-6C3-H5056-ELIGIBILITY: H 5056-1 §10.1(c) admissibility must be established (building type, storage, cover share)");
        var product = CollectorTable50(kind);
        var gross = En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorGrossKWh(
            apertureAreaM2, unshadedPlaneIrradiationKWhM2, horizonFactor,
            product.Eta0, product.A1Wm2K, operatingPoint);
        var net = En15316Part43UnifiedRenewablePhysics.H5056SimplifiedCollectorNetToStorageKWh(
            gross, .95, collectorPipeLossKWh);
        return new RenewableMonth(RequireId(deviceId), RequireMonth(monthIndex), RenewableMethod.H5056SimplifiedMonthly,
            EnergyBoundary.CollectorToStorageInlet, net, 0, 0, false,
            product.Evidence+";STANDARD:AT-H5056-1:2025/EQ160/EQ176-177/ETA-R-0.95",
            "NO_POSTING_UNTIL_THERMAL_STORAGE_AND_SERVICE_OWNER_CLOSED", "HEATING_AND_DHW_UNALLOCATED");
    }

    /// <summary>
    /// Method 2's collector *product data* can reuse Table50 eta0 and a1.
    /// Method 2 still requires independent a2, collector-loop pipe loss,
    /// exchanger efficiency, IAM, heat use, storage data and F-chart parameters.
    /// The H 5056 monthly operating point x and control eta_R are NOT transplanted.
    /// Already-shadowed EPW plane input must not be multiplied by Table49 again.
    /// </summary>
    public static En15316Part43Numerical.SolarMethod2MonthlyInputs BindH5056CollectorToEnMethod2(
        En15316Part43Numerical.SolarMethod2MonthlyInputs fullyAuthored,
        CollectorKind kind, double secondOrderLossWm2K2, double collectorLoopPipeHeatLossWK)
    {
        ArgumentNullException.ThrowIfNull(fullyAuthored);
        if (!double.IsFinite(secondOrderLossWm2K2) || secondOrderLossWm2K2 < 0 ||
            !double.IsFinite(collectorLoopPipeHeatLossWK) || collectorLoopPipeHeatLossWK < 0)
            throw new ArgumentOutOfRangeException(nameof(secondOrderLossWm2K2), "A2 and pipe heat loss must be explicit physical data");
        if (fullyAuthored.Contract.Selection.Method != En15316Part43Method.SolarThermalMonthly)
            throw new InvalidOperationException("EN43-6C3-M2-METHOD: explicit monthly Method 2 contract required");
        var product = CollectorTable50(kind);
        var loop = En15316Part43Numerical.CollectorLoopH(product.A1Wm2K,
            secondOrderLossWm2K2, collectorLoopPipeHeatLossWK, fullyAuthored.CollectorAreaM2);
        return fullyAuthored with { CollectorEta0 = product.Eta0, CollectorLoopHeatLossWPerM2K = loop };
    }

    public static RenewableMonth FromEnMethod2(
        En15316Part43Numerical.SolarMethod2MonthlyResult result, int monthIndex, string evidence,
        string service)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(evidence))
            throw new ArgumentException("Method 2 complete system data provenance required", nameof(evidence));
        if (service is not ("HEATING" or "DHW"))
            throw new InvalidOperationException("EN43-6C3-M2-SERVICE: Method2 source result must be assigned to one frozen service, not reallocated as combined solar energy");
        if (!double.IsFinite(result.SolarUsefulHeatKWh) || result.SolarUsefulHeatKWh < 0 ||
            !double.IsFinite(result.PumpAuxiliaryKWh) || result.PumpAuxiliaryKWh < 0)
            throw new InvalidOperationException("EN43-6C3-M2-ENERGY: non-finite or negative source result");
        return new RenewableMonth(RequireId(result.DeviceId), RequireMonth(monthIndex), RenewableMethod.En15316Part43Method2,
            EnergyBoundary.UsefulSolarHeatAfterStorage, result.SolarUsefulHeatKWh,
            result.PumpAuxiliaryKWh, result.SolarStorageLossKWh, true, evidence,
            "NO_POSTING_UNTIL_NATIVE_H5056_STORAGE_LOSS_BYPASS_AND_SERVICE_OWNER_CLOSED", service);
    }

    public static RenewableMonth FromPvMonth(string deviceId,int monthIndex, RenewableMethod method,
        double effectivePlaneIrradiationKWhM2,double peakKW,PvNationalData coefficient)
    {
        if(method is not (RenewableMethod.En15316Part43Pv5 or RenewableMethod.En15316Part43Pv6))
            throw new InvalidOperationException("EN43-6C3-PV-METHOD: monthly or aggregated hourly PV only");
        return new RenewableMonth(RequireId(deviceId),RequireMonth(monthIndex),method,
            EnergyBoundary.PvGrossBeforeNationalUseExport,PvGrossKWh(effectivePlaneIrradiationKWhM2,peakKW,coefficient),
            0,0,false,coefficient.Evidence,"NO_POSTING_UNTIL_H5056_197_222_EXCLUSIVE_OWNER", "BUILDING_ELECTRICITY");
    }

    /// <summary>
    /// Hourly EN Method 6 PV -> twelve calendar monthly source rows.
    /// This is exactly additive for a fixed f_perf and prevents parallel
    /// monthly PV recalculation of the same installation. Irradiation must
    /// already be on the effective/shaded plane. No interpolated missing hours.
    /// </summary>
    public static IReadOnlyList<RenewableMonth> AggregatePvMethod6Hours(
        string deviceId, int year, IReadOnlyList<double> effectiveHourlyPlaneIrradiationKWhM2,
        double peakKW, PvNationalData coefficient)
    {
        RequireId(deviceId);
        ArgumentNullException.ThrowIfNull(effectiveHourlyPlaneIrradiationKWhM2);
        var expected = DateTime.IsLeapYear(year) ? 8784 : 8760;
        if (effectiveHourlyPlaneIrradiationKWhM2.Count != expected)
            throw new InvalidOperationException("EN43-6C3-PV-HOURS: complete calendar-year 8760/8784 hours required");
        var months = new List<RenewableMonth>(12);
        var index = 0;
        for(var month=1;month<=12;month++)
        {
            var count = DateTime.DaysInMonth(year,month)*24;
            double total=0;
            for(var h=0;h<count;h++)
                total+=PvGrossKWh(effectiveHourlyPlaneIrradiationKWhM2[index++],peakKW,coefficient);
            months.Add(new RenewableMonth(deviceId,month-1,RenewableMethod.En15316Part43Pv6,
                EnergyBoundary.PvGrossBeforeNationalUseExport,total,0,0,false,coefficient.Evidence,
                "NO_POSTING_UNTIL_H5056_197_222_EXCLUSIVE_OWNER", "BUILDING_ELECTRICITY"));
        }
        return ValidateExclusiveMonths(months);
    }

    /// <summary>
    /// EN Method3 annual accepted heat is an *inlet to thermal storage*, NOT
    /// the useful solar heat after storage discharge. Summation is allowed
    /// solely as a source-energy evidence series, never as an H5056 heat-use credit.
    /// </summary>
    public static IReadOnlyList<RenewableMonth> AggregateSolarMethod3Hours(
        string deviceId,int year,IReadOnlyList<En15316Part43HourlySolar.Result> hours,
        string validatedStorageOwnerEvidence)
    {
        RequireId(deviceId);
        if (string.IsNullOrWhiteSpace(validatedStorageOwnerEvidence))
            throw new InvalidOperationException("EN43-6C3-M3-STORAGE: explicit actual EN15316-5 callback ownership required");
        ArgumentNullException.ThrowIfNull(hours);
        var expected = DateTime.IsLeapYear(year) ? 8784 : 8760;
        if (hours.Count != expected)
            throw new InvalidOperationException("EN43-6C3-M3-HOURS: full calendar-year coupled storage results required");
        var months=new List<RenewableMonth>(12);
        var index=0;
        for(var m=1;m<=12;m++)
        {
            var count=DateTime.DaysInMonth(year,m)*24;
            double accepted=0,aux=0;
            for(var h=0;h<count;h++)
            {
                var r=hours[index++] ?? throw new InvalidOperationException("EN43-6C3-M3-HOUR: null collector result");
                if(r.DeviceId!=deviceId || !double.IsFinite(r.FinalStorageAcceptedKWh) ||
                   r.FinalStorageAcceptedKWh<0 || !double.IsFinite(r.AuxiliaryElectricityKWh) || r.AuxiliaryElectricityKWh<0)
                    throw new InvalidOperationException("EN43-6C3-M3-HOUR: wrong source identity or invalid energy");
                accepted+=r.FinalStorageAcceptedKWh;
                aux+=r.AuxiliaryElectricityKWh;
            }
            months.Add(new RenewableMonth(deviceId,m-1,RenewableMethod.En15316Part43Method3,
                EnergyBoundary.CollectorToStorageInlet,accepted,aux,0,false,
                validatedStorageOwnerEvidence,"NO_POSTING_UNTIL_STORAGE_DISCHARGE_AND_SERVICE_OWNER_CLOSED",
                "HEATING_AND_DHW_UNALLOCATED"));
        }
        return ValidateExclusiveMonths(months);
    }

    /// <summary>
    /// Physical identity prevents H 5056 simplified and EN Method2 for the
    /// same solar source-month from being added together. Also prevents PV
    /// national and EN Method6 results for the same installation-month.
    /// </summary>
    public static IReadOnlyList<RenewableMonth> ValidateExclusiveMonths(IEnumerable<RenewableMonth> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var list = entries.ToArray();
        var seen = new HashSet<(string,int)>();
        foreach(var row in list)
        {
            if(row is null) throw new InvalidOperationException("EN43-6C3-IDENTITY: null source row");
            RequireId(row.DeviceId); RequireMonth(row.MonthIndex);
            if(!seen.Add((row.DeviceId,row.MonthIndex)))
                throw new InvalidOperationException("EN43-6C3-DUPLICATE-OWNER: same physical device posted twice in same month");
            if(!double.IsFinite(row.EnergyKWh)||row.EnergyKWh<0)
                throw new InvalidOperationException("EN43-6C3-ENERGY: negative or nonfinite output");
        }
        return Array.AsReadOnly(list);
    }

    /// <summary>
    /// Deliberately blocks accidental H5056 posting of an EN Method2 useful
    /// after-storage output as though it were QSol,N at storage inlet. The native
    /// allocation must also identify the downstream storage loss owner.
    /// </summary>
    public static void ValidateStorageBoundaryForNativePosting(RenewableMonth row,
        bool downstreamStorageLossesEnabled, bool hasValidatedStorageOwner)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Boundary == EnergyBoundary.PvGrossBeforeNationalUseExport)
            throw new InvalidOperationException("EN43-6C3-PV-BUS: PV belongs to electricity owner, not thermal storage");
        if (!hasValidatedStorageOwner)
            throw new InvalidOperationException("EN43-6C3-STORAGE: native EN 15316-5 owner required");
        if (row.SourceIncludesStorageLoss && downstreamStorageLossesEnabled)
            throw new InvalidOperationException("EN43-6C3-DOUBLE-STORAGE: EN Method2 already contains solar storage losses");
        if (!row.SourceIncludesStorageLoss && !downstreamStorageLossesEnabled)
            throw new InvalidOperationException("EN43-6C3-MISSING-STORAGE: H5056 collector-to-storage output still requires storage accounting");
    }

    private static string RequireId(string id) => !string.IsNullOrWhiteSpace(id) ? id :
        throw new InvalidOperationException("EN43-6C3-IDENTITY: device ID required");
    private static int RequireMonth(int month) => month is >=0 and <12 ? month :
        throw new ArgumentOutOfRangeException(nameof(month));
}
