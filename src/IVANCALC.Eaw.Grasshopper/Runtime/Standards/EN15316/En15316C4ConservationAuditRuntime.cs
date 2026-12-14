using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 3C independent, read-only conservation and attribution auditor.
/// Consumes committed hourly generator/storage/emitter results, NEVER reruns a
/// generator, storage step, C.4 solver, or thermal model. A conserved tank is not
/// proof of zone delivery: unknown zone attribution remains explicitly nullable.
/// </summary>
public static class En15316C4ConservationAuditRuntime
{
    public const string Boundary = "EN15316-1_STAGE3C_INDEPENDENT_ACCOUNTING_AUDIT; " +
        "actual committed generator heat and carrier; declared circuit service; " +
        "homogeneous storage ledger where present; one owner per emitted zone; " +
        "unverified delivery is UNKNOWN, not zero; hourly post-solve ONLY; " +
        "no transient hydraulic/zone feedback, EN15316-5 certification or native Rhino acceptance";

    public sealed record Hour(int Index, string PhysicalStatus, bool DeliveryVerified,
        double GeneratorHeatKwh, double CarrierInputKwh, double GeneratorDemandKwh,
        double GeneratorUnmetKwh, double PlannedCircuitHeatKwh, double ActualCircuitRequestKwh,
        double? ActualCircuitDischargeKwh, double? AmbientExchangeKwh,
        double? DeltaStoredEnergyKwh, double RequestedRoomKwh,
        double PotentialRoomKwh, double? VerifiedRoomKwh, double? VerifiedUnmetRoomKwh,
        double? VerifiedExternalPipeLossKwh, double UnattributedThermalOutputKwh,
        double SourceResidualKwh, double? StorageResidualKwh, double? RoomResidualKwh);

    public sealed record PlantAudit(string SystemId, IReadOnlyList<Hour> Hours, string Boundary)
    {
        public int VerifiedHours => Hours.Count(x=>x.DeliveryVerified);
        public int UnresolvedHours => Hours.Count(x=>!x.DeliveryVerified);
        public double GeneratorHeatKwh => Hours.Sum(x=>x.GeneratorHeatKwh);
        public double CarrierInputKwh => Hours.Sum(x=>x.CarrierInputKwh);
        public double ActualCircuitDischargeKwh => Hours.Sum(x=>x.ActualCircuitDischargeKwh??0);
        public double? VerifiedRoomKwh => UnresolvedHours==0?Hours.Sum(x=>x.VerifiedRoomKwh!.Value):null;
        public double KnownVerifiedRoomKwh => Hours.Sum(x=>x.VerifiedRoomKwh??0);
        public double UnknownThermalOutputKwh => Hours.Sum(x=>x.UnattributedThermalOutputKwh);
        public double MaxAbsoluteResidualKwh => Hours.Count==0?0:Hours.Max(x=>new[]{Math.Abs(x.SourceResidualKwh),
            Math.Abs(x.StorageResidualKwh??0),Math.Abs(x.RoomResidualKwh??0)}.Max());
    }

    public sealed record ProjectionAudit(IReadOnlyList<PlantAudit> Plants, string Boundary)
    {
        public int VerifiedHours => Plants.Sum(x=>x.VerifiedHours);
        public int UnresolvedHours => Plants.Sum(x=>x.UnresolvedHours);
        public double GeneratorHeatKwh => Plants.Sum(x=>x.GeneratorHeatKwh);
        public double CarrierInputKwh => Plants.Sum(x=>x.CarrierInputKwh);
        public double UnknownThermalOutputKwh => Plants.Sum(x=>x.UnknownThermalOutputKwh);
        public double? FullyVerifiedRoomKwh => UnresolvedHours==0?Plants.Sum(x=>x.VerifiedRoomKwh??0):null;
    }

