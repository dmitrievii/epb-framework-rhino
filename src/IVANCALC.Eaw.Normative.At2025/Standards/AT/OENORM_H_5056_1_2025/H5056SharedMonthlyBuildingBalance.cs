using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using J = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using B = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBoiler;
using K = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>REF9K: bind shared equipment identities from the existing building ownership
/// projection, materialize zone inputs from resolved monthly period receipts, and settle HEB.
/// Only the REF9J topology at a common, already resolved operating period is supported.
/// This is a downstream numerical seam, not user-authored energy, nor national admission.</summary>
public static class H5056SharedMonthlyBuildingBalance
{
    public sealed record ComponentBoundary(IReadOnlyList<J.Share> Shares,ZoneId? HeatRecipient,string Source);
    public sealed record CommonPhysical(H5056HeatingDistributionInput HeatingNetwork,double MainLengthMetres,double RiserLengthMetres,
        H5056DhwLossInput DhwNetwork,ComponentBoundary HeatingCircuit,ComponentBoundary DhwCircuit,ComponentBoundary DhwStorage);
    // Local losses and auxiliary electricity must come from local-only component operators.
    // In particular no common equipment, pre-balance DHW recovery or common pump receipt is repeated here.
    public sealed record ZoneLocal(H5056ZoneHeatingPeriodResult Period,double GrossArea,double ReferenceArea,
        H5056HeatingEmissionInput Emission,MonthlyValues<EnergyKWh> HeatingDistribution,MonthlyValues<EnergyKWh> ConditionedHeatingDistribution,
        MonthlyValues<EnergyKWh> DhwEmission,MonthlyValues<EnergyKWh> DhwDistribution,MonthlyValues<EnergyKWh> RecoverableDhw,
        MonthlyValues<EnergyKWh> LocalAuxiliary,string Source);
    public sealed record Operation(IReadOnlyList<double> UsageDays,double DailyHeatingHours,double DailyDhwOperatingHours,
        double DailyDhwWhPerSquareMetre,double ConditionedTemperatureCelsius,double DhwStorageMeanCelsius,
        IReadOnlyList<double> DhwPipeMeanCelsius,IReadOnlyList<double> HeatingPumpHours,double HigherToLowerHeatingValueFactor,string Source)
    { public H5056ActualHeatingServiceRating? HeatingPumpRating {get;init;} }
    public sealed record Bound(string BuildingId,string PlantId,string GeneratorId,ClimateBasis Climate,B.Timebase Timebase,
        J.PhysicalInput Physical,IReadOnlyList<J.ZoneThermal> Zones);
    public sealed record Result(Bound Boundary,J.Result Components,MonthlyValues<EnergyKWh> HeatingFuel,
        MonthlyValues<EnergyKWh> DhwFuel,MonthlyValues<EnergyKWh> Auxiliary,MonthlyValues<EnergyKWh> Heb)
    {
        public double AnnualHeb=>K.Eq13AnnualHeatingEnergyDemand(Heb.ToArray());
        public bool StatutoryAdmission=>false;
    }
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    private static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF9K-HOLD: "+detail);}
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool P(double x)=>N(x)&&x>0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static IReadOnlyList<double> Freeze(IEnumerable<double> x)=>Array.AsReadOnly(x.ToArray());
    private static bool Same(IEnumerable<string> a,IEnumerable<string> b)=>a.ToHashSet(StringComparer.Ordinal).SetEquals(b);

    public sealed record Topology(EawBuildingEquipmentView Plant,EawBuildingEquipmentView Generator,
        EawBuildingEquipmentView HeatingCircuit,EawBuildingEquipmentView DhwCircuit,EawBuildingEquipmentView Storage);
    // Common thermal network identity. The boiler compatibility view and
    // resolved generator/dispatch graph both supply this same physical boundary.
    // No energy vectors or assumed ratings enter through it.
    internal sealed record NetworkIdentity(string PlantId,string GeneratorId,string HeatingCircuitId,
        string DhwCircuitId,string DhwStorageId,IReadOnlyList<ZoneId> Zones,string? HeatingBufferId=null);
    internal static NetworkIdentity Identify(Topology t,IReadOnlyList<ZoneId> zones)
        =>new(t.Plant.Id,t.Generator.Id,t.HeatingCircuit.Id,t.DhwCircuit.Id,t.Storage.Id,
            Array.AsReadOnly(zones.ToArray()));

