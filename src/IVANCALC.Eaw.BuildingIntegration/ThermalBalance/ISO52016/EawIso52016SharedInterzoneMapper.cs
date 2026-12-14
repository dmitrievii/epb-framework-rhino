using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// WP-05: fail-closed mapping of existing, canonical Annex-D PairIds to a SINGLE
/// physical shared-wall inventory. This mapper is non-executing: the existing
/// Stage-C Calculate coordinator still uses the historical zone-side pathway.
/// Only one-to-one mirrored boundary assignments are supported in this first gate.
/// </summary>
public static class EawIso52016SharedInterzoneMapper
{
    public static IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> Build(
        IReadOnlyList<EawInterzoneCoupling> interfaces,
        IReadOnlyDictionary<string,Iso52016HourlySolverInput> inputsByZoneId)
    {
        ArgumentNullException.ThrowIfNull(interfaces);
        ArgumentNullException.ThrowIfNull(inputsByZoneId);
        var usedFaces=new HashSet<(string Zone,string Element)>();
        var physicalIds=new HashSet<string>(StringComparer.Ordinal);
        var shared=new List<Iso52016SharedInterzoneNetwork.Wall>();
        foreach(var p in interfaces)
        {
            if(string.IsNullOrWhiteSpace(p.PairId) || !physicalIds.Add(p.PairId))
                throw new InvalidOperationException("WP05-PHYSICAL-PAIR-DUPLICATE: "+p.PairId);
            if(p.ZoneA==p.ZoneB || !inputsByZoneId.ContainsKey(p.ZoneA) || !inputsByZoneId.ContainsKey(p.ZoneB))
                throw new InvalidOperationException("WP05-PHYSICAL-ZONE-OWNER: "+p.PairId);
            if(p.BoundaryIdsA.Count!=1 || p.BoundaryIdsB.Count!=1)
                throw new NotSupportedException("WP05-MULTIFACE-HOLD: unqualified many-to-many mirrored faces in PairId "+p.PairId);
            var a=Face(p.ZoneA,p.BoundaryIdsA[0]);
            var b=Face(p.ZoneB,p.BoundaryIdsB[0]);
            Same(a.AreaSquareMetres,b.AreaSquareMetres,"area",p.PairId);
            Same(a.ComponentThermalResistanceSquareMetreKelvinPerWatt!.Value,
                b.ComponentThermalResistanceSquareMetreKelvinPerWatt!.Value,"component resistance",p.PairId);
            Same(a.ArealHeatCapacityJoulesPerSquareMetreKelvin,
                b.ArealHeatCapacityJoulesPerSquareMetreKelvin,"areal heat capacity",p.PairId);
            if(!MirroredDistribution(a.MassDistributionClass,b.MassDistributionClass))
                throw new InvalidOperationException("WP05-MASS-ORIENTATION-MISMATCH: "+p.PairId);
            shared.Add(new(p.PairId,p.ZoneA,p.ZoneB,
                a.AreaSquareMetres,a.ComponentThermalResistanceSquareMetreKelvinPerWatt.Value,
                a.ArealHeatCapacityJoulesPerSquareMetreKelvin,GlobalOrientationFromZoneAFace(a.MassDistributionClass),
                a.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
                b.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin,
                a.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin,
                b.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin));
        }
        return shared;

        Iso52016ElementInput Face(string zoneId,string boundaryId)
        {
            var elementId="IZ:"+boundaryId;
            if(!usedFaces.Add((zoneId,elementId)))
                throw new InvalidOperationException("WP05-DUPLICATE-BOUNDARY-OWNER: "+zoneId+":"+elementId);
            var matches=inputsByZoneId[zoneId].Elements.Where(x=>x.ElementId==elementId).ToArray();
            if(matches.Length!=1 || matches[0].Kind!=Iso52016ElementKind.OpaqueInterzone)
                throw new InvalidOperationException("WP05-MISSING-OR-AMBIGUOUS-FACE: "+zoneId+":"+elementId);
            return matches[0];
        }
    }

    /// <summary>
    /// R2 native bridge: only source-declared layer order is accepted. The Zone Manager/frozen
    /// model must say which physical face belongs to ZoneA. This is NOT inferable from an
    /// exterior-to-interior authoring default on both mirrored faces.
    /// </summary>
    public sealed record PhysicalLayerOwnership(
        string PairId,
        IReadOnlyList<Iso52016PhysicalWallLayer> LayersFromZoneAToZoneB,
        string SourceDescription);

