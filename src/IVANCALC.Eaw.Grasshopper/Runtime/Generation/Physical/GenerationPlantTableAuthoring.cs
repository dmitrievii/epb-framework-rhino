using System.Globalization;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

/// <summary>
/// R7D parameter-row authoring: the same canonical, strictly validated R7CPlant
/// contract is preserved. No UI draft, fabricated performance point or second
/// equipment energy owner may escape to the hourly calculation.
/// </summary>
public static class GenerationPlantTableAuthoring
{
    public static PhysicalGenerationPlant? Read(string? json) => string.IsNullOrWhiteSpace(json)
        ? null : GenerationPlantValidator.ReadAndValidate(json);

    public static string Save(PhysicalGenerationPlant plant) => GenerationPlantValidator.ToJson(plant);

    public static PhysicalGenerationPlant Add(PhysicalGenerationPlant? original,PhysicalGenerator unit,string plantEvidence)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if(string.IsNullOrWhiteSpace(plantEvidence))throw new ArgumentException("Plant evidence must be specified.");
        var units=original?.Generators.ToList() ?? new List<PhysicalGenerator>();
        if(units.Any(g=>string.Equals(g.Id,unit.Id,StringComparison.Ordinal)))
            throw new ArgumentException($"Duplicate generator ID: {unit.Id}");
        units.Add(unit);
        var plant=original is null
            ?new PhysicalGenerationPlant(units,GeneratorArrangement.Independent,GeneratorDispatchStrategy.CapacityBased,plantEvidence)
            :original with {Generators=units};
        GenerationPlantValidator.Validate(plant);
        return plant;
    }

    public static PhysicalGenerationPlant? Remove(PhysicalGenerationPlant plant,string id)
    {
        var items=plant.Generators.Where(g=>g.Id!=id).ToArray();
        if(items.Length==plant.Generators.Count)throw new ArgumentException($"Generator '{id}' does not exist.");
        if(items.Length==0)return null;
        var updated=plant with {Generators=items};
        GenerationPlantValidator.Validate(updated); // fail closed on dangling booster/primary
        return updated;
    }

    public static PhysicalGenerationPlant ChangeUnit(PhysicalGenerationPlant plant,string id,Func<PhysicalGenerator,PhysicalGenerator> change)
    {
        if(!plant.Generators.Any(g=>g.Id==id))throw new ArgumentException($"Generator '{id}' does not exist.");
        var units=plant.Generators.Select(g=>g.Id==id?change(g):g).ToArray();
        var updated=plant with {Generators=units};
        GenerationPlantValidator.Validate(updated);
        return updated;
    }

    public static PhysicalGenerationPlant ChangePlant(PhysicalGenerationPlant plant,Func<PhysicalGenerationPlant,PhysicalGenerationPlant> change)
    {
        var updated=change(plant);
        GenerationPlantValidator.Validate(updated);
        return updated;
    }

    public static GeneratorPerformance Constant(double capacityKw,double efficiency,
        GeneratorEnergyBoundary boundary,string evidence)
    {
        var performance=new GeneratorPerformance(GeneratorPerformanceMethod.Constant,capacityKw,efficiency,
            null,boundary,evidence);
        // Reused plant validation rejects impossible values and empty provenance.
        if(!double.IsFinite(capacityKw)||capacityKw<=0||!double.IsFinite(efficiency)||efficiency<=0||
            string.IsNullOrWhiteSpace(evidence))throw new ArgumentException("Positive capacity, efficiency and source evidence are required.");
        return performance;
    }

    public static GeneratorPerformance WithMap(GeneratorPerformance previous,string csv,string evidence)
    {
        if(string.IsNullOrWhiteSpace(evidence))throw new ArgumentException("Manufacturer-map evidence is required.");
        var map=GeneratorManufacturerPointCsv.Parse(csv);
        return previous with {Method=GeneratorPerformanceMethod.ManufacturerMap,
            ConstantCapacityKw=null,ConstantCopOrEer=null,MapPoints=map,Evidence=evidence};
    }

    public static GeneratorPerformance WithConstant(GeneratorPerformance previous,double capacityKw,double cop)
    {
        if(!double.IsFinite(capacityKw)||capacityKw<=0||!double.IsFinite(cop)||cop<=0)
            throw new ArgumentException("Positive capacity and COP/EER are required.");
        return previous with {Method=GeneratorPerformanceMethod.Constant,
            ConstantCapacityKw=capacityKw,ConstantCopOrEer=cop,MapPoints=null};
    }

    public static GeneratorEnergyBoundary DefaultBoundary(GeneratorTechnology technology)=>technology switch
    {
        GeneratorTechnology.Boiler=>GeneratorEnergyBoundary.FuelLowerHeatingValue,
        GeneratorTechnology.DistrictHeat or GeneratorTechnology.DistrictCool=>GeneratorEnergyBoundary.ThermalNetworkImport,
        _=>GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries
    };

    public static GeneratorService PermittedServices(GeneratorTechnology technology)=>technology switch
    {
        GeneratorTechnology.Boiler or GeneratorTechnology.DistrictHeat=>GeneratorService.Heating|GeneratorService.Dhw,
        GeneratorTechnology.Chiller or GeneratorTechnology.DistrictCool=>GeneratorService.Cooling,
        _=>GeneratorService.Heating|GeneratorService.Cooling|GeneratorService.Dhw
    };

    public static string TechnologyLabel(GeneratorTechnology technology)=>technology switch
    {
        GeneratorTechnology.HeatPump=>"Heat pump",GeneratorTechnology.Chiller=>"Chiller",
        GeneratorTechnology.Boiler=>"Boiler",GeneratorTechnology.DirectElectric=>"Direct electric",
        GeneratorTechnology.DistrictHeat=>"District heating",GeneratorTechnology.DistrictCool=>"District cooling",
        _=>technology.ToString()
    };
    public static string ArrangementLabel(GeneratorArrangement value)=>value switch
    {
        GeneratorArrangement.Independent=>"Independent",GeneratorArrangement.ParallelStaged=>"Parallel staged",
        GeneratorArrangement.BivalentAlternative=>"Bivalent alternative",
        GeneratorArrangement.BivalentParallel=>"Bivalent parallel",
        GeneratorArrangement.SerialBooster=>"Serial booster",_=>value.ToString()
    };
    public static string StrategyLabel(GeneratorDispatchStrategy value)=>value switch
    {
        GeneratorDispatchStrategy.CapacityBased=>"Capacity based",
        GeneratorDispatchStrategy.MinimiseCarrierInput=>"Minimise carrier input",_=>value.ToString()
    };
    public static string MethodLabel(GeneratorPerformanceMethod value)=>value==GeneratorPerformanceMethod.Constant
        ?"Constant": "Manufacturer points";

    public static string ServiceLabel(GeneratorService services)=>string.Join(" + ",
        new[]{GeneratorService.Heating,GeneratorService.Cooling,GeneratorService.Dhw}
        .Where(x=>services.HasFlag(x)).Select(x=>x==GeneratorService.Dhw?"DHW":x.ToString()));
}


