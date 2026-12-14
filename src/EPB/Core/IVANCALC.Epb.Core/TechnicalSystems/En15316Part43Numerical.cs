using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>
/// Stage 6C.2: physically typed EN 15316-4-3:2017 numerical kernel.
/// The normative source is the original BS EN PDF (2017) and the independently supplied
/// v0.8 Python companion, retained under validation/. No H5056/H5050 posting is performed.
/// </summary>
public static class En15316Part43Numerical
{
    private static double Finite(double x, string name)
    {
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(name, "Finite input required");
        return x;
    }
    private static double Positive(double x, string name)
    {
        Finite(x, name);
        if (x <= 0) throw new ArgumentOutOfRangeException(name, "Positive input required");
        return x;
    }
    private static double Nonnegative(double x, string name)
    {
        Finite(x, name);
        if (x < 0) throw new ArgumentOutOfRangeException(name, "Negative input not allowed");
        return x;
    }
    private static double Fraction(double x, string name)
    {
        Finite(x,name);
        if (x < 0 || x > 1) throw new ArgumentOutOfRangeException(name, "Expected [0,1]");
        return x;
    }

    // BS EN 15316-4-3:2017 6.2.2 / 6.2.3 / 6.2.4, Eqs. (62)-(69).
    // Input irradiation is PERIOD-ACCUMULATED kWh/m2, not irradiance W/m2.
    // Auxiliary, thermal output and recoverable thermal losses are zero INSIDE
    // the PV sub-system boundary (Clauses 6.2.2.8-.11, likewise monthly/hourly).
    public sealed record PvRequest(
        En15316Part43FrozenContract Contract,
        IReadOnlyList<double> PlaneIrradiationKWhM2,
        double PeakPowerKW,
        double SystemPerformanceFactor,
        double ReferenceIrradianceKWPerM2,
        string ExplicitPerformanceEvidence);
    public sealed record PvResult(
        En15316Part43Method Method,
        string DeviceId,
        IReadOnlyList<double> ElectricityKWh,
        double AnnualElectricityKWh,
        double AuxiliaryElectricityKWh,
        double ThermalOutputKWh,
        double ThermalLossesKWh,
        double RecoverableThermalLossesKWh,
        string PostingBoundary);
    public static double PvPeakPowerKW(double PeakPowerCoefficientKWPerM2, double ActiveModuleAreaM2) =>
        Nonnegative(PeakPowerCoefficientKWPerM2,nameof(PeakPowerCoefficientKWPerM2)) * Positive(ActiveModuleAreaM2,nameof(ActiveModuleAreaM2)); // (64), (67), (69)
    public static double PvPlaneIrradiationKWhM2(double HorizontalKWhM2, double TiltOrientationFactor) =>
        Nonnegative(HorizontalKWhM2,nameof(HorizontalKWhM2)) * Nonnegative(TiltOrientationFactor,nameof(TiltOrientationFactor)); // (63), (66)
    public static double PvElectricityKWh(double PlaneIrradiationKWhM2,double PeakPowerKW,double SystemPerformanceFactor,double ReferenceIrradianceKWPerM2) =>
        En15316Part43UnifiedRenewablePhysics.PvGrossElectricityKWh(PlaneIrradiationKWhM2,PeakPowerKW,
            SystemPerformanceFactor,ReferenceIrradianceKWPerM2); // shared with H 5056 (200)
    public static PvResult CalculatePv(PvRequest input)
    {
        ArgumentNullException.ThrowIfNull(input);
        En15316Part43FrozenContractValidator.Validate(input.Contract);
        var s=input.Contract.Selection;
        if(s.SourceKind!=En15316Part43SourceKind.Photovoltaic || s.Method is not (En15316Part43Method.PvAnnual or En15316Part43Method.PvMonthly or En15316Part43Method.PvHourly))
            throw new InvalidOperationException("EN43-6C2-PV-METHOD: frozen PV method required");
        var expected = s.Method switch { En15316Part43Method.PvAnnual=>1, En15316Part43Method.PvMonthly=>12, _=>8760 };
        if(input.PlaneIrradiationKWhM2 is null || (s.Method==En15316Part43Method.PvHourly
            ? (input.PlaneIrradiationKWhM2.Count!=8760 && input.PlaneIrradiationKWhM2.Count!=8784)
            : input.PlaneIrradiationKWhM2.Count!=expected))
            throw new InvalidOperationException($"EN43-6C2-PV-TIME: complete 1-year inputs required: {expected} values (hourly 8760 or leap-year 8784); no synthetic climate fill");
        if(string.IsNullOrWhiteSpace(input.ExplicitPerformanceEvidence) ||
            !(input.ExplicitPerformanceEvidence.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
              input.ExplicitPerformanceEvidence.StartsWith("STANDARD:",StringComparison.Ordinal) ||
              input.ExplicitPerformanceEvidence.StartsWith("MEASUREMENT:",StringComparison.Ordinal)))
            throw new InvalidOperationException("EN43-6C2-PV-EVIDENCE: performance factor requires explicit provenance");
        var vals=input.PlaneIrradiationKWhM2.Select(irr=>PvElectricityKWh(irr,input.PeakPowerKW,input.SystemPerformanceFactor,input.ReferenceIrradianceKWPerM2)).ToArray();
        return new PvResult(s.Method,s.DeviceId,Array.AsReadOnly(vals),vals.Sum(),0,0,0,0,"NO_H5056_H5050_POSTING_PENDING_EXCLUSIVE_OWNER");
    }