    // Same ownership guard for pre- and post-balance; no independent zone equipment loop.
    public static Topology ResolveTopology(EawBuildingOwnershipView owner,string buildingId,IReadOnlyList<ZoneId> zoneIds)
    {
        // One physical plant can serve any nonempty zone roster. Exact
        // physical membership and service connections, not zone count,
        // determine whether the common equipment operator is applicable.
        Require(!owner.HasOwnershipConflicts&&Text(buildingId)&&zoneIds.Count>0,"valid nonempty plant zone ownership required");
        var equipment=owner.BuildingEquipment.Where(e=>e.BuildingId==buildingId).ToArray();
        var both=EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater;
        // Narrow topology: entire building served by one common plant, no unaccounted other equipment.
        Require(equipment.Length==5&&equipment.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()==5,"exactly one plant, generator, two circuits and one store required");
        EawBuildingEquipmentView One(string kind,EawTechnicalService service)
        {
            var rows=equipment.Where(e=>e.Kind==kind&&e.Services==service).ToArray();
            Require(rows.Length==1&&Text(rows[0].Id)&&Text(rows[0].SourceId),"missing or ambiguous "+kind+" / "+service);
            return rows[0];
        }
        var plant=One("Plant",both);var gen=One("Generator",both);var hc=One("DistributionCircuit",EawTechnicalService.SpaceHeating);
        var dc=One("DistributionCircuit",EawTechnicalService.DomesticHotWater);var store=One("Storage",EawTechnicalService.DomesticHotWater);
        var ids=zoneIds.Select(z=>z.Value).ToArray();
        Require(ids.All(Text)&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length&&equipment.All(e=>e.PlantIds.Count==1&&e.PlantIds[0]==plant.Id&&Same(e.ServedZoneIds,ids)),"building component roster mismatch");
        Require(owner.ZoneEmitters.Count==2*ids.Length&&owner.ZoneEmitters.Select(e=>e.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(ids),"foreign, duplicate or missing zone service paths");
        foreach(var id in ids)
        {
            var paths=owner.ZoneEmitters.Where(e=>e.ZoneId==id).ToArray();
            Require(paths.Length==2&&paths.All(e=>e.PathState==EawResolvedPathState.Complete&&e.PlantIds.Count==1&&e.PlantIds[0]==plant.Id&&e.GeneratorIds.Count==1&&e.GeneratorIds[0]==gen.Id),"exclusive complete service paths required");
            Require(paths.Count(e=>e.Service==EawTechnicalService.SpaceHeating&&e.CircuitIds.Count==1&&e.CircuitIds[0]==hc.Id&&e.StorageIds.Count==0)==1&&
                paths.Count(e=>e.Service==EawTechnicalService.DomesticHotWater&&e.CircuitIds.Count==1&&e.CircuitIds[0]==dc.Id&&e.StorageIds.Count==1&&e.StorageIds[0]==store.Id)==1,"heating/DHW path topology mismatch");
        }
        return new(plant,gen,hc,dc,store);
    }

    public static Bound Bind(EawBuildingOwnershipView owner,string buildingId,CommonPhysical physical,Operation op,IReadOnlyList<ZoneLocal> local,bool localDhwOutlets=false)
    {
        ArgumentNullException.ThrowIfNull(owner);ArgumentNullException.ThrowIfNull(physical);ArgumentNullException.ThrowIfNull(op);ArgumentNullException.ThrowIfNull(local);
        Require(Text(op.Source),"missing operation source");
        var ids=local.Select(z=>z.Period.ZoneId).ToArray();
        return BindNetwork(buildingId,Identify(ResolveTopology(owner,buildingId,ids),ids),physical,op,local,localDhwOutlets);
    }

    // One period-to-network materializer for all graph-authenticated generators.
    // The upstream building/period solver is not repeated by individual plants.
    internal static Bound BindNetwork(string buildingId,NetworkIdentity topology,CommonPhysical physical,
        Operation op,IReadOnlyList<ZoneLocal> local,bool localDhwOutlets,J.HeatingBuffer? buffer=null)
    {
        Require(Text(buildingId)&&Text(op.Source)&&local.Count>0&&
            local.Count==topology.Zones.Count&&local.Select(z=>z.Period.ZoneId).Distinct().Count()==local.Count&&
            local.Select(z=>z.Period.ZoneId).ToHashSet().SetEquals(topology.Zones)&&
            topology.HeatingBufferId==buffer?.Boundary.Id,"exact physical network period roster and buffer identity required");
        var first=local[0].Period;
        Require(Enum.IsDefined(first.ClimateBasis)&&local.All(z=>z.Period.ClimateBasis==first.ClimateBasis&&z.Period.ExecutableHeatingPeriodClosed&&z.Period.Months.Count==12&&Text(z.Period.SourceNote)&&Text(z.Source)&&P(z.GrossArea)&&P(z.ReferenceArea)&&z.GrossArea>=z.ReferenceArea&&Text(z.Emission.Source)),"missing resolved zone period or local equipment provenance");
        Require(op.UsageDays.Count==12&&op.UsageDays.Select((d,m)=>N(d)&&d<=Days[m]).All(x=>x)&&N(op.DailyDhwWhPerSquareMetre)&&P(op.DailyHeatingHours)&&op.DailyHeatingHours<=24,"invalid common usage schedule");
        Require(physical.HeatingNetwork.CircuitControlMode==H5056HeatingCircuitControlMode.Constant&&physical.HeatingNetwork.DesignFlowTemperatureCelsius>physical.HeatingNetwork.DesignReturnTemperatureCelsius&&physical.DhwNetwork.StorageVolumeLitres is >0,"constant heating circuit and explicit tank volume required");
        var heatingDays=first.MonthlyHeatingDays!;var outdoor=first.Months.Select(m=>m.MonthlyMeanOutdoorTemperatureCelsius).ToArray();
        var zones=new List<J.ZoneThermal>();
        foreach(var z in local)
        {
            var p=z.Period;var f=p.MonthlyHeatingFractions!;var d=p.MonthlyHeatingDays!;
            Require(z.Emission.EmitterType==physical.HeatingNetwork.EmitterType&&z.Emission.EmitterType is H5056EmitterType.RadiatorOrIndividualHeater or H5056EmitterType.SurfaceHeating,"unsupported or inconsistent emitter type");
            Require(z.LocalAuxiliary.ToArray().All(N),"invalid local auxiliary receipt");
            for(int m=0;m<12;m++)
            {
                var r=p.Months[m];
                Require(r.MonthNumber==m+1&&r.CalendarDays==Days[m]&&N(d[m])&&d[m]<=Days[m]&&Near(d[m],heatingDays[m])&&N(f[m])&&f[m]<=1&&Near(r.MonthlyMeanOutdoorTemperatureCelsius,outdoor[m])&&double.IsFinite(r.HeatTransferHeatingKilowattHours)&&double.IsFinite(r.BaseHeatGainsHeatingKilowattHours)&&r.NumericalParameterHeating is double a&&P(a),"different or incomplete monthly period / climate; no inferred common runtime");
                // The old full solver clamps the period-weighted transfer and base gains before utilization.
                // A signed unweighted month contributes exactly zero when fH is zero.
                // Preserve the hold for any active signed thermal boundary.
                Require(f[m]==0||(r.HeatTransferHeatingKilowattHours>=0&&r.BaseHeatGainsHeatingKilowattHours>=0),"signed active monthly thermal boundary unsupported");
            }
            var specific=H5056HeatingEmissionCatalog.SpecificLossWattsPerSquareMetre(z.Emission.RoomControlType, z.Emission.EmitterType, z.Emission.HeatingCostAccountingType);
            zones.Add(new(p.ZoneId,V(m=>p.Months[m].HeatTransferHeatingKilowattHours*f[m]),V(m=>p.Months[m].BaseHeatGainsHeatingKilowattHours*f[m]),
                Freeze(p.Months.Select(m=>m.NumericalParameterHeating!.Value)),V(m=>K.Eq64MonthlyHeatingEmissionLoss(specific,d[m],op.DailyHeatingHours,z.ReferenceArea)),z.HeatingDistribution,z.ConditionedHeatingDistribution,
                V(m=>K.Eq8MonthlyUsefulDhw(op.DailyDhwWhPerSquareMetre,z.GrossArea,op.UsageDays[m])),z.DhwEmission,z.DhwDistribution,z.RecoverableDhw));
        }
        var bf=local.Sum(z=>z.ReferenceArea);var bgf=local.Sum(z=>z.GrossArea);
        var mean=K.Eq2MeanHeatingCircuitTemperature(physical.HeatingNetwork.DesignFlowTemperatureCelsius,physical.HeatingNetwork.DesignReturnTemperatureCelsius);
        var time=new B.Timebase(Freeze(heatingDays),Freeze(op.UsageDays),op.DailyHeatingHours,Freeze(Enumerable.Repeat(mean,12)),Freeze(outdoor),Freeze(op.DhwPipeMeanCelsius),bf,op.DailyDhwWhPerSquareMetre,op.ConditionedTemperatureCelsius,op.DhwStorageMeanCelsius,physical.DhwNetwork.StorageVolumeLitres!.Value,op.HigherToLowerHeatingValueFactor,op.Source);
        J.Component BindComponent(string id,ComponentBoundary c)=>new(id,Array.AsReadOnly(c.Shares.ToArray()),c.HeatRecipient,c.Source);
        var input=new J.PhysicalInput(physical.HeatingNetwork,physical.MainLengthMetres,physical.RiserLengthMetres,physical.DhwNetwork,bgf,op.DailyDhwOperatingHours,Freeze(op.HeatingPumpHours),BindComponent(topology.HeatingCircuitId,physical.HeatingCircuit),BindComponent(topology.DhwCircuitId,physical.DhwCircuit),BindComponent(topology.DhwStorageId,physical.DhwStorage)){HeatingPumpRating=op.HeatingPumpRating,LocalDhwOutlets=localDhwOutlets,Buffer=buffer};
        return new(buildingId,topology.PlantId,topology.GeneratorId,first.ClimateBasis,time,input,zones.AsReadOnly());
    }

    public static Result Calculate(EawBuildingOwnershipView ownership,string buildingId,H5056HeatingGenerationInput generator,H5056AuxiliaryEnergyInput auxiliary,CommonPhysical physical,Operation operation,IReadOnlyList<ZoneLocal> local,bool localDhwOutlets=false)
    {
        var boundary=Bind(ownership,buildingId,physical,operation,local,localDhwOutlets);
        var r=J.Calculate(ownership,boundary.BuildingId,boundary.PlantId,boundary.GeneratorId,boundary.Climate,generator,auxiliary,boundary.Timebase,boundary.Physical,boundary.Zones);
        var s=r.Settlement;
        // Eq.15/16: losses of common generation are posted once, after service inlet settlement.
        // Verify the final service calculation independently from the already clamped inlet.
        // An inlet that was clipped before generation could otherwise hide a negative residual.
        var heating=V(m=>{
            var transfer=boundary.Zones.Sum(z=>z.Transfer[m]);
            var losses=boundary.Zones.Sum(z=>z.HeatingEmission[m]+z.LocalHeatingDistribution[m])+r.GrossHeatingDistribution[m];
            var utilized=boundary.Zones.Sum(z=>{var b=r.Zones.Single(x=>x.ZoneId==z.ZoneId);return b.Utilization[m]*(z.Gains[m]+b.RecoverableHeating[m]+b.RecoverableDhw[m]);});
            Require(Near(transfer+losses-utilized,s.ZoneInlets.Sum(z=>z.Heating[m])),"clipped heating inlet cannot establish Eq.15 equivalence");
            // Sum individually utilized gains, with eta=1 solely to avoid applying utilization twice.
            return K.Eq15MonthlyHeatingEnergyDemand(transfer,losses+s.HeatingGenerationLoss[m],0,0,0,1,utilized,0,0,0,0);
        });
        var dhw=V(m=>{
            var useful=boundary.Zones.Sum(z=>z.UsefulDhw[m]);
            var losses=boundary.Zones.Sum(z=>z.DhwEmission[m]+z.LocalDhwDistribution[m])+r.DhwDiagnostics.DistributionLosses[m]+r.DhwDiagnostics.StorageLosses[m];
            var circ=s.CommonComponents.Single(c=>c.EquipmentId==boundary.Physical.DhwCircuit.Id).AuxiliaryElectricity[m];
            Require(Near(useful+losses-0.5*circ,s.ZoneInlets.Sum(z=>z.Dhw[m])),"clipped DHW inlet cannot establish Eq.16 equivalence");
            return K.Eq16MonthlyDhwHeatingEnergyDemand(useful,losses+s.DhwGenerationLoss[m],0,0,circ,0);
        });
        var electricity=V(m=>s.CommonAuxiliary[m]+s.GeneratorAuxiliary[m]+local.Sum(z=>z.LocalAuxiliary[m]));
        var heb=V(m=>K.Eq14MonthlyHeatingEnergyDemand(heating[m],dhw[m],electricity[m]));
        return new(boundary,r,heating,dhw,electricity,heb);
    }
}