/// <summary>
/// R7F convenience templates are DRAFT AUTHORING, NOT product ratings. They
/// cannot pass the research hourly admission gate until replaced with sourced
/// performance evidence. Source-exact production Calculate does not consume R7C.
/// </summary>
public static class GeneratorTemplates
{
    public const string ProvenancePrefix="R7F-TEMPLATE:";
    public static string NextId(GeneratorTechnology technology,IEnumerable<string> used)
    {
        var prefix=technology switch
        {
            GeneratorTechnology.HeatPump=>"HP",GeneratorTechnology.Chiller=>"CH",
            GeneratorTechnology.Boiler=>"BOILER",GeneratorTechnology.DirectElectric=>"EL",
            GeneratorTechnology.DistrictHeat=>"DH",GeneratorTechnology.DistrictCool=>"DC",
            _=>throw new ArgumentOutOfRangeException(nameof(technology))
        };
        var ids=used.ToHashSet(StringComparer.Ordinal);
        for(var i=1;i<10000;i++)
        {
            var id=$"{prefix}{i:00}";
            if(!ids.Contains(id))return id;
        }
        throw new InvalidOperationException("No free generator identifier");
    }
    public static PhysicalGenerationPlant AddTemplate(PhysicalGenerationPlant? current,GeneratorTechnology technology,
        GeneratorService services,IEnumerable<string>? knownIds=null)
    {
        if(services==GeneratorService.None || (services&~GenerationPlantTableAuthoring.PermittedServices(technology))!=0)
            throw new ArgumentException("Generator technology and connected services are incompatible");
        var ids=(knownIds??[]).Concat(current?.Generators.Select(g=>g.Id)??[]);
        var id=NextId(technology,ids);
        var evidence=ProvenancePrefix+technology+"; provisional engineering example; replace capacity, efficiency and source evidence before hourly calculation";
        var efficiency=technology switch
        {
            GeneratorTechnology.HeatPump=>3.0,GeneratorTechnology.Chiller=>3.0,
            GeneratorTechnology.Boiler=>0.92,_=>1.0
        };
        var boundary=GenerationPlantTableAuthoring.DefaultBoundary(technology);
        var heat=(services&(GeneratorService.Heating|GeneratorService.Dhw))!=0
            ?GenerationPlantTableAuthoring.Constant(10.0,efficiency,boundary,evidence):null;
        var cool=services.HasFlag(GeneratorService.Cooling)
            ?GenerationPlantTableAuthoring.Constant(10.0,efficiency,boundary,evidence):null;
        return GenerationPlantTableAuthoring.Add(current,
            new PhysicalGenerator(id,technology,services,heat,cool),current?.Evidence??evidence);
    }
    public static void RequireQualified(PhysicalGenerationPlant plant)
    {
        foreach(var g in plant.Generators)
            if(g.HeatingPerformance?.Evidence.StartsWith(ProvenancePrefix,StringComparison.Ordinal)==true ||
               g.CoolingPerformance?.Evidence.StartsWith(ProvenancePrefix,StringComparison.Ordinal)==true)
                throw new InvalidOperationException($"Generator {g.Id} still has provisional template performance; enter source-backed capacity and efficiency before research hourly dispatch");
    }
}
