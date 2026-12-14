using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 6C.6 normative-equation-backed storage calculation for EN 15316-5:2017.
/// A: finite-volume stratification (§6.4.3); B: homogeneous temperature (§6.4.4).
/// The layer advection, exchanger transfer sequencing and controller settlement below
/// are explicit physical numerical interpretations, NOT a certified literal implementation
/// of every EN 15316-5 formula (especially A (5)-(9), (13), B (19)-(27)).
/// Does not silently post to H5056. A single physical tank owns the entire loss ledger.
/// </summary>
public static class En15316Part5StorageRuntime
{

    public enum Model { StratifiedA, HomogeneousB }

    public enum SourceType { Solar, Backup, Other }

    public enum ServiceType { Dhw, Heating }

    public sealed record Definition(
        string PhysicalStorageId, Model Method, double VolumeL, double DensityKgL,
        double SpecificHeatKwhKgK, double StandbyUaWK, double StandbyFactor,
        double ConnectionLossFactor, double AmbientC, double SetC,
        double MaximumC, IReadOnlyList<double> LayerVolumesL, string Evidence)
    {
        public double Capacity => VolumeL * DensityKgL * SpecificHeatKwhKgK;
        public double KwhPerLitreK => DensityKgL * SpecificHeatKwhKgK;
        public void Validate()
        {
            ArgumentNullException.ThrowIfNull(LayerVolumesL);
            Require(!string.IsNullOrWhiteSpace(PhysicalStorageId) && !string.IsNullOrWhiteSpace(Evidence), "IDENTITY", "Storage ID and evidence required");
            Require(Valid(VolumeL) && VolumeL>0 && Valid(DensityKgL) && DensityKgL>0 && Valid(SpecificHeatKwhKgK) && SpecificHeatKwhKgK>0, "CAPACITY", "Positive volume, density, heat capacity required");
            Require(Valid(StandbyUaWK) && StandbyUaWK>=0 && Valid(StandbyFactor) && StandbyFactor>=0 && StandbyFactor<=5 && Valid(ConnectionLossFactor) && ConnectionLossFactor>=1 && ConnectionLossFactor<=5, "LOSS", "Standby loss data invalid");
            Require(Valid(AmbientC) && Valid(SetC) && Valid(MaximumC) && MaximumC>=SetC, "TEMP", "Invalid temperatures");
            Require(LayerVolumesL.Count>0 && LayerVolumesL.All(x=>Valid(x)&&x>0),"VOLUMES","Positive physical volumes required");
            Require(Method!=Model.HomogeneousB || LayerVolumesL.Count==1,"METHOD-B","Method B must use exactly one volume");
            Require(Method!=Model.StratifiedA || LayerVolumesL.Count>=3,"METHOD-A","Stratified tank must have at least three control volumes");
            Require(Math.Abs(LayerVolumesL.Sum()-VolumeL)<1e-8*Math.Max(1,VolumeL),"VOLUME-CLOSURE","Layer volumes do not sum to tank volume");
        }
    }

    public sealed record State(IReadOnlyList<double> TemperaturesC)
    {
        public void Validate(Definition d)
        {
            Require(TemperaturesC is not null && TemperaturesC.Count==d.LayerVolumesL.Count && TemperaturesC.All(Valid),"STATE","Temperature state does not match tank topology");
        }
    }

    public sealed record Source(string DeviceId, SourceType Type, double OfferedKwh,
        double SupplyC, double MaximumPowerKw, int LayerIndex, double? ExchangerUaWK,
        double PumpPowerKw, double PumpOperatingHours, bool Authorized, string Evidence)
    {
        public string PumpDeviceId { get; init; } = string.Empty;
    }

    public sealed record Demand(ServiceType Service, double RequiredKwh, double MinimumOutletC,
        double ReturnC, double MaximumPowerKw, int LayerIndex,
        double? ExchangerUaWK, string Evidence);

    public sealed record Request(double DurationHours, IReadOnlyList<Source> Sources,
        IReadOnlyList<Demand> Demands, bool DhwFirst, double RoomLossFraction,
        double AuxiliaryRecoveredToMediumFraction);

    public sealed record SourceResult(string DeviceId,SourceType Type,double OfferedKwh,double AcceptedKwh,
        double RejectedKwh,double PumpElectricKwh);

    public sealed record DemandResult(ServiceType Service,double RequestedKwh,double DeliveredKwh,double UnmetKwh);

    public sealed record StepResult(State EndState,IReadOnlyList<SourceResult> Sources,
        IReadOnlyList<DemandResult> Demands,double StandbyLossKwh,
        double RecoverableStorageLossKwh,double AuxiliaryElectricityKwh,
        double RecoveredAuxiliaryToMediumKwh,double DeltaStoredKwh,double EnergyResidualKwh,
        string PhysicalStorageId,string Boundary)
    {
        public double SolarAcceptedKwh=>Sources.Where(x=>x.Type==SourceType.Solar).Sum(x=>x.AcceptedKwh);
        public double BackupAcceptedKwh=>Sources.Where(x=>x.Type==SourceType.Backup).Sum(x=>x.AcceptedKwh);
        public double DhwDeliveredKwh=>Demands.Where(x=>x.Service==ServiceType.Dhw).Sum(x=>x.DeliveredKwh);
        public double HeatingDeliveredKwh=>Demands.Where(x=>x.Service==ServiceType.Heating).Sum(x=>x.DeliveredKwh);
    }

    private static bool Valid(double x)=>double.IsFinite(x);
    private static void Require(bool ok,string code,string message)
    { if(!ok) throw new InvalidOperationException($"EN15316-5-6C6-{code}: {message}"); }

    public static State InitializeAtSetPoint(Definition d)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.InitializeAtSetPoint(d);

    public static double StoredEnergy(Definition definition, State state)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.StoredEnergy(definition,state);

    public static StepResult Step(Definition d,State state,Request r)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.Step(d,state,r);
}
