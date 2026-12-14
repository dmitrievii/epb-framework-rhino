using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Persisted, geometry-bound manual boundary decisions. Automatic is represented by absence.</summary>
public static class ManualBoundaryOverrides
{
    public static string Stamp(BoundaryRecord b) => EawFingerprint.Of(new { b.BoundaryId, b.ZoneId, b.GeometryRevision, b.SurfaceDomainRevision, b.GrossAreaM2, b.OpeningAreaM2, b.Condition, b.PairId, b.AdjacentZoneId, b.AdjacentBuildingId });
    public static string Entry(BoundaryRecord b, BoundaryConditionKind condition, string partnerId="") => condition + "|" + Stamp(b) + "|" + partnerId;
    private static readonly JsonSerializerOptions Json = new() { NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals };

    // Clone the complete analytical snapshot, never mutate an upstream GH object.
    public static BuildingModelSnapshot Copy(BuildingModelSnapshot model) => JsonSerializer.Deserialize<BuildingModelSnapshot>(JsonSerializer.Serialize(model,Json),Json)!;
    public static BuildingModelSnapshot Apply(BuildingModelSnapshot source, IReadOnlyDictionary<string,string> overrides, out bool changed)
    {
        changed=false;
        if(overrides.Count==0) return source;
        var model=Copy(source);
        var messages=model.Validation.ToList();
        var byId=model.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
        var desired=new Dictionary<string,BoundaryConditionKind>(StringComparer.Ordinal);
        var partners=new Dictionary<string,string>(StringComparer.Ordinal);
        void Error(string id,string reason)=>messages.Add(new(ValidationSeverity.Error,"BC_MANUAL_OVERRIDE_HOLD",reason,id));
        foreach(var kv in overrides.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            if(!byId.TryGetValue(kv.Key,out var b)){Error(kv.Key,"Saved override no longer matches a boundary. Reset or reselect it.");continue;}
            var parts=(kv.Value??string.Empty).Split('|');
            if(parts.Length!=3 || !Enum.TryParse<BoundaryConditionKind>(parts[0],out var target) || !Enum.IsDefined(target) || parts[1]!=Stamp(b))
            {Error(kv.Key,"Saved override has stale geometry/topology or an invalid value. Reset or reapply.");continue;}
            desired.Add(kv.Key,target);partners.Add(kv.Key,parts[2]);
        }
        foreach(var kv in desired)
        {
            var b=byId[kv.Key];var target=kv.Value;
            bool pairedTarget=target is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding;
            if(target==b.Condition && !pairedTarget && target!=BoundaryConditionKind.Unresolved) continue;
            if(b.OpeningAreaM2>1e-9 || b.OpeningIds.Count>0 || model.Openings.Any(x=>x.HostBoundaryId==b.BoundaryId))
            {Error(kv.Key,"Cannot reclassify a host with windows/doors. Remove/reassign openings in Building Creator first.");continue;}
            if(pairedTarget)
            {
                var otherId=partners[kv.Key];
                if(!byId.TryGetValue(otherId,out var other) || otherId==kv.Key || !desired.TryGetValue(otherId,out var otherTarget) || otherTarget!=target || partners.GetValueOrDefault(otherId)!=kv.Key)
                {Error(kv.Key,"Select exactly two matching unpaired surfaces, or both sides of an existing pair, for a reciprocal connection.");continue;}
                if(b.ZoneId==other.ZoneId || string.IsNullOrWhiteSpace(b.ZoneId)||string.IsNullOrWhiteSpace(other.ZoneId) || (target==BoundaryConditionKind.AdjacentZone && b.BuildingId!=other.BuildingId) || (target==BoundaryConditionKind.AdjacentBuilding && (string.IsNullOrWhiteSpace(b.BuildingId)||string.IsNullOrWhiteSpace(other.BuildingId)||b.BuildingId==other.BuildingId)))
                    Error(kv.Key,"AdjacentZone requires different zones in one building; AdjacentBuilding requires different identified buildings.");
                if((!string.IsNullOrEmpty(b.PairId)||!string.IsNullOrEmpty(other.PairId)) && (string.IsNullOrEmpty(b.PairId)||b.PairId!=other.PairId || model.Boundaries.Count(x=>x.PairId==b.PairId)!=2 || b.AdjacentZoneId!=other.ZoneId || other.AdjacentZoneId!=b.ZoneId))
                    Error(kv.Key,"Cannot steal a side from another existing pair. Correct topology upstream.");
                if(!(b.GrossAreaM2>0) || !(other.GrossAreaM2>0)|| Math.Abs(b.GrossAreaM2-other.GrossAreaM2)>Math.Max(1e-8,Math.Max(b.GrossAreaM2,other.GrossAreaM2)*1e-6))
                    Error(kv.Key,"Manual pair must have equal full-face area; partial overlap requires splitting upstream.");
                continue;
            }
            if(!string.IsNullOrEmpty(b.PairId) || b.Condition is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding)
            {
                var sides=model.Boundaries.Where(x=>x.PairId==b.PairId && !string.IsNullOrEmpty(b.PairId)).ToArray();
                if(target!=BoundaryConditionKind.InteriorUnmodelledSpace || sides.Length!=2 || sides.Any(x=>!desired.TryGetValue(x.BoundaryId,out var t)||t!=target||x.OpeningAreaM2>1e-9||x.OpeningIds.Count>0||model.Openings.Any(o=>o.HostBoundaryId==x.BoundaryId)))
                    Error(kv.Key,"Paired interfaces can only be made adiabatic by selecting both intact sides together. Other changes require geometry reconciliation.");
            }
            if(target==BoundaryConditionKind.Ground && (!double.IsFinite(b.MaximumElevationM)||!double.IsFinite(model.GroundElevationM)||b.MaximumElevationM>model.GroundElevationM+1e-6 || b.RoofLikeAreaM2>1e-9 || b.Role is BoundaryRole.Roof or BoundaryRole.Ceiling))
                Error(kv.Key,"Ground contact requires a fully buried wall/floor at or below terrain; split at terrain upstream.");
        }
        // Transaction: no partial application. Preserve original geometry but invalidate output.
        if(messages.Any(x=>x.Code=="BC_MANUAL_OVERRIDE_HOLD"))
        {model.Validation=messages.ToArray();model.IsValid=false;model.ModelId="BC_MANUAL_HOLD_"+EawFingerprint.Short(new{source.ModelId,Overrides=overrides.OrderBy(x=>x.Key).ToArray()});return model;}
        foreach(var kv in desired)
        {
            var b=byId[kv.Key];var target=kv.Value;
            bool pairedTarget=target is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding;
            if(target==b.Condition && !pairedTarget && target!=BoundaryConditionKind.Unresolved) continue;
            changed=true;
            b.Condition=target;
            b.ThermalTreatment=target switch {BoundaryConditionKind.Outdoors=>ThermalBoundaryTreatment.External,BoundaryConditionKind.Ground=>ThermalBoundaryTreatment.GroundCoupled,BoundaryConditionKind.InteriorUnmodelledSpace or BoundaryConditionKind.AdjacentBuilding=>ThermalBoundaryTreatment.Adiabatic,BoundaryConditionKind.AdjacentZone=>ThermalBoundaryTreatment.CoupledToAdjacentZone,_=>ThermalBoundaryTreatment.Unresolved};
            if(pairedTarget)
            {
                var other=byId[partners[kv.Key]];
                b.PairId=string.IsNullOrEmpty(b.PairId)?"BC_MANUAL_PAIR_"+EawFingerprint.Short(new[]{b.BoundaryId,other.BoundaryId}.OrderBy(x=>x,StringComparer.Ordinal).ToArray()):b.PairId;
                b.AdjacentZoneId=other.ZoneId;b.AdjacentBuildingId=target==BoundaryConditionKind.AdjacentBuilding?other.BuildingId:string.Empty;
            }
            else b.PairId=b.AdjacentZoneId=b.AdjacentBuildingId=string.Empty;
            if(b.Role==BoundaryRole.Ceiling && target==BoundaryConditionKind.Outdoors)b.Role=BoundaryRole.Roof;
            if(b.Role==BoundaryRole.Roof && target!=BoundaryConditionKind.Outdoors)b.Role=BoundaryRole.Ceiling;
            foreach(var element in model.SurfaceElements.Where(x=>x.ParentBoundaryId==b.BoundaryId))element.Condition=target;
            messages.Add(new(ValidationSeverity.Warning,"BC_MANUAL_OVERRIDE",$"Manual boundary: {source.Boundaries.First(x=>x.BoundaryId==b.BoundaryId).Condition} -> {target}; {b.NetOpaqueAreaM2:G6} m². Geometry and materials unchanged.",b.BoundaryId));
            if(target==BoundaryConditionKind.InteriorUnmodelledSpace)messages.Add(new(ValidationSeverity.Warning,"BC_MANUAL_ADIABATIC_APPROXIMATION","Existing adiabatic route excludes transmission and explicit hourly construction mass. SIA monthly may hold. Not a qualified dynamic adiabatic element.",b.BoundaryId));
            if(target==BoundaryConditionKind.Outdoors && b.MinimumElevationM<source.GroundElevationM-1e-6)
                messages.Add(new(ValidationSeverity.Warning,"BC_MANUAL_OUTDOOR_BELOW_TERRAIN","Explicit outdoor exposure below the nominal terrain elevation. Verify local exposure (e.g. sunken courtyard); this override does not change the terrain model.",b.BoundaryId));
            if(target==BoundaryConditionKind.AdjacentBuilding)messages.Add(new(ValidationSeverity.Warning,"BC_MANUAL_PARTY_WALL_APPROXIMATION","Existing AdjacentBuilding treatment is adiabatic; it does not solve heat exchange between different buildings.",b.BoundaryId));
            if(target==BoundaryConditionKind.Unresolved)Error(b.BoundaryId,"User explicitly marked boundary unresolved.");
        }
        if(!changed)return source;
        model.ModelId="BC_MANUAL_"+EawFingerprint.Short(new{source.ModelId,Overrides=overrides.OrderBy(x=>x.Key).ToArray()});
        model.Validation=messages.ToArray(); model.IsValid=source.IsValid&&!messages.Any(x=>x.Severity==ValidationSeverity.Error);
        // Never admit stale ISO 13370/14683 records. Native adapter must rebuild from original gross Breps.
        model.GroundContactRegions=Array.Empty<GroundContactRegionRecord>();model.AnalyticalJunctions=Array.Empty<AnalyticalJunctionRecord>();
        model.IsValid=false;
        model.Validation=model.Validation.Append(new ValidationMessage(ValidationSeverity.Error,"BC_MANUAL_NATIVE_PENDING","Native gross geometry and any new reciprocal pairs must be reconciled before admission.")).ToArray();
        return model;
    }
}