    private static void Finite(double value,string code)
    {
        if(!double.IsFinite(value)) throw new InvalidOperationException("EN15316-1-3C-"+code+": non-finite ledger value.");
    }
    private static void Near(double a,double b,string code)
    {
        Finite(a,code);Finite(b,code);
        if(Math.Abs(a-b)>1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))))
            throw new InvalidOperationException("EN15316-1-3C-"+code+": independent conservation mismatch: "+
                a.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+" != "+
                b.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+" kWh.");
    }

    public static PlantAudit Audit(HourlyGenerationProductionRuntime.PlantRun plant)
    {
        ArgumentNullException.ThrowIfNull(plant);
        var emit=plant.C4EmissionHours??throw new InvalidOperationException(
            "EN15316-1-3C-001: audit requires frozen C4 committed hours.");
        var storage=plant.StorageHours;
        if(string.IsNullOrWhiteSpace(plant.SystemId)||plant.Hours.Count==0 ||
           emit.Count!=plant.Hours.Count ||
           storage is not null && storage.Count!=plant.Hours.Count ||
           plant.HeatingCircuitHours is { } circuits && circuits.Count!=plant.Hours.Count)
            throw new InvalidOperationException("EN15316-1-3C-002: misaligned hourly C4/source/storage time axes.");
        if(plant.ZoneIds.Count==0 || plant.ZoneIds.Distinct(StringComparer.Ordinal).Count()!=plant.ZoneIds.Count)
            throw new InvalidOperationException("EN15316-1-3C-003: zone ownership absent/duplicated.");
        var rows=new List<Hour>(emit.Count);
        for(int i=0;i<emit.Count;i++)
        {
            var h=emit[i];var g=plant.Hours[i];var tank=storage?[i];
            var output=g.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
            var carrier=g.ByGenerator.Sum(x=>x.CarrierInputKilowattHours);
            Finite(output,"004");Finite(carrier,"004");
            if(output<0||carrier<0||g.HeatingDemandKilowattHours<0||g.UnmetHeatingKilowattHours<0 ||
               g.ByGenerator.Any(x=>!double.IsFinite(x.DhwHeatKilowattHours)||Math.Abs(x.DhwHeatKilowattHours)>1e-9))
                throw new InvalidOperationException("EN15316-1-3C-004: invalid/heating-unowned generator flow.");
            var sourceResidual=g.HeatingDemandKilowattHours-output-g.UnmetHeatingKilowattHours;
            Near(sourceResidual,0,"005");
            Near(h.ActualGeneratorThermalOutputKwh,output,"006");
            Near(h.RequestedRoomHeatKwh,h.ZoneEmissions.Sum(z=>z.Emission.DeliveredRoomHeatKwh+z.Emission.UnmetRoomHeatKwh),"007");
            Near(h.RequestedRoomHeatKwh,h.PotentialDeliveredRoomHeatKwh +
                h.ZoneEmissions.Sum(z=>z.Emission.UnmetRoomHeatKwh),"008");
            if(h.ZoneEmissions.Count!=plant.ZoneIds.Count || h.ZoneEmissions.Select(z=>z.ZoneId)
                   .Distinct(StringComparer.Ordinal).Count()!=plant.ZoneIds.Count ||
               h.ZoneEmissions.Any(z=>!plant.ZoneIds.Contains(z.ZoneId,StringComparer.Ordinal)))
                throw new InvalidOperationException("EN15316-1-3C-009: emitter-to-zone allocation not bijective.");
            var attempted=tank is null?h.GeneratorThermalRequestKwh:
                h.StorageCircuitThermalRequestKwh??throw new InvalidOperationException(
                    "EN15316-1-3C-014: missing planned circuit service.");
            Near(attempted,h.PotentialDeliveredRoomHeatKwh+h.NonRecoverableDistributionLossKwh,"010");
            var actualCircuit=tank?.HeatingCircuitRequestKilowattHours??g.HeatingDemandKilowattHours;
            var discharge=tank?.Tank.DeliveredUsefulKilowattHours;
            double? signedAmbient=tank?.Tank.AmbientExchangeKilowattHours;
            double? delta=tank?.Tank.DeltaStoredEnergyKilowattHours;
            double? storageResidual=null;
            if(tank is null)
            {
                if(h.ThermalSource!="DIRECT_GENERATOR"||h.StoragePhysicalBalanceResidualKwh is not null)
                    throw new InvalidOperationException("EN15316-1-3C-011: direct source misattributed as storage.");
                // A failed non-committing ON-power probe intentionally dispatches
                // ZERO thermal request, while the frozen C.4 planned requirement
                // remains visible. Those two quantities must not be conflated.
                if(h.Status=="C4_UNRESOLVED_INSTANTANEOUS_SOURCE")
                    Near(g.HeatingDemandKilowattHours,0,"012");
                else Near(h.GeneratorThermalRequestKwh,g.HeatingDemandKilowattHours,"012");
            }
            else
            {
                if(h.ThermalSource!="HOMOGENEOUS_STORAGE" || h.StoragePhysicalBalanceResidualKwh is null ||
                   h.StorageCircuitThermalRequestKwh is null ||h.StorageEnergyChangeKwh is null ||
                   h.StorageAmbientExchangeKwh is null ||
                   !ReferenceEquals(tank.Generator,g))
                    throw new InvalidOperationException("EN15316-1-3C-013: missing/mismatched committed storage evidence.");
                Near(h.GeneratorThermalRequestKwh,g.HeatingDemandKilowattHours,"014");
                Near(tank.GeneratorHeatKilowattHours,output,"015");
                Near(tank.Tank.AcceptedChargeKilowattHours,output,"016");
                Near(actualCircuit,discharge!.Value+tank.Tank.UnmetUsefulKilowattHours,"017");
                Near(tank.Tank.UnacceptedChargeKilowattHours,0,"018");
                Near(h.StorageEnergyChangeKwh.Value,delta!.Value,"019");
                Near(h.StorageAmbientExchangeKwh.Value,signedAmbient!.Value,"020");
                storageResidual=output-discharge.Value-signedAmbient.Value-delta.Value;
                Near(storageResidual.Value,0,"021");
                Near(h.StoragePhysicalBalanceResidualKwh.Value,storageResidual.Value,"022");
                Near(tank.CoupledEnergyResidualKilowattHours,storageResidual.Value,"023");
                if(h.StorageTemperatureBeforeDischargeC is { } pre &&
                   h.StorageTemperatureAfterDischargeC is { } post &&
                   h.StorageOutletTemperatureFloorC is { } floor)
                {
                    Finite(pre,"025");Finite(post,"025");Finite(floor,"025");
                    Near(floor,Math.Min(pre,post),"026");
                    if(discharge.Value>1e-10 && pre+1e-8<post)
                        throw new InvalidOperationException("EN15316-1-3C-027: tank warmed during withdrawal.");
                    if(h.Verified)
                    {
                        if(h.StorageHotMixingFractions is not { } fractions ||
                           fractions.Count!=h.ZoneEmissions.Count)
                            throw new InvalidOperationException("EN15316-1-3C-045: no per-zone tank outlet mixer evidence.");
                        for(int z=0;z<h.ZoneEmissions.Count;z++)
                        {
                            var emitter=h.ZoneEmissions[z].Emission;
                            var f=fractions[z];
                            Finite(f,"046");
                            if(emitter.ActualOnHours>1e-10)
                            {
                                if(f<=0 || f>1+1e-8 || floor+1e-8<emitter.EmitterFlowTemperatureC)
                                    throw new InvalidOperationException("EN15316-1-3C-047: verified supply exceeds conservative homogeneous tank temperature or mixer fraction invalid.");
                            }
                            else Near(f,0,"048");
                        }
                    }
                }
            }
            if(h.Verified)
            {
                if(h.VerifiedDeliveredRoomHeatKwh is null ||h.VerifiedUnmetRoomHeatKwh is null ||
                   h.FirstLawResidualKwh is null)
                    throw new InvalidOperationException("EN15316-1-3C-028: verified delivery has incomplete ledger.");
                Near(h.VerifiedDeliveredRoomHeatKwh.Value,h.PotentialDeliveredRoomHeatKwh,"029");
                Near(h.VerifiedDeliveredRoomHeatKwh.Value+h.VerifiedUnmetRoomHeatKwh.Value,h.RequestedRoomHeatKwh,"030");
                Near(discharge??output,h.VerifiedDeliveredRoomHeatKwh.Value+h.NonRecoverableDistributionLossKwh,"031");
                var roomResidual=output-h.VerifiedDeliveredRoomHeatKwh.Value-
                    h.NonRecoverableDistributionLossKwh-(signedAmbient??0)-(delta??0);
                Near(roomResidual,0,"032");
                Near(roomResidual,h.FirstLawResidualKwh.Value,"033");
            }
            else if(h.VerifiedDeliveredRoomHeatKwh is not null||h.VerifiedUnmetRoomHeatKwh is not null||
                h.FirstLawResidualKwh is not null)
                throw new InvalidOperationException("EN15316-1-3C-034: unverified service must preserve null room values.");
            if(plant.HeatingCircuitHours is { } stepHours)
            {
                Near(stepHours[i].GeneratorHeatingRequestKilowattHours,actualCircuit,"035");
                if(h.Verified)Near(stepHours[i].NonRecoverableDistributionLossKilowattHours,
                    h.NonRecoverableDistributionLossKwh,"036");
            }
            rows.Add(new Hour(i,h.Status,h.Verified,output,carrier,g.HeatingDemandKilowattHours,
                g.UnmetHeatingKilowattHours,attempted,actualCircuit,discharge,signedAmbient,delta,
                h.RequestedRoomHeatKwh,h.PotentialDeliveredRoomHeatKwh,
                h.VerifiedDeliveredRoomHeatKwh,h.VerifiedUnmetRoomHeatKwh,
                h.Verified?h.NonRecoverableDistributionLossKwh:null,
                !h.Verified?discharge??output:0,sourceResidual,storageResidual,h.FirstLawResidualKwh));
        }
        Near(plant.DeliveredHeatingKilowattHours,rows.Sum(x=>x.GeneratorHeatKwh),"037");
        Near(plant.GeneratorCarrierInputKilowattHours,rows.Sum(x=>x.CarrierInputKwh),"038");
        Near(plant.IdealHeatingNeedKilowattHours,rows.Sum(x=>x.RequestedRoomKwh),"039");
        Near(plant.UnmetHeatingKilowattHours,rows.Sum(x=>x.GeneratorUnmetKwh),"040");
        Near(plant.NonRecoverableDistributionLossKilowattHours,
            rows.Sum(x=>x.VerifiedExternalPipeLossKwh??0),"041");
        if(storage is not null)
            Near(rows.Sum(x=>x.GeneratorHeatKwh),rows.Sum(x=>(x.ActualCircuitDischargeKwh??0)+
                (x.AmbientExchangeKwh??0)+(x.DeltaStoredEnergyKwh??0)),"042");
        return new PlantAudit(plant.SystemId,Array.AsReadOnly(rows.ToArray()),Boundary);
    }

    public static ProjectionAudit Audit(HourlyGenerationProductionRuntime.Projection result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var audit=new List<PlantAudit>();
        foreach(var plant in result.Plants.Where(p=>p.C4EmissionHours is not null))audit.Add(Audit(plant));
        var projection=new ProjectionAudit(Array.AsReadOnly(audit.ToArray()),Boundary);
        Near(projection.GeneratorHeatKwh,result.Plants.Where(p=>p.C4EmissionHours is not null)
            .Sum(p=>p.DeliveredHeatingKilowattHours),"043");
        Near(projection.CarrierInputKwh,result.Plants.Where(p=>p.C4EmissionHours is not null)
            .Sum(p=>p.GeneratorCarrierInputKilowattHours),"044");
        return projection;
    }
}
