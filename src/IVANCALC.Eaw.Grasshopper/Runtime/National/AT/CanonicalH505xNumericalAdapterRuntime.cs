using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Canonical -> H505x production adapter. Canonical identity/topology is authoritative for
/// ownership; complete 7.23.4 typed payloads remain authoritative for H505x numerical parameters.</summary>
public static class CanonicalH505xNumericalAdapterRuntime
{
    private const string SourceId = "STAGE-G/CANONICAL-TO-H505X-NUMERICAL-ADAPTER/7.23.6";

    public static EawCanonicalH505xNumericalAdapterResult Resolve(
        EawTechnicalSystemProductionResolution canonical,
        EawH505xCompleteSystemAuthoringModel authoring,
        EawBuildingSystems? providerSystems = null)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        ArgumentNullException.ThrowIfNull(authoring);

        var canonicalIds = canonical.CanonicalModel.Emissions.Select(x=>x.Id)
            .Concat(canonical.CanonicalModel.Circuits.Select(x=>x.Id))
            .Concat(canonical.CanonicalModel.StorageUnits.Select(x=>x.Id))
            .Concat(canonical.CanonicalModel.GeneratorUnits.Select(x=>x.Id))
            .Concat(canonical.CanonicalModel.Plants.Select(x=>x.Id))
            .ToHashSet(StringComparer.Ordinal);

        var capabilities = new List<EawCanonicalH505xCapability>();
        var allowed = new HashSet<(string Family,string Fingerprint)>();
        foreach (var group in authoring.CanonicalBindings.GroupBy(x => (x.ProviderFamily,x.PayloadFingerprint)))
        {
            var bindings=group.ToArray();
            var nodeIds=bindings.Select(x=>x.CanonicalNodeId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var zones=bindings.SelectMany(x=>x.ZoneIds).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            var missing=nodeIds.Where(x=>!canonicalIds.Contains(x)).ToArray();
            var state=missing.Length==0 ? EawCanonicalH505xCapabilityState.Resolved : EawCanonicalH505xCapabilityState.Incomplete;
            if(state==EawCanonicalH505xCapabilityState.Resolved) allowed.Add(group.Key);
            capabilities.Add(new(group.Key.ProviderFamily,group.Key.PayloadFingerprint,state,nodeIds,zones,
                missing.Length==0 ? "Canonical ownership/topology validated; retained typed H505x payload released." : $"Canonical nodes missing: {string.Join(", ",missing)}"));
        }

        // Payloads with no canonical binding are fail-closed rather than silently bypassing canonical ownership.
        void MarkUnbound(string family,string fp,IEnumerable<string> zones)
        {
            if(capabilities.Any(x=>x.ProviderFamily==family && x.PayloadFingerprint==fp)) return;
            capabilities.Add(new(family,fp,EawCanonicalH505xCapabilityState.Unsupported,Array.Empty<string>(),zones.Distinct().OrderBy(x=>x).ToArray(),"No canonical node binding; numerical payload withheld."));
        }
        foreach(var x in authoring.HeatingSystems) MarkUnbound("H5056",EawFingerprint.Of(x),x.ZoneIds.Select(z=>z.Value));
        foreach(var x in authoring.RltSystems) MarkUnbound("H5057",EawFingerprint.Of(x),x.ZoneIds.Select(z=>z.Value));
        foreach(var x in authoring.CoolingSystems) MarkUnbound("H5058",EawFingerprint.Of(x),x.ZoneIds.Select(z=>z.Value));

        var heating=authoring.HeatingSystems.Where(x=>allowed.Contains(("H5056",EawFingerprint.Of(x)))).SelectMany(x=>x.CoreDefinitions).ToArray();
        // Earlier code used `|| allowedRltZones.Count>0`, which released EVERY RLT definition
        // as soon as ANY RLT system passed the canonical gate. Only explicitly referenced
        // ventilation circuits may release their corresponding H5057 numerical definitions.
        var canonicalVentilationIds = canonical.CanonicalModel.Circuits
            .Where(c => (c.Services & EawTechnicalService.Ventilation) != 0 && !string.IsNullOrWhiteSpace(c.ScopeReferenceId))
            .Select(c => c.ScopeReferenceId!).ToHashSet(StringComparer.Ordinal);
        var rlt = authoring.RltCoreDefinitions
            .Where(x => canonicalVentilationIds.Contains(x.VentilationId.Value)).ToArray();
        foreach (var missing in authoring.RltCoreDefinitions.Where(x => !canonicalVentilationIds.Contains(x.VentilationId.Value)))
            capabilities.Add(new("H5057", EawFingerprint.Of(missing), EawCanonicalH505xCapabilityState.Unsupported,
                Array.Empty<string>(), Array.Empty<string>(),
                $"VentilationId '{missing.VentilationId.Value}' has no canonical H5057 air-circuit reference; numerical payload withheld."));
        var cooling=authoring.CoolingSystems.Where(x=>allowed.Contains(("H5058",EawFingerprint.Of(x)))).Select(x=>x.CoreDefinition).ToArray();
        // H5059 is a typed, independent normative provider, not a canonical HVAC generator.
        // Carry every area segment (not just the first per zone), but reject invalid ownership.
        var lighting = providerSystems is not null
            ? providerSystems.Lighting.Where(x => !x.IsPlaceholder && x.Definition is not null).Select(x => x.Definition!).ToArray()
            : authoring.LightingDefinitions.ToArray();
        if (providerSystems is not null || authoring.H5059BindingAttached)
        {
            foreach (var zone in lighting.GroupBy(x => x.H5059.ZoneId.Value, StringComparer.Ordinal))
            {
                var segments = zone.ToArray();
                var area = segments.Sum(x => x.H5059.AreaFraction);
                var invalid = segments.Any(x => !double.IsFinite(x.H5059.AreaFraction) || x.H5059.AreaFraction <= 0)
                    || !double.IsFinite(area) || Math.Abs(area - 1.0) > 0.000001;
                capabilities.Add(new("H5059", EawFingerprint.Of(segments),
                    invalid ? EawCanonicalH505xCapabilityState.Unsupported : EawCanonicalH505xCapabilityState.Resolved,
                    Array.Empty<string>(), new[] { zone.Key },
                    invalid ? $"H5059 area fraction invalid for zone {zone.Key}: {area:G17}." :
                    $"Independent H5059 numerical provider; {segments.Length} area segment(s), area fraction={area:G17}; no canonical HVAC equipment ID fabricated."));
            }
        }
        var ready=!capabilities.Any(x=>x.State is EawCanonicalH505xCapabilityState.Incomplete or EawCanonicalH505xCapabilityState.Unsupported);
        return new(EawCanonicalH505xNumericalAdapterResult.CurrentSchemaVersion,heating,rlt,cooling,capabilities.OrderBy(x=>x.ProviderFamily).ThenBy(x=>x.PayloadFingerprint).ToArray(),ready,SourceId)
        {
            LightingDefinitions = lighting,
            LightingProviderBound = providerSystems is not null || authoring.H5059BindingAttached,
        };
    }
}
