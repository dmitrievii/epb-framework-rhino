using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Scoped accepted-hour coupling of the existing two-mass tank operator.
/// The same frozen pre-hour state is used for capacity probing and accepted load.
/// No direct potable generation or post-solve dispatch is admitted.</summary>
public static class DhwTankSource
{
    public sealed record TankHour(string StorageId,double DrawLitres,
        double RequiredDhwKwh,TankInTankRuntime.State StartState,
        TankInTankRuntime.StepResult Result)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwStorageRecovery.Receipt? Recovery {get;init;}
    }

    public sealed record DirectDemand(EawHourlyDhwDemand Demand,double DensityKgPerL,double SpecificHeatKwhPerKgKelvin)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwPotablePipe.Boundary? Pipe {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwCirculation.Boundary? Circulation {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwHeatRecovery.Boundary? Recovery {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public EawUniversalGenerator? IndependentGenerator {get;init;}
        public double NeedKwh(double litres)=>litres*DensityKgPerL*SpecificHeatKwhPerKgKelvin*(Demand.RequiredOutletCelsius-Demand.ColdInletCelsius);
        public void Validate()
        {
            Demand.Validate();
            if(IndependentGenerator is {} g)
            {
                IndependentDhwSystems.Validate(g);
                if(Pipe is not null||Circulation is not null||Recovery is not null)throw Hold("independent electric DHW currently supports direct outlet only");
            }
            if(Recovery is {} recovery){if(Pipe is null)throw Hold("recoverable heat requires a declared pipe");DhwHeatRecovery.Validate(recovery);}
            if(Pipe is {} pipe)DhwPotablePipe.Validate(pipe,Demand.RequiredOutletCelsius);
            if(Circulation is {} circ){if(Pipe is null)throw Hold("circulation requires explicit separate draw branch");DhwCirculation.Validate(circ);}
            if(!double.IsFinite(DensityKgPerL)||DensityKgPerL<=0||!double.IsFinite(SpecificHeatKwhPerKgKelvin)||SpecificHeatKwhPerKgKelvin<=0||!double.IsFinite(NeedKwh(1))||NeedKwh(1)<=0||
               (Demand.Provenance==DhwAuthoring.AutoSource ? Demand.AuthoredLitresPerStep is not null :
               Demand.AuthoredLitresPerStep is not {Count:24} && Demand.AuthoredLitresPerStep is not {Count:8760} && Demand.AuthoredLitresPerStep is not {Count:8784}))
                throw Hold("direct DHW requires explicit water properties and an authored or selected profile draw calendar");
        }
    }
    public sealed record DirectHour(double DrawLitres,double RequiredDhwKwh,double DeliveredDhwKwh,double UnmetDhwKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwPotablePipe.Receipt? Pipe {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwCirculation.Receipt? Circulation {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public DhwHeatRecovery.Receipt? Recovery {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? IndependentGeneratorId {get;init;}
    }
    internal static DirectDemand? ResolveDirect(EawBuildingSystems s,EawHeatingSystemData heating)
    {
        if(s.PhysicalAhuDhwConnections is not null)return SharedDhw.Resolve(s,heating);
        var ids=heating.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal);
        var candidates=s.Dhw.Where(x=>!x.IsPlaceholder&&x.Data?.ResolvedHourlyDirectDhw is not null).Select(x=>x.Data!).ToArray();
        if(candidates.Length==0)return null;
        if(candidates.Length==1&&candidates[0].ResolvedHourlyDirectDhw is {IndependentGenerator:{} independent} separate)
        {
            var d0=candidates[0];separate.Validate();
            if(s.Heating.Count!=1||s.Dhw.Count(x=>!x.IsPlaceholder&&x.Data is not null)!=1||!ids.SetEquals(d0.ZoneIds.Select(z=>z.Value))||d0.Circulation||d0.Storage is not null||heating.Storage is not null||heating.ResolvedHourlyStorage is not null||heating.Dhw is not null||heating.ResolvedGenerationPlant is not {} plant||plant.Generators.Any(g=>g.ServesDhw||g.Id==independent.Id)||d0.Generator.TypeId!=independent.Id||d0.Generator.GeneratorKind!=independent.Kind||d0.Generator.EnergyCarrier!=independent.Carrier||d0.Generator.RatedPowerKilowatts!=independent.RatedThermalPowerKilowatts||d0.Generator.MaximumAvailableThermalPowerKilowatts!=independent.DeclaredAvailablePowerAtDesignPointKilowatts||d0.Generator.AbsoluteThermalPowerLimitKilowatts!=independent.AbsoluteThermalPowerLimitKilowatts||d0.Generator.DeclaredHeatConversionEfficiency!=independent.ConversionEfficiency)
                throw Hold("independent DHW physical identity or service conflict");
            return separate;
        }
        if(s.Heating.Count!=1||candidates.Length!=1||s.Dhw.Count(x=>!x.IsPlaceholder&&x.Data is not null)!=1||
           !ids.SetEquals(candidates[0].ZoneIds.Select(z=>z.Value))||candidates[0].Circulation!=(candidates[0].ResolvedHourlyDirectDhw!.Circulation is not null)||candidates[0].Storage is not null||heating.Storage is not null||heating.ResolvedHourlyStorage is not null||heating.Dhw is not null||
           BuildingModelComponentRuntime.GeneratorIdentity(heating.Generator)!=BuildingModelComponentRuntime.GeneratorIdentity(candidates[0].Generator)||
           heating.ResolvedGenerationPlant?.Generators.Any(g=>g.ServesDhw&&g.ServesHeating)!=true)
            throw Hold("direct DHW owner, topology or circulation conflict");
        var d=candidates[0].ResolvedHourlyDirectDhw!;d.Validate();return d;
    }
    public static DhwOwnership.BoundTank Validate(EawZoneAssignmentPlan plan)
    {
        var b=DhwOwnership.BindTank(plan);
        if(b.Dhw.ResolvedHourlyDirectDhw is not null)throw Hold("competing direct DHW source");
        if(b.Dhw.Circulation)throw Hold("potable circulation not coupled");
        if(b.Storage.ZoneHeatRecovery is {} recovery)
        {
            if(b.Heating.Storage!.LocationId!="Conditioned" || !b.Heating.ZoneIds.Any(z=>z.Value==recovery.ZoneId))
                throw Hold("storage recovery requires matching conditioned location and served zone");
        }
        else if(b.Heating.Storage!.LocationId!="Unconditioned" && b.Storage.Physical.StandbyUaWattsPerKelvin!=0)
            throw Hold("conditioned storage gains require same-hour room feedback");
        if(b.Storage.DhwDemand!.AuthoredLitresPerStep is not {Count:24} &&
           b.Storage.DhwDemand.AuthoredLitresPerStep is not {Count:8760} &&
           b.Storage.DhwDemand.AuthoredLitresPerStep is not {Count:8784})
            throw Hold("explicit daily or annual potable draw required");
        return b;
    }
    internal static double[] DrawCalendar(EawResolvedHourlyStorage storage,EawIso52016HourlyMaterialization mat,
        IEnumerable<string> zoneIds)
    {
        return DrawCalendar(storage.DhwDemand??throw Hold("missing potable demand"),mat,zoneIds);
    }
    internal static double[] DrawCalendar(EawHourlyDhwDemand d,EawIso52016HourlyMaterialization mat,IEnumerable<string> zoneIds)
    {
        d.Validate();
        var a=d.AuthoredLitresPerStep??throw Hold("missing authored potable demand");
        var first=mat.InputsByZoneId.Values.First();var n=first.Boundary.Count;
        var init=first.InitializationHours;var annual=first.AnnualHours;
        var clock=zoneIds.Select(z=>mat.OperatingStatesByZoneId[z]).ToArray();
        if(clock.Length==0||clock.Any(c=>c.Count!=n)||a.Count!=24&&a.Count!=annual||init+annual!=n)
            throw Hold("potable draw calendar mismatch");
        var result=new double[n];
        for(int i=0;i<n;i++)
        {
            var h=clock[0][i].SourceHour1To24;
            if(h<1||h>24||clock.Any(c=>c[i].SourceHour1To24!=h))throw Hold("potable local clock mismatch");
            var j=(i-init+annual)%annual;
            if(a.Count!=24 && clock[0][init+j].SourceHour1To24!=h)throw Hold("annual draw initialization clock mismatch");
            result[i]=a.Count==24?a[h-1]:a[j];
        }
        return result;
    }
    internal static InvalidOperationException Hold(string message)=>new("REF15B3-HF1-HOLD: "+message);
}