    // Method 1 laboratory/test-system evaluation, Eqs. (1)-(13): equation-level only;
    // annual test results cannot be invented from a collector datasheet.
    public static double TestSystemDistributionFactor(double planeIrradianceWm2,double hours,double annualSouth45IrradianceWm2,double annualHours) =>
        Finite(planeIrradianceWm2,nameof(planeIrradianceWm2))*Positive(hours,nameof(hours)) /
        Positive(annualSouth45IrradianceWm2*annualHours,"annual radiation-hour denominator"); // (2)
    public static double TestResultInterpolate(double target,double lowUse,double highUse,double lowResult,double highResult)
    {
        if(highUse==lowUse)throw new ArgumentException("Distinct lab heat-use points required");
        return lowResult+(target-lowUse)*(highResult-lowResult)/(highUse-lowUse); // (3)
    }
    public static double TestBackupPreheat(double use,double distrib,double annualSolar) => use-distrib*annualSolar; // (4)
    public static double TestBackupSupplementary(double use,double distrib,double annualUse,double annualBackup) => use-distrib*(annualUse-annualBackup); // (5)
    public static double TestSolarAuxiliary(double distrib,double annualAuxiliary) => distrib*annualAuxiliary; // (6)
    public static double TestSolarFraction(double use,double backup) => (use-backup)/Positive(use,nameof(use)); // (7)
    public static double TestSolarStorageLoss(double serviceUse,double hours,double hotTemp,double ambientTemp,double solarFraction)
    {
        Positive(hours,nameof(hours));Nonnegative(serviceUse,nameof(serviceUse));Fraction(solarFraction,nameof(solarFraction));
        return Math.Max(0,(hotTemp-ambientTemp)*(0.37+2.06*Math.Pow(serviceUse/hours,0.4))*solarFraction*hours/1000); // (8)
    }
    public static double TestBackupStorageLoss(double serviceUse,double hours,double hotTemp,double ambientTemp,bool preheatOrSolarOnly) =>
        preheatOrSolarOnly?0:Math.Max(0,(hotTemp-ambientTemp)*(0.37+2.06*Math.Pow(Nonnegative(serviceUse,nameof(serviceUse))/Positive(hours,nameof(hours)),0.4))*hours/1000); // (9)

