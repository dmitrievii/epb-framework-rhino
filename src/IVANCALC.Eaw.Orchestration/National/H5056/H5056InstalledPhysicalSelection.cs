using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Declared equipment characteristics, independent of validation and preset IDs.
/// REF9D compatibility boundary: resolves only a unique, already qualified legacy operator
/// with exactly the declared base service characteristics. Does not authorize arbitrary equipment
/// or substitute numerical defaults for missing physical inputs.</summary>
public sealed record H5056PhysicalEquipmentCharacteristics(
    string UsageProfileId, H5056GeneratorKind GeneratorKind, H5056EnergyCarrier Carrier,
    H5056SystemFeature Services, H5056SystemDefaultSet ThermalAndRenewableParameters,
    H5056HeatingGenerationInput? Generation, H5056HeatingEmissionInput Emission,
    H5056HeatingDistributionInput? Distribution, H5056DhwLossInput? Dhw,
    H5056AuxiliaryEnergyInput? Auxiliaries, H5056HeatingStorageInput? HeatingStorage,
    bool SolarMandate, bool MonthlyConversionFactors)
{
    // Provenance is not a selection input. Numeric values and physical topology are.
    public H5056PhysicalEquipmentCharacteristics Normalize() => this with {
        ThermalAndRenewableParameters=ThermalAndRenewableParameters with {SourceNote="",SourceInputsClosed=false},
        Generation=Generation is null?null:Generation with {Source=""},
        Emission=Emission with {Source="",SourceTranscribed=false},
        Distribution=Distribution is null?null:Distribution with {Source="",SourceTranscribed=false},
        Dhw=Dhw is null?null:Dhw with {Source="",SourceTranscribed=false,ProjectDeclaredAndValidated=false},
        Auxiliaries=Auxiliaries is null?null:Auxiliaries with {Source="",SourceTranscribed=false},
        HeatingStorage=HeatingStorage is null?null:HeatingStorage with {Source="",SourceTranscribed=false}
    };
}

