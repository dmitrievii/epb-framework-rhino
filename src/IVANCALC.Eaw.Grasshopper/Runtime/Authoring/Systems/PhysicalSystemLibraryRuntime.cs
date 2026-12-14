using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage A: a project-level, identity-preserving projection of already resolved physical equipment.
/// It is NOT an independent numerical authoring path; H505x remains authoritative. No generator,
/// storage, circuit, or cooling/DHW dispatch share is inferred from an equipment/preset label.
/// </summary>
public static class PhysicalSystemLibraryRuntime
{
    private const string SourceId = "STAGE_G_UNIFIED_PHYSICAL_ARCHITECTURE_STAGE_A";
    private const string DefaultId = global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.Default;

    /// <summary>Old two-argument calls remain valid. The extended arguments provide the mandatory Default set and Lighting/DHW projections.</summary>
    public static EawPhysicalSystemLibrary Resolve(
        IReadOnlyList<EawZoneSystemBinding> bindings,
        EawTechnicalSystemProductionResolution? canonical,
        EawBuildingSystems? defaults = null,
        EawBuildingSystems? resolved = null,
        IReadOnlyList<string>? allZoneIds = null)
    {
        bindings ??= Array.Empty<EawZoneSystemBinding>();
        var templates = BuildTemplates();
        var project = new List<EawPhysicalSystemInstance>();
        // Per-zone physical ownership must NOT be approximated by broadcasting a whole set's node IDs.
        var zoneEquipment = new Dictionary<(string InstanceId, string ZoneId), IReadOnlyList<string>>();
        var findings = new List<string>();
        var physical = canonical?.CanonicalModel;
        var zoneSources = canonical?.ZoneServices ?? Array.Empty<EawZoneTechnicalServiceOwnership>();
        var registry = new Dictionary<string, (string Role, string Technology, string Source, string Provenance)>(StringComparer.Ordinal);
        void Register(string id, string role, string tech, string source, string provenance)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            if (registry.TryGetValue(id, out var old))
            {
                if (old.Role != role || old.Technology != tech)
                    findings.Add($"EAW-STAGEA-IDENTITY-001: Physical ID '{id}' reused with conflicting role/technology ({old.Role}/{old.Technology} vs {role}/{tech}).");
                return;
            }
            registry.Add(id, (role, tech, source, provenance));
        }
        if (physical is not null)
        {
            foreach (var e in physical.Emissions) Register(e.Id, "Emission", e.TechnologyId, e.SourceId, e.SourceNote);
            foreach (var c in physical.Circuits) Register(c.Id, "Circuit", c.TechnologyId, c.SourceId, c.SourceNote);
            foreach (var p in physical.Plants) Register(p.Id, "PlantAssembly", p.TechnologyId, p.SourceId, p.SourceNote);
            foreach (var g in physical.GeneratorUnits) Register(g.Id, "Generator", g.TechnologyId, g.SourceId, g.SourceNote);
            foreach (var s in physical.StorageUnits) Register(s.Id, "Storage", s.TechnologyId, s.SourceId, s.SourceNote);
        }

        // A zone can have several H5059 lighting segments (area fractions), even identical
        // luminaire technologies. Preserve every production segment instead of First().
        var lightingByZone = (resolved?.Lighting ?? Array.Empty<EawLightingSystem>())
            .Where(x => !x.IsPlaceholder && x.Definition is not null)
            .GroupBy(x => x.Definition!.H5059.ZoneId.Value, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => (IReadOnlyList<(string Id, EawLightingSystem Light)>)x
                .OrderBy(y => y.ValueFingerprint, StringComparer.Ordinal)
                .Select((y, i) => (LightingId(x.Key, y.ValueFingerprint, i), y)).ToArray(), StringComparer.Ordinal);
        foreach (var (zoneId, segments) in lightingByZone)
            foreach (var (lightId, light) in segments)
                Register(lightId, "Lighting", "AT2025.H5059.LIGHTING", SourceId,
                    $"H5059 production lighting segment for zone '{zoneId}', fingerprint '{light.ValueFingerprint}'.");