    /// <summary>Automatic only when both zone-face construction declarations prove the same A-to-B stack.
    /// Never choose the direction of an ambiguous asymmetric role default.</summary>
    public static IReadOnlyDictionary<string,PhysicalLayerOwnership> ResolveConstructionOwners(EawIso52016HourlyMaterialization material)
    {
        var model=material.ResolvedModel;var result=new Dictionary<string,PhysicalLayerOwnership>(StringComparer.Ordinal);
        foreach(var pair in model.AnnexDInterfaces)
        {
            if(pair.BoundaryIdsA.Count!=1||pair.BoundaryIdsB.Count!=1)throw new NotSupportedException("E5C3-WALL-HOLD: ambiguous interface "+pair.PairId);
            var a=model.BuildingModel.Boundaries.Single(b=>b.BoundaryId==pair.BoundaryIdsA[0]);
            var b=model.BuildingModel.Boundaries.Single(b=>b.BoundaryId==pair.BoundaryIdsB[0]);
            var ca=model.ConstructionContext.ResolveOpaque(EawResolvedEpbModelMaterializer.ResolveRole(a),a.BoundaryId);
            var cb=model.ConstructionContext.ResolveOpaque(EawResolvedEpbModelMaterializer.ResolveRole(b),b.BoundaryId);
            if(ca.Construction is null||cb.Construction is null)throw new InvalidOperationException("E5C3-WALL-HOLD: physical layers missing for "+pair.PairId);
            var layers=ResolveMirroredLayers(ca,cb,pair.PairId);
            result.Add(pair.PairId,new(pair.PairId,layers,$"MODEL:mirrored physical construction declarations {ca.Construction.Id} / {cb.Construction.Id}; {a.BoundaryId} to {b.BoundaryId}"));
        }
        // Validate against the actual prepared face area, resistance, capacity and mass classes.
        _=BuildLayered(material,result);return result;
    }
    public static IReadOnlyList<Iso52016PhysicalWallLayer> ResolveMirroredLayers(EawAssignedOpaqueConstruction a,EawAssignedOpaqueConstruction b,string pairId)
    {
        if(a.Construction is null||b.Construction is null)throw new InvalidOperationException("E5C3-WALL-HOLD: physical layers missing for "+pairId);
        var x=PhysicalLayersFromConstruction(a.Construction,a.AuthoringDirection!=EawLayerAuthoringDirection.ExteriorToInterior);
        var y=PhysicalLayersFromConstruction(b.Construction,b.AuthoringDirection!=EawLayerAuthoringDirection.InteriorToExterior);
        bool Equal(IReadOnlyList<Iso52016PhysicalWallLayer> first,IEnumerable<Iso52016PhysicalWallLayer> second)=>first.Select(l=>(l.ThicknessMetres,l.ThermalConductivityWattsPerMetreKelvin,l.DensityKilogramsPerCubicMetre,l.SpecificHeatCapacityJoulesPerKilogramKelvin,l.FiniteVolumes)).SequenceEqual(second.Select(l=>(l.ThicknessMetres,l.ThermalConductivityWattsPerMetreKelvin,l.DensityKilogramsPerCubicMetre,l.SpecificHeatCapacityJoulesPerKilogramKelvin,l.FiniteVolumes)));
        if(!Equal(x,y)||a.AuthoringDirection==EawLayerAuthoringDirection.NotApplicable&&!Equal(x,x.Reverse())||b.AuthoringDirection==EawLayerAuthoringDirection.NotApplicable&&!Equal(y,y.Reverse()))throw new InvalidOperationException("E5C3-WALL-HOLD: ambiguous or inconsistent A-to-B layer order for "+pairId+"; author mirrored face stacks or supply explicit physical layer ownership.");
        return x;
    }

    public static IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> BuildLayered(
        IReadOnlyList<EawInterzoneCoupling> interfaces,
        IReadOnlyDictionary<string,Iso52016HourlySolverInput> inputsByZoneId,
        IReadOnlyDictionary<string,PhysicalLayerOwnership> ownedLayersByPairId)
    {
        ArgumentNullException.ThrowIfNull(ownedLayersByPairId);
        var mapped=Build(interfaces,inputsByZoneId);
        if(ownedLayersByPairId.Count!=mapped.Count)
            throw new InvalidOperationException("WP05-R2-LAYER-PROVENANCE-COVERAGE: every physical PairId needs exactly one source-backed layer stack and direction.");
        return mapped.Select(w=>
        {
            if(!ownedLayersByPairId.TryGetValue(w.PhysicalWallId,out var owner) ||
               owner.PairId!=w.PhysicalWallId || string.IsNullOrWhiteSpace(owner.SourceDescription) ||
               !(owner.SourceDescription.StartsWith("MODEL:",StringComparison.Ordinal) ||
                 owner.SourceDescription.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
                 owner.SourceDescription.StartsWith("MEASURED:",StringComparison.Ordinal)))
                throw new InvalidOperationException("WP05-R2-LAYER-PROVENANCE-MISSING: "+w.PhysicalWallId);
            var layers=Iso52016LayeredWallDiscretization.FromLayers(owner.LayersFromZoneAToZoneB);
            layers.Validate(w.ArealHeatCapacityJoulesPerSquareMetreKelvin,w.ComponentThermalResistanceSquareMetreKelvinPerWatt);
            return w with{LayeredDiscretization=layers};
        }).ToArray();
    }