/// <summary>Transitional materializer; one physical service owner, no case/result selector.
/// Base equipment and project-specific dimensions are separate. A matching legacy operator
/// remains an internal implementation detail, not a user-selected fixture.</summary>
public sealed record H5056InstalledPhysicalSelection(
    ZoneId ZoneId, string SourceId, H5056PhysicalEquipmentCharacteristics Equipment,
    H5056InstalledCatalogInputs ClimateAndAssessment,
    H5056SystemOverrides? Overrides=null,
    H5056DwellingUnitContext? DwellingUnitContext=null,
    H5056DhwPhysicalTopology? DhwTopology=null,
    H5056HeatingDistributionAuthoringDefinition? HeatingDistribution=null,
    H5056HeatingStorageAuthoringDefinition? HeatingStorage=null,
    H5056PhotovoltaicPeakPowerPartition? PvPartition=null)
{
    public H5056InstalledPhysicalSelection Freeze()
    {
        if(string.IsNullOrWhiteSpace(SourceId) || string.IsNullOrWhiteSpace(ZoneId.Value) || Equipment is null || Equipment.ThermalAndRenewableParameters is null || Equipment.Emission is null)
            throw new InvalidOperationException("REF9D: physical equipment, zone and provenance required.");
        var normalized=Equipment.Normalize();
        _=H5056PhysicalOperatorResolution.ResolveDirect(normalized);
        _=DwellingUnitContext?.Validate(); _=HeatingDistribution?.Validate(); _=HeatingStorage?.Validate(); _=PvPartition?.Validate();
        return this with {Equipment=normalized,ClimateAndAssessment=ClimateAndAssessment.Freeze()};
    }
    public H5056HeatingDhwDefinition Materialize()
    {
        var frozen=Freeze();
        var preset=H5056PhysicalOperatorResolution.ResolveDirect(frozen.Equipment);
        return frozen.Definition(preset,H5056PhysicalOperatorResolution.BindRows(preset,frozen.Equipment));
    }

    // Finalized models already own the numerical rows. Verify their source,
    // topology and every authored overlay without re-materializing equipment.
    public void RequireBoundDefinition(H5056HeatingDhwDefinition definition)
    {
        var frozen=Freeze();
        var equipment=H5056PhysicalOperatorResolution.ReadBoundEquipment(definition);
        if(equipment!=frozen.Equipment ||
           System.Text.Json.JsonSerializer.Serialize(definition)!=System.Text.Json.JsonSerializer.Serialize(
               frozen.Definition(definition.Preset,definition.DirectEquipmentRows!)))
            throw new InvalidOperationException("REF12E: conflicting installed equipment definitions.");
    }

    /// <summary>Carry the existing qualified operating-input convention into
    /// either numerical execution architecture. This does not select a provider,
    /// change equipment, or confer source/statutory admission.</summary>
    public EawCalculationRequest BindValidatedOperatingInputs(EawCalculationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var frozen=Freeze();
        var definition=H505xPhysicalInputBinding.RequireLocalHeating(request,frozen.ZoneId);
        if(request.Project.UseZones.Single().UsageProfileId.Value!=frozen.Equipment.UsageProfileId||
           H505xPhysicalInputBinding.ResolveAssessmentBenchmark(request.Project)!=frozen.ClimateAndAssessment.DesignBenchmark)
            throw new InvalidOperationException("Validated operating inputs require matching physical usage and assessment.");
        frozen.RequireBoundDefinition(definition);
        var qualified=H5050BatchValidatedProductionAdmission.IsCandidate(frozen,definition)||
            H5050BatchValidatedProductionAdmission.IsActualPairCandidate(frozen,request,definition)||
            H5050BatchValidatedProductionAdmission.IsCapacityHeldActualCandidate(frozen,request,definition)||
            H5050BatchValidatedProductionAdmission.IsApEquivalentLocalCandidate(frozen,request,definition);
        return qualified?request with {Policies=request.Policies with {
            InternalGainTimeBasis=IVANCALC.Eaw.Core.Calculation.MonthlyTimeBasisPolicy.CalendarMonthHours}}:request;
    }

    public EawCalculationRequest BindNationalOperatingInputs(EawCalculationRequest request)
    {
        var bound=BindValidatedOperatingInputs(request);
        var original=bound.HeatingDhwDefinitions.Single();
        if(!H5050BatchValidatedProductionAdmission.IsCandidate(Freeze(),original))return bound;
        var installed=H5056PhysicalPipeLengths.LocalBranches.Bind(original);
        var candidate=H5056CombinedBoilerOperation.Bind(installed);
        if(candidate.BoilerOperation is not null)
        {
            var zone=bound.Project.UseZones.Single();
            var units=H5056AnnexD.ResolveInstalledUnits(installed,bound.Project.Building,zone.ConditionedGrossFloorAreaSquareMetres);
            if(units.UnitCount==units.EquipmentMultiplicity)installed=candidate;
        }
        return ReferenceEquals(installed,original)?bound:bound with {
            HeatingDhwDefinitions=Array.AsReadOnly(new[]{installed})};
    }

    private H5056HeatingDhwDefinition Definition(H5056HeatingDhwPreset preset,H5056DirectEquipmentRows rows)
    {
        return new H5056HeatingDhwDefinition(ZoneId,preset,SourceId,Overrides) {
            DirectEquipmentRows=rows,
            DwellingUnitContext=DwellingUnitContext,DhwTopology=DhwTopology,
            HeatingDistributionAuthoring=HeatingDistribution,HeatingStorageAuthoring=HeatingStorage,
            PhotovoltaicPeakPowerPartition=PvPartition,
            // This existing local service reconciliation is part of the selected operator,
            // not a user-supplied diagnostic switch.
            ReconcilePositiveH5050DemandWithZeroHeatingFraction=Equipment.Generation?.Route==H5056HeatingGenerationRoute.RoomHeaterOrStove
        };
    }
}