    // Method 2 monthly, Eqs. (13a)-(48). All empirical coefficients are explicit
    // product/Annex A inputs; no values are taken silently from Annex B.
    public static double HemisphericalIAM(double k40_0,double k0_40)=>k40_0*k0_40; // (13a)
    public static double PlaneIrradianceWm2(double south45Wm2,double orientationFactor)=>south45Wm2*orientationFactor; // (14)
    public static double ServiceShare(double serviceUseKWh,double otherServiceUseKWh,bool serviceOnly=false)=>
        serviceOnly?1:serviceUseKWh/Positive(serviceUseKWh+otherServiceUseKWh,"combined service heat use"); // (15),(22)
    public static double WaterHeatingReferenceTempC(double serviceTempC,double coldWaterTempC,double outdoorTempC)=>
        11.6+1.18*serviceTempC+3.86*coldWaterTempC-1.32*outdoorTempC; // (20)
    public static double SpaceHeatingReferenceTempC(double distributionReturnTempC)=>0.75*distributionReturnTempC+55.0; // (27)
    public static double StorageCapacityCorrection(double serviceCollectorAreaM2,double solarDedicatedVolumeL)=>
        Math.Pow(75.0*Nonnegative(serviceCollectorAreaM2,nameof(serviceCollectorAreaM2))/Positive(solarDedicatedVolumeL,nameof(solarDedicatedVolumeL)),0.25); // (29)
    public static double SolarDedicatedVolumeL(string layout,double serviceTotalVolumeL,double backupFraction)=>
        layout switch {"SER"=>serviceTotalVolumeL,"PAR"=>serviceTotalVolumeL*(1-Fraction(backupFraction,nameof(backupFraction))),_=>throw new ArgumentException("Method 2 layout must be SER or PAR")}; // (30)
    public static double BackupStorageFraction(double serviceBackupVolumeL,double backupControlFactor,double totalVolumeL)=>
        serviceBackupVolumeL/Positive(backupControlFactor*totalVolumeL,"backup-control x total volume"); // (31)
    public static double BackupStorageLossKWh(double heatLossWPerK,double totalVolumeL,double solarDedicatedVolumeL,double backupSetTempC,double ambientC,double hours,bool alreadyInBackupEfficiency)=>
        alreadyInBackupEfficiency?0:heatLossWPerK*((totalVolumeL-solarDedicatedVolumeL)/Positive(totalVolumeL,nameof(totalVolumeL)))*(backupSetTempC-ambientC)*hours/1000; // (32)
    public static double CollectorLoopH(double a1,double a2,double pipingWPerK,double areaM2)=>a1+40*a2+pipingWPerK/Positive(areaM2,nameof(areaM2)); // (34)
    public static double XFactor(double area,double loopH,double loopEta,double refTempC,double outdoorC,double capacityFactor,double hours,double heatUseKWh)=>
        Math.Clamp(area*loopH*loopEta*(refTempC-outdoorC)*capacityFactor*hours/(1000*Positive(heatUseKWh,nameof(heatUseKWh))),0,18); // (33)
    public static double YFactor(double area,double iam,double eta0,double loopEta,double planeIrrWm2,double hours,double heatUseKWh)=>
        Math.Max(0,area*iam*eta0*loopEta*planeIrrWm2*hours/(1000*Positive(heatUseKWh,nameof(heatUseKWh)))); // (35)
    public static double FirstSolarEstimateKWh(double app,double a,double b,double c,double d,double e,double f,double x,double y,double use)=>
        Math.Max(0,app*(a*y+b*x+c*y*y+d*x*x+e*y*y*y+f*x*x*x)*use); // (36)
    public static double TemporarySolarFraction(double estimatedKWh,double useKWh)=>Math.Min(1,estimatedKWh/Positive(useKWh,nameof(useKWh))); // (37)
    public static double SolarStorageLossKWh(double heatLossWPerK,double dedicatedVolumeL,double totalVolumeL,double lowTempC,double highTempC,double temporaryFraction,double ambientC,double hours)=>
        heatLossWPerK*(dedicatedVolumeL/Positive(totalVolumeL,nameof(totalVolumeL)))*(lowTempC+(highTempC-lowTempC)*temporaryFraction-ambientC)*temporaryFraction*hours/1000; // (38)
    public static double SolarOutputKWh(double estimated,double storageLoss,double heatUse)=>Math.Clamp(estimated-storageLoss,0,heatUse); // (39)
    public static double BackupOutputKWh(double heatUse,double solarOutput,double backupStorageLoss)=>heatUse-solarOutput+backupStorageLoss; // (40)
    public static double RecoverableLossKWh(double recoverableShare,double storageSolarLoss,double storageBackupLoss,double backupLoopLoss,double spaceHeatingUse)=>
        spaceHeatingUse==0?0:recoverableShare*(storageSolarLoss+storageBackupLoss+backupLoopLoss); // (43)
    public static double PumpAuxiliaryKWh(double pumpPowerW,double operationHours)=>pumpPowerW*operationHours/1000; // (44)
    public static double MonthlyPumpHours(double annualPumpHours,double monthlyIrrWm2,double annualSumOfMonthlyIrrWm2)=>
        annualPumpHours*monthlyIrrWm2/Positive(annualSumOfMonthlyIrrWm2,nameof(annualSumOfMonthlyIrrWm2)); // (45)
    public static double ReducedBackupAuxKWh(double nominal,double fraction)=>nominal*(1-Fraction(fraction,nameof(fraction))); // (46)
    public static double SolarFraction(double solarOutput,double solarPartHeatUse)=>solarOutput/Positive(solarPartHeatUse,nameof(solarPartHeatUse)); // (47)
    public static double ReducedBackupLossKWh(double nominal,double fraction)=>Fraction(fraction,nameof(fraction))<0.8?nominal:nominal*(1-fraction); // (48)

