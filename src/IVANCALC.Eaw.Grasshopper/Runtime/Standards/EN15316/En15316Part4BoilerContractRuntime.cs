using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 6A.1: EN 15316-4-1 normative-identity/frozen-parameter contract.
/// Static contract is frozen in StageG, while Calculate may only Audit the frozen snapshot.
/// Execution and coefficient resolution belong to Stage 6A.2. Does not add any energy to ledgers.</summary>
public static class En15316Part4BoilerContractRuntime
{
    public const string Boundary = EawEn15316Part4FrozenBoiler.Boundary;
    public sealed record GeneratorEvidence(int HeatingSystemIndex, string GeneratorId, string SourceGraphNode,
        string Route, string Reference, string Status);
    public sealed record Result(string Status, IReadOnlyList<GeneratorEvidence> Generators,
        int BoilerContracts, int UnconfiguredBoilers, string Boundary);

    private static void Require(bool valid,string id,string description)
    {
        if (!valid) throw new InvalidOperationException("EN4-6A1-" + id + ": " + description);
    }

    public static EawEn15316Part4FrozenBoiler Freeze(string generatorId,EawHeatGeneratorData source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var c = source.En15316Part4BoilerAuthoring ??
            throw new InvalidOperationException("EN4-6A1-001: no authored EN 15316-4-1 contract");
        Require(!string.IsNullOrWhiteSpace(generatorId),"002","missing existing generator identity");
        Require(source.GeneratorKind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler
            or H5056GeneratorKind.CombinationBoiler,"003","boiler method cannot be attached to a non-boiler generator");
        Require(source.EnergyCarrier is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.HeatingOil
            or H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood
            or H5056EnergyCarrier.WoodChips,"004","carrier is not an explicitly supported combustion boiler carrier");
        Require(source.RatedPowerKilowatts is { } rated && double.IsFinite(rated) && rated>0,
            "005","rated power [kW] must be explicit and positive");
        Require(Enum.IsDefined(c.Route),"006","unknown EN 15316-4-1 data route");
        Require(!string.IsNullOrWhiteSpace(c.GeneratorFuelId) &&
            string.Equals(c.GeneratorFuelId,source.EnergyCarrier.ToString(),StringComparison.Ordinal),
            "007","EN4 fuel category must match the existing generator carrier (no fabricated conversion)");
        Require(!string.IsNullOrWhiteSpace(c.GeneratorTypeId) &&
            !string.IsNullOrWhiteSpace(c.BurnerTypeId) &&
            !string.IsNullOrWhiteSpace(c.GenerationControlTypeId) &&
            !string.IsNullOrWhiteSpace(c.GenerationCircuitTypologyId) &&
            !string.IsNullOrWhiteSpace(c.ThermalLocationId),
            "008","EN Table 5 classifications require authored values");
        Require(!string.IsNullOrWhiteSpace(c.Source) &&
            c.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),
            "009","static EN4 contract must originate from Zone Manager");
        Require(!string.IsNullOrWhiteSpace(c.EvidenceReference),"010","method source reference is mandatory");
        if (c.Route == EawEn15316Part4BoilerDataRoute.DefaultValues)
        {
            Require(c.AnnexBDefaultsExplicitlySelected,"011",
                "default-values route requires explicit Annex B authorisation");
            Require(c.EvidenceReference.StartsWith("STANDARD:EN15316-4-1:2017/ANNEX_B/",StringComparison.Ordinal) &&
                c.EvidenceReference.Length>"STANDARD:EN15316-4-1:2017/ANNEX_B/".Length,
                "012","default-values route requires explicit Annex B reference and national-choice trace");
        }
        else
        {
            Require(!c.AnnexBDefaultsExplicitlySelected,"013",
                "product/measured route cannot silently enable Annex B defaults");
            var prefix = c.Route==EawEn15316Part4BoilerDataRoute.ProductValues?"PRODUCT:":"MEASUREMENT:";
            Require(c.EvidenceReference.StartsWith(prefix,StringComparison.Ordinal),"014",
                "product/measured route requires independent matching evidence reference");
        }
        Require(c.GenerationOnlyAuxiliaryDeviceIds is not null && c.DistributionPumpDeviceIds is not null,
            "015","the auxiliary ownership lists must be explicitly present (possibly empty)");
        var genAux=c.GenerationOnlyAuxiliaryDeviceIds!;
        var distPump=c.DistributionPumpDeviceIds!;
        Require(genAux.All(x=>!string.IsNullOrWhiteSpace(x)) &&
            genAux.Distinct(StringComparer.Ordinal).Count()==genAux.Count &&
            distPump.All(x=>!string.IsNullOrWhiteSpace(x)) &&
            distPump.Distinct(StringComparer.Ordinal).Count()==distPump.Count &&
            !genAux.Intersect(distPump,StringComparer.Ordinal).Any(),
            "016","one physical pump/device cannot belong to generation and distribution simultaneously");
        // These are author-declared ID lists, not proof of graph linkage. Stage5F
        // provenance checks the actual equipment graph separately; no synthetic device is created.
        if(c.Numerical is { } numeric)
        {
            ValidateNumerical(numeric);
            var expected=c.Route switch
            {
                EawEn15316Part4BoilerDataRoute.DefaultValues=>"STANDARD:EN15316-4-1:2017/ANNEX_B/",
                EawEn15316Part4BoilerDataRoute.ProductValues=>"PRODUCT:",
                EawEn15316Part4BoilerDataRoute.MeasuredValues=>"MEASUREMENT:",
                _=>throw new InvalidOperationException("EN4-6A2-046: unsupported numerical data route")
            };
            Require(numeric.SourceReference.StartsWith(expected,StringComparison.Ordinal),"046",
                "numerical endpoints do not match the explicitly frozen source route");
            Require((numeric.OffState?.AuxiliaryElectricPowerKilowatts??0)==0 || genAux.Count>0,
                "047","OFF auxiliary electricity requires a uniquely identified generation-owned device");
            Require(numeric.AuxiliaryPowerAtZeroKilowatts==0 &&
                numeric.AuxiliaryPowerAtIntermediateKilowatts==0 &&
                numeric.AuxiliaryPowerAtFullKilowatts==0 || genAux.Count>0,"047",
                "positive boiler-specific auxiliary power requires authored generator-only device identity");
        }
        return new EawEn15316Part4FrozenBoiler(generatorId,source.GeneratorKind,
            source.EnergyCarrier,source.RatedPowerKilowatts!.Value,c.Route,c.GeneratorFuelId,
            c.GeneratorTypeId,c.BurnerTypeId,c.GenerationControlTypeId,c.GenerationCircuitTypologyId,
            c.ThermalLocationId,c.EvidenceReference,c.AnnexBDefaultsExplicitlySelected,
            Array.AsReadOnly(genAux.ToArray()),Array.AsReadOnly(distPump.ToArray()),c.Source) { Numerical = c.Numerical is null ? null : c.Numerical with { OperationHours = Array.AsReadOnly(c.Numerical.OperationHours.ToArray()), OffState = c.Numerical.OffState is null ? null : c.Numerical.OffState with { } } };
    }

    public static void ValidateFrozen(EawUniversalGenerator generator)
    {
        if (generator.En15316Part4Boiler is not { } c) return;
        Require(generator.Id==c.GeneratorId && generator.Kind==c.GeneratorKind &&
                generator.Carrier==c.Carrier,"020","EN4 frozen identity or carrier differs from canonical generator");
        Require(generator.RatedThermalPowerKilowatts.HasValue &&
                Math.Abs(generator.RatedThermalPowerKilowatts.Value-c.RatedThermalPowerKilowatts)<1e-9,
                "021","frozen boiler power differs from canonical generator rating");
        Require(c.RatedThermalPowerKilowatts>0 && double.IsFinite(c.RatedThermalPowerKilowatts),
                "022","frozen boiler power is not physical");
        if(c.Numerical is { } numeric) ValidateNumerical(numeric);
        Require(c.AuthoringSource.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),
                "023","frozen data lost authoring provenance");
    }

    private static void CheckAuthoringSnapshot(EawHeatGeneratorData source,EawUniversalGenerator g)
    {
        var authored=source.En15316Part4BoilerAuthoring;
        var c=g.En15316Part4Boiler;
        Require((authored is null)==(c is null),"032",
            "Zone Manager boiler authoring and frozen generator are inconsistent; authoring must re-freeze");
        if (authored is null || c is null) return;
        Require(source.GeneratorKind==c.GeneratorKind && source.EnergyCarrier==c.Carrier &&
            source.RatedPowerKilowatts.HasValue &&
            Math.Abs(source.RatedPowerKilowatts.Value-c.RatedThermalPowerKilowatts)<1e-9 &&
            authored.Route==c.Route && authored.GeneratorFuelId==c.GeneratorFuelId &&
            authored.GeneratorTypeId==c.GeneratorTypeId && authored.BurnerTypeId==c.BurnerTypeId &&
            authored.GenerationControlTypeId==c.GenerationControlTypeId &&
            authored.GenerationCircuitTypologyId==c.GenerationCircuitTypologyId &&
            authored.ThermalLocationId==c.ThermalLocationId &&
            authored.EvidenceReference==c.EvidenceReference &&
            authored.AnnexBDefaultsExplicitlySelected==c.AnnexBDefaultsExplicitlySelected &&
            authored.Source==c.AuthoringSource &&
            NumericalMatches(authored.Numerical,c.Numerical) &&
            authored.GenerationOnlyAuxiliaryDeviceIds.SequenceEqual(c.GenerationOnlyAuxiliaryDeviceIds,StringComparer.Ordinal) &&
            authored.DistributionPumpDeviceIds.SequenceEqual(c.DistributionPumpDeviceIds,StringComparer.Ordinal),
            "033","stale frozen boiler input differs from current Zone Manager source");
    }

    private static bool NumericalMatches(EawEn15316Part4NumericalParameters? authored,
        EawEn15316Part4NumericalParameters? frozen)
    {
        if(authored is null || frozen is null) return authored is null && frozen is null;
        return Equals(authored with { OperationHours=Array.Empty<EawEn15316Part4BoilerOperationHour>() },
                      frozen with { OperationHours=Array.Empty<EawEn15316Part4BoilerOperationHour>() }) &&
            authored.OperationHours.SequenceEqual(frozen.OperationHours);
    }

    public static void ValidateNumerical(EawEn15316Part4NumericalParameters p)
    {
        Require(p.IntermediateLoadFraction>0 && p.IntermediateLoadFraction<1 &&
            double.IsFinite(p.IntermediateLoadFraction),"040","intermediate load fraction must be (0,1)");
        foreach(var v in new[]{p.CorrectedLossPowerAtZeroKilowatts,p.CorrectedLossPowerAtIntermediateKilowatts,
            p.CorrectedLossPowerAtFullKilowatts,p.AuxiliaryPowerAtZeroKilowatts,
            p.AuxiliaryPowerAtIntermediateKilowatts,p.AuxiliaryPowerAtFullKilowatts})
            Require(double.IsFinite(v) && v>=0,"041","explicit corrected loss and auxiliary powers must be finite nonnegative kW");
        foreach(var v in new[]{p.AuxiliaryToMediumFraction,p.AuxiliaryToConditionedRoomFraction,
            p.ThermalLossRecoverableToConditionedRoomFraction})
            Require(double.IsFinite(v) && v>=0 && v<=1,"042","recovery fractions must lie in [0,1]");
        Require(p.AuxiliaryToMediumFraction+p.AuxiliaryToConditionedRoomFraction<=1+1e-12,
            "043","auxiliary heat cannot be credited to water and conditioned room twice");
        Require(p.FiringOperationMode is "CONTINUOUS_MODULATION_ONLY" or "EXPLICIT_ON_OFF_WITH_STORAGE",
            "044","unsupported burner mode; no inferred cycling or standby");
        if(p.FiringOperationMode=="CONTINUOUS_MODULATION_ONLY")
        {
            Require(p.OperationHours.Count==0 && p.OffState is null,"048",
                "continuous route must not carry an unused ON/OFF schedule");
        }
        else
        {
            Require(p.OperationHours.Count>0 && p.OffState is not null,"049",
                "explicit cycling requires real ON/OFF schedule and measured OFF characteristics");
            ValidateOffState(p.OffState!);
            for(int i=0;i<p.OperationHours.Count;i++)
            {
                var h=p.OperationHours[i];
                Require(h.HourIndex==i && double.IsFinite(h.BurnerOnHours) && h.BurnerOnHours>=0 &&
                    double.IsFinite(h.BurnerOffHours) && h.BurnerOffHours>=0 &&
                    double.IsFinite(h.StoredHeatAtStartKilowattHours) && h.StoredHeatAtStartKilowattHours>=0 &&
                    double.IsFinite(h.StoredHeatAtEndKilowattHours) && h.StoredHeatAtEndKilowattHours>=0 &&
                    !string.IsNullOrWhiteSpace(h.SourceReference),"050",
                    "every operating interval must be indexed, physical, finite and sourced");
                if(i>0)Require(Math.Abs(h.StoredHeatAtStartKilowattHours-
                    p.OperationHours[i-1].StoredHeatAtEndKilowattHours)<1e-8,"051",
                    "stored boiler energy must be continuous between clock intervals");
            }
        }
        Require(!string.IsNullOrWhiteSpace(p.SourceReference) &&
            (p.SourceReference.StartsWith("STANDARD:",StringComparison.Ordinal) ||
             p.SourceReference.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
             p.SourceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal)),
            "045","every numerical endpoint requires explicit traceable source");
    }

    public static void ValidateOffState(EawEn15316Part4BoilerOffState p)
    {
        Require(double.IsFinite(p.ThermalLossPowerKilowatts) && p.ThermalLossPowerKilowatts>=0 &&
            double.IsFinite(p.AuxiliaryElectricPowerKilowatts) && p.AuxiliaryElectricPowerKilowatts>=0,
            "052","OFF loss and auxiliary power must be finite nonnegative kW");
        Require(new[]{p.AuxiliaryHeatToMediumFraction,p.AuxiliaryHeatToConditionedRoomFraction,
            p.ThermalLossRecoverableToConditionedRoomFraction}.All(v=>double.IsFinite(v)&&v>=0&&v<=1) &&
            p.AuxiliaryHeatToMediumFraction+p.AuxiliaryHeatToConditionedRoomFraction<=1+1e-12,
            "053","OFF auxiliary/thermal recovery fractions cannot double claim the same heat");
        Require(!string.IsNullOrWhiteSpace(p.SourceReference) &&
            (p.SourceReference.StartsWith("STANDARD:",StringComparison.Ordinal) ||
             p.SourceReference.StartsWith("PRODUCT:",StringComparison.Ordinal) ||
             p.SourceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal)),
            "054","OFF data must have traceable same-boundary source");
    }

    public static Result Audit(EawBuildingSystems? systems)
    {
        if (systems is null) return new("NO_FROZEN_SYSTEMS",Array.Empty<GeneratorEvidence>(),0,0,Boundary);
        var items=new List<GeneratorEvidence>();
        for(var i=0;i<systems.Heating.Count;i++)
        {
            var h=systems.Heating[i].Data;
            if (h is null) continue;
            var plant=h.ResolvedGenerationPlant;
            // A new EN4 authoring contract must never disappear because of an older unresolved branch.
            var intended=h.Generator.Primary??h.Generator;
            if (intended.En15316Part4BoilerAuthoring is not null)
                Require(plant is not null,"030","Zone Manager EN4 authoring missing frozen generation topology");
            if (h.Generator.Secondary?.En15316Part4BoilerAuthoring is not null)
                Require(plant is not null,"030","secondary EN4 authoring missing frozen generation topology");
            if (plant is null) continue;
            UniversalGenerationRuntime.Validate(plant);
            var sourceGenerators=h.Generator.Secondary is null
                ? new[]{intended} : new[]{intended,h.Generator.Secondary};
            // This audit verifies identity and unchanged values; it NEVER recomputes static
            // coefficients or resolves the plant in Calculate.
            if (sourceGenerators.Any(g=>g.En15316Part4BoilerAuthoring is not null) ||
                plant.Generators.Any(g=>g.En15316Part4Boiler is not null))
            {
                Require(sourceGenerators.Length==plant.Generators.Count,"034",
                    "frozen generation topology no longer matches Zone Manager authoring");
                for(int j=0;j<sourceGenerators.Length;j++)
                    CheckAuthoringSnapshot(sourceGenerators[j],plant.Generators[j]);
            }
            foreach(var g in plant.Generators)
            {
                ValidateFrozen(g);
                if (g.Kind is not (H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler
                    or H5056GeneratorKind.CombinationBoiler) && g.En15316Part4Boiler is null) continue;
                var frozen=g.En15316Part4Boiler;
                items.Add(new(i,g.Id,$"HEATING:{i}/HEAT_GENERATOR:{g.Id}",
                    frozen?.Route.ToString()??"UNSELECTED",frozen?.EvidenceReference??"",
                    frozen is null?"NO_EN4_FROZEN_CONTRACT":"FROZEN_SOURCE_ONLY_NO_EN4_NUMERICAL_POSTING"));
            }
        }
        // Distinct standalone DHW generators are not yet represented by the universal
        // heating plant. Never silently misreport such equipment as frozen.
        for(int i=0;i<systems.Dhw.Count;i++)
            Require(systems.Dhw[i].Data?.Generator.En15316Part4BoilerAuthoring is null,"031",
                "standalone DHW boiler must have its own frozen generator topology before EN4 activation");
        // A generation-only auxiliary may belong to only one frozen boiler in one
        // building. Shared distribution pumps may appear in several service graphs,
        // but can never simultaneously be claimed as generator-only auxiliaries.
        var frozenContracts=systems.Heating.SelectMany(h=>h.Data?.ResolvedGenerationPlant?.Generators ??
            Array.Empty<EawUniversalGenerator>()).Select(g=>g.En15316Part4Boiler)
            .Where(c=>c is not null).ToArray();
        var generationIds=frozenContracts.SelectMany(c=>c!.GenerationOnlyAuxiliaryDeviceIds).ToArray();
        var distributionIds=frozenContracts.SelectMany(c=>c!.DistributionPumpDeviceIds)
            .ToHashSet(StringComparer.Ordinal);
        Require(generationIds.Distinct(StringComparer.Ordinal).Count()==generationIds.Length &&
            !generationIds.Any(distributionIds.Contains),"035",
            "generator-only auxiliary is claimed by multiple boilers or by distribution");
        var selected=items.Count(x=>x.Status.StartsWith("FROZEN_",StringComparison.Ordinal));
        return new(selected==0?"NO_EN4_BOILER_ACTIVATION":
                selected==items.Count?"ALL_SELECTED_BOILERS_FROZEN_CONTRACT_ONLY":"PARTIAL_EN4_BOILER_CONTRACT",
            items.AsReadOnly(),selected,items.Count-selected,Boundary);
    }
}
