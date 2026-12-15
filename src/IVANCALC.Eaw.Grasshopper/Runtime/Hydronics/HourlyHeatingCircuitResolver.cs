using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Repair8: project-authoring-only projection from the SAME H5056 distribution
/// topology/geometry/insulation definitions consumed by the monthly calculation.
/// Heat transfer to conditioned rooms is NOT a non-recoverable generator loss.
/// This is a static UA derivation, not a duplicate monthly H5056 energy model.
/// </summary>
public static class HourlyHeatingCircuitResolver
{
    public static EawResolvedHourlyHeatingCircuit? Resolve(
        EawPhysicalServiceCustomization customization,
        EawHeatingSystemData system,
        BuildingModelSnapshot building)
    {
        ArgumentNullException.ThrowIfNull(customization);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(building);
        var indoor=customization.HourlyIndoorDesignTemperatureCelsius;
        var outdoor=customization.HourlyOutdoorDesignTemperatureCelsius;
        var limit=customization.HourlyHeatingLimitTemperatureCelsius;
        if(indoor is null && outdoor is null && limit is null) return null;
        if(indoor is null || outdoor is null || limit is null)
            throw new InvalidOperationException("REPAIR8-CIRCUIT-001: indoor, design outdoor and heating limit temperatures must be declared together in Zone Manager.");
        if(system.CoreDefinitions.Count == 0)
            throw new InvalidOperationException("REPAIR8-CIRCUIT-002: H5056 source definitions are not available for physical pipe projection.");
        var zoneMap=building.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        var zones=system.ZoneIds.Select(x=>x.Value).Distinct(StringComparer.Ordinal).ToArray();
        if(zones.Length==0 || zones.Any(id=>!zoneMap.ContainsKey(id)))
            throw new InvalidOperationException("REPAIR8-CIRCUIT-003: project BGF of the entire plant zone set is unresolved.");
        var totalBgf=zones.Sum(id=>zoneMap[id].FloorAreaM2);
        if(!double.IsFinite(totalBgf) || totalBgf<=0)
            throw new InvalidOperationException("REPAIR8-CIRCUIT-003: project BGF must be finite and positive.");
        var defs=system.CoreDefinitions.ToArray();
        if(defs.Select(d=>d.ZoneId.Value).Distinct(StringComparer.Ordinal).Count()!=zones.Length ||
           defs.Any(d=>!zones.Contains(d.ZoneId.Value,StringComparer.Ordinal)))
            throw new InvalidOperationException("REPAIR8-CIRCUIT-004: H5056 definitions and system ZoneIds do not match.");
        // H5056 monthly calculates each zone on its own BGF/BF and system-unit basis.
        // The same per-zone rows must be used when deriving hourly UA; plant-wide
        // pipe length assumptions would diverge from the normative ledger.
        double ua=0;
        H5056HeatingDistributionInput? circuitReference=null;
        H5056EmitterType? emitterReference=null;
        foreach(var def in defs)
        {
            var b=zoneMap[def.ZoneId.Value].FloorAreaM2;
            if(!double.IsFinite(b)||b<=0)
                throw new InvalidOperationException("REPAIR8-CIRCUIT-003: invalid source-owned zone BGF.");
            var bfZone=B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(b);
            var r=H5056ResolvedHeatingEquipment.Distribution(def);
            var emitterClass=r.EmitterType;
            if(circuitReference is not null &&
               (Math.Abs(r.DesignFlowTemperatureCelsius-circuitReference.DesignFlowTemperatureCelsius)>1e-8 ||
                Math.Abs(r.DesignReturnTemperatureCelsius-circuitReference.DesignReturnTemperatureCelsius)>1e-8 ||
                emitterReference!=emitterClass))
                throw new InvalidOperationException("REPAIR8-CIRCUIT-005: heterogeneous emitter/design temperatures require separate heating circuits.");
            circuitReference??=r;
            emitterReference??=emitterClass;
            if(r.SystemUnitCount<=0)
                throw new InvalidOperationException("REPAIR8-CIRCUIT-006: invalid H5056 system-unit count.");
            foreach(var section in new[]{H5056PipeSection.Distribution,H5056PipeSection.Riser})
            {
                var pipe=H5056ResolvedHeatingEquipment.ResolvePipe(def,r,bfZone,b,r.SystemUnitCount,section);
                if(pipe.Location==H5056PipeLocation.Unconditioned) ua+=pipe.UaWattsPerKelvin;
            }
            // Branch location cannot be separately declared in the H5056 input row.
            // Do not invent an externally exposed branch-pipe length or temperature.
        }
        if(!double.IsFinite(ua)||ua<0)
            throw new InvalidOperationException("REPAIR8-CIRCUIT-007: derived H5056 pipe UA is invalid.");
        var distribution=circuitReference!;
        var emitter=emitterReference!.Value;
        // Positive UA without source-declared outside ambient must remain unresolved.
        // Zero UA is *known* when the resolved row has no unconditioned branches.
        double? knownUa=ua>0 && customization.HourlyExternalPipeAmbientCelsius is null ? null : ua;
        double? environment=knownUa is null ? null :
            customization.HourlyExternalPipeAmbientCelsius ?? indoor;
        var flow=distribution.DesignFlowTemperatureCelsius;
        var ret=distribution.DesignReturnTemperatureCelsius;
        var exponent=H5056HeatingDistributionCatalog.EmitterExponent(emitter);
        var result=new EawResolvedHourlyHeatingCircuit(indoor.Value,outdoor.Value,limit.Value,
            flow,ret,exponent,knownUa,environment,
            $"ZONE_MANAGER:{customization.Source}; H5056 Tables 2,3,25–28; BGF={totalBgf:0.###} m2; per-zone H5056 BF; " +
            $"unconditioned pipe UA={(knownUa is null?"UNRESOLVED":knownUa.Value.ToString("0.###"))} W/K; " +
            "non-recoverable ONLY; normative monthly ledger not modified");
        result.Validate();
        return result;
    }
}