        void AddSet(string setName, string stableId, IReadOnlyList<string> ids,
            EawZoneServiceSelection? heating, EawZoneServiceSelection? cooling,
            EawZoneServiceSelection? ventilation, EawZoneServiceSelection? dhw,
            EawLightingDefinitionTemplate? explicitLighting, bool isDefault,
            EawPhysicalServiceCustomization? heatingPhysical = null,
            EawPhysicalServiceCustomization? coolingPhysical = null,
            EawDhwPhysicalCustomization? dhwPhysical = null)
        {
            var id = string.IsNullOrWhiteSpace(stableId) ? global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.FromLegacyName(setName) : stableId;
            if (project.Any(x => x.SystemSetId == id))
            {
                findings.Add($"EAW-STAGEA-IDENTITY-002: Repeated System Set identity '{id}'; duplicate physical instance withheld.");
                return;
            }
            var zoneSet = ids.ToHashSet(StringComparer.Ordinal);
            var services = new List<EawPhysicalSystemServiceInstance>();
            var heatingService = AddPhysical("Heating", heating, heatingPhysical);
            AddPhysical("Cooling", cooling, coolingPhysical);
            AddPhysical("Ventilation", ventilation, null);

            // Repair10: project DHW authoring is a numerically routed H5056 service,
            // not an independent or invented canonical generator. Project DHW owns
            // its zones; Default must not publish a second (incorrect) DHW owner.
            var effectiveDhw = dhw ?? (dhwPhysical is { HasOverrides: true }
                ? new EawZoneServiceSelection("DHW", EawSubsystemAuthoringMode.PresetReference,
                    dhwPhysical.Mode == "INDEPENDENT_ELECTRIC" ? "INDEPENDENT_ELECTRIC" :
                    dhwPhysical.Mode == "NOT_INSTALLED" ? "NOT_INSTALLED" : "SHARED_HEATING_GENERATOR",
                    null, dhwPhysical.Source)
                : null);
            if (effectiveDhw is not null)
            {
                dhw = effectiveDhw;
                var preset = dhw.Mode == EawSubsystemAuthoringMode.NotInstalled ? "NOT_INSTALLED" : dhw.PresetId ?? "CUSTOM";
                var shared = preset is "SHARED_HEATING_GENERATOR" or "SAME_AS_HEATING";
                var projectDhw = dhwPhysical is { HasOverrides: true };
                var overriddenZones = isDefault
                    ? bindings.Where(b => b.DhwPhysical is { HasOverrides: true })
                        .SelectMany(b => b.ZoneSet.ZoneIds).ToHashSet(StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);
                // The building Default DHW follows the FINAL per-zone Heating owner, including
                // Heating overridden by another System Set. Neither a second physical generator
                // nor an implicit DHW load fraction is created.
                var heatingOwners = shared
                    ? zoneSources.Where(x => zoneSet.Contains(x.ZoneId.Value)
                        && !overriddenZones.Contains(x.ZoneId.Value)
                        && x.AuthoringService == "Heating" && !x.IsExplicitNotInstalled).ToArray()
                    : Array.Empty<EawZoneTechnicalServiceOwnership>();
                var sharedIds = shared
                    ? heatingOwners.SelectMany(x => x.GeneratorUnitIds.Concat(x.StorageUnitIds))
                        .Distinct(StringComparer.Ordinal).Where(registry.ContainsKey).OrderBy(x => x, StringComparer.Ordinal).ToArray()
                    : Array.Empty<string>();
                var dhwZones = heatingOwners.Where(x => x.GeneratorUnitIds.Any(registry.ContainsKey))
                    .Select(x => x.ZoneId.Value).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                var notInstalled = dhw.Mode == EawSubsystemAuthoringMode.NotInstalled || preset == "NOT_INSTALLED";
                // DHW is not a separately proven H5056 authoring adapter; retain provider ownership visibly.
                var dhwState = notInstalled || (shared && sharedIds.Length > 0)
                    ? projectDhw ? EawPhysicalSystemInstanceState.Modified : EawPhysicalSystemInstanceState.Template
                    : EawPhysicalSystemInstanceState.Incomplete;
                if (projectDhw && preset == "INDEPENDENT_ELECTRIC")
                {
                    // H5056 has a direct-electric producer, but it has no canonical
                    // physical Equipment ID. Report source-owned numerical equipment,
                    // never attach the existing Heating generator to its DHW service.
                }
                else if (shared && sharedIds.Length == 0 && !projectDhw)
                    findings.Add($"EAW-STAGEA-DHW-011: Shared DHW for '{setName}' has no canonical heating equipment reference; cannot claim shared physical ownership.");
                var dhwInstanceId = ServiceId(id, "DHW");
                foreach (var owner in heatingOwners)
                {
                    var owned = owner.GeneratorUnitIds.Concat(owner.StorageUnitIds).Distinct(StringComparer.Ordinal)
                        .Where(registry.ContainsKey).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                    if (owned.Length > 0) zoneEquipment[(dhwInstanceId, owner.ZoneId.Value)] = owned;
                }
                services.Add(new EawPhysicalSystemServiceInstance("DHW", Template("DHW", dhw), preset, dhwState,
                    sharedIds, $"DHW physical reference: {(shared ? "same canonical Heating generator/storage ID" : "separate H5056 producer, no canonical equipment ID")}; numerical DHW is H5056-owned; authored={projectDhw}.")
                {
                    InstanceId = dhwInstanceId, EquipmentIds = sharedIds,
                    ZoneIds = notInstalled ? Array.Empty<string>() : shared ? dhwZones :
                        projectDhw ? zoneSet.OrderBy(z => z, StringComparer.Ordinal).ToArray() : Array.Empty<string>(),
                    IsCanonicalResolved = false
                });
            }

            if (isDefault)
            {
                var zones = zoneSet.Where(lightingByZone.ContainsKey).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                var eq = zones.SelectMany(z => lightingByZone[z].Select(x => x.Id)).ToArray();
                foreach (var zone in zones)
                    zoneEquipment[(ServiceId(id, "Lighting"), zone)] = lightingByZone[zone].Select(x => x.Id).ToArray();
                services.Add(new EawPhysicalSystemServiceInstance("Lighting", eq.Length == 0
                    ? "CANONICAL/LIGHTING/NOT_INSTALLED" : "AT2025/LIGHTING/H5059_PROVIDER",
                    eq.Length == 0 ? "NOT_APPLICABLE_OR_UNMODELLED" : "H5059_PROVIDER",
                    EawPhysicalSystemInstanceState.Template, eq,
                    "Lighting configuration belongs to existing H5059 numerical provider; registry references per-zone definitions without overwriting them.")
                {
                    InstanceId = ServiceId(id, "Lighting"), EquipmentIds = eq, ZoneIds = zones,
                    IsCanonicalResolved = false
                });
            }
            else if (explicitLighting is not null)
            {
                findings.Add($"EAW-STAGEA-LIGHTING-010: System Set '{setName}' lighting override is a schema reservation only and is not yet fed to H5059.");
                services.Add(new EawPhysicalSystemServiceInstance("Lighting", "PROJECT/LIGHTING/CUSTOM", "CUSTOM",
                    EawPhysicalSystemInstanceState.Incomplete, Array.Empty<string>(), "Unbound explicit Lighting declaration; no numerical effect claimed.")
                { InstanceId = ServiceId(id, "Lighting") });
            }

            var state = services.Any(x => x.State == EawPhysicalSystemInstanceState.Incomplete) ? EawPhysicalSystemInstanceState.Incomplete
                : services.Any(x => x.State is EawPhysicalSystemInstanceState.Modified or EawPhysicalSystemInstanceState.Custom) ? EawPhysicalSystemInstanceState.Modified
                : EawPhysicalSystemInstanceState.Template;
            project.Add(new EawPhysicalSystemInstance($"PROJECT/SYSTEM/{id}", setName, setName, services, state,
                $"Stage A: stable System Set identity '{id}', explicit provider-vs-physical boundary and canonical equipment IDs.")
            { SystemSetId = id });

            EawPhysicalSystemServiceInstance? AddPhysical(string service, EawZoneServiceSelection? selection, EawPhysicalServiceCustomization? custom)
            {
                if (selection is null) return null;
                var preset = selection.Mode == EawSubsystemAuthoringMode.NotInstalled ? "NOT_INSTALLED" : selection.PresetId ?? "CUSTOM";
                var matches = zoneSources.Where(x => zoneSet.Contains(x.ZoneId.Value)
                    && string.Equals(x.AuthoringService, service, StringComparison.OrdinalIgnoreCase)
                    && (isDefault ? IsDefaultOwnership(x.AuthoringSource) : x.AuthoringSource.StartsWith($"System Set '{setName}' (priority ", StringComparison.Ordinal)))
                    .ToArray();
                var idsForService = matches.SelectMany(x => x.EmissionIds.Concat(x.CircuitIds).Concat(x.PlantIds)
                    .Concat(x.GeneratorUnitIds).Concat(x.StorageUnitIds)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                var validIds = idsForService.Where(registry.ContainsKey).ToArray();
                if (idsForService.Length != validIds.Length)
                    findings.Add($"EAW-STAGEA-EQUIPMENT-020: '{setName}' {service} references canonical nodes absent from its equipment graph.");
                var modified = custom?.HasOverrides == true;
                var incomplete = matches.Any(x => x.State is EawTechnicalSystemAuthoringState.Unresolved or EawTechnicalSystemAuthoringState.CanonicalIncomplete);
                var state = selection.Mode == EawSubsystemAuthoringMode.Custom ? EawPhysicalSystemInstanceState.Custom
                    : incomplete ? EawPhysicalSystemInstanceState.Incomplete
                    : modified ? EawPhysicalSystemInstanceState.Modified : EawPhysicalSystemInstanceState.Template;
                var instance = new EawPhysicalSystemServiceInstance(service, Template(service, selection), preset, state, validIds,
                    $"{setName}/{service}: Stage-D preset={preset}; overrides={(modified ? custom!.Fingerprint : "none")}; H505x numeric ownership unchanged.")
                {
                    InstanceId = ServiceId(id, service), EquipmentIds = validIds,
                    ZoneIds = matches.Select(x => x.ZoneId.Value).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                    IsCanonicalResolved = matches.Length > 0 && matches.All(x => x.IsCanonicalResolved)
                };
                foreach (var owner in matches)
                {
                    var perZone = owner.EmissionIds.Concat(owner.CircuitIds).Concat(owner.PlantIds)
                        .Concat(owner.GeneratorUnitIds).Concat(owner.StorageUnitIds)
                        .Distinct(StringComparer.Ordinal).Where(registry.ContainsKey)
                        .OrderBy(x => x, StringComparer.Ordinal).ToArray();
                    zoneEquipment[(instance.InstanceId, owner.ZoneId.Value)] = perZone;
                }
                services.Add(instance);
                return instance;
            }
        }

        if (defaults?.TechnicalSystemSelections is { } d)
        {
            var ids = allZoneIds ?? zoneSources.Select(x => x.ZoneId.Value).Distinct(StringComparer.Ordinal).ToArray();
            AddSet("Default", DefaultId, ids, FromDefault(d.Heating), FromDefault(d.Cooling), FromDefault(d.Ventilation),
                FromDefault(d.Dhw), null, true);
        }
        foreach (var b in bindings.OrderBy(x => x.SystemLabel, StringComparer.Ordinal))
            AddSet(b.SystemLabel, b.SystemSetId, b.ZoneSet.ZoneIds, b.Heating, b.Cooling, b.Ventilation,
                b.Dhw, b.Lighting, false, b.HeatingPhysical, b.CoolingPhysical, b.DhwPhysical);

        var servicesByEquipment = project.SelectMany(p => p.Services).SelectMany(service => service.EquipmentIds.Select(e => (Id: e, Service: service.InstanceId)))
            .GroupBy(x => x.Id, StringComparer.Ordinal).ToDictionary(x => x.Key,
                x => (IReadOnlyList<string>)x.Select(y => y.Service).Distinct(StringComparer.Ordinal).OrderBy(y => y, StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
        var equipment = registry.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new EawPhysicalEquipmentEntry(
            x.Key, x.Value.Role, x.Value.Technology, servicesByEquipment.GetValueOrDefault(x.Key) ?? Array.Empty<string>(),
            x.Value.Source, x.Value.Provenance)).ToArray();
        var links = project.SelectMany(p => p.Services.SelectMany(s => s.ZoneIds.Select(z => new EawPhysicalZoneServiceLink(
            z, s.Service, p.SystemSetId, s.InstanceId,
            zoneEquipment.TryGetValue((s.InstanceId, z), out var owned) ? owned : Array.Empty<string>(),
            "Effective existing canonical/provider projection; no new load share allocated."))))
            .OrderBy(x => x.ZoneId, StringComparer.Ordinal).ThenBy(x => x.Service, StringComparer.Ordinal)
            .ThenBy(x => x.SystemSetId, StringComparer.Ordinal).ToArray();
        return new EawPhysicalSystemLibrary(EawPhysicalSystemLibrary.CurrentSchemaVersion, templates, project, SourceId)
        { Equipment = equipment, ZoneServiceLinks = links, Findings = findings };
    }

    private static bool IsDefaultOwnership(string value) => value is "Building Default" or "BUILDING_DEFAULT"
        || value.StartsWith("BUILDING_DEFAULT", StringComparison.Ordinal)
        || value.StartsWith("System Set 'Default' (priority ",StringComparison.Ordinal);
    private static string ServiceId(string set, string service) => $"PROJECT/SERVICE/{set}/{service.ToUpperInvariant()}";
    private static string LightingId(string zone, string fingerprint, int occurrence)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fingerprint));
        return $"H5059/LIGHTING/{zone}/{Convert.ToHexString(hash.AsSpan(0, 8))}/{occurrence:D3}";
    }
    private static EawZoneServiceSelection? FromDefault(EawSubsystemSelection? x)
        => x is null ? null : new EawZoneServiceSelection(x.Service, x.Mode, x.PresetId, null, x.Source);
    private static string Template(string service, EawZoneServiceSelection selection)
        => selection.Mode == EawSubsystemAuthoringMode.Custom ? $"PROJECT/{service.ToUpperInvariant()}/CUSTOM"
            : selection.Mode == EawSubsystemAuthoringMode.NotInstalled ? $"CANONICAL/{service.ToUpperInvariant()}/NOT_INSTALLED"
            : $"AT2025/{service.ToUpperInvariant()}/{selection.PresetId ?? "UNRESOLVED"}";
    private static IReadOnlyList<EawPhysicalSystemTemplate> BuildTemplates()
    {
        var templates = new List<EawPhysicalSystemTemplate>();
        void Add(string service, IEnumerable<string> ids)
        {
            foreach (var id in ids.OrderBy(x => x, StringComparer.Ordinal))
                templates.Add(new($"AT2025/{service.ToUpperInvariant()}/{id}", service,
                    PhysicalSystemUiCatalog.Human(id), "AT2025", id,
                    EawPhysicalSystemTemplateScope.BuiltIn, true, $"Registered Stage-D {service} preset '{id}'"));
            templates.Add(new($"CANONICAL/{service.ToUpperInvariant()}/NOT_INSTALLED", service,
                "Not installed / not separately modelled", "CANONICAL", "NOT_INSTALLED",
                EawPhysicalSystemTemplateScope.BuiltIn, true, "Explicit absence; no physical node is generated"));
        }
        Add("Heating", SystemPresetCatalog.HeatingIds);
        Add("Cooling", SystemPresetCatalog.CoolingIds);
        Add("Ventilation", SystemPresetCatalog.VentilationIds);
        Add("DHW", SystemPresetCatalog.DhwIds);
        Add("Lighting", new[] { "H5059_PROVIDER" });
        return templates;
    }
}
