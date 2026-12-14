using System.Globalization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit physical-only independent direct electric DHW authoring. No
/// heating nameplate or H5056 definition is copied. Monthly admission is HOLD.</summary>
public static class IndependentDhwSystems
{
    public const string Mode="INDEPENDENT_ELECTRIC_PHYSICAL";
    public const string Source="ZONE_MANAGER:REF15B3HF5:INDEPENDENT_ELECTRIC";
    public static DhwTankSource.DirectDemand Parse(string text)
    {
        var f=text.Split(';',StringSplitOptions.TrimEntries);
        if(f.Length!=9)throw new ArgumentException("Independent DHW: ID; nominal kW; available kW; efficiency; cold C; outlet C; density kg/L; cp kWh/(kg K); AUTO or 24 litres.");
        double N(string s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:throw new ArgumentException("Finite invariant-decimal values required.");
        var rated=N(f[1]);var available=N(f[2]);var efficiency=N(f[3]);
        var g=new EawUniversalGenerator(f[0],H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,rated,available,available,null,null,efficiency,null,null,null,null,false,true,Source);
        Validate(g);
        return DhwAuthoring.Parse(string.Join(";",f.Skip(4))) with{IndependentGenerator=g};
    }
    public static void Validate(EawUniversalGenerator g)
    {
        if(string.IsNullOrWhiteSpace(g.Id)||g.Id.Any(c=>!(char.IsLetterOrDigit(c)||c is '-' or '_'))||g.Kind!=H5056GeneratorKind.DirectElectric||g.Carrier!=H5056EnergyCarrier.Electricity||g.ServesHeating||!g.ServesDhw||g.Provenance!=Source||g.RatedThermalPowerKilowatts is not {} rated||g.DeclaredAvailablePowerAtDesignPointKilowatts is not {} cap||g.AbsoluteThermalPowerLimitKilowatts!=cap||g.ConversionEfficiency is not {} eta||!double.IsFinite(rated)||!double.IsFinite(cap)||!double.IsFinite(eta)||rated<=0||cap<=0||cap>rated||eta<=0||eta>1||g.MinimumModulationFraction is not null||g.ThermodynamicQualityFactor is not null||g.HeatPumpFamily is not null||g.MinimumSourceOperatingTemperatureCelsius is not null||g.MaximumSinkOperatingTemperatureCelsius is not null||g.En15316Part4Boiler is not null||g.En15316Part42HeatPump is not null)
            throw DhwTankSource.Hold("invalid independent electric DHW generator or missing distinct physical rating");
    }
    internal static EawUniversalGenerationPlant Plant(EawUniversalGenerator g)
    {Validate(g);return new(new[]{g},new("Single",g.Id,null,null,null),Source);}
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,string text)
    {
        var direct=Parse(text);var g=direct.IndependentGenerator!;
        if(plan.IsPlaceholder||DhwOwnership.Resolve(plan)?.Mode!="NOT_INSTALLED"||plan.Systems is not {} s||s.Heating.Count!=1||s.Heating[0].Data is not {} h||h.ResolvedGenerationPlant is not {} heating||h.Storage is not null||h.ResolvedHourlyStorage is not null||heating.Generators.Any(x=>x.Id==g.Id||x.ServesDhw)||CanonicalEquipment.Resolve(plan).Assets.Any(a=>a.Id==g.Id)||PhysicalGraphExecution.Select(plan)!=PhysicalGraphExecution.Route.None||plan.HebStudy is not null)
            throw DhwTankSource.Hold("independent electric DHW requires an unambiguous ordinary heating-only base and distinct generator ID");
        DhwServiceScope.Validate(plan,h);
        var generator=new EawHeatGeneratorData(g.Kind,g.Carrier,g.RatedThermalPowerKilowatts,false,g.Id,null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,Source){MaximumAvailableThermalPowerKilowatts=g.DeclaredAvailablePowerAtDesignPointKilowatts,AbsoluteThermalPowerLimitKilowatts=g.AbsoluteThermalPowerLimitKilowatts,DeclaredHeatConversionEfficiency=g.ConversionEfficiency};
        var d=new EawDhwSystemData(h.ZoneIds,null,null,generator,false,true,Source){ResolvedHourlyDirectDhw=direct};
        var next=s with{Dhw=new[]{new EawDhwSystem("Independent direct electric DHW",EawFingerprint.Of(d),false){Data=d}}};
        _=DhwTankSource.ResolveDirect(next,h);
        return plan with{Systems=next,DefaultDhwServiceMode=Mode,ValueFingerprint=EawFingerprint.Of(new{Base=plan.ValueFingerprint,Independent=direct})};
    }
}
