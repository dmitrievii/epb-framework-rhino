namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Physical length authority. Null means normative default; explicit zero means zero length.
/// Decentralized generator ownership does not imply absence of mains or risers.</summary>
public static class H5056PhysicalPipeLengths
{
    public sealed record DhwLengths(double Distribution,double Riser,double CirculationDistribution,double CirculationRiser,double Branch);
    public static DhwLengths ResolveDhw(H5056DhwLossInput row,double bfPerSystem)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!double.IsFinite(bfPerSystem) || bfPerSystem <= 0) throw new ArgumentOutOfRangeException(nameof(bfPerSystem));
        foreach(var length in new[]{row.DistributionLengthMetres,row.RiserLengthMetres,row.CirculationDistributionLengthMetres,row.CirculationRiserLengthMetres,row.BranchLengthMetres})
            if(length.HasValue && (!double.IsFinite(length.Value) || length.Value<0)) throw new ArgumentOutOfRangeException(nameof(row),"Invalid physical pipe length.");
        // §6.1: only actual system parts are evaluated. Never silently discard contradictory
        // positive authored dimensions when a component has explicitly been marked absent.
        if (!row.DistributionAndRiserApplicable && (row.HasCirculation ||
            row.DistributionLengthMetres is > 0 || row.RiserLengthMetres is > 0 ||
            row.CirculationDistributionLengthMetres is > 0 || row.CirculationRiserLengthMetres is > 0))
            throw new InvalidOperationException("EAW-H5056-DHW-PRESENCE-001: absent DHW mains/risers cannot have positive lengths or circulation.");
        if (!row.HasCirculation && (row.CirculationDistributionLengthMetres is > 0 || row.CirculationRiserLengthMetres is > 0))
            throw new InvalidOperationException("EAW-H5056-DHW-PRESENCE-002: absent circulation cannot have positive pipe lengths.");
        if (row.StorageType == H5056DhwStorageType.None && row.StorageVolumeLitres is > 0)
            throw new InvalidOperationException("EAW-H5056-DHW-PRESENCE-003: absent DHW storage cannot have positive volume.");
        var lDistribution = row.DistributionAndRiserApplicable
            ? row.DistributionLengthMetres ?? H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem, H5056DhwPipeSection.Distribution, row.UsageCategory)
            : 0.0;
        var lRiser = row.DistributionAndRiserApplicable
            ? row.RiserLengthMetres ?? H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem, H5056DhwPipeSection.Riser, row.UsageCategory)
            : 0.0;
        var lCirculationDistribution = row.DistributionAndRiserApplicable && row.HasCirculation
            ? row.CirculationDistributionLengthMetres ?? H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem, H5056DhwPipeSection.CirculationDistribution, row.UsageCategory)
            : 0.0;
        var lCirculationRiser = row.DistributionAndRiserApplicable && row.HasCirculation
            ? row.CirculationRiserLengthMetres ?? H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem, H5056DhwPipeSection.CirculationRiser, row.UsageCategory)
            : 0.0;
        var lBranch = row.BranchLengthMetres ?? H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem, H5056DhwPipeSection.Branch, row.UsageCategory);
        return new(lDistribution,lRiser,lCirculationDistribution,lCirculationRiser,lBranch);
    }
    /// <summary>Freeze resolved lengths of one explicitly authored whole-building service unit.
    /// Does not change source status, nor use reference outputs; not an Annex D mean-unit materializer.</summary>
    public static H5056HeatingDhwDefinition MaterializeSingleUnit(H5056HeatingDhwDefinition definition,double bgf,double bf)
    {
        if (!double.IsFinite(bgf) || bgf<=0 || !double.IsFinite(bf) || bf<=0) throw new ArgumentOutOfRangeException(nameof(bf));
        var dhw=definition.DhwTopology?.Validate() ?? throw new InvalidOperationException("Physical DHW topology required.");
        var author=definition.HeatingDistributionAuthoring?.Validate() ?? throw new InvalidOperationException("Physical heating circuit required.");
        var h=H5056ResolvedHeatingEquipment.Distribution(definition);
        if (dhw.LossInput.SystemUnitCount!=1 || h.SystemUnitCount!=1 || definition.DwellingUnitContext is not null || dhw.LossInput.GrossFloorAreaPerSystemSquareMetres.HasValue)
            throw new InvalidOperationException("Materialization is scoped to one whole-building physical service unit.");
        var d=ResolveDhw(dhw.LossInput,bf);
        double H(H5056PipeSection section)=>H5056ResolvedHeatingEquipment.ResolvePipe(definition,h,bf,bgf,1,section).LengthMetres;
        return definition with {
            DhwTopology=dhw with {LossInput=dhw.LossInput with {
                DistributionLengthMetres=d.Distribution,RiserLengthMetres=d.Riser,CirculationDistributionLengthMetres=d.CirculationDistribution,
                CirculationRiserLengthMetres=d.CirculationRiser,BranchLengthMetres=d.Branch}},
            HeatingDistributionAuthoring=author with {DistributionLengthMetres=H(H5056PipeSection.Distribution),RiserLengthMetres=H(H5056PipeSection.Riser),BranchLengthMetres=H(H5056PipeSection.Branch)}
        };
    }
}
