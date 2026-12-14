using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Bind the already-resolved Zone Manager heating topology and ISO terminal
/// bounds to WP21. No generator sizing, schedule invention, or hydraulic allocation.
/// This is only the source-qualified, non-J physical route, not national H505x.</summary>
public static class PhysicalPlantMaterializer
{
    public static bool NeedsAutomaticBinding(EawModel model) =>
        model.AuthoringRoute=="HOURLY_EPW" && !model.PhysicalResearchOnly &&
        model.PhysicalEquipmentSnapshot is null &&
        (model.CanonicalHeating || model.NativeEn16798Part7PhysicalAirflowByZoneId.Count>0) &&
        model.Systems is { } s && s.NativeAirNetworks.Count==0 &&
        s.StaticEnvironmentalEquipment is null && s.StaticHydronicEquipment is null && s.PhysicalProfileSources is null &&
        s.HourlyC4HydronicBoundaries.Count==0 &&
        (s.HourlySourceCouplingLinks.Count>0 && s.HourlyEmitterAvailableCapacities.Count==0 ||
         s.HourlySourceCouplingLinks.Count==0 && s.Heating.Any(h=>h.Data?.ResolvedHourlyHeatingCircuit is not null));

    public static EawBuildingSystems Bind(EawBuildingSystems systems,EawIso52016HourlyMaterialization mat)
        => BindCore(systems,mat,false);

    internal static EawBuildingSystems BindCanonicalHeating(EawBuildingSystems systems,EawIso52016HourlyMaterialization mat)
        => BindCore(systems,mat,true);

    private static EawBuildingSystems BindCore(EawBuildingSystems systems,EawIso52016HourlyMaterialization mat,bool allowIndependent)
    {
        if(!mat.IsReady || mat.InputsByZoneId.Count<(allowIndependent?1:2))throw Hold("synchronized zone materialization required");
        var links=systems.HourlySourceCouplingLinks;
        if(links.Count==0)
        {
            var generated=new List<EawSourceLink>();
            for(int i=0;i<systems.Heating.Count;i++)
            {
                var d=systems.Heating[i].Data;
                if(d is null || d.ZoneIds.Count!=1)
                    throw Hold("shared heating plant requires explicitly authored allocation weights");
                // A sole recipient has exactly one allocation; never invent shared weights.
                generated.Add(new(i,new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(
                    new Dictionary<string,double>(StringComparer.Ordinal){{d.ZoneIds[0].Value,1d}}),
                    "MODEL:REF14C7:EXCLUSIVE_AUTHORED_ZONE_OWNER"));
            }
            links=generated.AsReadOnly();
        }
        var zoneIds=new HashSet<string>(StringComparer.Ordinal);
        var generatorIds=new HashSet<string>(StringComparer.Ordinal);
        var indices=new HashSet<int>();
        foreach(var link in links)
        {
            link.Validate();
            if(!indices.Add(link.HeatingSystemIndex)||link.HeatingSystemIndex>=systems.Heating.Count)
                throw Hold("duplicate or absent heating system owner");
            var d=systems.Heating[link.HeatingSystemIndex].Data;
            if(d?.ResolvedGenerationPlant is not { } plant || d.ResolvedHourlyHeatingCircuit is not { } circuit ||
               (!allowIndependent && d.ResolvedHourlyStorage is not null) || circuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                throw Hold("existing generator, circuit and explicit external UA required; storage is outside this route");
            UniversalGenerationRuntime.Validate(plant);circuit.Validate();
            var tank=allowIndependent && d.ResolvedHourlyStorage is {TankInTank:not null,DhwDemand:not null};
            if(d.ResolvedHourlyStorage is not null && !tank)throw Hold("unqualified storage");
            var direct=allowIndependent && DhwTankSource.ResolveDirect(systems,d) is not null;
            if(plant.Generators.Any(g=>(g.ServesDhw&&!tank&&!direct)||!g.ServesHeating||!generatorIds.Add(g.Id)))
                throw Hold("ambiguous generator ID, non-heating or shared DHW owner");
            if(!d.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(link.AllocationWeights.Keys)||
               link.AllocationWeights.Keys.Any(z=>!zoneIds.Add(z)||!mat.InputsByZoneId.ContainsKey(z)))
                throw Hold("zone owner mismatch or duplicate");
        }
        if(indices.Count!=systems.Heating.Count||!zoneIds.SetEquals(mat.InputsByZoneId.Keys))
            throw Hold("not all authored heating groups and zones covered");
        var schedules=systems.HourlyEmitterAvailableCapacities;
        if(schedules.Count==0)
        {
            // These are numerical terminal bounds, not generator nameplates or
            // measured availability. Existing ISO profile owns thermostat timing.
            schedules=Array.AsReadOnly(mat.InputsByZoneId.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>
                new EawHourlyEmitterCapacitySchedule(p.Key,"MODEL:REF14C7:RESOLVED_ISO_TERMINAL_BOUND",
                    Array.AsReadOnly(Enumerable.Repeat(p.Value.Zone.MaximumHeatingPowerWatts,p.Value.Boundary.Count).ToArray()),
                    Array.AsReadOnly(Enumerable.Repeat(p.Value.Zone.MaximumCoolingPowerWatts,p.Value.Boundary.Count).ToArray()))).ToArray());
        }
        else if(schedules.Count!=zoneIds.Count||!schedules.Select(s=>s.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(zoneIds))
            throw Hold("partial explicit terminal schedule cannot be filled or overridden");
        return systems with {HourlySourceCouplingLinks=links,HourlyEmitterAvailableCapacities=schedules};
    }
    private static InvalidOperationException Hold(string detail)=>new("REF14C7-MATERIALIZATION-HOLD: "+detail);
}
