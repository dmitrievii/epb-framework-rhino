namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Physical length authority. Null means normative default; explicit zero means zero length.
/// Decentralized generator ownership does not imply absence of mains or risers.</summary>
public static class H5056PhysicalPipeLengths
{
    // The validated local instantaneous installation has draw-off and emitter
    // branches only. Preserve its geometry without importing a calendar,
    // a cycling convention or the diagnostic generation method.
    public sealed class LocalBranches
    {
        private readonly H5056DirectEquipmentRows rows;
        private readonly string zone;
        private readonly string source;
        public H5056DhwLossInput Water {get;}
        private LocalBranches(H5056HeatingDhwDefinition d,H5056DirectEquipmentRows installed)
        {
            rows=installed;zone=d.ZoneId.Value;source=d.SourceId;
            Water=installed.Dhw! with {DistributionAndRiserApplicable=false,
                DistributionLengthMetres=0,RiserLengthMetres=0,
                SourceTranscribed=false,ProjectDeclaredAndValidated=false,
                Source=installed.Dhw!.Source+"; local branch geometry, source interpretation open"};
        }

        public static H5056HeatingDhwDefinition Bind(H5056HeatingDhwDefinition d)
        {
            if(d.DirectEquipmentRows is not {Generation:{Route:H5056HeatingGenerationRoute.CombinedBoiler,
                Fuel:H5056BoilerFuel.Gas,Modulating:true,HasDhwStorage:false},
                Distribution:{SharedTwoPipeDistribution:false},
                Dhw:{StorageType:H5056DhwStorageType.None,HasCirculation:false,
                    DistributionLengthMetres:null,RiserLengthMetres:null,
                    StorageHasSolarRegister:false,StorageHasElectricImmersionHeater:false}} installed||
               d.HeatingDistributionAuthoring is not null||d.DhwTopology is not null||d.Overrides is not null||
               d.GeneratorClassification is not null||d.NativeGeneratorIdentity is not null||
               d.StorageTopology.Count!=0||d.HeatingStorageAuthoring is not null||
               d.AnnexCProjectPlant is not null||d.UseOibReferenceBoilerCoefficients)return d;
            installed.RequireProductionSourceRows(d);
            _=H5056AnnexD.InstalledMultiplicity(d);
            return d with {OperatingBranches=new LocalBranches(d,installed)};
        }

        internal void RequireOwner(H5056HeatingDhwDefinition d)
        {
            if(d.ZoneId.Value!=zone||d.SourceId!=source||d.DirectEquipmentRows!=rows||d.Preset!=rows.Family||
               d.HeatingDistributionAuthoring is not null||d.DhwTopology is not null||d.Overrides is not null||
               d.GeneratorClassification is not null||d.NativeGeneratorIdentity is not null||
               d.StorageTopology.Count!=0||d.HeatingStorageAuthoring is not null||d.AnnexCProjectPlant is not null)
                throw new InvalidOperationException("Local distribution geometry no longer belongs to this physical installation.");
        }
    }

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
    /// <summary>Annex D mean unit with one shared building network.
    /// The caller supplies building lengths for common sections and a local
    /// draw-off branch. A virtual dwelling factor is not a pipe count.</summary>
    public static DhwLengths ResolveSharedDhw(H5056DhwLossInput row,double unitReferenceArea,double weight)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!double.IsFinite(weight) || weight < 1 || row.SystemUnitCount != 1 ||
            !row.DistributionAndRiserApplicable)
            throw new InvalidOperationException("Shared distribution requires a mean unit and a building network.");
        var local=ResolveDhw(row,unitReferenceArea);
        var building=ResolveDhw(row,unitReferenceArea*weight);
        return new(building.Distribution/weight,building.Riser/weight,
            building.CirculationDistribution/weight,building.CirculationRiser/weight,local.Branch);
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
