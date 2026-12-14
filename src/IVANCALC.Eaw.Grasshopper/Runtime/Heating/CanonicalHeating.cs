using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.BuildingIntegration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// Common ordinary heating source; specialized monthly plants remain excluded.
public static class CanonicalHeating
{
    const string Local="ZONE_MANAGER_ZONE_EMITTER_CEILING:";
    // AHU owns airflow, not the room terminal rating. Preserve legacy airflow eligibility.
    public static bool EligibleForHeating(EawZoneAssignmentPlan p) => OrdinaryTerminals.Eligible(p) ||
        (!p.IsPlaceholder && !ZoneServiceAuthoring.HasPlant(p) && p.EquipmentAdmissionSnapshot?.HasDraft!=true && p.HebStudy is null && p.InstalledCatalogInputs is null &&
         AhuProfileSources.IsOrdinaryAirOnly(p.Systems) && p.Systems!.NativeAirNetworks.Count>0 && p.Systems.NativeAhus.Count>0);
    public static bool Requested(EawZoneAssignmentPlan? p) => p is not null && EligibleForHeating(p) &&
        p.ZoneHvacLimits.Values.Any(l=>l.HeatingCapSource.StartsWith(Local,StringComparison.Ordinal)) &&
        p.Systems!.Heating.Any(h=>h.Data?.ResolvedHourlyHeatingCircuit is not null);
    public static bool AdmitMonthly(EawZoneAssignmentPlan? p) => Requested(p) && p!.Systems!.PassiveAhuCoupling!=true && !AhuSourceRegistry.Present(p.Systems.PhysicalProfileSources) &&
        p.ZoneHvacLimits.Values.All(l=>l.HeatingInstalled==true && l.HeatingEmitterCapWatts!=0);
    public static void Validate(EawZoneAssignmentPlan p)=>Validate(p,true);
    public static void Validate(EawZoneAssignmentPlan p,bool requireHourlyRating)=>ValidateCore(p,requireHourlyRating,false,false);
    internal static void ValidateMonthly(EawZoneAssignmentPlan p,DhwOwnership.Declaration? dhw)
    {
        if(dhw?.Mode==IndependentDhwSystems.Mode)throw Hold("independent electric physical DHW has no qualified H5056 adapter");
        ValidateCore(p,false,dhw?.Mode=="SHARED_HEATING_GENERATOR",false);
    }
    internal static void ValidateHourly(EawZoneAssignmentPlan p,DhwOwnership.Declaration? dhw)
    {
        var tank=dhw?.Mode=="SHARED_HEATING_GENERATOR" && p.Systems!.Heating.Any(h=>h.Data?.ResolvedHourlyStorage is not null);
        if(tank)DhwTankSource.Validate(p);
        var direct=(dhw?.Mode=="SHARED_HEATING_GENERATOR"||dhw?.Mode==IndependentDhwSystems.Mode) && p.Systems!.Heating.Count==1 && p.Systems.Heating[0].Data is {} hd && DhwTankSource.ResolveDirect(p.Systems,hd) is not null;
        ValidateCore(p,true,tank||direct,tank);
    }
    private static void ValidateCore(EawZoneAssignmentPlan p,bool requireHourlyRating,bool allowMonthlySharedDhw,bool allowTank)
    {
        if(!Requested(p))throw Hold("ordinary explicit terminal and frozen circuit required");
        var c=CanonicalEquipment.Resolve(p);var s=p.Systems!;
        if(s.PassiveAhuCoupling || AhuProfileSources.IsGroupAirOnly(s))
        {
            if(!requireHourlyRating || !AhuProfileSources.IsOrdinaryAirOnly(s) || (!allowMonthlySharedDhw || !HeatingCoil.SupportsSharedDhw(s)) && (s.Dhw.Any(d=>!d.IsPlaceholder) || s.Heating.Any(h=>h.Data?.ResolvedHourlyStorage is not null || h.Data?.Storage is not null || h.Data?.Dhw is not null || h.Data?.ResolvedGenerationPlant?.Generators.Any(g=>g.ServesDhw)==true)))
                throw Hold("HF2D-C requires ordinary hourly air-only plant without DHW/storage");
        }
        if(c.Findings.Count>0)throw Hold(string.Join(";",c.Findings));
        var dx=requireHourlyRating?DirectCooling.Resolve(s):new Dictionary<string,DirectCooling.Unit>();
        var rltOnly=AhuOnlyCoolingBinding.Resolve(s);
        var fc=s.PhysicalFanCoils?.Terminals.Select(t=>t.ZoneId).ToHashSet(StringComparer.Ordinal)??new HashSet<string>(StringComparer.Ordinal);
        if(requireHourlyRating && dx.Values.Any(u=>u.Hydronic is not null&&u.SharedGeneratorCapacityKw is null)&&p.Rows.Select(r=>r.ZoneId).Distinct(StringComparer.Ordinal).Count()!=1)throw Hold("hydronic admission currently requires one zone");
        if(requireHourlyRating && dx.Any(x=>!p.ZoneHvacLimits.TryGetValue(x.Key,out var l)||l.CoolingInstalled!=true||!p.Rows.Any(r=>r.ZoneId==x.Key)))throw Hold("DX zone not explicitly installed");
        if(p.AirTerminalAllocations is {Count:>0} || p.ZoneHvacLimits.Values.Any(l=>l.CoolingCapSource.StartsWith(Local,StringComparison.Ordinal)&&!dx.ContainsKey(l.ZoneId)&&!fc.Contains(l.ZoneId)&&!(rltOnly is not null&&l.CoolingEmitterCapWatts==0&&rltOnly.ServedZones.Contains(l.ZoneId))) ||
            (!requireHourlyRating && s.Cooling.Any(x=>!x.IsPlaceholder&&x.Data is not null)) || (!allowMonthlySharedDhw && s.Dhw.Any(x=>!x.IsPlaceholder&&x.Data is not null)) ||
            s.HourlyEmitterAvailableCapacities.Count>0 || s.HourlyC4HydronicBoundaries.Count>0 || s.FrozenPumps.Count>0 ||
            s.PumpControls.Count>0 || s.PumpRoutings.Count>0 || s.HourlyEmissionAuxiliaryDevices.Count>0)
            throw Hold("competing cooling, airflow, DHW, pump or terminal schedule owner");
        var zones=p.ZoneHvacLimits.Keys.ToHashSet(StringComparer.Ordinal);
        if(zones.Count==0 || !zones.SetEquals(p.Rows.Select(x=>x.ZoneId)) || c.Terminals.Where(t=>t.Service=="Heating").Any(t=>t.State==CanonicalEquipment.RatingState.Unresolved))throw Hold("incomplete terminal ownership");
        var seen=new HashSet<string>(StringComparer.Ordinal);var generators=new HashSet<string>(StringComparer.Ordinal);
        foreach(var h in s.Heating)
        {
            var d=h.Data;
            if(h.IsPlaceholder||d?.ResolvedGenerationPlant is not {} plant||d.ResolvedHourlyHeatingCircuit is not {} circuit||d.Dhw is not null||(!allowTank&&(d.Storage is not null||d.ResolvedHourlyStorage is not null))||circuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                throw Hold("heating-only generator, circuit and known external UA required");
            UniversalGenerationRuntime.Validate(plant);circuit.Validate();
            if(requireHourlyRating && plant.Generators.Any(x=>x.RatedThermalPowerKilowatts is null))throw Hold("explicit nominal generator rating required; legacy monthly auto-sizing is not an hourly nameplate");
            if(plant.Generators.Any(x=>!x.ServesHeating||(!allowMonthlySharedDhw&&x.ServesDhw)||!generators.Add(x.Id)))throw Hold("duplicate generator or shared service");
            if(d.ZoneIds.Count==0||d.ZoneIds.Any(z=>!zones.Contains(z.Value)||!seen.Add(z.Value)))throw Hold("ambiguous heating zone owner");
            var buildings=p.Rows.Where(r=>d.ZoneIds.Any(z=>z.Value==r.ZoneId)).Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).ToArray();
            if(buildings.Length!=1||string.IsNullOrWhiteSpace(buildings[0]))throw Hold("heating circuit must have one explicit building owner");
        }
        if(!seen.SetEquals(zones))throw Hold("incomplete heating roster");
        if(s.HourlySourceCouplingLinks.Count>0)
        {
            var owners=new HashSet<int>();
            foreach(var l in s.HourlySourceCouplingLinks)
            {
                l.Validate();
                if(l.HeatingSystemIndex>=s.Heating.Count||!owners.Add(l.HeatingSystemIndex)||l.SharedHydraulicNetwork is not null||l.EnableThermalFeedback||l.ThermalPipeSections.Count>0||
                   !l.AllocationWeights.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(s.Heating[l.HeatingSystemIndex].Data!.ZoneIds.Select(z=>z.Value)))throw Hold("invalid or competing source link");
            }
            if(owners.Count!=s.Heating.Count)throw Hold("partial plant links");
        }
        if(s.HourlySourceCouplingLinks.Count==0 && s.Heating.Any(h=>h.Data!.ZoneIds.Count!=1))throw Hold("shared plant requires explicitly authored allocation weights");
    }
    public static EawBuildingSystems Bind(EawBuildingSystems s,EawIso52016HourlyMaterialization mat)
    {
        var dx=DirectCooling.Resolve(s);
        var fc=s.PhysicalFanCoils?.Terminals.ToDictionary(t=>t.ZoneId,StringComparer.Ordinal)??new Dictionary<string,FanCoil.Definition>(StringComparer.Ordinal);
        if(fc.Any(t=>!mat.InputsByZoneId.TryGetValue(t.Key,out var i)||i.Zone.MaximumCoolingPowerWatts!=1000*t.Value.RatedCoolingKw||i.Zone.CoolingEmissionConvectiveFraction!=1))throw Hold("fan coil rating or convective emission mismatch");
        if(mat.InputsByZoneId.Any(i=>i.Value.Zone.MaximumCoolingPowerWatts!=0&&!dx.ContainsKey(i.Key)&&!fc.ContainsKey(i.Key))||dx.Keys.Any(z=>!mat.InputsByZoneId.ContainsKey(z)))throw Hold("cooling power owner not admitted");
        // The reused full-load dispatcher does not consume product-map / cycling contracts.
        // Do not accept those properties and silently run a different calculation.
        foreach(var h in s.Heating)
        {
            var plant=h.Data?.ResolvedGenerationPlant??throw Hold("missing frozen generator plant");
            if(plant.Control.DispatchPriority!="PrimaryFirst" || plant.Generators.Any(g=>g.En15316Part4Boiler is not null ||
               g.En15316Part42HeatPump is not null || g.MinimumModulationFraction is not null))
                throw Hold("explicit product performance, modulation or non-primary dispatch priority requires its qualified hourly operator");
        }
        return PhysicalPlantMaterializer.BindCanonicalHeating(s,mat);
    }
    static InvalidOperationException Hold(string message)=>new("REF15B2-HEATING-HOLD: "+message);
}