    public sealed record SolarMethod2MonthlyInputs(
        En15316Part43FrozenContract Contract,
        double HeatUseKWh,double SpaceHeatingUseKWh,double CollectorAreaM2,double TotalStorageVolumeL,
        double SolarDedicatedStorageVolumeL,double BackupStorageLossKWh,
        double StorageHeatLossCoefficientWPerK,double SolarLowTemperatureC,double SolarHighTemperatureC,
        double StorageAmbientTemperatureC,double ReferenceTemperatureC,double OutsideAirTemperatureC,
        double CollectorLoopHeatLossWPerM2K,double CollectorLoopEfficiency,
        double CollectorIam,double CollectorEta0,double CollectorIrradianceWPerM2,
        double CorrectionFactor,double A,double B,double C,double D,double E,double F,
        double MonthHours,double PumpPowerW,double PumpOperationHours,
        double RecoverableShare,double BackupInsulationFactor);
    public sealed record SolarMethod2MonthlyResult(
        string DeviceId,double X,double Y,double TemporarySolarKWh,double SolarStorageLossKWh,
        double SolarUsefulHeatKWh,double BackupHeatKWh,double SolarFraction,
        double PumpAuxiliaryKWh,double RecoverableLossKWh,
        double BackupStorageLossKWh,double BackupLoopLossKWh,string PostingBoundary);
    public static SolarMethod2MonthlyResult CalculateSolarMethod2(SolarMethod2MonthlyInputs i)
    {
        ArgumentNullException.ThrowIfNull(i);
        En15316Part43FrozenContractValidator.Validate(i.Contract);
        if(i.Contract.Selection.Method!=En15316Part43Method.SolarThermalMonthly)
            throw new InvalidOperationException("EN43-6C2-SOLAR-METHOD: monthly source contract required");
        Nonnegative(i.HeatUseKWh,nameof(i.HeatUseKWh));
        Nonnegative(i.SpaceHeatingUseKWh,nameof(i.SpaceHeatingUseKWh));
        Positive(i.MonthHours,nameof(i.MonthHours));
        Positive(i.CollectorAreaM2,nameof(i.CollectorAreaM2));
        if(Math.Abs(i.CollectorAreaM2-i.Contract.Selection.CollectorOrModuleAreaM2)>1e-8)
            throw new InvalidOperationException("EN43-6C2-SOLAR-AREA: active area diverged from frozen authoring");
        // No implicit value for zero-load months: Method 2 Eq.(33)/(35) divide by use.
        // Caller must explicitly route months without heat use; no fabricated service energy.
        var solarPartUse=Positive(i.HeatUseKWh+i.BackupStorageLossKWh,"solar-part heat use (32a)");
        var cap=StorageCapacityCorrection(i.CollectorAreaM2,i.SolarDedicatedStorageVolumeL);
        var x=XFactor(i.CollectorAreaM2,i.CollectorLoopHeatLossWPerM2K,i.CollectorLoopEfficiency,
            i.ReferenceTemperatureC,i.OutsideAirTemperatureC,cap,i.MonthHours,solarPartUse);
        var y=YFactor(i.CollectorAreaM2,i.CollectorIam,i.CollectorEta0,i.CollectorLoopEfficiency,
            i.CollectorIrradianceWPerM2,i.MonthHours,solarPartUse);
        var tmp=FirstSolarEstimateKWh(i.CorrectionFactor,i.A,i.B,i.C,i.D,i.E,i.F,x,y,solarPartUse);
        var ftmp=TemporarySolarFraction(tmp,solarPartUse);
        var loss=SolarStorageLossKWh(i.StorageHeatLossCoefficientWPerK,i.SolarDedicatedStorageVolumeL,
            i.TotalStorageVolumeL,i.SolarLowTemperatureC,i.SolarHighTemperatureC,ftmp,
            i.StorageAmbientTemperatureC,i.MonthHours);
        var solar=SolarOutputKWh(tmp,loss,solarPartUse);
        var backup=BackupOutputKWh(i.HeatUseKWh,solar,i.BackupStorageLossKWh);
        var backupLoop=i.BackupInsulationFactor*backup;
        var recovered=RecoverableLossKWh(i.RecoverableShare,loss,i.BackupStorageLossKWh,backupLoop,i.SpaceHeatingUseKWh);
        var aux=PumpAuxiliaryKWh(i.PumpPowerW,i.PumpOperationHours);
        return new(i.Contract.Selection.DeviceId,x,y,tmp,loss,solar,backup,SolarFraction(solar,solarPartUse),aux,
            recovered,i.BackupStorageLossKWh,backupLoop,"NO_H5056_H5050_POSTING_PENDING_STORAGE_AND_SERVICE_OWNER");
    }
    /// <summary>Execute twelve source-defined monthly Method 2 records without altering
    /// device ownership. Result units kWh; no H5056/H5050 ledger writes.</summary>
    public sealed record SolarMethod2AnnualResult(
        string DeviceId,IReadOnlyList<SolarMethod2MonthlyResult> Months,
        double AnnualSolarContributionKWh,double AnnualBackupHeatKWh,
        double AnnualAuxiliaryElectricityKWh,double AnnualRecoverableLossesKWh,
        string PostingBoundary);
    public static SolarMethod2AnnualResult CalculateSolarMethod2Year(IReadOnlyList<SolarMethod2MonthlyInputs> months)
    {
        if (months is null || months.Count != 12)
            throw new InvalidOperationException("EN43-6C2-M2-YEAR: exactly twelve independently sourced months required");
        var first=months[0] ?? throw new InvalidOperationException("EN43-6C2-M2-YEAR: missing monthly data");
        var id=first.Contract.Selection.DeviceId;
        var results=new List<SolarMethod2MonthlyResult>(12);
        foreach (var month in months)
        {
            if(month is null || month.Contract.Selection.DeviceId!=id ||
                month.Contract.Selection.ServiceOwnerId!=first.Contract.Selection.ServiceOwnerId ||
                month.Contract.Selection.Method!=first.Contract.Selection.Method)
                throw new InvalidOperationException("EN43-6C2-M2-YEAR: mixed device, method, or service owner");
            var result=CalculateSolarMethod2(month);
            // Eq.(40) is a strict service-energy closure, including backup storage loss.
            var residual=result.SolarUsefulHeatKWh+result.BackupHeatKWh-month.HeatUseKWh-result.BackupStorageLossKWh;
            if(Math.Abs(residual)>1e-8*Math.Max(1,month.HeatUseKWh))
                throw new InvalidOperationException("EN43-6C2-M2-ENERGY: monthly solar+backup closure failed");
            results.Add(result);
        }
        return new(id,results.AsReadOnly(),results.Sum(x=>x.SolarUsefulHeatKWh),
            results.Sum(x=>x.BackupHeatKWh),results.Sum(x=>x.PumpAuxiliaryKWh),
            results.Sum(x=>x.RecoverableLossKWh),"NO_H5056_H5050_POSTING_PENDING_STORAGE_AND_SERVICE_OWNER");
    }

}
