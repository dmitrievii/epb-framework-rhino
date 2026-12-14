using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 6B.1: static, fail-closed EN 15316-4-2 provenance and method selection.
/// No numerical COP, part load, hourly dispatch, source extraction or H505x energy posting.</summary>
public static class En15316Part42HeatPumpContractRuntime
{
    public const string Boundary = EawEn15316Part42FrozenHeatPump.Boundary;
    public static readonly IReadOnlyList<string> Unresolved2017Equations =
        Array.AsReadOnly(new[]{"(17)","(19)","(28)","(55)","(58)","(D.5)"});

    public sealed record GeneratorEvidence(int HeatingSystemIndex,string GeneratorId,string SourceGraphNode,
        string Method,string EvidenceReference,string Status);
    public sealed record Result(string Status,IReadOnlyList<GeneratorEvidence> Generators,
        int FrozenHeatPumpContracts,int UnconfiguredHeatPumps,string Boundary,
        IReadOnlyList<string> UnresolvedEquations);

    private static void Require(bool condition,string code,string description)
    {
        if(!condition) throw new InvalidOperationException($"EN4-6B1-{code}: {description}");
    }
    private static bool IsHeatPump(H5056GeneratorKind kind) =>
        kind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump;

    private static string TypeForFamily(H5056HeatPumpSourceSinkFamily family) => family switch
    {
        H5056HeatPumpSourceSinkFamily.OutdoorAirToWater => "HP_TYPE_AIR_WATER",
        H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater => "HP_TYPE_WATER_WATER",
        H5056HeatPumpSourceSinkFamily.GroundBrineToWater => "HP_TYPE_BRINE_WATER",
        // Other native H5056 families do not have an unambiguous Annex A.1 mapping.
        _ => throw new InvalidOperationException("EN4-6B1-006: no exact Annex A.1 HP type for this H5056 family")
    };

    private static void ValidateAuxiliaries(EawEn15316Part42HeatPumpAuthoring a)
    {
        Require(a.CompressorAndGeneratorAuxiliaryDeviceIds is not null && a.DistributionPumpDeviceIds is not null,
            "014","explicit auxiliary ownership lists required (may be empty)");
        var gen=a.CompressorAndGeneratorAuxiliaryDeviceIds!;
        var dist=a.DistributionPumpDeviceIds!;
        Require(gen.All(x=>!string.IsNullOrWhiteSpace(x)) && dist.All(x=>!string.IsNullOrWhiteSpace(x)) &&
            gen.Distinct(StringComparer.Ordinal).Count()==gen.Count &&
            dist.Distinct(StringComparer.Ordinal).Count()==dist.Count &&
            !gen.Intersect(dist,StringComparer.Ordinal).Any(),
            "015","generator-only devices must not be counted again as distribution pumps");
    }

