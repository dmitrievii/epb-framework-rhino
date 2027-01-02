using IVANCALC.Eaw.Grasshopper.Runtime.Authoring;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class ZoneAssignmentRuntime
{
    public sealed record Resolution(
        IReadOnlyList<Components.EawZoneIndoorConditionsAssignment> IndoorConditions,
        EawBuildingSystems Systems,
        EawZoneAssignmentPlan Plan,
        IReadOnlyList<EawDiagnosticEntry> Diagnostics,
        bool Ready);

    private const int DefaultLayer = 0;
    private const int ManagerLayer = 1;
    private const int ExplicitOverrideLayer = 2;

    private sealed record PropertyState<T>(T Value, int Layer, int Priority, string Signature, string Source);

    public static Resolution Resolve(
        BuildingModelSnapshot model,
        EawUseContextDefinition? defaultIndoorConditions,
        EawBuildingSystems defaultSystems,
        EawLightingDefinitionTemplate? defaultLighting,
        IReadOnlyList<EawZoneOverride> overrides,
        IReadOnlyList<EawZoneUseBinding>? useBindings = null,
        IReadOnlyList<EawZoneSystemBinding>? systemBindings = null,
        double? buildingN50Override = null,
        IReadOnlyDictionary<string,UsageProfileOverrides>? zoneProfileOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(defaultSystems);

        var diagnostics = new List<EawDiagnosticEntry>();
        var zones = model.Zones
            .OrderBy(x => x.LevelIndex)
            .ThenBy(x => x.ComponentIndex)
            .ThenBy(x => x.ZoneId, StringComparer.Ordinal)
            .ToArray();
        if (zones.Length == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentNoZones, "Building Model contains no zones."));

        if (defaultIndoorConditions is not null && defaultIndoorConditions.Profile is null && defaultIndoorConditions.OperatingProfile is null)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentDefaultIndoorProfileMissing, "Default Indoor Conditions has neither a source-resolved AT use profile nor an hourly Operating Profile."));

        var use = new Dictionary<string, PropertyState<EawUseContextDefinition>>(StringComparer.Ordinal);
        var lighting = new Dictionary<string, PropertyState<EawLightingDefinitionTemplate?>>(StringComparer.Ordinal);
        var heat = new Dictionary<string, PropertyState<EawZoneServiceSelection>>(StringComparer.Ordinal);
        var cool = new Dictionary<string, PropertyState<EawZoneServiceSelection>>(StringComparer.Ordinal);
        var vent = new Dictionary<string, PropertyState<EawZoneServiceSelection>>(StringComparer.Ordinal);
        var dhwPhysical = new Dictionary<string, PropertyState<EawDhwPhysicalCustomization>>(StringComparer.Ordinal);

        var defaultSelections = defaultSystems.TechnicalSystemSelections;
        foreach (var z in zones)
        {
            if (defaultIndoorConditions is not null)
                use[z.ZoneId] = new(defaultIndoorConditions, DefaultLayer, int.MinValue, UseSignature(defaultIndoorConditions), "Building Default");
            lighting[z.ZoneId] = new(defaultLighting, DefaultLayer, int.MinValue, LightingSignature(defaultLighting), "Building Default");
            if (defaultSelections is not null)
            {
                var h = FromDefault(defaultSelections.Heating);
                var c = FromDefault(defaultSelections.Cooling);
                var v = FromDefault(defaultSelections.Ventilation);
                heat[z.ZoneId] = new(h, DefaultLayer, int.MinValue, h.Signature, "Building Default");
                cool[z.ZoneId] = new(c, DefaultLayer, int.MinValue, c.Signature, "Building Default");
                vent[z.ZoneId] = new(v, DefaultLayer, int.MinValue, v.Signature, "Building Default");
            }
        }

        var known = zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
        var bindings = (useBindings ?? Array.Empty<EawZoneUseBinding>()).Where(x => x is not null).ToArray();
        foreach (var binding in bindings.OrderBy(x => x.FunctionalLabel, StringComparer.Ordinal).ThenBy(x => x.ValueFingerprint, StringComparer.Ordinal))
        {
            if (binding.IsPlaceholder || binding.IndoorConditions is null)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentUseBindingPlaceholder, $"Use Binding '{binding.FunctionalLabel}' is unresolved/placeholder."));
                continue;
            }
            if (!string.Equals(binding.ZoneSet.ModelId, model.ModelId, StringComparison.Ordinal))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentUseBindingModelMismatch, $"Use Binding '{binding.FunctionalLabel}' belongs to model '{binding.ZoneSet.ModelId}', expected '{model.ModelId}'."));
                continue;
            }
            var unknown = binding.ZoneSet.ZoneIds.Where(x => !known.Contains(x)).Distinct(StringComparer.Ordinal).ToArray();
            if (unknown.Length > 0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentUseBindingUnknownZones, $"Use Binding '{binding.FunctionalLabel}' contains unknown ZoneIds [{string.Join(",", unknown)}]."));
            var source = $"Use Binding '{binding.FunctionalLabel}' [{binding.ProviderId}/{binding.ProfileId}{(string.IsNullOrWhiteSpace(binding.ScenarioId) ? string.Empty : "/" + binding.ScenarioId)}]";
            foreach (var zoneId in binding.ZoneSet.ZoneIds.Distinct(StringComparer.Ordinal).Where(known.Contains))
                Apply(use, zoneId, binding.IndoorConditions, ManagerLayer, 0, UseSignature(binding.IndoorConditions), source, "Indoor Conditions", diagnostics);
        }

        var systemLayer = (systemBindings ?? Array.Empty<EawZoneSystemBinding>()).Where(x => x is not null).ToArray();
        foreach (var binding in systemLayer.OrderBy(x => x.Priority).ThenBy(x => x.SystemLabel, StringComparer.Ordinal).ThenBy(x => x.ValueFingerprint, StringComparer.Ordinal))
        {
            if (binding.IsPlaceholder)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentSystemBindingPlaceholder, $"System Binding '{binding.SystemLabel}' is a placeholder."));
                continue;
            }
            if (!string.Equals(binding.ZoneSet.ModelId, model.ModelId, StringComparison.Ordinal))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentSystemBindingModelMismatch, $"System Binding '{binding.SystemLabel}' belongs to model '{binding.ZoneSet.ModelId}', expected '{model.ModelId}'."));
                continue;
            }
            var unknown = binding.ZoneSet.ZoneIds.Where(x => !known.Contains(x)).Distinct(StringComparer.Ordinal).ToArray();
            if (unknown.Length > 0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentSystemBindingUnknownZones, $"System Binding '{binding.SystemLabel}' contains unknown ZoneIds [{string.Join(",", unknown)}]."));
            var source = $"System Set '{binding.SystemLabel}' (priority {binding.Priority})";
            foreach (var zoneId in binding.ZoneSet.ZoneIds.Distinct(StringComparer.Ordinal).Where(known.Contains))
            {
                if (binding.Heating is not null) Apply(heat, zoneId, binding.Heating, ManagerLayer, binding.Priority, binding.Heating.Signature, source, "Heating", diagnostics);
                if (binding.Cooling is not null) Apply(cool, zoneId, binding.Cooling, ManagerLayer, binding.Priority, binding.Cooling.Signature, source, "Cooling", diagnostics);
                if (binding.Ventilation is not null) Apply(vent, zoneId, binding.Ventilation, ManagerLayer, binding.Priority, binding.Ventilation.Signature, source, "Ventilation", diagnostics);
                if (binding.Lighting is not null) Apply(lighting, zoneId, binding.Lighting, ManagerLayer, binding.Priority, LightingSignature(binding.Lighting), source, "Lighting", diagnostics);
                if (binding.DhwPhysical is not null) Apply(dhwPhysical, zoneId, binding.DhwPhysical, ManagerLayer, binding.Priority, EawFingerprint.Of(binding.DhwPhysical), source, "DHW", diagnostics);
            }
        }

        var enabled = (overrides ?? Array.Empty<EawZoneOverride>()).Where(x => x is not null && x.Enabled).ToArray();
        foreach (var ov in enabled.OrderBy(x => x.Priority).ThenBy(x => x.Target.Name, StringComparer.Ordinal).ThenBy(x => x.ValueFingerprint, StringComparer.Ordinal))
        {
            if (ov.IsPlaceholder)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentOverridePlaceholder, $"Zone Override '{ov.Target.Name}' is a placeholder."));
                continue;
            }
            if (!string.Equals(ov.Target.ModelId, model.ModelId, StringComparison.Ordinal))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentOverrideModelMismatch, $"Zone Override target '{ov.Target.Name}' belongs to model '{ov.Target.ModelId}', expected '{model.ModelId}'."));
                continue;
            }
            var target = ov.Target.ZoneIds.Distinct(StringComparer.Ordinal).Where(known.Contains).ToArray();
            var unknown = ov.Target.ZoneIds.Where(x => !known.Contains(x)).Distinct(StringComparer.Ordinal).ToArray();
            if (unknown.Length > 0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentOverrideUnknownZones, $"Zone Override '{ov.Target.Name}' contains unknown ZoneIds [{string.Join(",", unknown)}]."));
            if (target.Length == 0)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.ZoneAssignmentOverrideEmpty, $"Zone Override '{ov.Target.Name}' selects no zones and has no effect."));
                continue;
            }
            var source = $"Zone Override '{ov.Target.Name}' (priority {ov.Priority})";
            foreach (var zoneId in target)
            {
                if (ov.IndoorConditions is not null) Apply(use, zoneId, ov.IndoorConditions, ExplicitOverrideLayer, ov.Priority, UseSignature(ov.IndoorConditions), source, "Indoor Conditions", diagnostics);
                if (ov.Lighting is not null) Apply(lighting, zoneId, ov.Lighting, ExplicitOverrideLayer, ov.Priority, LightingSignature(ov.Lighting), source, "Lighting", diagnostics);
                if (ov.Heating is not null) Apply(heat, zoneId, ov.Heating, ExplicitOverrideLayer, ov.Priority, ov.Heating.Signature, source, "Heating", diagnostics);
                if (ov.Cooling is not null) Apply(cool, zoneId, ov.Cooling, ExplicitOverrideLayer, ov.Priority, ov.Cooling.Signature, source, "Cooling", diagnostics);
                if (ov.Ventilation is not null) Apply(vent, zoneId, ov.Ventilation, ExplicitOverrideLayer, ov.Priority, ov.Ventilation.Signature, source, "Ventilation", diagnostics);
            }
        }

        var uncovered = zones.Where(z => !use.ContainsKey(z.ZoneId)).Select(z => z.ZoneId).ToArray();
        if (uncovered.Length > 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentIndoorConditionsMissing, $"{uncovered.Length} zone(s) have no resolved Indoor Conditions after Use Bindings/Zone Overrides and no Default Indoor Conditions is available: [{string.Join(",", uncovered)}]."));

        var useMap = use.ToDictionary(x => x.Key, x => x.Value.Value, StringComparer.Ordinal);
        if(zoneProfileOverrides is not null)
        {
            foreach(var (id,values) in zoneProfileOverrides)
            {
                if(!useMap.TryGetValue(id,out var inherited))continue;
                try {useMap[id]=IndoorConditionsProviders.ApplyZoneOverrides(inherited,values);}
                catch(Exception ex) when(ex is ArgumentException or InvalidOperationException)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentIndoorProfileMissing,
                        $"Zone '{id}' has incompatible individual usage overrides. {ex.Message}"));
                }
            }
        }
        var explicitUses = zones.Where(z => useMap.ContainsKey(z.ZoneId)).Select(z => new Components.EawZoneIndoorConditionsAssignment(z.ZoneId, useMap[z.ZoneId])).ToArray();

        var baseResolved = SystemPresetMaterializer.Resolve(defaultSystems, model, useMap);
        diagnostics.AddRange(baseResolved.Diagnostics);
        var heatingTouched = systemLayer.Any(x => x.Heating is not null) || enabled.Any(x => x.Heating is not null);
        var coolingTouched = systemLayer.Any(x => x.Cooling is not null) || enabled.Any(x => x.Cooling is not null);
        var ventilationTouched = systemLayer.Any(x => x.Ventilation is not null) || enabled.Any(x => x.Ventilation is not null);
        var lightingTouched = defaultLighting is not null || systemLayer.Any(x => x.Lighting is not null) || enabled.Any(x => x.Lighting is not null);

        IReadOnlyList<EawHeatingSystem> heatingSystems = baseResolved.Systems.Heating;
        IReadOnlyList<EawCoolingSystem> coolingSystems = baseResolved.Systems.Cooling;
        IReadOnlyList<EawVentilation> ventilationSystems = baseResolved.Systems.Ventilation;
        IReadOnlyList<EawRltSystem> rltSystems = baseResolved.Systems.Rlt;

        if (heatingTouched) heatingSystems = MaterializeHeating(model, useMap, heat, systemLayer, diagnostics);
        if (coolingTouched) coolingSystems = MaterializeCooling(model, useMap, cool, systemLayer, diagnostics);
        if (ventilationTouched) (ventilationSystems, rltSystems) = MaterializeVentilation(model, useMap, vent, systemLayer, diagnostics);

        // A declared AHU-only chilled-water circuit must have exactly one matching
        // installed air service; no static fallback or second owner is manufactured.
        foreach(var binding in systemLayer.Where(b=>b.CoolingPhysical?.CoolingEquipment?.RltOnlyBranch is not null))
        {
            var branch=binding.CoolingPhysical!.CoolingEquipment!.RltOnlyBranch!;
            var declared=coolingSystems.Where(x=>x.Data is {} d && d.CoreDefinition.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression && d.CoreDefinition.CoolingTopology==H5058CoolingTopology.RltOnly && d.ZoneIds.Any(z=>binding.ZoneSet.ZoneIds.Contains(z.Value))).ToArray();
            foreach(var installed in declared)
            {
                var d=installed.Data!;
                var air=rltSystems.Where(x=>x.Data is {} r && r.ZoneIds.Any(d.ZoneIds.Contains)).Select(x=>x.Data!).ToArray();
                if(!AhuOnlyCoolingBinding.MatchesAirOwners(d,air,branch.HeatRecoveryPresent))
                    diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuOnlyCoolingOwnerInvalid,"Declared AHU-only cooling needs exact cooling-capable RLT ownership and consistent heat recovery; no alternate cooling circuit is generated."));
            }
        }

        // Building-owned n50 override is applied to the typed airtightness contracts BEFORE Stage-G
        // topology and B8110 numerical materialization. No duplicate per-System-Set n50 copies.
        if(buildingN50Override.HasValue)
        {
            var n50=buildingN50Override.Value;
            if(!double.IsFinite(n50)||n50<=0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AirtightnessInvalid,$"Building n50 override must be finite and >0 1/h, got '{n50}'."));
            else
            {
                var provenance=new ValueProvenance(EvidenceType.UserDeclared,"ZoneManager/Systems/Ventilation/Airflow & Infiltration",Note:$"Building-wide project n50={n50:0.###} 1/h");
                ventilationSystems=ventilationSystems.Select(v=>v.AirTightness is null?v:v with
                {
                    AirTightness=v.AirTightness with{AirChangeRateAt50PascalPerHour=n50,EvidenceType=EvidenceType.UserDeclared,Provenance=provenance},
                    ValueFingerprint=EawFingerprint.Of(new{v.ValueFingerprint,BuildingN50=n50}),
                    Summary=v.Summary+$"; building n50 override={n50:0.###} 1/h"
                }).ToArray();
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AirtightnessResolved,$"Building-level n50={n50:0.###} 1/h applied to {ventilationSystems.Count(x=>x.AirTightness is not null)} typed airtightness definition(s)."));
            }
        }

        IReadOnlyList<EawDhwSystem> dhwSystems = baseResolved.Systems.Dhw;
        if (heatingTouched && defaultSelections?.Dhw.Mode == EawSubsystemAuthoringMode.PresetReference &&
            string.Equals(defaultSelections.Dhw.PresetId, "SHARED_HEATING_GENERATOR", StringComparison.Ordinal))
        {
            dhwSystems = MaterializeDhwSameAsHeating(heatingSystems, useMap.Values.Any(x => x.Profile is not null), diagnostics);
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneAssignmentDhwFollowsHeating, "DHW=SAME_AS_HEATING follows the final resolved per-zone Heating ownership. Each resolved Heating generator owns DHW for exactly the same zone set; no independent DHW generator is invented."));
        }

        if (dhwPhysical.Count > 0)
            dhwSystems = DomesticHotWaterSystemCustomizer.Apply(dhwSystems, heatingSystems,
                dhwPhysical.ToDictionary(x => x.Key, x => x.Value.Value, StringComparer.Ordinal), diagnostics);

        // REF18B: default whole-building district source, not a property hash.
        // Explicit named/overlapping sets and custom/external equipment retain their contracts.
        // Numerical settlement still requires the existing shared ownership guard.
        if (zones.Length > 1 && zones.All(z=>!string.IsNullOrWhiteSpace(z.BuildingId)) &&
            zones.All(z=>model.Buildings.Count(b=>b.BuildingId==z.BuildingId&&b.ZoneIds.Contains(z.ZoneId))==1) &&
            defaultSelections?.Heating is {Mode:EawSubsystemAuthoringMode.PresetReference} &&
            defaultSelections.Dhw is {Mode:EawSubsystemAuthoringMode.PresetReference,PresetId:"SHARED_HEATING_GENERATOR"} &&
            heat.Count==zones.Length && heat.Values.All(h=>h.Priority==int.MinValue && h.Layer!=ExplicitOverrideLayer) &&
            heatingSystems.Count==1 && dhwSystems.Count==1 &&
            heatingSystems[0].Data is {} districtH && dhwSystems[0].Data is {} districtD &&
            districtH.Generator is {GeneratorKind:H5056GeneratorKind.DistrictHeating,EnergyCarrier:H5056EnergyCarrier.DistrictHeat,PhysicalOwnerId:null,Primary:null,Secondary:null,CombinedDhw:true} &&
            districtD.Generator is {PhysicalOwnerId:null} &&
            districtH.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones.Select(z=>z.ZoneId)) &&
            districtD.ZoneIds.ToHashSet().SetEquals(districtH.ZoneIds) &&
            districtH.CoreDefinitions.Count==zones.Length && districtH.CoreDefinitions.All(d=>d.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.DistrictHeating, Fuel:H5056EnergyCarrier.DistrictHeat, IndependentProductionGenerator:false} && d.NativeGeneratorIdentity is null && d.StorageTopology.Count==0 && d.HeatingStorageAuthoring is null) &&
            districtH.Storage is null && districtD.Storage is null &&
            BuildingModelComponentRuntime.GeneratorSpecificationFingerprint(districtH.Generator)==BuildingModelComponentRuntime.GeneratorSpecificationFingerprint(districtD.Generator))
        {
            // The Default System Set is a selection, not a physical district network
            // joining all BuildingCreator buildings. Bind one source per explicit building.
            // Single-building behavior is preserved, including the shared-settlement hold.
            var hs=new List<EawHeatingSystem>();var ws=new List<EawDhwSystem>();
            foreach(var building in zones.GroupBy(z=>z.BuildingId,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal))
            {
                var ownerId="ZONE_MANAGER:DISTRICT:DEFAULT:"+Uri.EscapeDataString(building.Key);
                var ids=building.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
                var h=CanonicalEquipment.BindOwner(districtH,ownerId) with{ZoneIds=districtH.ZoneIds.Where(z=>ids.Contains(z.Value)).ToArray(),CoreDefinitions=districtH.CoreDefinitions.Where(z=>ids.Contains(z.ZoneId.Value)).ToArray()};
                var d=districtD with{Generator=districtD.Generator with{PhysicalOwnerId=ownerId},ZoneIds=districtD.ZoneIds.Where(z=>ids.Contains(z.Value)).ToArray()};
                hs.Add(heatingSystems[0] with{Data=h,ValueFingerprint=EawFingerprint.Of(h)});
                ws.Add(dhwSystems[0] with{Data=d,ValueFingerprint=EawFingerprint.Of(d)});
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.DefaultDistrictOwnerBound,"One default district-heating/DHW building source: "+ownerId+". Shared distribution and MONTHLY settlement are not inferred from this identity."));
            }
            heatingSystems=hs.ToArray();dhwSystems=ws.ToArray();
        }

        // REF18D HF2: the ordinary generic preset already declares automatic
        // per-zone generator sizing (Phase46). Preserve that engineering
        // assumption as independent equipment, not a property-hash shared owner.
        // Never infer independence for district heat or declared shared equipment.
        if (zones.Length > 1 && defaultSelections?.Heating is {Mode:EawSubsystemAuthoringMode.PresetReference} &&
            defaultSelections.Dhw is {Mode:EawSubsystemAuthoringMode.PresetReference,PresetId:"SHARED_HEATING_GENERATOR"} &&
            heat.Count==zones.Length && heat.Values.All(h=>h.Priority==int.MinValue && h.Layer!=ExplicitOverrideLayer) &&
            dhwPhysical.Count==0 && heatingSystems.Count==1 && dhwSystems.Count==1 &&
            heatingSystems[0].Data is {} localH && dhwSystems[0].Data is {} localD &&
            localH.Generator is {PhysicalOwnerId:null,Primary:null,Secondary:null,RatedPowerKilowatts:null,CombinedDhw:true} &&
            localH.Generator.TypeId is "GAS_CONDENSING_BOILER" or "DIRECT_ELECTRIC" &&
            localH.Generator.GeneratorKind is H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.DirectElectric &&
            localD.Generator.PhysicalOwnerId is null && localH.Storage is null && localH.Dhw is null &&
            localH.Distribution is null && localH.Emission is null && localH.ResolvedHourlyHeatingCircuit is null && localH.ResolvedHourlyStorage is null &&
            localD.Storage is null && localD.Distribution is null && localD.AuthoredLossInput is null && localD.ResolvedHourlyDirectDhw is null && !localD.Circulation &&
            localH.ZoneIds.Select(z=>z.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones.Select(z=>z.ZoneId)) &&
            localD.ZoneIds.ToHashSet().SetEquals(localH.ZoneIds) &&
            localH.CoreDefinitions.Count==zones.Length && localH.CoreDefinitions.Select(d=>d.ZoneId).ToHashSet().SetEquals(localH.ZoneIds) &&
            localH.CoreDefinitions.All(d=>d.GeneratorClassification is {IndependentProductionGenerator:true,AutomaticNominalPower:true,NominalPowerKilowatts:null} &&
                d.GeneratorClassification.GeneratorKind==localH.Generator.GeneratorKind && d.GeneratorClassification.Fuel==localH.Generator.EnergyCarrier &&
                d.NativeGeneratorIdentity is null && d.StorageTopology.Count==0 && d.HeatingStorageAuthoring is null && d.HeatingDistributionAuthoring is null && d.DhwTopology is null) &&
            BuildingModelComponentRuntime.GeneratorSpecificationFingerprint(localH.Generator)==BuildingModelComponentRuntime.GeneratorSpecificationFingerprint(localD.Generator))
        {
            // Reuse the canonical bootstrap's existing physical identity. Reject
            // alias collisions and ambiguous paths; never bypass REF9I.
            var bootstrap=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize(heatingDhw:localH.CoreDefinitions);
            var topology=EawTechnicalSystemTopologyResolver.Resolve(bootstrap.Model);
            var paths=topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating&&localH.ZoneIds.Contains(p.ZoneId)).ToArray();
            if(paths.Length==zones.Length && paths.All(p=>p.IsComplete&&p.GeneratorUnitIds.Count==1) &&
               paths.Select(p=>p.ZoneId).ToHashSet().SetEquals(localH.ZoneIds) &&
               paths.Select(p=>p.GeneratorUnitIds[0]).Distinct(StringComparer.Ordinal).Count()==zones.Length)
            {
                var hs=new List<EawHeatingSystem>();var ws=new List<EawDhwSystem>();
                foreach(var path in paths.OrderBy(p=>p.ZoneId.Value,StringComparer.Ordinal))
                {
                    var owner=path.GeneratorUnitIds[0];var z=path.ZoneId;
                    var h=CanonicalEquipment.BindOwner(localH,owner) with{ZoneIds=new[]{z},CoreDefinitions=localH.CoreDefinitions.Where(d=>d.ZoneId==z).ToArray()};
                    var d=localD with{Generator=localD.Generator with{PhysicalOwnerId=owner},ZoneIds=new[]{z}};
                    hs.Add(heatingSystems[0] with{Data=h,ValueFingerprint=EawFingerprint.Of(h)});
                    ws.Add(dhwSystems[0] with{Data=d,ValueFingerprint=EawFingerprint.Of(d)});
                }
                heatingSystems=hs.ToArray();dhwSystems=ws.ToArray();
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.IndependentLocalGeneratorOwnersBound,$"Existing automatic per-zone generator sizing bound to {hs.Count} independent canonical generator IDs. No common building plant inferred."));
            }
        }

        // Template capability is not a connected DHW consumer. Reconcile explicit OFF
        // only for ordinary frozen circuits; preserve shared/active DHW and legacy paths.
        if((defaultSelections?.Dhw.Mode==EawSubsystemAuthoringMode.NotInstalled &&
           !dhwSystems.Any(x=>!x.IsPlaceholder&&x.Data is not null))||
           (dhwSystems.Count>0&&dhwSystems.All(LocalElectricDhwAuthoring.IsDeclared)))
        {
            heatingSystems=heatingSystems.Select(h=>
            {
                if(h.IsPlaceholder||h.Data is not {} d||d.Dhw is not null||d.ResolvedHourlyHeatingCircuit is null||
                   !d.Generator.CombinedDhw||d.Generator.Primary is not null||d.Generator.Secondary is not null||
                   d.Generator.En15316Part4BoilerAuthoring is not null||d.Generator.En15316Part42HeatPumpAuthoring is not null||
                   d.CoreDefinitions.Count==0||d.CoreDefinitions.Any(x=>x.GeneratorClassification?.IndependentProductionGenerator!=true))return h;
                var g=d.Generator with {CombinedDhw=false};
                var data=CanonicalEquipment.BindGenerator(d,g);
                return h with {Data=data,ValueFingerprint=EawFingerprint.Of(data)};
            }).ToArray();
        }
        IReadOnlyList<EawLightingSystem> lightingSystems;
        if (lightingTouched)
        {
            var authoredLighting = MaterializeLighting(model, lighting, diagnostics);
            var authoredZoneIds = authoredLighting.Where(x => x.Definition is not null).Select(x => x.Definition!.H5059.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
            lightingSystems = baseResolved.Systems.Lighting.Where(x => x.Definition is null || !authoredZoneIds.Contains(x.Definition.H5059.ZoneId.Value)).Concat(authoredLighting).ToArray();
        }
        else lightingSystems = baseResolved.Systems.Lighting;

        var zoneSelections = zones.Select(z => new EawZoneSubsystemSelectionSet(
            z.ZoneId,
            heat.TryGetValue(z.ZoneId, out var hsMeta) ? ToSubsystemSelection(hsMeta.Value) : null,
            cool.TryGetValue(z.ZoneId, out var csMeta) ? ToSubsystemSelection(csMeta.Value) : null,
            vent.TryGetValue(z.ZoneId, out var vsMeta) ? ToSubsystemSelection(vsMeta.Value) : null,
            hsMeta?.Source ?? "UNRESOLVED",
            csMeta?.Source ?? "UNRESOLVED",
            vsMeta?.Source ?? "UNRESOLVED")).ToArray();

        var invalid = defaultSystems.IsPlaceholder || diagnostics.Any(IsError);
        var systems = new EawBuildingSystems(
            $"Zone-resolved systems: H={heatingSystems.Count}; C={coolingSystems.Count}; V={ventilationSystems.Count}; RLT={rltSystems.Count}; Lighting={lightingSystems.Count}",
            EawFingerprint.Of(new
            {
                model.ModelId,
                Heating = heatingSystems.Select(x => x.ValueFingerprint).ToArray(),
                Cooling = coolingSystems.Select(x => x.ValueFingerprint).ToArray(),
                Ventilation = ventilationSystems.Select(x => x.ValueFingerprint).ToArray(),
                Rlt = rltSystems.Select(x => x.ValueFingerprint).ToArray(),
                Dhw = dhwSystems.Select(x => x.ValueFingerprint).ToArray(),
                Lighting = lightingSystems.Select(x => x.ValueFingerprint).ToArray(),
                Uses = explicitUses.Select(x => new { x.ZoneId, x.Conditions.ProfileId }).ToArray(),
                ZoneSelections = zoneSelections,
                FingerprintResolvedPhysicalDeviceNodes = baseResolved.Systems.PhysicalDeviceNodes.Select(x=>new {
                    x.DeviceId,x.Owner,x.EquipmentNodeId,x.SystemSetId,x.UnitCount,
                    Zones=x.ZoneIds.ToArray(),x.ScenarioId,x.NormativeComponentPath,x.Source}).ToArray(),
                FingerprintPhysicalHeatBasisPolicy = baseResolved.Systems.PhysicalHeatBasisPolicy,
                FrozenDistrictEnergyNetworks = baseResolved.Systems.FrozenDistrictEnergyNetworks.Select(x=>x.Authoring).ToArray(),
            }), invalid)
        {
            PhysicalDeviceNodes=baseResolved.Systems.PhysicalDeviceNodes,
            PhysicalHeatBasisPolicy=baseResolved.Systems.PhysicalHeatBasisPolicy,
            NativeDeviceBindings=baseResolved.Systems.NativeDeviceBindings,
            DeviceH5050Bindings=baseResolved.Systems.DeviceH5050Bindings,
            FrozenDistrictEnergyNetworks = baseResolved.Systems.FrozenDistrictEnergyNetworks,
            Heating = heatingSystems,
            Cooling = coolingSystems,
            Ventilation = ventilationSystems,
            Rlt = rltSystems,
            Dhw = dhwSystems,
            Lighting = lightingSystems,
            SolarThermal = baseResolved.Systems.SolarThermal,
            Photovoltaic = baseResolved.Systems.Photovoltaic,
            Battery = baseResolved.Systems.Battery,
            Chp = baseResolved.Systems.Chp,
            TechnicalSystemSelections = (!heatingTouched && !coolingTouched && !ventilationTouched) ? defaultSelections : null,
            ZoneSubsystemSelections = zoneSelections,
            PresetManifest = baseResolved.Systems.PresetManifest,
            PreferredThermalBridgeMethod = baseResolved.Systems.PreferredThermalBridgeMethod,
            RequestedThermalBridgePolicy = baseResolved.Systems.RequestedThermalBridgePolicy,
        };

        systems = SystemPresetMaterializer.PreserveBuildingOwnedEquipment(defaultSystems,systems);
        if(AhuSourceRegistry.Present(systems.PhysicalProfileSources))
        {
            try
            {
                systems=AhuNormativeProjection.MaterializeOrdinaryOwners(systems,zones.ToDictionary(z=>z.ZoneId,z=>z.VolumeM3,StringComparer.Ordinal));
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AhuOwnerBranchesMaterialized,"Owner-keyed RLT and ventilation branches materialized before canonical static sealing; national settlement remains open."));
            }
            catch(InvalidOperationException ex){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuOwnerBranchesMaterialized,ex.Message));}
        }


        // Repair4: static DHW/heating/renewables/RLT finalization belongs to authoring.
        // The same Phase43 source-certified materializer is invoked here ONCE. StageC must
        // consume these immutable definitions without constructing independent defaults.
        if (useMap.Count == zones.Length && zones.All(z => useMap.TryGetValue(z.ZoneId, out var u) && u.Profile is not null))
        {
            try
            {
                var cooled = systems.Cooling.Where(c => !c.IsPlaceholder && c.Data is not null)
                    .SelectMany(c => c.Data!.ZoneIds).Select(z => z.Value).ToHashSet(StringComparer.Ordinal);
                var physicalZones = zones.Select(z => new EawUseZone(
                    new ZoneId(z.ZoneId), z.ZoneId,
                    new UsageProfileId(useMap[z.ZoneId].ProfileId), z.FloorAreaM2, z.VolumeM3,
                    ConstructionMassClass.ExplicitHeatCapacity, null,
                    IsHeated: true, IsCooled: cooled.Contains(z.ZoneId))
                {
                    ProfileOverrides = useMap[z.ZoneId].ProfileOverrides
                }).ToArray();
                var ventilationDefinitions = systems.Ventilation
                    .Where(v => !v.IsPlaceholder && v.CoreVentilation is not null)
                    .Select(v => v.CoreVentilation!).ToArray();
                var mixed = useMap.Values.Select(u => u.Profile!.Group).Distinct().Count() > 1;
                var preFinal = BuildingModelComponentRuntime.MaterializeModelDefinitions(
                    systems, ventilationDefinitions, physicalZones, diagnostics, mixed);
                if (diagnostics.Any(IsError))
                    throw new InvalidOperationException("H505x early static provider reported an unresolved/unsupported topology; refusing to seal incomplete definitions.");
                var signature = BuildingModelComponentRuntime.StaticContextSignature(
                    systems, ventilationDefinitions, physicalZones, mixed);
                // Freeze every provider collection: later caller code cannot alter it through
                // its original mutable List<T> while StageC is building the EPB model.
                var immutableFinal = preFinal with
                {
                    HeatingDhw = preFinal.HeatingDhw.ToArray(),
                    Rlt = preFinal.Rlt.ToArray(), Cooling = preFinal.Cooling.ToArray(),
                    SolarThermal = preFinal.SolarThermal.ToArray(),
                    Photovoltaic = preFinal.Photovoltaic.ToArray(),
                    Battery = preFinal.Battery.ToArray(), Chp = preFinal.Chp.ToArray()
                };
                systems = systems with
                {
                    ZoneManagerFinalDefinitions = immutableFinal,
                    ZoneManagerFinalDefinitionsSignature = signature
                };
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.StaticSystemProvidersFrozen,
                    $"Zone Manager finalized immutable static providers: H5056={preFinal.HeatingDhw.Count}, H5057={preFinal.Rlt.Count}, H5058={preFinal.Cooling.Count}; StageC has no late materialization authority."));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.StaticSystemProvidersFailed, ex.Message));
            }
        }

        EawTechnicalSystemProductionResolution? canonicalTechnicalSystems = null;
        EawH505xCompleteSystemAuthoringModel? h505xCompleteAuthoring = null;
        try
        {
            canonicalTechnicalSystems = CanonicalSystemAuthoringRuntime.Resolve(model, systems);
            canonicalTechnicalSystems = PhysicalSystemCustomizationRuntime.Apply(canonicalTechnicalSystems, systemLayer);
            var resolvedConditioning = canonicalTechnicalSystems.ZoneServices.Count(x => (x.AuthoringService is "Heating" or "Cooling") && x.State == EawTechnicalSystemAuthoringState.CanonicalResolved);
            var incompleteConditioning = canonicalTechnicalSystems.ZoneServices.Count(x => (x.AuthoringService is "Heating" or "Cooling") && x.State == EawTechnicalSystemAuthoringState.CanonicalIncomplete);
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.CanonicalAuthoringAttached,
                $"Phase 7.23.3 canonical authoring seam attached: resolved H/C ownership={resolvedConditioning}; incomplete H/C ownership={incompleteConditioning}; emissions={canonicalTechnicalSystems.CanonicalModel.Emissions.Count}; circuits={canonicalTechnicalSystems.CanonicalModel.Circuits.Count}; plants={canonicalTechnicalSystems.CanonicalModel.Plants.Count}. H505x remains the authoritative numerical provider."));
        }
        catch (Exception ex)
        {
            // The Phase 7.23.3 projection is observational in this migration step. A projection defect must
            // be visible but must not silently replace or invalidate the established H505x numerical route.
            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.CanonicalAuthoringUnavailable,
                $"Canonical technical-system authoring projection could not be attached; current H505x numerical ownership is retained unchanged. {ex.GetType().Name}: {ex.Message}"));
        }

        if (canonicalTechnicalSystems is not null)
        {
            try
            {
                h505xCompleteAuthoring = H505xCompleteSystemAuthoringRuntime.Resolve(systems, canonicalTechnicalSystems);
                diagnostics.Add(EawDiagnosticsFactory.Info(
                    DiagnosticCodes.CompleteH505xAuthoringAttached,
                    $"Phase 7.23.4 complete H505x authoring snapshot attached: heating={h505xCompleteAuthoring.HeatingSystems.Count}; rlt={h505xCompleteAuthoring.RltSystems.Count}; cooling={h505xCompleteAuthoring.CoolingSystems.Count}; canonical-bindings={h505xCompleteAuthoring.CanonicalBindings.Count}. Typed provider payloads are retained losslessly; calculation ownership is unchanged."));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning(
                    DiagnosticCodes.CompleteH505xAuthoringUnavailable,
                    $"Complete H505x authoring snapshot could not be attached; 7.23.3 canonical and current numerical routes remain unchanged. {ex.GetType().Name}: {ex.Message}"));
            }
        }

        EawPhysicalSystemEditorModel? physicalSystemEditor = null;
        if (canonicalTechnicalSystems is not null)
        {
            try
            {
                physicalSystemEditor = PhysicalSystemEditorRuntime.Resolve(canonicalTechnicalSystems, h505xCompleteAuthoring);
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.EquipmentEditorProjected, $"Zone Manager physical editor projected {physicalSystemEditor.Emissions.Count} emissions, {physicalSystemEditor.Circuits.Count} circuits, {physicalSystemEditor.Plants.Count} plants, {physicalSystemEditor.Generators.Count} generators and {physicalSystemEditor.Connections.Count} explicit connections."));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.EquipmentEditorProjectionFailed, $"Physical editor projection is unavailable; canonical and H505x numerical routes remain unchanged. {ex.GetType().Name}: {ex.Message}"));
            }
        }

        EawCanonicalH505xNumericalAdapterResult? canonicalH505xNumericalAdapter = null;
        if (canonicalTechnicalSystems is not null && h505xCompleteAuthoring is not null)
        {
            try
            {
                canonicalH505xNumericalAdapter = CanonicalH505xNumericalAdapterRuntime.Resolve(canonicalTechnicalSystems, h505xCompleteAuthoring, systems);
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.CanonicalH505xAdaptationResolved, $"Phase 7.23.6 canonical -> H505x adapter: H5056={canonicalH505xNumericalAdapter.HeatingDhwDefinitions.Count}; H5057={canonicalH505xNumericalAdapter.RltDefinitions.Count}; H5058={canonicalH505xNumericalAdapter.CoolingDefinitions.Count}; capability-ready={canonicalH505xNumericalAdapter.IsCalculationReady}. Canonical ownership is now the release gate for H505x numerical payloads."));
                if (!canonicalH505xNumericalAdapter.IsCalculationReady)
                    diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.CanonicalH505xCapabilityHold, "Canonical -> H505x capability validation is incomplete; unsupported numerical payloads were withheld fail-closed."));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.CanonicalH505xAdaptationFailed, $"Canonical -> H505x numerical adaptation failed; no adapter result is exposed. {ex.GetType().Name}: {ex.Message}"));
            }
        }

        // The early canonical adapter is an ownership gate. Its numerical snapshot must
        // now carry the EXACT final static H505x provider data used by Calculate.
        if (canonicalH505xNumericalAdapter is not null && systems.ZoneManagerFinalDefinitions is { } frozen)
            canonicalH505xNumericalAdapter = canonicalH505xNumericalAdapter with
            {
                FinalHeatingDhwDefinitions = frozen.HeatingDhw,
                FinalRltDefinitions = frozen.Rlt,
                FinalCoolingDefinitions = frozen.Cooling,
                FinalLightingDefinitions = canonicalH505xNumericalAdapter.LightingDefinitions,
                NumericalBindingStatus = "ZONE_MANAGER_STATIC_FINAL"
            };

        // Repair3: perform deterministic physical-system resolution at the authoring
        // boundary, before StageC and before climate-dependent calculation.
        EawStaticPhysicalSystemSnapshot? staticPhysicalSystemSnapshot = null;
        if (canonicalH505xNumericalAdapter is not null && canonicalH505xNumericalAdapter.IsCalculationReady)
        {
            try
            {
                staticPhysicalSystemSnapshot = StaticPhysicalSystemResolver.Resolve(model,canonicalH505xNumericalAdapter,systems);
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.StaticPhysicalInputsResolved,
                    $"Resolved {staticPhysicalSystemSnapshot.Values.Count} physical authoring values, BF/pipe geometry and design operating inputs before Calculate; no reverse result binding."));
            }
            catch (Exception ex)
            {
                // A missing catalogue/invalid area must not be replaced with a fabricated numeric value.
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.StaticPhysicalInputsFailed,
                    $"Static physical system resolution failed closed: {ex.GetType().Name}: {ex.Message}"));
            }
        }

        var rows = zones.Select(z =>
        {
            use.TryGetValue(z.ZoneId, out var us);
            lighting.TryGetValue(z.ZoneId, out var ls);
            heat.TryGetValue(z.ZoneId, out var hs);
            cool.TryGetValue(z.ZoneId, out var cs);
            vent.TryGetValue(z.ZoneId, out var vs);
            return new EawZoneAssignmentRow(
                z.ZoneId, ZoneAssignmentNaming.DisplayName(model, z), z.BuildingId, z.LevelIndex, z.SourceGroup,
                us?.Value.ProfileId ?? "UNASSIGNED",
                ServiceLabel(hs?.Value, baseResolved.Systems.Heating, z.ZoneId, "Heating"),
                ServiceLabel(cs?.Value, baseResolved.Systems.Cooling, z.ZoneId, "Cooling"),
                ServiceLabel(vs?.Value, baseResolved.Systems.Rlt, z.ZoneId, "Ventilation"),
                LightingLabel(ls?.Value, lightingSystems, z.ZoneId),
                us?.Source ?? "UNASSIGNED",
                hs?.Source ?? "Unresolved",
                cs?.Source ?? "Unresolved",
                vs?.Source ?? "Unresolved",
                ls?.Source ?? "Unresolved");
        }).ToArray();

        var physicalSystemLibrary = PhysicalSystemLibraryRuntime.Resolve(systemLayer.Where(x=>x.SystemSetId!=global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.Default).ToArray(), canonicalTechnicalSystems, defaultSystems, systems, zones.Select(z => z.ZoneId).ToArray());
        var stageAInvalid = false;
        foreach (var finding in physicalSystemLibrary.Findings)
        {
            var code = finding.Split(':', 2)[0];
            var failClosed = code.StartsWith("EAW-STAGEA-IDENTITY-", StringComparison.Ordinal)
                || code is "EAW-STAGEA-DHW-010" or "EAW-STAGEA-LIGHTING-010";
            if (failClosed)
            {
                stageAInvalid = true;
                diagnostics.Add(EawDiagnosticsFactory.Error(code, finding));
            }
            else diagnostics.Add(EawDiagnosticsFactory.Warning(code, finding));
        }
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalSystemRegistryResolved,
            $"Stage A physical registry: system sets={physicalSystemLibrary.ProjectSystems.Count}; equipment IDs={physicalSystemLibrary.Equipment.Count}; effective zone/service links={physicalSystemLibrary.ZoneServiceLinks.Count}; findings={physicalSystemLibrary.Findings.Count}. H505x remains the numerical authority."));
        // All failures in early static finalization are fatal, not just the earlier
        // projection-only STATIC-901 diagnostic.
        var effectiveInvalid = invalid || stageAInvalid || diagnostics.Any(IsError);

        // R7H1: derive building ownership from the already resolved canonical topology.
        // This is a view, not a second authored graph and not a new numerical provider.
        EawBuildingOwnershipView? buildingOwnership = null;
        if (canonicalTechnicalSystems is not null)
        {
            buildingOwnership = EawBuildingOwnershipProjection.Resolve(canonicalTechnicalSystems.Topology);
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.InstalledEquipmentOwnership,
                $"Canonical graph: {buildingOwnership.ZoneEmitters.Count} zone-owned emitter paths, " +
                $"{buildingOwnership.Circuits.Count} building circuits, " +
                $"{buildingOwnership.BuildingEquipment.Count(x => x.Kind == "Generator")} generators, " +
                $"{buildingOwnership.BuildingEquipment.Count(x => x.Kind == "Storage")} storages; " +
                $"ownership findings={buildingOwnership.Findings.Count}. Numerical ownership unchanged."));
            foreach (var finding in buildingOwnership.Findings)
                diagnostics.Add(EawDiagnosticsFactory.Warning(finding.Code,
                    $"R7H graph admission {(finding.IsError ? "would hold" : "requires authoring")}: {finding.Message}"));
        }

        var plan = new EawZoneAssignmentPlan(
            $"Zone Assignment Plan: zones={rows.Length}; system-bindings={systemLayer.Length}; overrides={enabled.Length}; calculation-ready={!effectiveInvalid}",
            EawFingerprint.Of(new
            {
                Rows = rows,
                Use = useMap.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new{Zone=x.Key,Signature=UseSignature(x.Value)}).ToArray(),
                Systems = systems.ValueFingerprint,
                Canonical = canonicalTechnicalSystems is null ? null : new
                {
                    ProductionSchemaVersion = canonicalTechnicalSystems.SchemaVersion,
                    ModelSchemaVersion = canonicalTechnicalSystems.CanonicalModel.SchemaVersion,
                    ZoneServices = canonicalTechnicalSystems.ZoneServices.Select(x => new
                    {
                        Zone = x.ZoneId.Value,
                        x.AuthoringService,
                        State = x.State.ToString(),
                        x.SelectionIdentity,
                        x.EmissionIds,
                        x.CircuitIds,
                        x.PlantIds,
                        x.GeneratorUnitIds,
                    }).ToArray(),
                },
            }), effectiveInvalid)
        {
            DefaultDhwServiceMode = dhwPhysical.Values.All(x=>x.Value.Mode=="INHERIT") ?
                defaultSelections?.Dhw.Mode==EawSubsystemAuthoringMode.NotInstalled ? "NOT_INSTALLED" :
                defaultSelections?.Dhw.PresetId=="SHARED_HEATING_GENERATOR" ? "SHARED_HEATING_GENERATOR" : null : null,
            ModelId = model.ModelId,
            Rows = rows,
            IndoorConditionsByZoneId = useMap,
            Systems = systems,
            CanonicalTechnicalSystems = canonicalTechnicalSystems,
            BuildingOwnershipView = buildingOwnership,
            H505xCompleteAuthoring = h505xCompleteAuthoring,
            PhysicalSystemEditor = physicalSystemEditor,
            CanonicalH505xNumericalAdapter = canonicalH505xNumericalAdapter,
            PhysicalSystemLibrary = physicalSystemLibrary,
            StaticPhysicalSystemSnapshot = staticPhysicalSystemSnapshot
        };
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneAssignmentResolved, $"Resolved {rows.Length} zones with provider-neutral Use Bindings, overlapping sparse System Bindings and explicit Zone Overrides. Resolution order is Building Default < Zone Manager binding < explicit Zone Override; same-property equal-priority conflicts inside one layer fail closed."));
        return new Resolution(explicitUses, systems, plan, diagnostics, !effectiveInvalid);
    }

    /// <summary>Finalize the grouped authoring context after the Zone Manager has
    /// attached its shared physical equipment. Only the original static provider
    /// may prove that these attachments leave the earlier normative payload intact.
    /// No Calculate-side resealing, fallback or reassessment is permitted.</summary>
    internal static EawZoneAssignmentPlan FinalizeGroupedStaticContext(
        BuildingModelSnapshot model,EawZoneAssignmentPlan plan,List<EawDiagnosticEntry> diagnostics,
        IReadOnlyList<EawZoneSystemBinding> bindings,EawBuildingSystems defaults)
    {
        var systems=plan.Systems??throw new InvalidOperationException("Missing grouped systems.");
        var frozen=systems.ZoneManagerFinalDefinitions??throw new InvalidOperationException("Missing earlier static definitions.");
        var adapter=plan.CanonicalH505xNumericalAdapter??throw new InvalidOperationException("Missing canonical H505x adapter.");
        if(!adapter.IsCalculationReady)throw new InvalidOperationException("Canonical H505x ownership not ready.");
        var cooled=systems.Cooling.Where(c=>!c.IsPlaceholder&&c.Data is not null)
            .SelectMany(c=>c.Data!.ZoneIds).Select(z=>z.Value).ToHashSet(StringComparer.Ordinal);
        var zones=model.Zones.Select(z=>new EawUseZone(new ZoneId(z.ZoneId),z.ZoneId,
            new UsageProfileId(plan.IndoorConditionsByZoneId[z.ZoneId].ProfileId),z.FloorAreaM2,z.VolumeM3,
            ConstructionMassClass.ExplicitHeatCapacity,null,true,cooled.Contains(z.ZoneId))
            {ProfileOverrides=plan.IndoorConditionsByZoneId[z.ZoneId].ProfileOverrides}).ToArray();
        var vent=systems.Ventilation.Where(v=>!v.IsPlaceholder&&v.CoreVentilation is not null).Select(v=>v.CoreVentilation!).ToArray();
        var mixed=plan.IndoorConditionsByZoneId.Values.Select(u=>u.Profile!.Group).Distinct().Count()>1;
        var check=new List<EawDiagnosticEntry>();
        var verified=BuildingModelComponentRuntime.MaterializeModelDefinitions(systems with
            {ZoneManagerFinalDefinitions=null,ZoneManagerFinalDefinitionsSignature=null},vent,zones,check,mixed);
        if(check.Any(IsError))
            throw new InvalidOperationException("Grouped final provider rejected the authored payload: "+string.Join("; ",check.Select(x=>x.Message)));
        if(EawFingerprint.Of(adapter.FinalHeatingDhwDefinitions)!=EawFingerprint.Of(frozen.HeatingDhw)||
           EawFingerprint.Of(adapter.FinalRltDefinitions)!=EawFingerprint.Of(frozen.Rlt)||
           EawFingerprint.Of(adapter.FinalCoolingDefinitions)!=EawFingerprint.Of(frozen.Cooling))
            throw new InvalidOperationException("Grouped frozen canonical adapter differs from original static payload.");
        var rebound=false;
        if(EawFingerprint.Of(verified)!=EawFingerprint.Of(frozen))
        {
            // A district import serving direct DHW is rated after early static resolution.
            // StageDGeneratorIdentity includes that rating. Only the resulting DHW owner
            // identity may change; compare the entire remaining provider payload exactly.
            // No per-zone capacity or other national parameter is inferred from a nameplate.
            if(systems.PhysicalAhuDhwConnections is null || systems.Heating.Count!=1 ||
                systems.Heating[0].Data is not {} heating || heating.Generator.RatedPowerKilowatts is not double rating || !double.IsFinite(rating) || rating<=0)
                throw new InvalidOperationException("Grouped final authoring attachments changed the original normative payload outside the qualified district owner rebinding.");
            _=SharedDhw.Resolve(systems,heating);
            var currentId=BuildingModelComponentRuntime.GeneratorIdentity(heating.Generator);
            var oldByZone=frozen.HeatingDhw.ToDictionary(d=>d.ZoneId);
            var normalized=verified.HeatingDhw.Select(d=>{
                if(!oldByZone.TryGetValue(d.ZoneId,out var old) || old.DhwTopology is not {} oldDhw ||
                   d.DhwTopology is not {} newDhw || newDhw.GeneratorConnection!=H5056DhwGeneratorConnection.SharedHeatingGenerator ||
                   oldDhw.GeneratorConnection!=newDhw.GeneratorConnection || newDhw.GeneratorPhysicalId!=currentId)
                    throw new InvalidOperationException("Grouped district DHW owner rebind is not source-exact.");
                return d with{DhwTopology=newDhw with{GeneratorPhysicalId=oldDhw.GeneratorPhysicalId}};
            }).ToArray();
            if(EawFingerprint.Of(verified with{HeatingDhw=normalized})!=EawFingerprint.Of(frozen))
                throw new InvalidOperationException("Grouped district nameplate changed normative fields beyond DHW generator identity.");
            rebound=true;
        }
        var final=verified with{HeatingDhw=verified.HeatingDhw.ToArray(),Rlt=verified.Rlt.ToArray(),Cooling=verified.Cooling.ToArray(),
            SolarThermal=verified.SolarThermal.ToArray(),Photovoltaic=verified.Photovoltaic.ToArray(),Battery=verified.Battery.ToArray(),Chp=verified.Chp.ToArray()};
        var signature=BuildingModelComponentRuntime.StaticContextSignature(systems,vent,zones,mixed);
        var next=systems with{ZoneManagerFinalDefinitions=final,ZoneManagerFinalDefinitionsSignature=signature};
        var canonical=CanonicalGroupGraph.Resolve(plan,next);
        var ownership=EawBuildingOwnershipProjection.Resolve(canonical.Topology,plan.Rows.ToDictionary(r=>r.ZoneId,r=>r.BuildingId,StringComparer.Ordinal));
        if(ownership.HasOwnershipConflicts)throw new InvalidOperationException("HF7 grouped ownership conflict: "+string.Join("; ",ownership.Findings.Select(f=>f.Message)));
        var authoring=H505xCompleteSystemAuthoringRuntime.Resolve(next,canonical);
        var rebuilt=CanonicalH505xNumericalAdapterRuntime.Resolve(canonical,authoring,next);
        if(!rebuilt.IsCalculationReady)throw new InvalidOperationException("HF7 grouped canonical H505x binding incomplete.");
        var authoredEvidence=next.PhysicalProfileSources?.NormativeNetworkEvidence;
        var networkEvidence=authoredEvidence is null?null:H5056CanonicalNwgNetwork.BindAuthored(canonical.CanonicalModel,En15316Part4NativeH5056Runtime.Bind(next,final.HeatingDhw).Definitions,authoredEvidence);
        var finalAdapter=rebuilt with{GroupedNwgNetworkEvidence=networkEvidence,GroupedCanonicalGraph=canonical.CanonicalModel,FinalHeatingDhwDefinitions=final.HeatingDhw,FinalRltDefinitions=final.Rlt,FinalCoolingDefinitions=final.Cooling,
            FinalLightingDefinitions=adapter.FinalLightingDefinitions,NumericalBindingStatus=adapter.NumericalBindingStatus};
        var library=PhysicalSystemLibraryRuntime.Resolve(bindings.Where(b=>b.SystemSetId!=global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.Default).ToArray(),canonical,defaults,next,plan.Rows.Select(r=>r.ZoneId).ToArray());
        if(library.Findings.Any(f=>f.StartsWith("EAW-STAGEA-IDENTITY-",StringComparison.Ordinal)))throw new InvalidOperationException("HF7 grouped library ownership conflict.");
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AhuPhysicalNormativeGraphReconciled,"Final physical/normative graph reconciled with shared generator IDs, actual AHU section IDs and direct DHW boundary. National settlement remains HOLD."));
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.GroupedStaticContextSealed,
            "Final grouped Zone Manager context sealed after physical attachments; "+(rebound?"district DHW generator identity re-bound, all other normative fields verified unchanged.":"original H5056/H5057/H5058 payload reverified unchanged.")));
        return plan with{Systems=next,CanonicalTechnicalSystems=canonical,BuildingOwnershipView=ownership,H505xCompleteAuthoring=authoring,PhysicalSystemEditor=PhysicalSystemEditorRuntime.Resolve(canonical,authoring),PhysicalSystemLibrary=library,CanonicalH505xNumericalAdapter=finalAdapter,StaticPhysicalSystemSnapshot=StaticPhysicalSystemResolver.Resolve(model,finalAdapter,next),ValueFingerprint=networkEvidence is null?EawFingerprint.Of(new{Base=plan.ValueFingerprint,Graph=canonical.CanonicalModel}):EawFingerprint.Of(new{Base=plan.ValueFingerprint,Graph=canonical.CanonicalModel,NetworkEvidence=networkEvidence})};
    }

    private static void Apply<T>(Dictionary<string, PropertyState<T>> states, string zoneId, T value, int layer, int priority, string signature, string source, string property, List<EawDiagnosticEntry> diagnostics)
    {
        if (states.TryGetValue(zoneId, out var current))
        {
            if (layer < current.Layer) return;
            if (layer == current.Layer)
            {
                if (priority < current.Priority) return;
                if (priority == current.Priority && current.Layer != DefaultLayer && !string.Equals(signature, current.Signature, StringComparison.Ordinal))
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentEqualPriorityConflict, $"{property} conflict on {zoneId}: '{current.Source}' and '{source}' have equal priority {priority} in the same assignment layer but different values."));
                    return;
                }
            }
        }
        states[zoneId] = new(value, layer, priority, signature, source);
    }

    private static EawZoneServiceSelection FromDefault(EawSubsystemSelection s)
        => new(s.Service, s.Mode, s.PresetId, null, "BUILDING_DEFAULT");

    private static EawSubsystemSelection ToSubsystemSelection(EawZoneServiceSelection s)
        => new(s.Service, s.Mode, s.PresetId, s.CustomContract?.ContractTypeId, s.CustomContract?.ValueFingerprint, s.Source);

    private static string UseSignature(EawUseContextDefinition x) => EawFingerprint.Of(new
    {
        x.ProfileId, x.HeatingSetpointCelsius, x.CoolingSetpointCelsius, x.OperatingProfileSource,
        x.HeatingSetpointIsOverride, x.CoolingSetpointIsOverride,
        Profile = x.Profile is null ? null : new { Id=x.Profile.Id.Value, Dataset=x.Profile.DatasetId.Value },
        ProfileOverrides = x.ProfileOverrides?.Signature ?? "NONE"
    });
    private static string LightingSignature(EawLightingDefinitionTemplate? x) => x is null ? "NONE" : EawFingerprint.Of(x);


    private static IReadOnlyList<EawDhwSystem> MaterializeDhwSameAsHeating(IReadOnlyList<EawHeatingSystem> heating, bool hasAtOwnership, List<EawDiagnosticEntry> diagnostics)
    {
        if (heating.Count == 0)
        {
            if (hasAtOwnership) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentDhwHeatingRequired, "DHW=SAME_AS_HEATING requires an installed resolved Heating subsystem for AT-owned zones."));
            else diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneAssignmentDhwHeatingRequired, "DHW=SAME_AS_HEATING retains hourly ownership semantics for non-AT zones; no Austrian typed DHW contract is materialized."));
            return Array.Empty<EawDhwSystem>();
        }
        var result = new List<EawDhwSystem>();
        foreach (var h in heating)
        {
            if (h.Data is null)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentDhwHeatingDataMissing, "A resolved Heating subsystem has no typed data and cannot own DHW=SAME_AS_HEATING."));
                continue;
            }
            var data = new EawDhwSystemData(
                h.Data.ZoneIds,
                Distribution: null,
                Storage: null,
                Generator: h.Data.Generator,
                Circulation: false,
                SourceInputsClosed: h.Data.SourceInputsClosed,
                SourceNote: $"Stage-G DHW SAME_AS_HEATING follows the final resolved Heating generator for zones [{string.Join(",", h.Data.ZoneIds.Select(x => x.Value))}].");
            result.Add(new EawDhwSystem(
                $"DHW same as heating; zones={h.Data.ZoneIds.Count}",
                EawFingerprint.Of(data),
                false) { Data = data });
        }
        return result;
    }

    private static IReadOnlyList<EawHeatingSystem> MaterializeHeating(BuildingModelSnapshot model, IReadOnlyDictionary<string, EawUseContextDefinition> uses, IReadOnlyDictionary<string, PropertyState<EawZoneServiceSelection>> states, IReadOnlyList<EawZoneSystemBinding> systemBindings, List<EawDiagnosticEntry> diagnostics)
    {
        var result = new List<EawHeatingSystem>();
        foreach (var g in states.GroupBy(x => new { x.Value.Value.Signature, x.Value.Source }).OrderBy(x => x.Key.Signature, StringComparer.Ordinal).ThenBy(x => x.Key.Source, StringComparer.Ordinal))
        {
            var selection = g.First().Value.Value;
            var source = g.First().Value.Source;
            var ids = g.Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (selection.Mode == EawSubsystemAuthoringMode.NotInstalled) continue;
            if (selection.Mode == EawSubsystemAuthoringMode.Custom)
            {
                if (selection.CustomContract is EawHeatingSystem h && SameIds(h.Data?.ZoneIds.Select(x => x.Value), ids)) result.Add(h);
                else diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentCustomHeatingMismatch, $"Custom Heating override must be an EawHeatingSystem already authored for exactly target zones [{string.Join(",", ids)}]."));
                continue;
            }
            var atIds = ProviderPartition(ids, uses, diagnostics, "Heating", out var nonAtIds);
            if (atIds.Length > 0)
            {
                var atZones = BuildPresetZones(model, uses, atIds, diagnostics);
                var built = ResultPresentationComponentRuntime.BuildHeating(atZones, selection.PresetId ?? string.Empty, LegacyNormalize(selection.PresetId), diagnostics);
                built = ApplyOib2025ReferenceEmissionDistribution(built, selection.PresetId ?? string.Empty, atZones, diagnostics);
                var customization = PhysicalCustomizationForSource(source, systemBindings, "Heating");
                if (customization is not null) built = ApplyHeatingCustomization(built, customization, model, diagnostics);
                // The existing explicit nameplate contract admits one independent ordinary
                // generator for exactly one zone. Bind that declaration, not its rating.
                var owners = systemBindings.Where(b => source == $"System Set '{b.SystemLabel}' (priority {b.Priority})" &&
                    b.Priority != int.MinValue && !string.IsNullOrWhiteSpace(b.SystemSetId) &&
                    b.Heating?.Mode == EawSubsystemAuthoringMode.PresetReference &&
                    b.ZoneSet.ZoneIds.Count == 1 && ids.Length == 1 && b.ZoneSet.ZoneIds[0] == ids[0] &&
                    b.HeatingPhysical?.NominalGeneratorPowerKilowatts is > 0).ToArray();
                if (owners.Length == 1 && built.Count == 1 && built[0].Data is { } data && data.ZoneIds.Count == 1 &&
                    data.CoreDefinitions.Count == 1 && data.CoreDefinitions[0].GeneratorClassification is { IndependentProductionGenerator:true })
                {
                    var bound = CanonicalEquipment.BindOwner(data,"ZONE_MANAGER:HEATING:" + owners[0].SystemSetId);
                    built = new[] { built[0] with { Data = bound, ValueFingerprint = EawFingerprint.Of(bound) } };
                }
                result.AddRange(built);
            }
            if (nonAtIds.Length > 0)
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneAssignmentNonAustrianHeating, $"Heating preset '{selection.PresetId}' retained as hourly service ownership for {nonAtIds.Length} non-AT zone(s); AT H5056 typed materialization is intentionally skipped for those zones."));
        }
        return result;
    }

    private static IReadOnlyList<EawCoolingSystem> MaterializeCooling(BuildingModelSnapshot model, IReadOnlyDictionary<string, EawUseContextDefinition> uses, IReadOnlyDictionary<string, PropertyState<EawZoneServiceSelection>> states, IReadOnlyList<EawZoneSystemBinding> systemBindings, List<EawDiagnosticEntry> diagnostics)
    {
        var result = new List<EawCoolingSystem>();
        foreach (var g in states.GroupBy(x => new { x.Value.Value.Signature, x.Value.Source }).OrderBy(x => x.Key.Signature, StringComparer.Ordinal).ThenBy(x => x.Key.Source, StringComparer.Ordinal))
        {
            var selection = g.First().Value.Value;
            var source = g.First().Value.Source;
            var ids = g.Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (selection.Mode == EawSubsystemAuthoringMode.NotInstalled) continue;
            if (selection.Mode == EawSubsystemAuthoringMode.Custom)
            {
                if (selection.CustomContract is EawCoolingSystem c && SameIds(c.Data?.ZoneIds.Select(x => x.Value), ids)) result.Add(c);
                else diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentCustomCoolingMismatch, $"Custom Cooling override must be an EawCoolingSystem already authored for exactly target zones [{string.Join(",", ids)}]."));
                continue;
            }
            var atIds = ProviderPartition(ids, uses, diagnostics, "Cooling", out var nonAtIds);
            if (atIds.Length > 0)
            {
                var atZones = BuildPresetZones(model, uses, atIds, diagnostics);
                var built = ResultPresentationComponentRuntime.BuildCooling(atZones, selection.PresetId ?? string.Empty, LegacyNormalize(selection.PresetId), diagnostics);
                var customization = PhysicalCustomizationForSource(source, systemBindings, "Cooling");
                if (customization?.CoolingEquipment is not null && (built.Count!=1 || result.Count!=0))
                    throw new InvalidOperationException("One physical cooling installation is required for the building equipment editor.");
                if (customization is not null) built = ApplyCoolingCustomization(built, customization, diagnostics);
                result.AddRange(built);
            }
            if (nonAtIds.Length > 0)
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneAssignmentNonAustrianCooling, $"Cooling preset '{selection.PresetId}' retained as hourly service ownership for {nonAtIds.Length} non-AT zone(s); AT H5058 typed materialization is intentionally skipped for those zones."));
        }
        return result;
    }

    private static EawPhysicalServiceCustomization? PhysicalCustomizationForSource(string source, IReadOnlyList<EawZoneSystemBinding> bindings, string service)
    {
        foreach (var binding in bindings)
        {
            var expected = $"System Set '{binding.SystemLabel}' (priority {binding.Priority})";
            if (!string.Equals(source, expected, StringComparison.Ordinal)) continue;
            return string.Equals(service, "Cooling", StringComparison.OrdinalIgnoreCase) ? binding.CoolingPhysical : binding.HeatingPhysical;
        }
        return null;
    }

    /// <summary>
    /// The original H5056-2 fixture supplies equation topology; OIB RL6 §8.1 supplies
    /// design defaults for new Zone Manager reference templates.  Neither changes the
    /// selected production generator. Do not apply an unrelated heat-pump benchmark
    /// to a physical DIRECT_ELECTRIC system: that comparison is a separate OIB §8.3 route.
    /// </summary>
    private static IReadOnlyList<EawHeatingSystem> ApplyOib2025ReferenceEmissionDistribution(
        IReadOnlyList<EawHeatingSystem> systems, string presetId, IReadOnlyList<EawZone> zones,
        List<EawDiagnosticEntry> diagnostics)
    {
        var normalized = SystemPresetCatalog.Normalize(presetId);
        if (normalized == "DIRECT_ELECTRIC" || !SystemPresetCatalog.HeatingIds.Contains(normalized))
            return systems;
        var categories = zones.ToDictionary(z => z.CoreZone!.Id.Value,
            z => string.Equals(z.CoreZone!.UsageProfileId.Value, "WG_1_2", StringComparison.OrdinalIgnoreCase) ? 1
                 : z.CoreZone!.UsageProfileId.Value.StartsWith("WG_", StringComparison.OrdinalIgnoreCase) ? 2 : 4,
            StringComparer.Ordinal);
        var result = new List<EawHeatingSystem>(systems.Count);
        foreach (var system in systems)
        {
            if (system.Data is null) { result.Add(system); continue; }
            var data = system.Data;
            var defs = data.CoreDefinitions.Select(d =>
            {
                if (!categories.TryGetValue(d.ZoneId.Value, out var category)) return d;
                var reference = Oib2025ReferenceTemplates.Resolve(normalized, category);
                return d with
                {
                    HeatingEmissionAuthoring = reference.EmissionAuthoring,
                    HeatingDistributionAuthoring = reference.DistributionAuthoring
                };
            }).ToArray();
            var modified = data with
            {
                CoreDefinitions = defs,
                SourceNote = data.SourceNote + "; OIB RL6 2025 §8.1 verified reference emission/distribution/control defaults (generator and storage identity untouched)"
            };
            result.Add(system with
            {
                Summary = system.Summary + "; OIB §8.1 reference defaults",
                ValueFingerprint = EawFingerprint.Of(modified),
                Data = modified
            });
        }
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.OibReferenceSystemDefaults,
            $"OIB RL6 2025 §8.1 typed reference emission/control/pipe/temperature defaults applied for preset '{normalized}' to AT zone definitions; actual generator stays '{normalized}'. §8.2 source verified; generator/storage reference comparison remains informational until independent H5056 numerical acceptance."));
        // Reference §8.2 equipment identity is retained separately from the actual
        // H5056-2 generation and storage calculation.  A provisional cross-edition
        // storage row MUST NOT silently replace the user's installed equipment.
        var referenceEquipment = OibReferenceEquipmentCatalog.ResolveProjectPreset(normalized);
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.OibReferenceEquipmentResolved,
            $"OIB reference equipment {referenceEquipment.OibSection}: reference generator={referenceEquipment.Generator.Technology}; " +
            $"heating storage={referenceEquipment.HeatingStorage.Kind}; DHW storage={referenceEquipment.Dhw.Storage}; " +
            $"2025 §8.2 validated={referenceEquipment.SourceVerification == OibReferenceEquipmentCatalog.SourceStatus.Oib2025Verified}; " +
            $"H5056 numerical acceptance={referenceEquipment.NormativelyClosed}. Installed generator and storage remain H5056-owned."));
        return result;
    }

    private static IReadOnlyList<EawHeatingSystem> ApplyHeatingCustomization(
        IReadOnlyList<EawHeatingSystem> systems,
        EawPhysicalServiceCustomization c,
        BuildingModelSnapshot model,
        List<EawDiagnosticEntry> diagnostics)
    {
        var emitter = ResolveHeatingEmitter(c.EmissionTypeId);
        var control = ResolveHeatingControl(c.ControlTypeId);
        var distribution = ResolveHeatingDistribution(c.DistributionTypeId);
        var result = new List<EawHeatingSystem>(systems.Count);
        foreach (var system in systems)
        {
            if (system.Data is null) { result.Add(system); continue; }
            var data = system.Data;
            var emissionAuthoring = emitter.HasValue || control.HasValue || c.HeatingAccounting.HasValue
                ? new H5056HeatingEmissionAuthoringDefinition(control, emitter, c.HeatingAccounting, $"ZONE_MANAGER:{c.Source}")
                : null;
            var defs = data.CoreDefinitions.Select(d => d with
            {
                // Override only the selected parameter; preserve all other typed template
                // fields (especially OIB §8.1 control when only the emitter is changed).
                HeatingEmissionAuthoring = emissionAuthoring is null ? d.HeatingEmissionAuthoring :
                    (d.HeatingEmissionAuthoring ?? new H5056HeatingEmissionAuthoringDefinition()) with
                    {
                        EmitterType = emitter ?? d.HeatingEmissionAuthoring?.EmitterType,
                        RoomControlType = control ?? d.HeatingEmissionAuthoring?.RoomControlType,
                        HeatingCostAccountingType = c.HeatingAccounting ?? d.HeatingEmissionAuthoring?.HeatingCostAccountingType,
                        SourceId = $"{d.HeatingEmissionAuthoring?.SourceId}; ZONE_MANAGER:{c.Source}"
                    },
                HeatingDistributionAuthoring = MergeDistribution(d.HeatingDistributionAuthoring, distribution) is { } basic
                    ? basic with { DistributionInsulation=c.HeatingPipeInsulation ?? basic.DistributionInsulation,
                        RiserInsulation=c.HeatingPipeInsulation ?? basic.RiserInsulation,
                        BranchInsulation=c.HeatingBranchInsulation ?? c.HeatingPipeInsulation ?? basic.BranchInsulation,
                        DistributionFittingsInsulated=c.HeatingFittingsInsulated ?? basic.DistributionFittingsInsulated,
                        RiserFittingsInsulated=c.HeatingFittingsInsulated ?? basic.RiserFittingsInsulated,
                        BranchFittingsInsulated=c.HeatingFittingsInsulated ?? basic.BranchFittingsInsulated }
                    : c.HeatingPipeInsulation.HasValue || c.HeatingBranchInsulation.HasValue || c.HeatingFittingsInsulated.HasValue
                        ? new H5056HeatingDistributionAuthoringDefinition(
                            DistributionInsulation:c.HeatingPipeInsulation,RiserInsulation:c.HeatingPipeInsulation,BranchInsulation:c.HeatingBranchInsulation ?? c.HeatingPipeInsulation,DistributionFittingsInsulated:c.HeatingFittingsInsulated,RiserFittingsInsulated:c.HeatingFittingsInsulated,BranchFittingsInsulated:c.HeatingFittingsInsulated,SourceId:$"ZONE_MANAGER:{c.Source}")
                        : d.HeatingDistributionAuthoring,
                HeatingStorageAuthoring = c.HeatingStorageLitres is { } volume
                    ? (d.HeatingStorageAuthoring ?? (data.CoreDefinitions.Count==1 ? data.Storage?.CoreDefinition : null) ?? new H5056HeatingStorageAuthoringDefinition()) with
                    { ExplicitVolumeLitres=volume,SizingRoute=H5056HeatingStorageSizingRoute.ExplicitVolume,SourceId=$"ZONE_MANAGER:{c.Source}" }
                    : d.HeatingStorageAuthoring,
                Overrides = c.GeneratorEfficiency.HasValue || c.HeatPumpQualityFactor.HasValue
                    ? (d.Overrides ?? new H5056SystemOverrides()) with
                      {GeneratorEfficiencyAtFullLoad = c.GeneratorEfficiency ?? d.Overrides?.GeneratorEfficiencyAtFullLoad,
                       HeatPumpThermodynamicQualityFactor = c.HeatPumpQualityFactor ?? d.Overrides?.HeatPumpThermodynamicQualityFactor}
                    : d.Overrides
            }).ToArray();
            // The user-editable lengths modify the SAME H5056 monthly input row;
            // Repair8 hourly UA consumes this row without maintaining another set.
            if(c.HeatingDistributionLengthMetres.HasValue || c.HeatingRiserLengthMetres.HasValue || c.HeatingBranchLengthMetres.HasValue ||
                c.HeatingDesignSupplyCelsius.HasValue || c.HeatingDesignReturnCelsius.HasValue ||
                c.HeatingDistributionLocation.HasValue || c.HeatingRiserLocation.HasValue)
                defs=defs.Select(d=>d with
                {
                    // Older saved systems may also hold a higher-precedence temperature.
                // Keep the explicit edit authoritative in both projections.
                Overrides=d.Overrides is {} old ? old with {
                    HeatingFlowTemperatureCelsius=old.HeatingFlowTemperatureCelsius.HasValue?
                        c.HeatingDesignSupplyCelsius??old.HeatingFlowTemperatureCelsius:null,
                    HeatingReturnTemperatureCelsius=old.HeatingReturnTemperatureCelsius.HasValue?
                        c.HeatingDesignReturnCelsius??old.HeatingReturnTemperatureCelsius:null
                }:null,
                HeatingDistributionAuthoring=(d.HeatingDistributionAuthoring ?? new H5056HeatingDistributionAuthoringDefinition()) with
                    {
                        DistributionLengthMetres=c.HeatingDistributionLengthMetres ?? d.HeatingDistributionAuthoring?.DistributionLengthMetres,
                        RiserLengthMetres=c.HeatingRiserLengthMetres ?? d.HeatingDistributionAuthoring?.RiserLengthMetres,
                        BranchLengthMetres=c.HeatingBranchLengthMetres ?? d.HeatingDistributionAuthoring?.BranchLengthMetres,
                        DesignFlowTemperatureCelsius=c.HeatingDesignSupplyCelsius ?? d.HeatingDistributionAuthoring?.DesignFlowTemperatureCelsius,
                        DesignReturnTemperatureCelsius=c.HeatingDesignReturnCelsius ?? d.HeatingDistributionAuthoring?.DesignReturnTemperatureCelsius,
                        DistributionLocation=c.HeatingDistributionLocation ?? d.HeatingDistributionAuthoring?.DistributionLocation,
                        RiserLocation=c.HeatingRiserLocation ?? d.HeatingDistributionAuthoring?.RiserLocation,
                        SourceId=$"ZONE_MANAGER:{c.Source}:PIPE_LENGTHS"
                    }
                }).ToArray();

            // Effective temperatures must be checked AFTER combining the user's nullable
            // overrides with the existing H5056 preset.  A single edited value can
            // otherwise invert the supply/return pair even though both individually
            // satisfy the optional-field validation.
            foreach (var def in defs)
            {
                var effectivePipe = H5056ResolvedHeatingEquipment.Distribution(def);
                if (effectivePipe.DesignReturnTemperatureCelsius > effectivePipe.DesignFlowTemperatureCelsius)
                    throw new InvalidOperationException(
                        "REPAIR8-DISTRIBUTION-009: effective return temperature exceeds supply temperature after applying H5056 preset defaults.");
            }

            var baseEmission = H5056HeatingEmissionCatalog.Resolve(data.ResolvedPreset);
            var resolvedEmission = defs.FirstOrDefault()?.HeatingEmissionAuthoring?.Apply(baseEmission) ?? baseEmission;
            var emissionData = new EawHeatEmissionData(
                data.ZoneIds,
                c.EmissionTypeId ?? resolvedEmission.EmitterType.ToString(),
                c.ControlTypeId ?? resolvedEmission.RoomControlType.ToString(),
                c.HeatingDesignSupplyCelsius ?? data.Emission?.DesignSupplyTemperatureCelsius,
                c.HeatingDesignReturnCelsius ?? data.Emission?.DesignReturnTemperatureCelsius,
                data.Emission?.SurfaceHeatingEnvelopeAssociations ?? Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),
                true,
                $"H5056 room emission/control resolved from preset '{data.ResolvedPreset}' plus Zone Manager overrides. {resolvedEmission.Source}");
            // Stage 3A: static C.4 equipment is frozen here, before any Calculate step.
            // H5056 preset control/emission coefficients are NOT substituted as passport values.
            if(c.En15316C4Mode == "ON_OFF")
            {
                if(resolvedEmission.EmitterType == H5056EmitterType.NotApplicable ||
                   data.Generator.GeneratorKind == H5056GeneratorKind.DirectElectric)
                    throw new InvalidOperationException(
                        "EN15316-1-3A-008: water emitter C.4 cannot be assigned to a non-hydronic/direct-electric heating system.");
                var authored = new EawEn15316C4EmissionAuthoring(
                    "ON_OFF", c.En15316C4NominalPowerKw, c.En15316C4NominalMeanWaterToAirDeltaK,
                    c.En15316C4NominalWaterDeltaK, c.En15316C4Exponent,
                    c.En15316C4VolumetricHeatCapacityKwhM3K, c.En15316C4MaximumFlowTemperatureC,
                    c.En15316C4DesiredOnDutyFraction,c.En15316C4HydraulicConnection,
                    c.En15316C4RatedPowerScope,
                    $"ZONE_MANAGER:{c.Source}; EN15316-1 Annex C.4 passport values")
                {
                    BranchDefinition=c.En15316C4Branches,
                    StorageOutletControl=c.En15316C4StorageOutletControl,
                    DistributionPlacement=c.En15316C4DistributionPlacement
                };
                emissionData = emissionData with
                {
                    FrozenEn15316C4Emission = authored.Freeze(c.HourlyIndoorDesignTemperatureCelsius)
                };
                var missing = authored.MissingFields();
                if(missing.Count > 0)
                    diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-EN15316-1-3A-INCOMPLETE",
                        $"EN15316-1 Annex C.4 equipment not frozen for {string.Join(",", data.ZoneIds.Select(z=>z.Value))}: declare {string.Join(", ", missing)}. Hourly C.4 remains disabled."));
                else
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-EN15316-1-3A-FROZEN",
                        "EN15316-1 C.4 explicit equipment snapshot frozen; Stage 3B hourly coupling remains disabled."));
            }
            // EN 15316-2 Stage 4A: freeze independent normative emission-performance
            // declarations. Do NOT modify C.4, H5056, or Calculate energy ledger.
            if(c.En15316Part2Authoring is { Mode:"PREPARE" or "HEATING_MONTHLY" } en2Heating)
            {
                var zoneNames=data.ZoneIds.Select(z=>z.Value).ToArray();
                var snapshot=en2Heating.Freeze("HEATING",zoneNames,$"ZONE_MANAGER:{c.Source}");
                emissionData=emissionData with { FrozenEn15316Part2Emission=snapshot };
                var missing=en2Heating.MissingFields(zoneNames);
                diagnostics.Add(missing.Count>0
                    ? EawDiagnosticsFactory.Warning("EAW-EN15316-2-4A-INCOMPLETE",
                        "Heating EN 15316-2 freeze unresolved: "+string.Join(", ",missing)+". Stage 3C unaffected.")
                    : EawDiagnosticsFactory.Info("EAW-EN15316-2-4A-FROZEN",
                        "Heating EN 15316-2 STATIC_FROZEN_ONLY; no additional losses or auxiliaries dispatched."));
            }
            EawHeatingDistributionData? distributionData = data.Distribution;
            if (distribution is not null || c.HeatingPipeInsulation.HasValue || c.HeatingBranchInsulation.HasValue || c.HeatingFittingsInsulated.HasValue || c.HeatingDistributionLengthMetres.HasValue || c.HeatingRiserLengthMetres.HasValue || c.HeatingBranchLengthMetres.HasValue ||
                c.HeatingDesignSupplyCelsius.HasValue || c.HeatingDesignReturnCelsius.HasValue || c.HeatingDistributionLocation.HasValue || c.HeatingRiserLocation.HasValue)
                distributionData = new EawHeatingDistributionData(
                    c.DistributionTypeId ?? "TEMPLATE", "PRESET", Array.Empty<double>(), null, false,
                    defs[0].HeatingDistributionAuthoring, true,
                    "H5056 source-backed distribution topology override from Zone Manager; all unspecified pipe properties remain owned by the selected preset row.");

            // Repair5: the Zone Manager edits the ONE frozen generator definition.
            // Numerical H5056 overrides and the new typed hourly plant MUST see the
            // same authoring facts; Calculate may not reconstruct static parameters.
            // Nameplate is distinct from available design-point output.
            if(c.NominalGeneratorPowerKilowatts is { } nominal)
            {
                if(!double.IsFinite(nominal)||nominal<=0||data.ZoneIds.Count!=1||defs.Length!=1||
                   defs[0].GeneratorClassification is not {IndependentProductionGenerator:true} classification||
                   data.Generator.Primary is not null||data.Generator.Secondary is not null||data.Generator.Section18BoilerSelector is not null)
                    throw new InvalidOperationException("REF15B2HF2-NOMINAL-HOLD: explicit nameplate requires a single ordinary generator and one zone; no per-zone multiplication or product selector override.");
                defs=defs.Select(d=>d with {GeneratorClassification=classification with {NominalPowerKilowatts=nominal,AutomaticNominalPower=false},
                    Overrides=(d.Overrides??new H5056SystemOverrides()) with {NominalHeatingPowerKilowatts=nominal}}).ToArray();
            }
            var updatedGenerator = data.Generator with
            {
                RatedPowerKilowatts = c.NominalGeneratorPowerKilowatts ?? data.Generator.RatedPowerKilowatts,
                MaximumAvailableThermalPowerKilowatts = c.MaximumAvailableThermalPowerKilowatts
                    ?? data.Generator.MaximumAvailableThermalPowerKilowatts,
                DeclaredHeatConversionEfficiency = c.GeneratorEfficiency
                    ?? data.Generator.DeclaredHeatConversionEfficiency,
                Overrides = c.HeatPumpQualityFactor.HasValue || c.GeneratorEfficiency.HasValue
                    ? data.Generator.Overrides with
                      {
                          HeatPumpThermodynamicQualityFactor=c.HeatPumpQualityFactor
                              ?? data.Generator.Overrides.HeatPumpThermodynamicQualityFactor,
                          GeneratorEfficiencyAtFullLoad=c.GeneratorEfficiency
                              ?? data.Generator.Overrides.GeneratorEfficiencyAtFullLoad
                      }
                    : data.Generator.Overrides
            };
            if(c.NominalGeneratorPowerKilowatts is { } explicitNominal)
                updatedGenerator=updatedGenerator with {Overrides=updatedGenerator.Overrides with {NominalHeatingPowerKilowatts=explicitNominal}, SourceNote=$"ZONE_MANAGER:{c.Source}: explicit nominal rating {explicitNominal:R} kW; {updatedGenerator.SourceNote}"};
            var modified = CanonicalEquipment.BindGenerator(data,updatedGenerator) with
            {
                Emission = emissionData,
                Distribution = distributionData,
                CoreDefinitions = defs,
                SourceNote = data.SourceNote + $" Zone Manager numerical physical override: emission={c.EmissionTypeId ?? "template"}; distribution={c.DistributionTypeId ?? "template"}; control={c.ControlTypeId ?? "template"}."
            };
            var circuit=HourlyHeatingCircuitResolver.Resolve(c,modified,model);
            if(circuit is not null)
            {
                // The source-owned emission contract must agree with frozen curve.
                modified=modified with
                {
                    Emission=modified.Emission is null ? null : modified.Emission with
                    {
                        DesignSupplyTemperatureCelsius=circuit.DesignSupplyTemperatureCelsius,
                        DesignReturnTemperatureCelsius=circuit.DesignReturnTemperatureCelsius
                    },
                    ResolvedHourlyHeatingCircuit=circuit,
                    SourceNote=modified.SourceNote+"; Repair8 project-owned H5056 temperature/pipe snapshot frozen"
                };
                if(circuit.NonRecoverableDistributionUaWattsPerKelvin is null)
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-REPAIR8-CIRCUIT-UNRESOLVED",
                        "Hourly heating curve available; external unconditioned pipe UA remains unresolved until outside ambient temperature is declared."));
            }
            modified=CanonicalEquipment.BindStorage(modified,c);
            modified=modified with { ResolvedHourlyStorage=HourlyStorageResolver.Resolve(c,modified) };
            CanonicalEquipment.ValidateHeating(modified);
            result.Add(system with
            {
                Summary = system.Summary + "; physical override",
                ValueFingerprint = EawFingerprint.Of(modified),
                Data = modified
            });
        }
        if (c.HasOverrides)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalHeatingPropertiesBound,
                $"Heating physical customization is applied to the H5056 numerical payload: emitter={emitter?.ToString() ?? "template"}; control={control?.ToString() ?? "template"}; distribution={c.DistributionTypeId ?? "template"}."));
        return result;
    }

    private static IReadOnlyList<EawCoolingSystem> ApplyCoolingCustomization(
        IReadOnlyList<EawCoolingSystem> systems,
        EawPhysicalServiceCustomization c,
        List<EawDiagnosticEntry> diagnostics)
    {
        var staticKind = ResolveCoolingStaticSystem(c.EmissionTypeId);
        var distributionMode = ResolveCoolingDistributionMode(c.DistributionTypeId);
        var result = new List<EawCoolingSystem>(systems.Count);
        foreach (var system in systems)
        {
            if (system.Data is null) { result.Add(system); continue; }
            var data = system.Data;
            var core = data.CoreDefinition;
            var originalStaticSystem = core.StaticCoolingSystem;
            var emissionToken = SystemPresetCatalog.Normalize(c.EmissionTypeId ?? string.Empty);
            var wantsPureRlt = emissionToken is "RLT" or "AIR";

            if (staticKind.HasValue)
                core = core with { StaticCoolingSystem = staticKind.Value };
            else if (wantsPureRlt)
                core = core with { StaticCoolingSystem = H5058StaticCoolingSystemKind.None };

            if (distributionMode.HasValue)
            {
                core = distributionMode.Value switch
                {
                    CoolingDistributionMode.DirectOrStatic => core with
                    {
                        CoolingTopology = H5058CoolingTopology.StaticOrDecentralOnly,
                        RltCoolingMedium = H5058RltCoolingMediumKind.None,
                        RltPumpCircuit = null,
                    },
                    CoolingDistributionMode.Rlt => core with
                    {
                        CoolingTopology = wantsPureRlt ? H5058CoolingTopology.RltOnly : H5058CoolingTopology.CombinedRltAndStatic,
                    },
                    _ => core,
                };
            }
            else if (wantsPureRlt)
            {
                core = core with { CoolingTopology = H5058CoolingTopology.RltOnly };
            }

            // A pure DX/local terminal has no hydronic static pump circuit. For water-based
            // terminals retain source-defined pump data. Only an explicit change of terminal
            // can trigger alignment: a capacity or other equipment edit must not invent a consumer exchanger.
            if (core.StaticCoolingSystem == H5058StaticCoolingSystemKind.DirectExpansion)
                core = core with { StaticPumpCircuit = null };
            else if (staticKind.HasValue && core.StaticCoolingSystem != originalStaticSystem && core.StaticCoolingSystem != H5058StaticCoolingSystemKind.None && core.StaticPumpCircuit is not null)
                core = core with { StaticPumpCircuit = AlignStaticPumpConsumer(core.StaticPumpCircuit, core.StaticCoolingSystem) };

            if(c.CoolingEquipment is not null)core=c.CoolingEquipment.Apply(core);
            var distributionData = data.Distribution;
            if (!string.IsNullOrWhiteSpace(c.DistributionTypeId) && !string.Equals(c.DistributionTypeId, "TEMPLATE", StringComparison.OrdinalIgnoreCase))
                distributionData = new EawCoolingDistributionData(
                    c.DistributionTypeId!, null, null, null, null,
                    core.CoolingTopology is H5058CoolingTopology.StaticOrDecentralOnly or H5058CoolingTopology.CombinedRltAndStatic ? core.StaticPumpCircuit : core.RltPumpCircuit,
                    data.SourceInputsClosed,
                    "H5058 source-backed cooling topology override from Zone Manager; normative emission/distribution efficiencies are resolved from the selected H5058 terminal/medium.");

            if(c.CoolingEquipment is not null && distributionData is not null)
            {
                var circuit=core.CoolingTopology==H5058CoolingTopology.RltOnly?core.RltPumpCircuit:core.StaticPumpCircuit;
                distributionData=distributionData with{PumpCircuit=circuit,DesignFlowCubicMetresPerSecond=circuit?.DeclaredDesignVolumeFlowCubicMetresPerSecond,DesignPressurePascal=circuit?.DeclaredDesignPressurePascal};
            }
            EawFrozenEn15316Part2Emission? en2CoolingSnapshot=null;
            if(c.En15316Part2Authoring is { Mode:"PREPARE" } en2Cooling)
            {
                var zoneNames=data.ZoneIds.Select(z=>z.Value).ToArray();
                en2CoolingSnapshot=en2Cooling.Freeze("COOLING",zoneNames,$"ZONE_MANAGER:{c.Source}");
                var missing=en2Cooling.MissingFields(zoneNames);
                diagnostics.Add(missing.Count>0
                    ? EawDiagnosticsFactory.Warning("EAW-EN15316-2-4A-INCOMPLETE",
                        "Cooling EN 15316-2 freeze unresolved: "+string.Join(", ",missing)+". H5058 unaffected.")
                    : EawDiagnosticsFactory.Info("EAW-EN15316-2-4A-FROZEN",
                        "Cooling EN 15316-2 STATIC_FROZEN_ONLY; sign adjudication and M2-2 required before calculation."));
            }
            var modified = data with
            {
                FrozenEn15316Part2Emission = en2CoolingSnapshot,
                DxCompressorEer = c.CoolingEquipment?.DxCompressorEer ?? data.DxCompressorEer,
                DxIndoorFanWatts = c.CoolingEquipment?.DxIndoorFanWatts ?? data.DxIndoorFanWatts,
                HydronicCooling = c.CoolingEquipment?.HydronicHourly?.Freeze(data.ZoneIds.Single().Value) ?? data.HydronicCooling,
                HydronicCompressorEer = c.CoolingEquipment?.HydronicHourly?.Eer ?? data.HydronicCompressorEer,
                RltOnlyCompressorEer = c.CoolingEquipment?.RltOnlyBranch?.HourlyCompressorEer ?? data.RltOnlyCompressorEer,
                EmissionTypeId = string.IsNullOrWhiteSpace(c.EmissionTypeId) || string.Equals(c.EmissionTypeId, "TEMPLATE", StringComparison.OrdinalIgnoreCase)
                    ? core.StaticCoolingSystem.ToString()
                    : c.EmissionTypeId!,
                Distribution = distributionData,
                CoreDefinition = core,
                Generator = c.CoolingEquipment is not null ? BuildingModelComponentRuntime.GeneratorDataFromDefinition(core) : data.Generator,
                SourceNote = data.SourceNote + $" Zone Manager numerical physical override: emission={c.EmissionTypeId ?? "template"}; distribution={c.DistributionTypeId ?? "template"}."
            };
            result.Add(system with
            {
                Summary = system.Summary + "; physical override",
                ValueFingerprint = EawFingerprint.Of(modified),
                Data = modified
            });
        }

        if (staticKind.HasValue || distributionMode.HasValue || string.Equals(SystemPresetCatalog.Normalize(c.EmissionTypeId ?? string.Empty), "RLT", StringComparison.Ordinal) || string.Equals(SystemPresetCatalog.Normalize(c.EmissionTypeId ?? string.Empty), "AIR", StringComparison.Ordinal))
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhysicalCoolingPropertiesBound,
                $"Cooling physical customization is applied to the H5058 numerical payload: emission={c.EmissionTypeId ?? "template"}; distribution={c.DistributionTypeId ?? "template"}; static-system={staticKind?.ToString() ?? "preset/RLT"}."));
        return result;
    }

    private enum CoolingDistributionMode { DirectOrStatic, Rlt }

    private static H5058StaticCoolingSystemKind? ResolveCoolingStaticSystem(string? id) => SystemPresetCatalog.Normalize(id ?? string.Empty) switch
    {
        "DIRECT_EXPANSION" or "ROOM_UNIT" => H5058StaticCoolingSystemKind.DirectExpansion,
        "FAN_COIL" => H5058StaticCoolingSystemKind.FanCoil8_14,
        "COOLING_CEILING" => H5058StaticCoolingSystemKind.CoolingCeiling16_18,
        "ACTIVATED_SLAB" => H5058StaticCoolingSystemKind.ActivatedSlab18_20,
        "INDUCTION" => H5058StaticCoolingSystemKind.Induction14_18,
        "RLT" or "AIR" or "" or "TEMPLATE" => null,
        _ => null,
    };

    private static CoolingDistributionMode? ResolveCoolingDistributionMode(string? id) => SystemPresetCatalog.Normalize(id ?? string.Empty) switch
    {
        "DIRECT_EXPANSION" or "DECENTRALIZED" or "CHILLED_WATER" or "STATIC_CHILLED_WATER" or "FAN_COIL" or "COOLING_CEILING" => CoolingDistributionMode.DirectOrStatic,
        "RLT_CHILLED_WATER" => CoolingDistributionMode.Rlt,
        "" or "TEMPLATE" => null,
        _ => null,
    };

    private static H5058PumpCircuitDefinition AlignStaticPumpConsumer(H5058PumpCircuitDefinition pump, H5058StaticCoolingSystemKind kind)
    {
        var consumer = kind switch
        {
            H5058StaticCoolingSystemKind.Induction14_18 => H5058PumpComponent.InductionUnit,
            H5058StaticCoolingSystemKind.FanCoil8_14 or H5058StaticCoolingSystemKind.CoolingCeiling16_18 or H5058StaticCoolingSystemKind.ActivatedSlab18_20 or H5058StaticCoolingSystemKind.ChilledWater6_12 => H5058PumpComponent.CoolingCeilingOrConvector,
            _ => pump.ConsumerHeatExchanger,
        };
        return pump with { ConsumerHeatExchanger = consumer, SourceNote = pump.SourceNote + $"; Zone Manager terminal={kind}" };
    }

    private static H5056HeatingDistributionAuthoringDefinition? MergeDistribution(
        H5056HeatingDistributionAuthoringDefinition? current,
        H5056HeatingDistributionAuthoringDefinition? overlay)
    {
        if (overlay is null) return current;
        current ??= new H5056HeatingDistributionAuthoringDefinition();
        return current with
        {
            SharedTwoPipeDistribution = overlay.SharedTwoPipeDistribution ?? current.SharedTwoPipeDistribution,
            SourceId = string.Join("; ", new[] { current.SourceId, overlay.SourceId }.Where(x => !string.IsNullOrWhiteSpace(x)))
        };
    }

    private static H5056EmitterType? ResolveHeatingEmitter(string? id) => SystemPresetCatalog.Normalize(id ?? string.Empty) switch
    {
        "RADIATOR" or "LOW_TEMPERATURE_RADIATOR" => H5056EmitterType.RadiatorOrIndividualHeater,
        "FLOOR_HEATING" or "SURFACE_HEATING" => H5056EmitterType.SurfaceHeating,
        "FAN_COIL" => H5056EmitterType.FanCoil,
        "" or "TEMPLATE" => null,
        _ => null,
    };

    private static H5056RoomControlType? ResolveHeatingControl(string? id) => SystemPresetCatalog.Normalize(id ?? string.Empty) switch
    {
        "ELECTRONIC_ROOM_CONTROL_WITH_OPTIMIZATION" or "INDIVIDUAL_ROOM_CONTROL" => H5056RoomControlType.ElectronicRoomControlWithOptimization,
        "PI_CONTROLLER_WITH_THERMOSTAT" => H5056RoomControlType.PiControllerWithThermostat,
        "ZONE_ROOM_THERMOSTAT_WITH_TIME_CONTROL" or "ROOM_CONTROL" => H5056RoomControlType.ZoneRoomThermostatWithTimeControl,
        "THERMOSTATIC_VALVES" or "THERMOSTATIC" => H5056RoomControlType.ThermostaticValves,
        "MANUAL_VALVES" => H5056RoomControlType.ManualValves,
        "NO_CONTROL" or "CENTRAL_CONTROL" => H5056RoomControlType.NoControl,
        "" or "TEMPLATE" => null,
        _ => null,
    };

    private static H5056HeatingDistributionAuthoringDefinition? ResolveHeatingDistribution(string? id) => SystemPresetCatalog.Normalize(id ?? string.Empty) switch
    {
        "CENTRAL_TWO_PIPE" => new H5056HeatingDistributionAuthoringDefinition(SharedTwoPipeDistribution: true, SourceId: "ZONE_MANAGER/CENTRAL_TWO_PIPE"),
        "CENTRAL" => new H5056HeatingDistributionAuthoringDefinition(SharedTwoPipeDistribution: false, SourceId: "ZONE_MANAGER/CENTRAL"),
        "" or "TEMPLATE" => null,
        _ => null,
    };

    private static (IReadOnlyList<EawVentilation>, IReadOnlyList<EawRltSystem>) MaterializeVentilation(
        BuildingModelSnapshot model,
        IReadOnlyDictionary<string, EawUseContextDefinition> uses,
        IReadOnlyDictionary<string, PropertyState<EawZoneServiceSelection>> states,
        IReadOnlyList<EawZoneSystemBinding> systemBindings,
        List<EawDiagnosticEntry> diagnostics)
    {
        var v = new List<EawVentilation>();
        var r = new List<EawRltSystem>();
        foreach (var g in states.GroupBy(x => new { x.Value.Value.Signature, x.Value.Source }).OrderBy(x => x.Key.Signature, StringComparer.Ordinal).ThenBy(x => x.Key.Source, StringComparer.Ordinal))
        {
            var selection = g.First().Value.Value;
            var source = g.First().Value.Source;
            var ids = g.Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (selection.Mode == EawSubsystemAuthoringMode.NotInstalled) continue;
            if (selection.Mode == EawSubsystemAuthoringMode.Custom)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentCustomVentilationUnsupported, "Custom Ventilation overrides must be authored through explicit advanced zone-owned systems in this stage; Zone Override supports the canonical NATURAL/MECHANICAL presets."));
                continue;
            }
            var atIds = ProviderPartition(ids, uses, diagnostics, "Ventilation", out var nonAtIds);
            if (atIds.Length > 0)
            {
                var atZones = BuildPresetZones(model, uses, atIds, diagnostics);
                var pair = ResultPresentationComponentRuntime.BuildVentilation(atZones, selection.PresetId ?? string.Empty, LegacyNormalize(selection.PresetId), diagnostics);
                var customization = VentilationCustomizationForSource(source, systemBindings);
                if (customization is not null)
                    pair = ApplyVentilationCustomization(pair, customization, diagnostics);
                v.AddRange(pair.Ventilation);
                r.AddRange(pair.Rlt);
            }
            if (nonAtIds.Length > 0)
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.ZoneAssignmentNonAustrianVentilation, $"Ventilation preset '{selection.PresetId}' retained as hourly service ownership for {nonAtIds.Length} non-AT zone(s); airflow demand remains owned by the non-AT Operating Profile/custom ventilation contract."));
        }
        return (v, r);
    }

    private static EawVentilationPhysicalCustomization? VentilationCustomizationForSource(string source, IReadOnlyList<EawZoneSystemBinding> bindings)
    {
        foreach (var binding in bindings)
        {
            var expected = $"System Set '{binding.SystemLabel}' (priority {binding.Priority})";
            if (string.Equals(source, expected, StringComparison.Ordinal)) return binding.VentilationPhysical;
        }
        return null;
    }

    private static (IReadOnlyList<EawVentilation> Ventilation, IReadOnlyList<EawRltSystem> Rlt) ApplyVentilationCustomization(
        (IReadOnlyList<EawVentilation> Ventilation, IReadOnlyList<EawRltSystem> Rlt) pair,
        EawVentilationPhysicalCustomization c,
        List<EawDiagnosticEntry> diagnostics)
    {
        var isNatural = c.SystemTypeId.Contains("NATURAL", StringComparison.OrdinalIgnoreCase);
        var fanMode = (c.FanDefinitionMode ?? "NORMATIVE_SFP").Trim().ToUpperInvariant();
        var hrMode = (c.HeatRecoveryMode ?? "TEMPLATE").Trim().ToUpperInvariant();
        var treatment = (c.AirTreatmentMode ?? "TEMPLATE").Trim().ToUpperInvariant();
        if(c.HeatRecoveryDuctCorrectionFactor is double f && (isNatural || !double.IsFinite(f) || f<0 || f>1))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringDuctCorrectionInvalid,"Duct correction requires mechanical ventilation and a fraction in [0,1]."));
        if (!(c.MechanicalCoverageFraction >= 0.0 && c.MechanicalCoverageFraction <= 1.0))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringCoverageInvalid, $"Ventilation mechanical coverage must be within [0,1], got {c.MechanicalCoverageFraction:G17}."));
        if (string.Equals(c.AirflowMode, "CUSTOM", StringComparison.OrdinalIgnoreCase) && (!c.DesignAirFlowCubicMetresPerHour.HasValue || c.DesignAirFlowCubicMetresPerHour <= 0.0))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringCustomFlowInvalid, "Ventilation custom airflow mode requires a positive design airflow in m³/h."));
        if (isNatural && (hrMode != "TEMPLATE" || fanMode != "NORMATIVE_SFP" || c.DesignAirFlowCubicMetresPerHour.HasValue || c.MechanicalCoverageFraction < 0.999999))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringNaturalMechanicalConflict, "Natural ventilation cannot own mechanical fan, heat-recovery, custom mechanical-airflow or partial mechanical-coverage parameters. Select a mechanical ventilation template or reset those fields."));
        if (fanMode == "CUSTOM_SFP" && (!c.SupplySpecificFanPower.HasValue || !c.ExtractSpecificFanPower.HasValue || c.SupplySpecificFanPower <= 0 || c.ExtractSpecificFanPower <= 0))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringSfpInvalid, "Custom SFP mode requires positive Supply and Extract SFP values."));
        if (fanMode == "PRESSURE_EFFICIENCY" && (!c.SupplyPressureRisePascal.HasValue || !c.ExtractPressureRisePascal.HasValue || !c.SupplyFanEfficiency.HasValue || !c.ExtractFanEfficiency.HasValue || c.SupplyPressureRisePascal <= 0 || c.ExtractPressureRisePascal <= 0 || c.SupplyFanEfficiency <= 0 || c.SupplyFanEfficiency > 1 || c.ExtractFanEfficiency <= 0 || c.ExtractFanEfficiency > 1))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringPressureEfficiencyInvalid, "Pressure+efficiency fan mode requires positive supply/extract pressure rise and fan efficiencies in (0,1]."));
        if(fanMode==LocalFanOwnership.Mode && new[]{c.SupplySpecificFanPower,c.ExtractSpecificFanPower,c.SupplyPressureRisePascal,c.ExtractPressureRisePascal,c.SupplyFanEfficiency,c.ExtractFanEfficiency}.Any(v=>v.HasValue))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringLocalFanAccountingConflict,"Local monthly plant ventilation accounting cannot retain independent fan ratings."));
        if (diagnostics.Any(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase) && DiagnosticCodes.IsVentilationAuthoringCode(x.Code)))
            return pair;

        var sharedProcess=c.CanonicalAhuProjection&&pair.Ventilation.Count>1;
        if(c.CanonicalAhuProjection && (pair.Rlt.Count!=pair.Ventilation.Count||pair.Rlt.Count==0||
            pair.Rlt.Any(r=>r.Data is not {} owner||pair.Ventilation.Count(v=>v.CoreVentilation is {} cv&&owner.ZoneIds.ToHashSet().SetEquals(cv.ZoneIds))!=1)))
        {diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuStatutoryOwnerInvalid,"Canonical AHU requires exact disjoint statutory ventilation branches."));return pair;}
        try {AhuNormativeProjection.ValidateSharedProjectionInputs(c,pair.Ventilation);}
        catch(InvalidOperationException ex){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AhuStatutoryBoundaryInvalid,ex.Message));return pair;}
        c.Humidifier?.Validate();c.AirHeating?.Validate();
        H5057HeatRecoveryKind? resolvedHr = hrMode switch
        {
            "NONE" => H5057HeatRecoveryKind.None,
            "SENSIBLE" or "HEAT" => H5057HeatRecoveryKind.Heat,
            "HEAT_AND_MOISTURE" or "HEAT+MOISTURE" => H5057HeatRecoveryKind.HeatAndMoisture,
            _ => null,
        };
        H5057ConditioningKind? resolvedTreatment = treatment switch
        {
            "NONE" => H5057ConditioningKind.None,
            "HEATING" => H5057ConditioningKind.Heating,
            "HEATING_HUMIDIFICATION_COOLING" => H5057ConditioningKind.HeatingHumidificationCooling,
            _ => null,
        };

        var customFlow=string.Equals(c.AirflowMode,"CUSTOM",StringComparison.OrdinalIgnoreCase);
        IReadOnlyDictionary<string,double>? partitionFlows=null;
        if(customFlow && pair.Ventilation.Count>1)
        {
            try{partitionFlows=VentilationSourceBinding.PartitionCustomFlow(pair.Ventilation,pair.Rlt,c.DesignAirFlowCubicMetresPerHour!.Value,sharedProcess);}
            catch(InvalidOperationException ex){diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringCommonFlowPartitionInvalid,ex.Message));return pair;}
            // Treatment overrides may not turn a linearly allocated LE plant into a process plant.
            if(!sharedProcess && (resolvedTreatment is not null && resolvedTreatment!=H5057ConditioningKind.None || c.SystemKind is not null && c.SystemKind!=H5057SystemKind.AirRenewal ||
               c.AirHeating is not null || c.Humidifier is {Kind:not H5057HumidifierKind.None} || c.NightVentilationAvailable==true))
            {diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.VentilationAuthoringCommonFlowPartitionInvalid,"Common flow partition is only supported for pure air renewal without night operation."));return pair;}
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.CommonDesignAirflowPartitioned,$"One common design flow {c.DesignAirFlowCubicMetresPerHour:G17} m3/h apportioned over {partitionFlows.Count} existing usage partitions using their resolved automatic flow proportions."));
        }
        double? VentFlow(VentilationDefinition v)=>customFlow?(partitionFlows is null?c.DesignAirFlowCubicMetresPerHour:partitionFlows[v.Id.Value]):v.MechanicalAirFlowCubicMetresPerHour;
        double? RltFlow(EawRltSystemData d)=>customFlow?(partitionFlows is null?c.DesignAirFlowCubicMetresPerHour:partitionFlows[pair.Ventilation.Single(v=>v.CoreVentilation!.ZoneIds.ToHashSet().SetEquals(d.ZoneIds)).CoreVentilation!.Id.Value]):d.DesignAirFlowCubicMetresPerHour;

        var vent = pair.Ventilation.Select(x => x.CoreVentilation is null ? x : x with
        {
            Summary = x.Summary + "; Zone Manager ventilation physical override",
            ValueFingerprint = EawFingerprint.Of(new { x.ValueFingerprint, c.Fingerprint }),
            CoreVentilation = x.CoreVentilation with
            {
                MechanicalAirFlowCubicMetresPerHour = VentFlow(x.CoreVentilation),
                MechanicalVentilatedVolumeFraction = isNatural ? 0.0 : c.MechanicalCoverageFraction,
                HeatRecoveryDuctCorrectionFactor = c.HeatRecoveryDuctCorrectionFactor ?? x.CoreVentilation.HeatRecoveryDuctCorrectionFactor,
                HeatRecoveryTemperatureEfficiency = resolvedHr == H5057HeatRecoveryKind.None ? null : c.HeatRecoveryTemperatureEfficiency ?? x.CoreVentilation.HeatRecoveryTemperatureEfficiency,
                HeatRecoveryMoistureEfficiency = resolvedHr == H5057HeatRecoveryKind.None ? null : c.HeatRecoveryMoistureEfficiency ?? x.CoreVentilation.HeatRecoveryMoistureEfficiency,
                SummerBypassAvailable = c.SummerBypassAvailable ?? x.CoreVentilation.SummerBypassAvailable,
                NightVentilationAvailable = c.NightVentilationAvailable ?? x.CoreVentilation.NightVentilationAvailable,
                GroundHeatExchangerEfficiencyHeating = c.GroundHeatExchangerEfficiencyHeating,
                GroundHeatExchangerEfficiencyCooling = c.GroundHeatExchangerEfficiencyCooling,
            }
        }).ToArray();

        // A process preset is a topology, not a closed humidifier/heater source. Once
        // both missing physical inputs are explicitly declared, release only this input
        // gate; downstream H5057/H5056 source and statutory gates remain independent.
        bool ProcessInputsDeclared(EawRltSystemData d)
        {
            var kind=c.SystemKind??d.SystemKind;
            var conditioning=resolvedTreatment??d.Conditioning;
            return pair.Rlt.Count==1 && pair.Ventilation.Count==1 && d.ZoneIds.Count==1 &&
                kind is H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess &&
                conditioning is H5057ConditioningKind.Heating or H5057ConditioningKind.HeatingHumidificationCooling &&
                c.Humidifier is {SourceInputsClosed:true,Kind:not H5057HumidifierKind.None} &&
                c.AirHeating is {SourceInputsClosed:true,Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect} &&
                c.MechanicalCoverageFraction==1 &&
                (kind!=H5057SystemKind.VariableVolumeProcess || customFlow && c.DesignAirFlowCubicMetresPerHour is double q && double.IsFinite(q) && q>0);
        }

        var rlt = pair.Rlt.Select(x => x.Data is null ? x : x with
        {
            Summary = x.Summary + "; Zone Manager ventilation physical override",
            ValueFingerprint = EawFingerprint.Of(new { x.ValueFingerprint, c.Fingerprint }),
            Data = x.Data with
            {
                DesignAirFlowCubicMetresPerHour = RltFlow(x.Data),
                HeatRecoveryKind = resolvedHr ?? x.Data.HeatRecoveryKind,
                HeatRecoveryFraction = resolvedHr == H5057HeatRecoveryKind.None ? null : c.HeatRecoveryTemperatureEfficiency ?? x.Data.HeatRecoveryFraction,
                MoistureRecoveryFraction = resolvedHr == H5057HeatRecoveryKind.None ? null : c.HeatRecoveryMoistureEfficiency ?? x.Data.MoistureRecoveryFraction,
                SupplySpecificFanPower = fanMode == "CUSTOM_SFP" ? c.SupplySpecificFanPower : fanMode == "PRESSURE_EFFICIENCY" || fanMode==LocalFanOwnership.Mode ? null : x.Data.SupplySpecificFanPower,
                ExtractSpecificFanPower = fanMode == "CUSTOM_SFP" ? c.ExtractSpecificFanPower : fanMode == "PRESSURE_EFFICIENCY" || fanMode==LocalFanOwnership.Mode ? null : x.Data.ExtractSpecificFanPower,
                UseNormativeDefaultSfp = fanMode == "NORMATIVE_SFP" || ResidentialFanBinding.IsHeatingOnly(fanMode),
                SupplyPressureRisePascal = fanMode == "PRESSURE_EFFICIENCY" ? c.SupplyPressureRisePascal : null,
                ExtractPressureRisePascal = fanMode == "PRESSURE_EFFICIENCY" ? c.ExtractPressureRisePascal : null,
                SupplyFanEfficiency = fanMode == "PRESSURE_EFFICIENCY" ? c.SupplyFanEfficiency : null,
                ExtractFanEfficiency = fanMode == "PRESSURE_EFFICIENCY" ? c.ExtractFanEfficiency : null,
                MechanicalVentilatedVolumeFraction = c.MechanicalCoverageFraction,
                SummerBypassAvailable = c.SummerBypassAvailable,
                GroundHeatExchangerEfficiencyHeating = c.GroundHeatExchangerEfficiencyHeating,
                GroundHeatExchangerEfficiencyCooling = c.GroundHeatExchangerEfficiencyCooling,
                // Preserve the single-zone calendar too; only multi-branch settlement uses a shared fan owner.
                CommonCavCalendar = c.CanonicalAhuProjection ? c.CommonCavCalendar : x.Data.CommonCavCalendar,
                SystemKind = c.SystemKind ?? x.Data.SystemKind,
                Conditioning = resolvedTreatment ?? x.Data.Conditioning,
                Humidifier = c.Humidifier ?? x.Data.Humidifier,
                AirHeating = c.AirHeating ?? x.Data.AirHeating,
                HeatingSupplyTemperatureLimitCelsius = c.HeatingSupplyTemperatureLimitCelsius ?? x.Data.HeatingSupplyTemperatureLimitCelsius,
                CoolingSupplyTemperatureLimitCelsius = c.CoolingSupplyTemperatureLimitCelsius ?? x.Data.CoolingSupplyTemperatureLimitCelsius,
                FanDefinitionMode = fanMode,
                AirTreatmentMode = treatment,
                SourceInputsClosed = (c.SystemKind??x.Data.SystemKind) is H5057SystemKind.ConstantVolumeProcess or H5057SystemKind.VariableVolumeProcess ? ProcessInputsDeclared(x.Data) : x.Data.SourceInputsClosed,
                SourceNote = x.Data.SourceNote + (ProcessInputsDeclared(x.Data) ? " REF14C10 explicitly declared process humidifier and indirect air heater; input gate only." : "") + " Zone Manager physical ventilation override; functional hygienic ACH/schedules/n50/zone volume remain upstream-owned.",
            }
        }).ToArray();
        if(sharedProcess)
        {
            var data=rlt[0].Data! with{ZoneIds=rlt.SelectMany(x=>x.Data!.ZoneIds).ToArray(),OperatingProfileId=null,
                DesignAirFlowCubicMetresPerHour=c.DesignAirFlowCubicMetresPerHour,SourceInputsClosed=false,CanonicalSharedProcessProjection=true,CommonCavCalendar=c.CommonCavCalendar,
                SourceNote="HF2DQ-HF2A shared process AHU; common design flow conserved; nonlinear process settlement HOLD."};
            rlt=new[]{rlt[0] with{Summary="Canonical shared process AHU; profile branches="+vent.Length,ValueFingerprint=EawFingerprint.Of(data),Data=data}};
        }
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.VentilationAuthoringResolved, $"Ventilation physical configuration resolved for system '{c.SystemTypeId}': airflow={c.AirflowMode}, coverage={c.MechanicalCoverageFraction:P0}, HR={c.HeatRecoveryMode}, fans={c.FanDefinitionMode}, treatment={c.AirTreatmentMode}. Functional-owned hygienic requirements remain read-only."));
        return (vent, rlt);
    }

    private static string[] ProviderPartition(IReadOnlyCollection<string> ids, IReadOnlyDictionary<string, EawUseContextDefinition> uses, List<EawDiagnosticEntry> diagnostics, string service, out string[] nonAtIds)
    {
        var at = new List<string>();
        var nonAt = new List<string>();
        foreach (var id in ids)
        {
            if (!uses.TryGetValue(id, out var use) || (use.Profile is null && use.OperatingProfile is null))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentIndoorProfileMissing, $"Zone '{id}' has no source-resolved Indoor Conditions profile for {service} system materialization."));
                continue;
            }
            if (use.Profile is not null) at.Add(id);
            else nonAt.Add(id);
        }
        nonAtIds = nonAt.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        return at.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<EawLightingSystem> MaterializeLighting(BuildingModelSnapshot model, IReadOnlyDictionary<string, PropertyState<EawLightingDefinitionTemplate?>> states, List<EawDiagnosticEntry> diagnostics)
    {
        var result = new List<EawLightingSystem>();
        foreach (var zone in model.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            if (!states.TryGetValue(zone.ZoneId, out var state) || state.Value is null) continue;
            var t = state.Value;
            var room = 1d;
            var roomSource = "B8110-6-1 Table 11 standard room-load factor μL=1";
            if (t.RoomLoadTreatment == "EXHAUST_LUMINAIRE" && t.ExhaustAirPath.HasValue && t.SpecificAirflowCubicMetresPerHourPerWatt.HasValue)
            {
                room = new B8110LightingRoomLoadFactorCatalog().ResolveExact(t.ExhaustAirPath.Value, t.SpecificAirflowCubicMetresPerHourPerWatt.Value);
                roomSource = $"B8110 Table 11 {t.ExhaustAirPath}/{t.SpecificAirflowCubicMetresPerHourPerWatt:0.###}";
            }
            var def = new H5059LightingDefinition(new ZoneId(zone.ZoneId), t.Method, 1d, t.Luminaire, t.Lamp, t.OccupancyControl, t.ConstantLightSystem, t.EmergencyLighting, t.SpecificConnectedLightingPowerWattsPerSquareMetre, null, t.Source);
            var sys = new EawLightingSystemDefinition(def, room, roomSource)
            {DimmingAvailable=t.DimmingAvailable, DaylightDeskModel=t.DaylightDeskModel,
             RatedArtificialIlluminanceLux=t.RatedArtificialIlluminanceLux,
             DimmingCurve=t.DimmingCurve, SwitchingGroups=t.SwitchingGroups}.Validate();
            result.Add(new EawLightingSystem($"{ZoneAssignmentNaming.DisplayName(model, zone)}: {t.Lamp}", EawFingerprint.Of(sys), false) { Definition = sys });
        }
        return result;
    }

    private static IReadOnlyList<EawZone> BuildPresetZones(BuildingModelSnapshot model, IReadOnlyDictionary<string, EawUseContextDefinition> uses, IReadOnlyCollection<string> ids, List<EawDiagnosticEntry> diagnostics)
    {
        var wanted = ids.ToHashSet(StringComparer.Ordinal);
        var result = new List<EawZone>();
        foreach (var zone in model.Zones.Where(x => wanted.Contains(x.ZoneId)).OrderBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            if (!uses.TryGetValue(zone.ZoneId, out var use) || use.Profile is null)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.ZoneAssignmentIndoorProfileMissing, $"Zone '{zone.ZoneId}' has no AT/B8110 Indoor Conditions profile for national H505x materialization."));
                continue;
            }
            var core = new EawUseZone(new ZoneId(zone.ZoneId), ZoneAssignmentNaming.DisplayName(model, zone), use.Profile.Id, zone.FloorAreaM2, zone.VolumeM3, ConstructionMassClass.Medium, null, true, use.CoolingSetpointCelsius.HasValue, null, zone.FloorAreaM2)
            {
                ResidentialCoolingInternalGainsWattsPerSquareMetre = use.ResidentialCoolingInternalGainsWattsPerSquareMetre,
                ProfileOverrides = use.ProfileOverrides,
            };
            result.Add(new EawZone($"Stage-G zone {zone.ZoneId}", EawFingerprint.Of(new { zone.ZoneId, use.Profile.Id }), false) { CoreZone = core });
        }
        return result;
    }

    private static bool SameIds(IEnumerable<string>? actual, IReadOnlyCollection<string> expected)
    {
        if (actual is null) return false;
        return actual.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expected.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);
    }

    private static string LegacyNormalize(string? text) => new((text ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static bool IsError(EawDiagnosticEntry x) => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);

    private static string ServiceLabel(EawZoneServiceSelection? selection, IEnumerable<EawContractValue> resolved, string zoneId, string service)
    {
        if (selection is not null) return selection.Mode switch
        {
            EawSubsystemAuthoringMode.NotInstalled => "Not installed",
            EawSubsystemAuthoringMode.PresetReference => SystemPresetCatalog.DisplayName(selection.PresetId),
            EawSubsystemAuthoringMode.Custom => "Custom",
            _ => selection.Signature
        };
        return resolved.Any() ? "Resolved custom/default" : $"{service}: not installed";
    }

    private static string LightingLabel(EawLightingDefinitionTemplate? template, IReadOnlyList<EawLightingSystem> systems, string zoneId)
    {
        if (template is not null) return $"{template.Lamp} / {template.Luminaire}";
        var found = systems.FirstOrDefault(x => string.Equals(x.Definition?.H5059.ZoneId.Value, zoneId, StringComparison.Ordinal));
        return found?.Definition is null ? "Not assigned" : $"{found.Definition.H5059.LampType} / {found.Definition.H5059.LuminaireType}";
    }
}
