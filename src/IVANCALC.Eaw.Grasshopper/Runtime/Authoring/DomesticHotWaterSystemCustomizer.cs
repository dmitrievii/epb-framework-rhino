using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Authoring;

/// <summary>
/// Repair10: one resolved DHW physical row per serviced zone. No global substitution
/// of Heating systems or duplicate heat-pump generator is performed here.
/// </summary>
internal static class DomesticHotWaterSystemCustomizer
{
    internal static IReadOnlyList<EawDhwSystem> Apply(
        IReadOnlyList<EawDhwSystem> baseline,
        IReadOnlyList<EawHeatingSystem> heating,
        IReadOnlyDictionary<string, EawDhwPhysicalCustomization> overrides,
        List<EawDiagnosticEntry> diagnostics)
    {
        if (overrides.Count == 0) return baseline;
        var owned = new Dictionary<string, EawDhwSystem>(StringComparer.Ordinal);
        foreach (var system in baseline.Where(x => x.Data is not null))
        {
            foreach (var zone in system.Data!.ZoneIds)
            {
                if (owned.ContainsKey(zone.Value))
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-DHW-R10-OWN-001",
                        $"Zone '{zone.Value}' has more than one DHW owner. Multiple source services may not be silently merged."));
                    continue;
                }
                var data = system.Data with { ZoneIds = new[] { zone } };
                owned[zone.Value] = system with { Data = data, ValueFingerprint = EawFingerprint.Of(data) };
            }
        }
        var heatingByZone = new Dictionary<string, EawHeatingSystemData>(StringComparer.Ordinal);
        foreach (var heat in heating.Where(x => x.Data is not null))
            foreach (var zone in heat.Data!.ZoneIds)
                if (!heatingByZone.TryAdd(zone.Value, heat.Data))
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-DHW-R10-OWN-002",
                        $"Zone '{zone.Value}' has multiple Heating owners. Shared DHW generator ownership is ambiguous."));

        foreach (var (zone, authored) in overrides.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            if (!owned.TryGetValue(zone, out var source) || source.Data is null)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-DHW-R10-NOROUTE-001",
                    $"Zone '{zone}' requests project DHW authoring without a resolved H5056 DHW source. DHW-only requires a separately validated numerical route; no fictitious Heating is generated."));
                continue;
            }
            if (!heatingByZone.TryGetValue(zone, out var heat))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-DHW-R10-NOROUTE-002",
                    $"Zone '{zone}' has no Heating numerical owner; DHW-only H5056 execution remains unverified."));
                continue;
            }
            if (authored.Mode == "NOT_INSTALLED")
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-DHW-R10-NOTINSTALLED",
                    $"Zone '{zone}' requests DHW NOT_INSTALLED but its current H5056 combined definition still contains a DHW service. Service suppression requires a validated zero-DHW numerical definition."));
                continue;
            }
            try
            {
                var baseInput = source.Data.AuthoredLossInput ??
                    H5056DhwLossCatalog.Resolve(heat.ResolvedPreset);
                var input = authored.Apply(baseInput);
                var generator = authored.Mode == "SHARED_HEATING" ? heat.Generator : source.Data.Generator;
                if (authored.Mode == "INDEPENDENT_ELECTRIC")
                {
                    if (generator.GeneratorKind != H5056GeneratorKind.HeatPump)
                        throw new InvalidOperationException("Independent electric DHW is currently numerically bound only with an independently classified Heating heat pump. Other generator pairings require their own production dispatch.");
                    generator = heat.Generator with
                    {
                        PhysicalOwnerId = null, // Independent DHW must not inherit the heating device identity.
                        GeneratorKind = H5056GeneratorKind.DirectElectric,
                        EnergyCarrier = H5056EnergyCarrier.Electricity,
                        TypeId = "DHW_INDEPENDENT_DIRECT_ELECTRIC",
                        PresetHint = null,
                        CombinedDhw = false
                    };
                }
                var updated = source.Data with
                {
                    Generator = generator,
                    Circulation = input.HasCirculation,
                    AuthoredLossInput = input,
                    SourceInputsClosed = source.Data.SourceInputsClosed && heat.SourceInputsClosed,
                    SourceNote = $"Stage-G DHW project authoring; zone={zone}; mode={authored.Mode}; {authored.Source}"
                };
                owned[zone] = source with
                {
                    Data = updated,
                    ValueFingerprint = EawFingerprint.Of(updated),
                    Summary = $"DHW · {zone} · {authored.Mode}; circulation={input.HasCirculation}"
                };
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-DHW-R10-AUTH-100",
                    $"Zone '{zone}' uses authored H5056 DHW row: mode={authored.Mode}; pipes={input.DistributionLengthMetres?.ToString() ?? "normative"} m; storage={input.StorageType}, volume={input.StorageVolumeLitres?.ToString() ?? "normative"} l; one generator owner."));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-DHW-R10-AUTH-010",
                    $"Zone '{zone}' DHW physical authoring could not be bound: {ex.Message}"));
            }
        }
        return owned.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Value).ToArray();
    }
}