    public static EawEn15316Part42FrozenHeatPump Freeze(string generatorId,EawHeatGeneratorData source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var a=source.En15316Part42HeatPumpAuthoring ??
            throw new InvalidOperationException("EN4-6B1-001: missing authoring source");
        Require(!string.IsNullOrWhiteSpace(generatorId),"002","existing GeneratorId required");
        Require(IsHeatPump(source.GeneratorKind),"003","EN 15316-4-2 contract belongs to physical heat pump only");
        Require(source.EnergyCarrier==H5056EnergyCarrier.Electricity,"004",
            "this executable boundary supports electric HP only; gas/absorption HP requires separate device accounting");
        var rated=source.RatedPowerKilowatts.GetValueOrDefault();
        Require(source.RatedPowerKilowatts.HasValue && double.IsFinite(rated) && rated>0,
            "005","positive, finite rated thermal power required");
        Require(source.HeatSource is not null,"006","explicit source family required; never infer from COP");
        // The existing H5056 frozen family is the only authority; share that resolver.
        var probe=source with { Primary=null, Secondary=null, En15316Part42HeatPumpAuthoring=null };
        var plant=UniversalGenerationRuntime.Resolve(probe);
        var family=plant.Generators[0].HeatPumpFamily;
        Require(family.HasValue,"006","H5056 source/sink family unresolved");
        var expectedType=TypeForFamily(family!.Value);
        Require(a.HeatPumpTypeCode==expectedType,"007","Annex A.1 type differs from H5056 physical source/sink family");
        Require(a.HeatPumpUseCode is "HP_USE_H" or "HP_USE_W" or "HP_USE_STO" or "HP_USE_ALL",
            "008","invalid Annex A.2 use code");
        Require((source.CombinedDhw && a.HeatPumpUseCode=="HP_USE_ALL") ||
            (!source.CombinedDhw && a.HeatPumpUseCode=="HP_USE_H"),
            "008","service classification must match frozen heating and combined DHW capability");
        Require(a.HeatPumpFuelCode=="HP_FUEL_EL","009","electric HP must have Annex A.3 electricity code");
        Require(Enum.IsDefined(a.Method) && Enum.IsDefined(a.PerformanceSource),"010","unknown method or performance source");
        Require(!string.IsNullOrWhiteSpace(a.SourceTemperatureContractId) &&
            !string.IsNullOrWhiteSpace(a.SinkTemperatureContractId),"011",
            "independent physical source and sink temperature contracts required");
        if(a.Method==EawEn15316Part42Method.MethodB)
            Require(!string.IsNullOrWhiteSpace(a.MonthlyBinClimateContractId),"012",
                "Method B requires explicitly selected bin climate; no bins generated in Calculate");
        else Require(string.IsNullOrWhiteSpace(a.MonthlyBinClimateContractId),"012",
                "Method A must not silently inherit a Method B bin convention");
        Require(!string.IsNullOrWhiteSpace(a.Source) &&
            a.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),"013",
            "static contract must be exclusively authored in Zone Manager");
        ValidateAuxiliaries(a);
        string expectedPrefix=a.PerformanceSource switch
        {
            EawEn15316Part42PerformanceSource.ManufacturerEN14511 => "PRODUCT:EN14511/",
            EawEn15316Part42PerformanceSource.ManufacturerEN14825 => "PRODUCT:EN14825/",
            EawEn15316Part42PerformanceSource.ExplicitNationalAnnex => "STANDARD:EN15316-4-2:2017/ANNEX_C/",
            EawEn15316Part42PerformanceSource.MeasuredPerformance => "MEASUREMENT:",
            _ => throw new InvalidOperationException("EN4-6B1-010: unknown source route")
        };
        Require(a.PerformanceEvidenceReference is { } reference &&
            reference.StartsWith(expectedPrefix,StringComparison.Ordinal) &&
            reference.Length>expectedPrefix.Length,"016",
            "traceable product, measurement or explicitly selected Annex C source required");
        Require(a.AnnexCDefaultsExplicitlySelected ==
            (a.PerformanceSource==EawEn15316Part42PerformanceSource.ExplicitNationalAnnex),"017",
            "informative Annex C must never be silently mixed with product values");
        // Stage 6B.2: matrices are optional, but if supplied are validated before freeze.
        // Never derive unverified performance data from H5056 thermodynamic quality defaults.
        if(a.PerformanceMap is { } performance)
        {
            global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.ValidateMap(performance);
            Require(performance.EvidenceReference==a.PerformanceEvidenceReference,"040",
                "numerical product/source must match the selected normative evidence route");
        }
        var frozen=new EawEn15316Part42FrozenHeatPump(generatorId,source.GeneratorKind,
            source.EnergyCarrier,rated,family.Value,source.HeatSource!,source.HeatSink??"",a.Method,a.PerformanceSource,
            a.HeatPumpTypeCode,a.HeatPumpUseCode,a.HeatPumpFuelCode,
            a.SourceTemperatureContractId,a.SinkTemperatureContractId,a.MonthlyBinClimateContractId,
            a.PerformanceEvidenceReference,a.AnnexCDefaultsExplicitlySelected,
            Array.AsReadOnly(a.CompressorAndGeneratorAuxiliaryDeviceIds.ToArray()),
            Array.AsReadOnly(a.DistributionPumpDeviceIds.ToArray()),a.Source)
        {
            PerformanceMap=a.PerformanceMap is null?null:a.PerformanceMap with
            {
                Points=Array.AsReadOnly(a.PerformanceMap.Points.ToArray())
            }
        };
        return frozen;
    }

    public static void ValidateFrozen(EawUniversalGenerator generator)
    {
        if(generator.En15316Part42HeatPump is not { } f) return;
        Require(generator.Id==f.GeneratorId && generator.Kind==f.GeneratorKind &&
            generator.Carrier==f.Carrier && generator.HeatPumpFamily==f.Family &&
            generator.ThermalSourceId==f.PhysicalSourceId &&
            (generator.HeatSinkId??"")==f.PhysicalSinkId,
            "020","frozen HP identity, carrier or source family differs from the real generator");
        Require(generator.RatedThermalPowerKilowatts is { } power &&
            double.IsFinite(power) && Math.Abs(power-f.RatedThermalPowerKilowatts)<1e-9,
            "021","frozen and existing generator rated powers differ");
        Require(generator.En15316Part4Boiler is null,"022","boiler and HP methods may not claim the same generator");
        Require(f.HeatPumpTypeCode==TypeForFamily(f.Family) && f.HeatPumpFuelCode=="HP_FUEL_EL" &&
            (f.HeatPumpUseCode is "HP_USE_H" or "HP_USE_ALL"),"025","frozen Annex A codes inconsistent");
        Require(f.AuthoringSource.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),"023",
            "frozen provenance is not Zone Manager");
        Require(f.Method==EawEn15316Part42Method.MethodB ==
            !string.IsNullOrWhiteSpace(f.MonthlyBinClimateContractId),"024","method/climate snapshot changed");
        if(f.PerformanceMap is { } performance)
        {
            global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.En15316HeatPumpPerformanceCalculator.ValidateMap(performance);
            Require(performance.EvidenceReference==f.PerformanceEvidenceReference,"041",
                "frozen numerical evidence route changed");
        }
    }

    private static void VerifySnapshot(EawHeatGeneratorData author,EawUniversalGenerator frozen)
    {
        var authored=author.En15316Part42HeatPumpAuthoring;
        if(authored is null)
        {
            Require(frozen.En15316Part42HeatPump is null,"030","orphaned frozen HP contract");
            return;
        }
        Require(frozen.En15316Part42HeatPump is not null,"031","authored HP contract lost in static freeze");
        var expect=Freeze(frozen.Id,author);
        var actual=frozen.En15316Part42HeatPump!;
        Require(expect with { CompressorAndGeneratorAuxiliaryDeviceIds=Array.Empty<string>(),
                DistributionPumpDeviceIds=Array.Empty<string>() } ==
            actual with { CompressorAndGeneratorAuxiliaryDeviceIds=Array.Empty<string>(),
                DistributionPumpDeviceIds=Array.Empty<string>() } &&
            expect.CompressorAndGeneratorAuxiliaryDeviceIds.SequenceEqual(actual.CompressorAndGeneratorAuxiliaryDeviceIds) &&
            expect.DistributionPumpDeviceIds.SequenceEqual(actual.DistributionPumpDeviceIds) &&
            ((expect.PerformanceMap is null && actual.PerformanceMap is null) ||
             (expect.PerformanceMap is { } ep && actual.PerformanceMap is { } ap &&
              ep with {Points=Array.Empty<EawEn15316Part42MapPoint>()} ==
              ap with {Points=Array.Empty<EawEn15316Part42MapPoint>()} &&
              ep.Points.SequenceEqual(ap.Points))),
            "032","Zone Manager HP authoring changed since freeze");
        Require(author.RatedPowerKilowatts==frozen.RatedThermalPowerKilowatts &&
            author.EnergyCarrier==frozen.Carrier && author.GeneratorKind==frozen.Kind,
            "033","canonical heat pump inputs changed after freeze");
    }

    public static Result Audit(EawBuildingSystems? systems)
    {
        if(systems is null)return new("NO_FROZEN_SYSTEMS",Array.Empty<GeneratorEvidence>(),0,0,
            Boundary,Unresolved2017Equations);
        var rows=new List<GeneratorEvidence>();
        var generationAux=new HashSet<string>(StringComparer.Ordinal);
        var distributionAux=new HashSet<string>(StringComparer.Ordinal);
        // Preserve uniqueness across both EN 15316-4-1 and -4-2 in a bivalent plant.
        var allGeneratorDevices=new HashSet<string>(StringComparer.Ordinal);
        for(var i=0;i<systems.Heating.Count;i++)
        {
            var data=systems.Heating[i].Data;
            if(data is null)continue;
            var primary=data.Generator.Primary??data.Generator;
            var sources=data.Generator.Secondary is null ? new[]{primary} : new[]{primary,data.Generator.Secondary};
            var plant=data.ResolvedGenerationPlant;
            if(sources.Any(x=>x.En15316Part42HeatPumpAuthoring is not null))
                Require(plant is not null,"034","authored HP contract requires frozen generation topology");
            if(plant is null)continue;
            UniversalGenerationRuntime.Validate(plant);
            Require(sources.Length==plant.Generators.Count ||
                !sources.Any(x=>x.En15316Part42HeatPumpAuthoring is not null),
                "035","authored and frozen generator counts differ");
            if(sources.Length==plant.Generators.Count)
                for(int j=0;j<sources.Length;j++)VerifySnapshot(sources[j],plant.Generators[j]);
            foreach(var g in plant.Generators)
            {
                ValidateFrozen(g);
                if(g.En15316Part4Boiler is { } boiler)
                {
                    foreach(var id in boiler.GenerationOnlyAuxiliaryDeviceIds)
                        Require(allGeneratorDevices.Add(id),"036","same auxiliary claimed by multiple generators");
                    foreach(var id in boiler.DistributionPumpDeviceIds)distributionAux.Add(id);
                }
                if(g.En15316Part42HeatPump is { } hp)
                {
                    foreach(var id in hp.CompressorAndGeneratorAuxiliaryDeviceIds)
                    {
                        Require(allGeneratorDevices.Add(id),"036","same compressor/auxiliary claimed by two generators");
                        generationAux.Add(id);
                    }
                    foreach(var id in hp.DistributionPumpDeviceIds)distributionAux.Add(id);
                }
                if(!IsHeatPump(g.Kind))continue;
                var f=g.En15316Part42HeatPump;
                rows.Add(new(i,g.Id,$"HEATING:{i}/HEAT_GENERATOR:{g.Id}",
                    f?.Method.ToString()??"UNSELECTED",f?.PerformanceEvidenceReference??"",
                    f is null?"NO_EN4_2_FROZEN_CONTRACT":"FROZEN_METHOD_AND_SOURCE_ONLY_NO_NUMERICAL_POSTING"));
            }
        }
        Require(!allGeneratorDevices.Overlaps(distributionAux),"037",
            "one physical auxiliary cannot be generation-owned and distribution-owned");
        for(int i=0;i<systems.Dhw.Count;i++)
            Require(systems.Dhw[i].Data?.Generator.En15316Part42HeatPumpAuthoring is null,"038",
                "standalone DHW heat pump requires a distinct frozen canonical plant");
        var count=rows.Count(x=>x.Status.StartsWith("FROZEN_",StringComparison.Ordinal));
        return new(rows.Count==0?"NO_HEAT_PUMPS":
                count==0?"NO_EN4_2_HEAT_PUMP_ACTIVATION":
                count==rows.Count?"ALL_SELECTED_HEAT_PUMPS_FROZEN_CONTRACT_ONLY":"PARTIAL_HEAT_PUMP_CONTRACT",
            rows.AsReadOnly(),count,rows.Count-count,Boundary,Unresolved2017Equations);
    }
}
