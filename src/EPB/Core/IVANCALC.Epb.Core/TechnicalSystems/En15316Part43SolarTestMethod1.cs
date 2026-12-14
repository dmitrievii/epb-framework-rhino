using System;
namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>BS EN 15316-4-3:2017 Method 1, Clauses 6.1.1.4, Eq.(1)-(13).
/// Consumes explicitly measured annual system-test results. Does not synthesize test data.</summary>
public static class En15316Part43SolarTestMethod1
{
    public sealed record Input(
        En15316Part43FrozenContract Contract,
        bool PreheatConfiguration,
        double ServiceHeatUseKWh,double SpaceHeatingUseKWh,
        double CollectorPlaneIrradianceWm2,double IntervalHours,
        double AnnualSouth45IrradianceWm2,double AnnualHours,
        double AnnualTestSolarContributionKWh,double AnnualTestBackupContributionKWh,
        double AnnualTestServiceHeatUseKWh,double AnnualTestSolarAuxiliaryKWh,
        double HotWaterTemperatureC,double StorageAmbientTemperatureC,
        bool SolarPreheatOrSolarOnly,double BackupInsulationFactor,double RecoverableLossFraction,
        double NominalBackupAuxiliaryKWh,double NominalBackupHeatLossKWh);
    public sealed record Result(
        string DeviceId,double DistributionFactor,double BackupContributionKWh,double SolarFraction,
        double SolarStorageHeatLossKWh,double BackupStorageHeatLossKWh,double BackupLoopHeatLossKWh,
        double RecoverableSystemHeatLossKWh,double SolarAuxiliaryElectricityKWh,
        double ReducedBackupAuxiliaryElectricityKWh,double ReducedBackupHeatLossKWh,string PostingBoundary);
    public static Result Calculate(Input i)
    {
        ArgumentNullException.ThrowIfNull(i);
        En15316Part43FrozenContractValidator.Validate(i.Contract);
        if(i.Contract.Selection.Method!=En15316Part43Method.SolarThermalSystemTest ||
            i.Contract.Selection.SourceKind!=En15316Part43SourceKind.SolarThermal)
            throw new InvalidOperationException("EN43-6C2-M1-METHOD: frozen Method 1 system-test contract required");
        if(i.ServiceHeatUseKWh<=0 || i.AnnualTestServiceHeatUseKWh<=0)
            throw new InvalidOperationException("EN43-6C2-M1-LAB: positive service/test heat use required");
        var d=En15316Part43Numerical.TestSystemDistributionFactor(
            i.CollectorPlaneIrradianceWm2,i.IntervalHours,i.AnnualSouth45IrradianceWm2,i.AnnualHours);
        var backup=i.PreheatConfiguration
            ? En15316Part43Numerical.TestBackupPreheat(i.ServiceHeatUseKWh,d,i.AnnualTestSolarContributionKWh)
            : En15316Part43Numerical.TestBackupSupplementary(i.ServiceHeatUseKWh,d,
                i.AnnualTestServiceHeatUseKWh,i.AnnualTestBackupContributionKWh);
        var solarFraction=En15316Part43Numerical.TestSolarFraction(i.ServiceHeatUseKWh,backup);
        if(backup<0 || solarFraction<0 || solarFraction>1)
            throw new InvalidOperationException("EN43-6C2-M1-CLOSURE: lab result exceeds or contradicts service heat; review source/test applicability");
        var solarLoss=En15316Part43Numerical.TestSolarStorageLoss(
            i.ServiceHeatUseKWh,i.IntervalHours,i.HotWaterTemperatureC,i.StorageAmbientTemperatureC,solarFraction);
        var backupLoss=En15316Part43Numerical.TestBackupStorageLoss(i.ServiceHeatUseKWh,i.IntervalHours,
            i.HotWaterTemperatureC,i.StorageAmbientTemperatureC,i.SolarPreheatOrSolarOnly);
        var loopLoss=backup*i.BackupInsulationFactor;
        var recovered=i.SpaceHeatingUseKWh==0?0:i.RecoverableLossFraction*(solarLoss+backupLoss+loopLoss);
        var solarAux=En15316Part43Numerical.TestSolarAuxiliary(d,i.AnnualTestSolarAuxiliaryKWh);
        var backupAux=En15316Part43Numerical.ReducedBackupAuxKWh(i.NominalBackupAuxiliaryKWh,solarFraction);
        var backupHeatLoss=En15316Part43Numerical.ReducedBackupLossKWh(i.NominalBackupHeatLossKWh,solarFraction);
        return new(i.Contract.Selection.DeviceId,d,backup,solarFraction,solarLoss,backupLoss,loopLoss,
            recovered,solarAux,backupAux,backupHeatLoss,"NO_H5056_H5050_POSTING_PENDING_SYSTEM_TEST_OWNER");
    }
}