public static class H5056PhysicalOperatorResolution
{
    // Existing source rows only. No validation ID, result, fixture file or oracle lookup.
    // The catalog remains the implementation adapter until the operators consume independent
    // physical rows directly. Ambiguity and non-equivalence fail closed.
    private static readonly Lazy<IReadOnlyList<(H5056HeatingDhwPreset Preset,H5056PhysicalEquipmentCharacteristics Equipment)>> Rows = new(()=>
        H5056HeatingDhwCatalog.All.Where(m=>H5056ActualReferenceMethod.Supports(m.Preset)&&H5050ReferenceComparisonMethod.Supports(m.Preset))
        .Select(m=>(m.Preset,DescribeLegacyOperator(m.Preset).Normalize())).ToArray());

    public static H5056HeatingDhwPreset Resolve(H5056PhysicalEquipmentCharacteristics equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        var normalized=equipment.Normalize();
        var matches=Rows.Value.Where(r=>r.Equipment==normalized).ToArray();
        if(matches.Length!=1)throw new InvalidOperationException($"REF9D: physical input matches {matches.Length} existing operators; an exact unique physical service contract is required. No nearest-template fallback.");
        return matches[0].Preset;
    }

    // Structural selection is separate from parameter admission. The legacy enum
    // is still an adapter to existing calculation branches, not an authoring input.
    public sealed record TechnologyTopology(string UsageProfileId,H5056GeneratorKind GeneratorKind,
        H5056EnergyCarrier Carrier,H5056SystemFeature Services,H5056HeatingGenerationRoute? GenerationRoute,
        H5056BoilerFuel? Fuel,bool? HasDhwStorage,bool HasDistribution,bool? SharedTwoPipe,
        bool HasDhw,bool HasHeatingStorage,bool SolarMandate,bool MonthlyConversionFactors);
    public static TechnologyTopology Topology(H5056PhysicalEquipmentCharacteristics e) => new(
        e.UsageProfileId,e.GeneratorKind,e.Carrier,e.Services,e.Generation?.Route,e.Generation?.Fuel,
        e.Generation?.HasDhwStorage,e.Distribution is not null,e.Distribution?.SharedTwoPipeDistribution,
        e.Dhw is not null,e.HeatingStorage is not null,e.SolarMandate,e.MonthlyConversionFactors);
    private static readonly Lazy<IReadOnlyDictionary<TechnologyTopology,(H5056HeatingDhwPreset Preset,H5056PhysicalEquipmentCharacteristics Equipment)>> Topologies = new(() =>
        Rows.Value.ToDictionary(x=>Topology(x.Equipment)));
    public static H5056HeatingDhwPreset ResolveTopology(H5056PhysicalEquipmentCharacteristics equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        if(!Topologies.Value.TryGetValue(Topology(equipment),out var route))
            throw new InvalidOperationException("REF9F: unsupported technology/service topology; no nearest-template fallback.");
        return route.Preset;
    }
    private static bool Conventional(H5056PhysicalEquipmentCharacteristics e) =>
        e.Generation is {Route:H5056HeatingGenerationRoute.CombinedBoiler or H5056HeatingGenerationRoute.CombinedDistrictSecondary}
        && !e.Services.HasFlag(H5056SystemFeature.SolarThermal) && !e.Services.HasFlag(H5056SystemFeature.HeatPump);
    private static H5056PhysicalEquipmentCharacteristics ForAdmission(H5056PhysicalEquipmentCharacteristics e,H5056PhysicalEquipmentCharacteristics baseline)
    {
        if(!Enum.IsDefined(e.Emission.RoomControlType)||!Enum.IsDefined(e.Emission.HeatingCostAccountingType))
            throw new InvalidOperationException("REF9F: invalid emission control/accounting type.");
        if(baseline.Generation is not {Route:H5056HeatingGenerationRoute.CombinedBoiler or H5056HeatingGenerationRoute.CombinedDistrictSecondary})return e;
        var emission=e.Emission;
        if(emission.RoomControlType!=H5056RoomControlType.NotApplicable && baseline.Emission.RoomControlType!=H5056RoomControlType.NotApplicable)
            emission=emission with {RoomControlType=baseline.Emission.RoomControlType};
        if(Conventional(baseline) && emission.HeatingCostAccountingType!=H5056HeatingCostAccountingType.NotApplicable && baseline.Emission.HeatingCostAccountingType!=H5056HeatingCostAccountingType.NotApplicable)
            emission=emission with {HeatingCostAccountingType=baseline.Emission.HeatingCostAccountingType};
        // REF9G: the existing modulating, single-unit combined boiler operator
        // consumes these physical rows directly. Keep all other values and topology
        // fixed until their actual operator boundaries are independently qualified.
        if(baseline.Generation is {Route:H5056HeatingGenerationRoute.CombinedBoiler,Modulating:true,SystemUnitCount:1} bg && Conventional(baseline) && baseline.Distribution is not null && baseline.Dhw is not null && baseline.Auxiliaries is not null)
        {
            var g=e.Generation!;
            if(!double.IsFinite(g.NominalPowerPerSystemKilowatts) || g.NominalPowerPerSystemKilowatts<=0)
                throw new InvalidOperationException("REF9G: declared combined boiler rating must be finite and positive.");
            // The existing Eq.325/326 operator consumes the declared test-point
            // efficiencies as constant rows (slope zero); never reinterpret a
            // generic efficiency multiplier as a measured boiler test value.
            if ((g.EfficiencyA,g.EfficiencyB)!=(bg.EfficiencyA,bg.EfficiencyB))
            {
                if(g.EfficiencyB!=0||!double.IsFinite(g.EfficiencyA)||g.EfficiencyA<=0||g.EfficiencyA>120)
                    throw new InvalidOperationException("Declared full-load boiler test efficiency must be in (0,1.2].");
                g=g with{EfficiencyA=bg.EfficiencyA,EfficiencyB=bg.EfficiencyB};
            }
            if ((g.EfficiencyC,g.EfficiencyD)!=(bg.EfficiencyC,bg.EfficiencyD))
            {
                if(g.EfficiencyD!=0||!double.IsFinite(g.EfficiencyC)||g.EfficiencyC<=0||g.EfficiencyC>120)
                    throw new InvalidOperationException("Declared part-load boiler test efficiency must be in (0,1.2].");
                g=g with{EfficiencyC=bg.EfficiencyC,EfficiencyD=bg.EfficiencyD};
            }
            var distribution=e.Distribution!; var bd=baseline.Distribution!;
            if(!Enum.IsDefined(distribution.BranchInsulation) || !Enum.IsDefined(distribution.DistributionInsulation) || !Enum.IsDefined(distribution.RiserInsulation))
                throw new InvalidOperationException("REF9G: invalid pipe insulation class.");
            // Instantaneous local topology has no main/riser lengths. Do not admit
            // changes to inputs ignored by this established operator.
            distribution=distribution with {BranchInsulation=bd.BranchInsulation,BranchFittingsInsulated=bd.BranchFittingsInsulated};
            var dhw=e.Dhw!; var bw=baseline.Dhw!;
            if(dhw.StorageVolumeLitres is {} v && (!double.IsFinite(v) || v<=0 || !bg.HasDhwStorage))
                throw new InvalidOperationException("REF9G: positive declared DHW volume requires an installed storage cylinder.");
            if(bg.HasDhwStorage)
            {
                distribution=distribution with {DistributionInsulation=bd.DistributionInsulation,RiserInsulation=bd.RiserInsulation,
                    DistributionFittingsInsulated=bd.DistributionFittingsInsulated,RiserFittingsInsulated=bd.RiserFittingsInsulated};
                dhw=dhw with {StorageVolumeLitres=bw.StorageVolumeLitres};
            }
            var aux=e.Auxiliaries ?? throw new InvalidOperationException("REF9G: combined boiler auxiliary owner is required."); var ba=baseline.Auxiliaries!;
            if(!Enum.IsDefined(aux.ComponentAge))throw new InvalidOperationException("REF9G: invalid auxiliary age class.");
            return e with {Emission=emission,Generation=bg.HasDhwStorage?g with {NominalPowerPerSystemKilowatts=bg.NominalPowerPerSystemKilowatts}:g,
                Distribution=distribution,Dhw=dhw,Auxiliaries=aux with {ComponentAge=ba.ComponentAge}};
        }
        return e with {Emission=emission};
    }
    public static H5056HeatingDhwPreset ResolveDirect(H5056PhysicalEquipmentCharacteristics equipment)
    {
        var normalized=equipment.Normalize();
        var family=ResolveTopology(normalized);
        var baseline=Topologies.Value[Topology(normalized)].Equipment;
        if(ForAdmission(normalized,baseline)!=baseline)
            throw new InvalidOperationException("REF9F: technology identified, but physical parameter variation is not yet admitted for this operator.");
        return family;
    }

