using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.Climate;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage-D boundary that resolves public preset references to the same typed subsystem contracts
/// produced by the custom assemblers. Resolution is deliberately deferred until Building Model
/// and per-zone Indoor Conditions are available, so no system component owns use/airflow demand.
/// </summary>
public static class SystemPresetMaterializer
{
    private static readonly At2025ClimateDataRepository Repository = new();
    private static readonly At2025UsageProfileService UsageProfiles = new(Repository);
    public sealed record Resolution(
        EawBuildingSystems Systems,
        IReadOnlyList<EawDiagnosticEntry> Diagnostics,
        bool Ready);

    public static Resolution Resolve(
        EawBuildingSystems authored,
        BuildingModelSnapshot model,
        IReadOnlyDictionary<string, EawUseContextDefinition> useByZoneId)
    {
        ArgumentNullException.ThrowIfNull(authored);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(useByZoneId);

        if (authored.TechnicalSystemSelections is null)
            return new Resolution(authored, Array.Empty<EawDiagnosticEntry>(), !authored.IsPlaceholder);

        var diagnostics = new List<EawDiagnosticEntry>();
        var selections = authored.TechnicalSystemSelections;
        var missingUseOwnership = model.Zones
            .Where(z => !useByZoneId.TryGetValue(z.ZoneId, out var use) || (use.Profile is null && use.OperatingProfile is null))
            .Select(z => z.ZoneId)
            .ToArray();
        foreach (var zoneId in missingUseOwnership)
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.ZoneSystemProfileMissing,
                $"Zone '{zoneId}' has neither an AT/B8110 use profile nor an hourly Operating Profile; system ownership cannot be resolved."));

        // Keep the certified AT/B8110 materialization path exactly separate from the non-AT hourly path.
        // A zone is AT-owned whenever Profile != null, irrespective of whether an hourly OperatingProfile is also
        // attached as a schedule.  The SIA/non-AT branch is legal only for the explicit complementary state
        // Profile == null && OperatingProfile != null.  This prevents an hourly schedule from accidentally
        // diverting a valid Austrian use profile away from the established H5056/H5057/H5058/H5059 materializer.
        var atZoneIds = model.Zones
            .Where(z => useByZoneId.TryGetValue(z.ZoneId, out var use) && use.Profile is not null)
            .Select(z => z.ZoneId)
            .ToArray();
        var nonAtHourlyZoneIds = model.Zones
            .Where(z => useByZoneId.TryGetValue(z.ZoneId, out var use) && use.Profile is null && use.OperatingProfile is not null)
            .Select(z => z.ZoneId)
            .ToArray();
        var allAt = missingUseOwnership.Length == 0 && atZoneIds.Length == model.Zones.Count;
        var allNonAtHourly = missingUseOwnership.Length == 0 && nonAtHourlyZoneIds.Length == model.Zones.Count;

        IReadOnlyList<EawHeatingSystem> heating;
        IReadOnlyList<EawCoolingSystem> cooling;
        IReadOnlyList<EawVentilation> ventilation;
        IReadOnlyList<EawRltSystem> rlt;
        IReadOnlyList<EawDhwSystem> dhw;
        IReadOnlyList<EawLightingSystem> lighting;
        if (allAt)
        {
            // Legacy/certified Austrian branch: preserve the pre-SIA Stage-D heating + DHW materialization
            // unchanged for B8110-owned zones.  OperatingProfile, when additionally present, is only an hourly
            // schedule and must not change national system ownership.
            var zones = BuildPresetZones(model, useByZoneId, diagnostics);
            heating = ResolveHeating(authored, zones, selections.Heating, diagnostics);
            cooling = ResolveCooling(authored, zones, selections.Cooling, diagnostics);
            (ventilation, rlt) = ResolveVentilation(authored, zones, selections.Ventilation, diagnostics);
            dhw = ResolveDhw(authored, heating, selections, diagnostics);
            lighting = ResolveLighting(authored, zones, diagnostics);
        }
        else if (allNonAtHourly)
        {
            // SIA/other hourly operating profiles are valid M2 owners but are not B8110/H505x usage profiles.
            // Do not invent a national usage-group mapping merely to materialize AT system equations. Keep any
            // explicitly authored custom typed systems, retain Stage-D selections for the country-neutral hourly
            // ownership adapter, and defer national H505x final-energy materialization as not applicable.
            heating = selections.Heating.Mode == EawSubsystemAuthoringMode.NotInstalled ? Array.Empty<EawHeatingSystem>() : authored.Heating;
            cooling = selections.Cooling.Mode == EawSubsystemAuthoringMode.NotInstalled ? Array.Empty<EawCoolingSystem>() : authored.Cooling;
            ventilation = selections.Ventilation.Mode == EawSubsystemAuthoringMode.NotInstalled ? Array.Empty<EawVentilation>() : authored.Ventilation;
            rlt = selections.Ventilation.Mode == EawSubsystemAuthoringMode.NotInstalled ? Array.Empty<EawRltSystem>() : authored.Rlt;
            dhw = selections.Dhw.Mode == EawSubsystemAuthoringMode.NotInstalled ? Array.Empty<EawDhwSystem>() : authored.Dhw;
            lighting = authored.Lighting;
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.NonAustrianHourlyPresetOwnership,
                "Hourly Operating Profile ownership is present with Profile == null. Stage-D preset identities are retained for ISO 52016 system ownership, while H5056/H5057/H5058/H5059 materialization is intentionally skipped rather than fabricating an Austrian usage-group mapping."));
        }
        else
        {
            // Mixed-provider ownership is source-safe when materialization is partitioned by provider.
            // AT/B8110 zones keep the certified H505x typed path; non-AT hourly zones retain only the
            // Stage-D preset identity for the country-neutral hourly ownership adapter. No AT usage profile
            // is fabricated for SIA/non-AT zones and AT zones are never demoted to generic ownership.
            var atZones = BuildPresetZones(model, useByZoneId, diagnostics, atZoneIds);
            heating = ResolveHeating(authored, atZones, selections.Heating, diagnostics);
            cooling = ResolveCooling(authored, atZones, selections.Cooling, diagnostics);
            (ventilation, rlt) = ResolveVentilation(authored, atZones, selections.Ventilation, diagnostics);
            dhw = atZones.Count == 0
                ? (selections.Dhw.Mode == EawSubsystemAuthoringMode.NotInstalled ? Array.Empty<EawDhwSystem>() : authored.Dhw)
                : ResolveDhw(authored, heating, selections, diagnostics);
            lighting = ResolveLighting(authored, atZones, diagnostics);
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.MixedUsePresetPartition,
                $"Mixed provider ownership partitioned deterministically: AT/B8110 zones={atZoneIds.Length} use H505x typed materialization; non-AT hourly zones={nonAtHourlyZoneIds.Length} retain Stage-D preset identities for country-neutral hourly ownership. No cross-standard usage-profile mapping was created."));
        }

        var invalid = authored.IsPlaceholder || diagnostics.Any(IsError);
        var resolved = new EawBuildingSystems(
            $"Stage D resolved systems: H={heating.Count}; C={cooling.Count}; V={ventilation.Count}; RLT={rlt.Count}; DHW={dhw.Count}; SolarThermal={authored.SolarThermal.Count}; PV={authored.Photovoltaic.Count}",
            EawFingerprint.Of(new
            {
                Selections = selections,
                Heating = heating.Select(x => x.ValueFingerprint).ToArray(),
                Cooling = cooling.Select(x => x.ValueFingerprint).ToArray(),
                Ventilation = ventilation.Select(x => x.ValueFingerprint).ToArray(),
                Rlt = rlt.Select(x => x.ValueFingerprint).ToArray(),
                Dhw = dhw.Select(x => x.ValueFingerprint).ToArray(),
                Lighting = lighting.Select(x => x.ValueFingerprint).ToArray(),
                Solar = authored.SolarThermal.Select(x => x.ValueFingerprint).ToArray(),
                Pv = authored.Photovoltaic.Select(x => x.ValueFingerprint).ToArray(),
                FrozenDistrictEnergyNetworks=authored.FrozenDistrictEnergyNetworks.Select(x=>x.Authoring).ToArray(),
            }),
            invalid)
        {
            FrozenDistrictEnergyNetworks = authored.FrozenDistrictEnergyNetworks,
            Heating = heating,
            Cooling = cooling,
            Ventilation = ventilation,
            Rlt = rlt,
            Dhw = dhw,
            Lighting = lighting,
            SolarThermal = authored.SolarThermal,
            Photovoltaic = authored.Photovoltaic,
            Battery = authored.Battery,
            Chp = authored.Chp,
            TechnicalSystemSelections = selections,
            PresetManifest = authored.PresetManifest,
            PreferredThermalBridgeMethod = authored.PreferredThermalBridgeMethod,
            RequestedThermalBridgePolicy = authored.RequestedThermalBridgePolicy,
        };

        resolved = PreserveBuildingOwnedEquipment(authored,resolved);

        diagnostics.Add(EawDiagnosticsFactory.Info(
            DiagnosticCodes.PresetResolutionCompleted,
            "All installed Stage-D preset references were resolved at EPB Model ownership boundary to the same EawHeatingSystem/EawCoolingSystem/EawVentilation+EawRltSystem/EawDhwSystem contracts accepted from custom assemblers. Downstream code does not branch on preset-vs-custom authoring mode."));
        return new Resolution(resolved, diagnostics, !invalid);
    }

    /// <summary>Preset/zone service materialization does not own the building's
    /// explicit native equipment. Preserve these exact contracts and bind their
    /// content to the output fingerprint, independently of service presets.</summary>
    internal static EawBuildingSystems PreserveBuildingOwnedEquipment(EawBuildingSystems authored,EawBuildingSystems resolved)
    {
        if(authored.PhysicalFanCoils is {} fanCoils)
            resolved=resolved with{PhysicalFanCoils=fanCoils,ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,fanCoils})};
        if(authored.PhysicalProfileSources is {} profiles)
            resolved=resolved with {PhysicalProfileSources=profiles,ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,profiles})};
        if(authored.StaticHydronicEquipment is {} hydronic)
            resolved=resolved with {StaticHydronicEquipment=hydronic,ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,hydronic})};
        if(authored.StaticEnvironmentalEquipment is {} environmental)
            resolved=resolved with {StaticEnvironmentalEquipment=environmental,ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,environmental})};
        // HF2 treatment belongs to the building, not to the resolved usage partition.
        // Preserve even an incomplete declaration so the existing hourly guards can
        // reject it instead of silently turning an installed coil into passive air.
        if(authored.PassiveAhuCoupling || authored.HeatingCoil is not null || authored.CoolingCoil is not null)
            resolved=resolved with {
                PassiveAhuCoupling=authored.PassiveAhuCoupling,
                HeatingCoil=authored.HeatingCoil,
                CoolingCoil=authored.CoolingCoil,
                ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,FingerprintPassiveAhuCoupling = authored.PassiveAhuCoupling,
                    authored.HeatingCoil,authored.CoolingCoil})
            };
        if(authored.AhuMonthlyCooling is {} coolingProjection)
            resolved=resolved with{AhuMonthlyCooling=coolingProjection,ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,coolingProjection})};
        // Preserve the legacy fingerprint for the completely absent inventory.
        if(authored.NativeAhus.Count==0&&authored.NativeCo2Zones.Count==0&&authored.NativeAirNetworks.Count==0&&
           authored.FrozenPumps.Count==0&&authored.PumpControls.Count==0&&authored.CircuitControls.Count==0&&
           authored.PumpRoutings.Count==0&&authored.PhysicalDeviceNodes.Count==0&&authored.PhysicalHeatBasisPolicy=="AUDIT_ONLY"&&
           authored.NativeDeviceBindings.Count==0&&authored.DeviceH5050Bindings.Count==0)return resolved;
        return resolved with
        {
            NativeAhus=authored.NativeAhus,NativeCo2Zones=authored.NativeCo2Zones,
            NativeAirNetworks=authored.NativeAirNetworks,FrozenPumps=authored.FrozenPumps,
            PumpControls=authored.PumpControls,CircuitControls=authored.CircuitControls,
            PumpRoutings=authored.PumpRoutings,PhysicalDeviceNodes=authored.PhysicalDeviceNodes,
            PhysicalHeatBasisPolicy=authored.PhysicalHeatBasisPolicy,NativeDeviceBindings=authored.NativeDeviceBindings,
            DeviceH5050Bindings=authored.DeviceH5050Bindings,
            ValueFingerprint=EawFingerprint.Of(new{Base=resolved.ValueFingerprint,FingerprintNativeAhus = authored.NativeAhus,FingerprintNativeCo2Zones = authored.NativeCo2Zones,
                FingerprintNativeAirNetworks = authored.NativeAirNetworks,FingerprintFrozenPumps = authored.FrozenPumps,FingerprintPumpControls = authored.PumpControls,FingerprintCircuitControls = authored.CircuitControls,
                FingerprintPumpRoutings = authored.PumpRoutings,FingerprintAuthoredPhysicalDeviceNodes = authored.PhysicalDeviceNodes,FingerprintPhysicalHeatBasisPolicy = authored.PhysicalHeatBasisPolicy,FingerprintNativeDeviceBindings = authored.NativeDeviceBindings,
                FingerprintDeviceH5050Bindings = authored.DeviceH5050Bindings})
        };
    }

    private static IReadOnlyList<EawZone> BuildPresetZones(
        BuildingModelSnapshot model,
        IReadOnlyDictionary<string, EawUseContextDefinition> useByZoneId,
        List<EawDiagnosticEntry> diagnostics,
        IReadOnlyCollection<string>? restrictToZoneIds = null)
    {
        var result = new List<EawZone>();
        var wanted = restrictToZoneIds is null ? null : restrictToZoneIds.ToHashSet(StringComparer.Ordinal);
        foreach (var zone in model.Zones.Where(z => wanted is null || wanted.Contains(z.ZoneId)).OrderBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            if (!useByZoneId.TryGetValue(zone.ZoneId, out var use) || use.Profile is null)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.ZoneSystemProfileMissing,
                    $"Zone '{zone.ZoneId}' has no source-resolved Indoor Conditions/use profile; Stage-D system presets cannot be materialized without inventing usage ownership."));
                continue;
            }
            if (!double.IsFinite(zone.FloorAreaM2) || zone.FloorAreaM2 <= 0d || !double.IsFinite(zone.VolumeM3) || zone.VolumeM3 <= 0d)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(
                    DiagnosticCodes.PresetInvalidZoneGeometry,
                    $"Zone '{zone.ZoneId}' has invalid floor area/volume for system-preset materialization: A={zone.FloorAreaM2}, V={zone.VolumeM3}."));
                continue;
            }

            var core = new EawUseZone(
                new ZoneId(zone.ZoneId),
                zone.ZoneId,
                use.Profile.Id,
                zone.FloorAreaM2,
                zone.VolumeM3,
                ConstructionMassClass.Medium,
                null,
                IsHeated: true,
                IsCooled: use.CoolingSetpointCelsius.HasValue,
                Provenance: null,
                ConditionedNetFloorAreaSquareMetres: zone.FloorAreaM2)
            {
                ResidentialCoolingInternalGainsWattsPerSquareMetre=use.ResidentialCoolingInternalGainsWattsPerSquareMetre,
                ProfileOverrides=use.ProfileOverrides,
            };
            result.Add(new EawZone($"Stage-D preset zone {zone.ZoneId}", EawFingerprint.Of(new { zone.ZoneId, use.Profile.Id }), false)
            {
                CoreZone = core,
                NumberOfDwellingUnits = null,
            });
        }
        return result;
    }

    private static IReadOnlyList<EawHeatingSystem> ResolveHeating(
        EawBuildingSystems authored,
        IReadOnlyList<EawZone> zones,
        EawSubsystemSelection selection,
        List<EawDiagnosticEntry> diagnostics)
    {
        return selection.Mode switch
        {
            EawSubsystemAuthoringMode.NotInstalled => EnsureEmpty(authored.Heating, "Heating", diagnostics),
            EawSubsystemAuthoringMode.Custom => EnsureCustom(authored.Heating, "Heating", selection, diagnostics),
            EawSubsystemAuthoringMode.PresetReference => ResultPresentationComponentRuntime.BuildHeating(
                zones,
                selection.PresetId ?? string.Empty,
                LegacyNormalize(selection.PresetId),
                diagnostics),
            _ => Array.Empty<EawHeatingSystem>(),
        };
    }

    private static IReadOnlyList<EawCoolingSystem> ResolveCooling(
        EawBuildingSystems authored,
        IReadOnlyList<EawZone> zones,
        EawSubsystemSelection selection,
        List<EawDiagnosticEntry> diagnostics)
    {
        return selection.Mode switch
        {
            EawSubsystemAuthoringMode.NotInstalled => EnsureEmpty(authored.Cooling, "Cooling", diagnostics),
            EawSubsystemAuthoringMode.Custom => EnsureCustom(authored.Cooling, "Cooling", selection, diagnostics),
            EawSubsystemAuthoringMode.PresetReference => ResultPresentationComponentRuntime.BuildCooling(
                zones,
                selection.PresetId ?? string.Empty,
                LegacyNormalize(selection.PresetId),
                diagnostics),
            _ => Array.Empty<EawCoolingSystem>(),
        };
    }

    private static (IReadOnlyList<EawVentilation> Ventilation, IReadOnlyList<EawRltSystem> Rlt) ResolveVentilation(
        EawBuildingSystems authored,
        IReadOnlyList<EawZone> zones,
        EawSubsystemSelection selection,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (selection.Mode == EawSubsystemAuthoringMode.NotInstalled)
        {
            EnsureEmpty(authored.Ventilation, "Ventilation", diagnostics);
            EnsureEmpty(authored.Rlt, "RLT", diagnostics);
            return (Array.Empty<EawVentilation>(), Array.Empty<EawRltSystem>());
        }
        if (selection.Mode == EawSubsystemAuthoringMode.Custom)
        {
            if (authored.Ventilation.Count == 0 && authored.Rlt.Count == 0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationCustomVentilationMissing, "Ventilation is marked CUSTOM but no typed EawVentilation/EawRltSystem is attached."));
            return (authored.Ventilation, authored.Rlt);
        }
        return ResultPresentationComponentRuntime.BuildVentilation(
            zones,
            selection.PresetId ?? string.Empty,
            LegacyNormalize(selection.PresetId),
            diagnostics);
    }

    private static IReadOnlyList<EawDhwSystem> ResolveDhw(
        EawBuildingSystems authored,
        IReadOnlyList<EawHeatingSystem> heating,
        EawSystemsSelectionSet selections,
        List<EawDiagnosticEntry> diagnostics)
    {
        var selection = selections.Dhw;
        if (selection.Mode == EawSubsystemAuthoringMode.NotInstalled)
            return EnsureEmpty(authored.Dhw, "DHW", diagnostics);
        if (selection.Mode == EawSubsystemAuthoringMode.Custom)
            return EnsureCustom(authored.Dhw, "DHW", selection, diagnostics);

        var preset = selection.PresetId ?? string.Empty;
        if (!string.Equals(preset, "SHARED_HEATING_GENERATOR", StringComparison.Ordinal))
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationDhwPresetUnsupported, $"DHW preset '{preset}' has no source-closed Stage-D materializer."));
            return Array.Empty<EawDhwSystem>();
        }
        if (selections.Heating.Mode == EawSubsystemAuthoringMode.NotInstalled || heating.Count == 0)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(
                DiagnosticCodes.SharedDhwHeatingMissing,
                "DHW preset SHARED_HEATING_GENERATOR requires an installed/resolved Heating subsystem. A DHW-only generator is not inferred."));
            return Array.Empty<EawDhwSystem>();
        }

        var result = new List<EawDhwSystem>();
        foreach (var h in heating)
        {
            if (h.Data is null)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationDhwHeatingDataMissing, "Resolved Heating subsystem has no typed data and cannot own SHARED_HEATING_GENERATOR DHW."));
                continue;
            }
            var data = new EawDhwSystemData(
                h.Data.ZoneIds,
                Distribution: null,
                Storage: null,
                Generator: h.Data.Generator,
                Circulation: false,
                SourceInputsClosed: h.Data.SourceInputsClosed,
                SourceNote: $"Stage D source-backed DHW service ownership shares the explicitly resolved Heating generator for zones [{string.Join(",", h.Data.ZoneIds.Select(x => x.Value))}]. The underlying H 5056 service topology remains the resolved heating/DHW preset; no independent DHW generator/distribution/circulation is invented.");
            result.Add(new EawDhwSystem(
                $"DHW shared heating generator; zones={h.Data.ZoneIds.Count}",
                EawFingerprint.Of(data),
                false) { Data = data });
        }
        return result;
    }


    private static IReadOnlyList<EawLightingSystem> ResolveLighting(
        EawBuildingSystems authored,
        IReadOnlyList<EawZone> zones,
        List<EawDiagnosticEntry> diagnostics)
    {
        var result = authored.Lighting.ToList();
        var assigned = result
            .Where(x => x.Definition is not null)
            .Select(x => x.Definition!.H5059.ZoneId.Value)
            .ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var zone in zones)
        {
            var core = zone.CoreZone;
            if (core is null) continue;
            var profile = core.ResolveUsageProfile(UsageProfiles);
            if (profile.Group != UsageProfileGroup.NonResidential || assigned.Contains(core.Id.Value)) continue;
            result.Add(BuildDefaultLighting(zone));
            assigned.Add(core.Id.Value);
            added++;
        }
        if (added > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.NonResidentialLightingDefaults,
                $"Materialized H 5059 FastTrack LED authoring defaults for {added} non-residential zone(s) without an explicit Lighting owner. Explicit Lighting assignments remain authoritative."));
        return result;
    }

    private static EawLightingSystem BuildDefaultLighting(EawZone zone)
    {
        var core = zone.CoreZone ?? throw new InvalidOperationException("Lighting default requires a resolved zone.");
        var definition = new H5059LightingDefinition(
            core.Id,
            H5059LightingMethod.FastTrack,
            1.0,
            H5059LuminaireType.RasterPrismatic,
            H5059LampType.LedUnspecified,
            H5059OccupancyControl.ManualOnOff,
            H5059ConstantLightSystem.NonDimmable,
            false,
            null,
            null,
            "GrasshopperStageD/Systems/H5059_LED_DEFAULT");
        var system = new EawLightingSystemDefinition(
            definition,
            1.0,
            "B8110-6-1 Table 11 standard room-load factor μL=1").Validate();
        return new EawLightingSystem(
            $"LED default: zone={core.Id}; H5059 FastTrack; μL=1",
            EawFingerprint.Of(system),
            false) { Definition = system };
    }

    private static IReadOnlyList<T> EnsureEmpty<T>(IReadOnlyList<T> values, string service, List<EawDiagnosticEntry> diagnostics)
        where T : EawContractValue
    {
        if (values.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationDisabledWithAttachedEquipment, $"{service} is NOT_INSTALLED but {values.Count} typed subsystem object(s) are attached."));
        return Array.Empty<T>();
    }

    private static IReadOnlyList<T> EnsureCustom<T>(IReadOnlyList<T> values, string service, EawSubsystemSelection selection, List<EawDiagnosticEntry> diagnostics)
        where T : EawContractValue
    {
        if (values.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationCustomMissing, $"{service} is marked CUSTOM but no typed subsystem is attached."));
        if (values.Any(x => x.IsPlaceholder))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationCustomPlaceholder, $"{service} CUSTOM contains a placeholder subsystem."));
        if (!string.IsNullOrWhiteSpace(selection.CustomFingerprint) && values.Count == 1 &&
            !string.Equals(values[0].ValueFingerprint, selection.CustomFingerprint, StringComparison.Ordinal))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SystemMaterializationFingerprintChanged, $"{service} CUSTOM fingerprint changed between Systems authoring and EPB Model materialization."));
        return values;
    }

    private static string LegacyNormalize(string? text) =>
        new((text ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static bool IsError(EawDiagnosticEntry x) =>
        string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);
}