    /// <summary>
    /// R2 Stage-C materialization boundary: use the ACTUAL frozen Effective EPB Model's
    /// PairIds and hourly element contracts, not synthetic stand-in ZoneIds.
    /// This is a pre-execution typed map, not yet full coupled Calculate dispatch.
    /// </summary>
    public static IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> BuildLayered(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyDictionary<string,PhysicalLayerOwnership> ownedLayersByPairId)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        if(!materialization.IsReady)
            throw new InvalidOperationException("WP05-R2-MATERIALIZATION-NOT-READY");
        return BuildLayered(materialization.ResolvedModel.AnnexDInterfaces,
            materialization.InputsByZoneId,ownedLayersByPairId);
    }

    /// <summary>Generate a source-preserving physical stack from an existing authored construction;
    /// caller must separately prove whether the original layer order points A-to-B or B-to-A.</summary>
    public static IReadOnlyList<Iso52016PhysicalWallLayer> PhysicalLayersFromConstruction(
        EpbOpaqueConstruction construction,bool authoredOrderFromZoneAToZoneB,
        double maximumCellThicknessMetres=0.025)
    {
        ArgumentNullException.ThrowIfNull(construction);
        construction.Validate();
        if(!double.IsFinite(maximumCellThicknessMetres)||maximumCellThicknessMetres<=0)
            throw new ArgumentOutOfRangeException(nameof(maximumCellThicknessMetres));
        var list=new List<Iso52016PhysicalWallLayer>();
        IEnumerable<IEpbConstructionLayer> layers=authoredOrderFromZoneAToZoneB?
            construction.Layers:construction.Layers.Reverse();
        foreach(var l in layers)
        {
            if(l is not EpbMaterialLayer ml ||
               ml.ThermalProperty.DesignThermalConductivityWattsPerMetreKelvin is not { } lambda ||
               ml.DynamicProperty is not { } dyn)
                throw new NotSupportedException("WP05-R2-LAYER-NODATA: unqualified air-layer or conductivity/density/heat-capacity missing in "+l.Name);
            var cells=(int)Math.Ceiling(ml.ThicknessMetres/maximumCellThicknessMetres);
            if(cells>500)throw new NotSupportedException("WP05-R2-LAYER-RESOLUTION-OUT-OF-RANGE: "+ml.Id);
            list.Add(new(ml.Id,ml.ThicknessMetres,lambda,dyn.DensityKilogramsPerCubicMetre,
                dyn.SpecificHeatCapacityJoulesPerKilogramKelvin,Math.Max(1,cells)));
        }
        return list;
    }

    private static void Same(double a,double b,string field,string physicalId)
    {
        if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-9*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))))
            throw new InvalidOperationException("WP05-MIRROR-MISMATCH:"+field+":"+physicalId);
    }

    // ISO 52016-1 I/E are defined relative to the interior of EACH zone-facing element.
    // The shared-wall global discretization starts at ZoneA's face (pl1) and ends at ZoneB
    // (pln). Therefore ZoneA's I must place mass on pl1 => global E, and vice versa.
    private static Iso52016MassDistributionClass GlobalOrientationFromZoneAFace(Iso52016MassDistributionClass a)
        => a switch
        {
            Iso52016MassDistributionClass.I => Iso52016MassDistributionClass.E,
            Iso52016MassDistributionClass.E => Iso52016MassDistributionClass.I,
            _ => a,
        };

    private static bool MirroredDistribution(Iso52016MassDistributionClass a,Iso52016MassDistributionClass b)
        =>a switch
        {
            Iso52016MassDistributionClass.I => b==Iso52016MassDistributionClass.E,
            Iso52016MassDistributionClass.E => b==Iso52016MassDistributionClass.I,
            _ => a==b
        };
}