    // Reattach the existing source receipts, not numerical defaults. The base physical
    // values below are taken from the declared contract. Changed room control remains
    // source-open; neither author-provided flags nor reference targets determine admission.
    public static H5056DirectEquipmentRows BindRows(H5056HeatingDhwPreset family,H5056PhysicalEquipmentCharacteristics input)
    {
        if(ResolveDirect(input)!=family)throw new InvalidOperationException("REF9E: equipment family mismatch.");
        var e=input.Normalize();
        var released=H5056DirectEquipmentRows.FromReleasedCatalog(family);
        var legacy=DescribeReleasedRows(family,released);var b=legacy.Normalize();
        // Exact input materialization must preserve the released receipt itself.
        // Authored variations keep their existing separate admission/provenance rules.
        if(e==b)return released;
        const string edited="; REF9G project-declared physical variation (not fixture-qualified)";
        return new(family,e.ThermalAndRenewableParameters with {SourceNote=legacy.ThermalAndRenewableParameters.SourceNote,SourceInputsClosed=legacy.ThermalAndRenewableParameters.SourceInputsClosed},
            e.Generation is null?null:e.Generation with {Source=legacy.Generation!.Source+(e.Generation==b.Generation?"":edited)},
            e.Emission with {Source=legacy.Emission.Source,SourceTranscribed=legacy.Emission.SourceTranscribed && (e.Emission with {Source=legacy.Emission.Source,SourceTranscribed=legacy.Emission.SourceTranscribed})==legacy.Emission},
            e.Distribution is null?null:e.Distribution with {Source=legacy.Distribution!.Source+(e.Distribution==b.Distribution?"":edited),SourceTranscribed=legacy.Distribution.SourceTranscribed && e.Distribution==b.Distribution},
            e.Dhw is null?null:e.Dhw with {Source=legacy.Dhw!.Source+(e.Dhw==b.Dhw?"":edited),SourceTranscribed=legacy.Dhw.SourceTranscribed && e.Dhw==b.Dhw,ProjectDeclaredAndValidated=legacy.Dhw.ProjectDeclaredAndValidated && e.Dhw==b.Dhw},
            e.Auxiliaries is null?null:e.Auxiliaries with {Source=legacy.Auxiliaries!.Source+(e.Auxiliaries==b.Auxiliaries?"":edited),SourceTranscribed=legacy.Auxiliaries.SourceTranscribed && e.Auxiliaries==b.Auxiliaries},
            e.HeatingStorage is null?null:e.HeatingStorage with {Source=legacy.HeatingStorage!.Source,SourceTranscribed=legacy.HeatingStorage.SourceTranscribed}) {GeneratorKind=e.GeneratorKind,Carrier=e.Carrier,Services=e.Services};
    }

