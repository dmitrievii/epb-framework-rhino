namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Physical length authority. Null means normative default; explicit zero means zero length.
/// Decentralized generator ownership does not imply absence of mains or risers.</summary>
public static class H5056PhysicalPipeLengths
{
    public sealed record DhwLengths(double Distribution,double Riser,double CirculationDistribution,double CirculationRiser,double Branch);

    // One geometry authority for both thermal services. Explicit zero is
    // absence of length, not an instruction to select a normative default.
    private static double ResolveLength(double? declared,bool present,Func<double> defaultLength)
    {
        if(declared.HasValue&&(!double.IsFinite(declared.Value)||declared.Value<0))
            throw new ArgumentOutOfRangeException(nameof(declared),"Invalid authored pipe length.");
        if(!present)
        {
            if(declared is >0)throw new InvalidOperationException("EAW-H5056-PIPE-OWNER: absent or differently owned pipe section has positive authored length.");
            return 0;
        }
        var result=declared??defaultLength();
        if(!double.IsFinite(result)||result<0)
            throw new InvalidOperationException("Invalid resolved pipe geometry.");
        return result;
    }

    /// <summary>Table 26 and §8.3: shared mains/risers belong to the DHW
    /// network; do not override that physical ownership with a positive RH
    /// length. Defaults are evaluated per service unit and aggregated once.</summary>
    public static double ResolveHeating(double? declaredLengthMetres,double referenceArea,int units,
        H5056EmitterType emitter,H5056PipeSection section,bool sharedTwoPipeDistribution)
    {
        if(!double.IsFinite(referenceArea)||referenceArea<=0||units<=0||
            !Enum.IsDefined(section)||!Enum.IsDefined(emitter))
            throw new ArgumentException("Invalid heating pipe area, multiplicity or section.");
        var present=!sharedTwoPipeDistribution||section==H5056PipeSection.Branch;
        return ResolveLength(declaredLengthMetres,present,()=>
            H5056HeatingDistributionCatalog.DefaultLengthMetres(referenceArea,units,emitter,section,sharedTwoPipeDistribution));
    }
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
        double D(double? declared,bool present,H5056DhwPipeSection section)=>ResolveLength(declared,present,
            ()=>H5056DhwLossCatalog.DefaultLengthMetres(bfPerSystem,section,row.UsageCategory));
        var lDistribution=D(row.DistributionLengthMetres,row.DistributionAndRiserApplicable,H5056DhwPipeSection.Distribution);
        var lRiser=D(row.RiserLengthMetres,row.DistributionAndRiserApplicable,H5056DhwPipeSection.Riser);
        var lCirculationDistribution=D(row.CirculationDistributionLengthMetres,row.DistributionAndRiserApplicable&&row.HasCirculation,H5056DhwPipeSection.CirculationDistribution);
        var lCirculationRiser=D(row.CirculationRiserLengthMetres,row.DistributionAndRiserApplicable&&row.HasCirculation,H5056DhwPipeSection.CirculationRiser);
        var lBranch=D(row.BranchLengthMetres,true,H5056DhwPipeSection.Branch);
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