    public static void ValidateBoundRows(H5056HeatingDhwDefinition definition)
    {
        if(definition.DirectEquipmentRows is not null)_=ReadBoundEquipment(definition);
    }

    internal static H5056PhysicalEquipmentCharacteristics ReadBoundEquipment(H5056HeatingDhwDefinition definition)
    {
        var rows=definition.DirectEquipmentRows??throw new InvalidOperationException("Final physical equipment rows required.");
        rows.RequireFamily(definition);
        var baseEquipment=DescribeLegacyOperator(definition.Preset);
        var baseline=baseEquipment.Normalize();
        if(rows.Generation is { } g && definition.Overrides?.NominalHeatingPowerKilowatts is { } power &&
            g.NominalPowerPerSystemKilowatts!=baseline.Generation?.NominalPowerPerSystemKilowatts &&
            power!=g.NominalPowerPerSystemKilowatts*g.SystemUnitCount)
            throw new InvalidOperationException("REF9G: conflicting generator rating owners.");
        if(rows.Dhw is { } w && w.StorageVolumeLitres!=baseline.Dhw?.StorageVolumeLitres && definition.DhwTopology is { } topology &&
            w.StorageVolumeLitres!=topology.LossInput.StorageVolumeLitres)
            throw new InvalidOperationException("REF9G: conflicting DHW storage volume owners.");
        if(rows.Distribution is { } d && baseline.Distribution is { } b && definition.HeatingDistributionAuthoring is { } authoring)
        {
            var effective=authoring.Apply(d);
            if((d.DistributionInsulation!=b.DistributionInsulation && effective.DistributionInsulation!=d.DistributionInsulation) ||
               (d.RiserInsulation!=b.RiserInsulation && effective.RiserInsulation!=d.RiserInsulation) ||
               (d.BranchInsulation!=b.BranchInsulation && effective.BranchInsulation!=d.BranchInsulation) ||
               (d.DistributionFittingsInsulated!=b.DistributionFittingsInsulated && effective.DistributionFittingsInsulated!=d.DistributionFittingsInsulated) ||
               (d.RiserFittingsInsulated!=b.RiserFittingsInsulated && effective.RiserFittingsInsulated!=d.RiserFittingsInsulated) ||
               (d.BranchFittingsInsulated!=b.BranchFittingsInsulated && effective.BranchFittingsInsulated!=d.BranchFittingsInsulated))
                throw new InvalidOperationException("REF9G: conflicting heating pipe insulation owners.");
        }
        var candidate=baseEquipment with {ThermalAndRenewableParameters=rows.Defaults,Generation=rows.Generation,Emission=rows.Emission,
            Distribution=rows.Distribution,Dhw=rows.Dhw,Auxiliaries=rows.Auxiliaries,HeatingStorage=rows.HeatingStorage};
        if(BindRows(definition.Preset,candidate)!=rows)
            throw new InvalidOperationException("REF9E: direct rows do not match the admitted physical contract and source receipts.");
        return candidate.Normalize();
    }

    /// <summary>Compatibility/import helper only; not a production authoring selector.
    /// Exports the typed base physical characteristics of an existing source row.</summary>
    public static H5056PhysicalEquipmentCharacteristics DescribeLegacyOperator(H5056HeatingDhwPreset preset)
        => DescribeReleasedRows(preset,H5056DirectEquipmentRows.FromReleasedCatalog(preset));

    private static H5056PhysicalEquipmentCharacteristics DescribeReleasedRows(H5056HeatingDhwPreset preset,H5056DirectEquipmentRows rows)
    {
        var m=H5056HeatingDhwCatalog.Metadata(preset);
        return new(m.IntendedUsageProfileId.Value,rows.GeneratorKind!.Value,rows.Carrier!.Value,rows.Services!.Value,
            rows.Defaults,rows.Generation,rows.Emission,rows.Distribution,rows.Dhw,rows.Auxiliaries,rows.HeatingStorage,
            preset is H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion,
            preset==H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion);
    }
}
