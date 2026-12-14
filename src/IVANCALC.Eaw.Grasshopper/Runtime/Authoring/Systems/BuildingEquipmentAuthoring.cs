using IVANCALC.Eaw.Core.Model;
using System.Text.Json;
using System.ComponentModel;
using System.Text.RegularExpressions;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Building editor adapter over the existing exclusive monthly owner. No second stored equipment graph.
/// Source rows are explicit starter descriptions, not dispatch selectors or validation targets.</summary>
public static class BuildingEquipmentAuthoring
{
    public enum Starter { GasInstantaneous, PelletWithCylinder, DistrictHeat }
    public static string Label(Starter s)=>s switch {
        Starter.GasInstantaneous=>"Gas combination appliance — instantaneous DHW, 70/55 °C",
        Starter.PelletWithCylinder=>"Pellet boiler — indirect DHW cylinder, 70/55 °C",
        Starter.DistrictHeat=>"District heat — secondary transfer, 70/55 °C",
        _=>throw new ArgumentOutOfRangeException(nameof(s))};
    public static IReadOnlyList<Starter> Starters(EawZoneAssignmentPlan? plan)=>plan is {IsPlaceholder:false,Rows.Count:1}&&plan.Rows[0].UseProfileId=="WG_1_2"
        ?Enum.GetValues<Starter>():Array.Empty<Starter>();
    private static H5056HeatingDhwPreset SourceRow(Starter s)=>s switch {
        Starter.GasInstantaneous=>H5056HeatingDhwPreset.EfhGasCombination70_55,
        Starter.PelletWithCylinder=>H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
        Starter.DistrictHeat=>H5056HeatingDhwPreset.EfhDistrictHeating70_55,
        _=>throw new ArgumentOutOfRangeException(nameof(s))};
    public static string CreateSingle(EawZoneAssignmentPlan plan,Starter starter,double? designTemperature,string sourceId)
    {
        if(!Starters(plan).Contains(starter))throw new InvalidOperationException("This starter requires one resolved WG_1_2 zone. Other topologies retain their existing authoring route.");
        if(string.IsNullOrWhiteSpace(sourceId))throw new ArgumentException("Equipment identity/source required.");
        if(starter==Starter.GasInstantaneous&&designTemperature is not double)throw new ArgumentException("Declare the local design outdoor temperature; do not copy it from a validation example.");
        if(starter!=Starter.GasInstantaneous&&designTemperature.HasValue)throw new ArgumentException("This starter does not accept a separately declared local design temperature.");
        var equipment=H5056PhysicalOperatorResolution.DescribeLegacyOperator(SourceRow(starter));
        var selected=new H5056InstalledPhysicalSelection(new ZoneId(plan.Rows[0].ZoneId),sourceId,equipment,
            new H5056InstalledCatalogInputs(sourceId,H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,designTemperature));
        var text=InstalledEquipmentAuthoring.Serialize(selected);
        H5056PhysicalOperatorResolution.ValidateBoundRows(selected.Materialize());
        return text;
    }

    // New shared graph: all physical quantities and thermal recipients are explicit declarations.
    // Identity and service paths alone are generated. Never infer loss allocation from the expected result.
    public static string CreateShared(EawZoneAssignmentPlan plan,H5056HeatingGenerationInput generator,H5056AuxiliaryEnergyInput auxiliary,
        H5056HeatingDistributionInput heating,H5056DhwLossInput dhw,double main,double riser,double heatingServiceKw,
        IReadOnlyList<H5056SharedMonthlyPlan.ZoneEmission> emissions,B.ComponentBoundary heatBoundary,B.ComponentBoundary waterBoundary,B.ComponentBoundary storageBoundary,string source)
    {
        if(plan.IsPlaceholder||plan.Rows.Count<2||plan.Rows.Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1||plan.Rows.Select(r=>r.UseProfileId).Distinct().Count()!=1||plan.Rows.Any(r=>r.UseProfileId!="WG_1_2"))
            throw new InvalidOperationException("Shared creation currently requires one residential building with several WG_1_2 zones.");
        if(string.IsNullOrWhiteSpace(source))throw new ArgumentException("Declare equipment provenance.");
        var building=plan.Rows[0].BuildingId;var ids=plan.Rows.Select(r=>r.ZoneId).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(ids.Distinct().Count()!=ids.Length||emissions.Count!=ids.Length||!emissions.Select(e=>e.Id.Value).ToHashSet().SetEquals(ids))throw new ArgumentException("Every served zone requires one heating emitter.");
        var prefix="ZM-"+Guid.NewGuid().ToString("N");var plant=prefix+"-PLANT";var gen=prefix+"-GEN";var hc=prefix+"-H";var dc=prefix+"-DHW";var tank=prefix+"-TANK";
        var both=EawTechnicalService.SpaceHeating|EawTechnicalService.DomesticHotWater;
        EawBuildingEquipmentView Asset(string id,string kind,EawTechnicalService services)=>new(id,kind,services,new[]{plant},ids,source){BuildingId=building};
        var equipment=new[]{Asset(plant,"Plant",both),Asset(gen,"Generator",both),Asset(hc,"DistributionCircuit",EawTechnicalService.SpaceHeating),Asset(dc,"DistributionCircuit",EawTechnicalService.DomesticHotWater),Asset(tank,"Storage",EawTechnicalService.DomesticHotWater)};
        var paths=ids.SelectMany(z=>new[]{
            new EawZoneEmitterView(z,EawTechnicalService.SpaceHeating,prefix+"-EM-H-"+z,new[]{hc},new[]{gen},Array.Empty<string>(),new[]{plant},EawResolvedPathState.Complete),
            new EawZoneEmitterView(z,EawTechnicalService.DomesticHotWater,prefix+"-EM-D-"+z,new[]{dc},new[]{gen},new[]{tank},new[]{plant},EawResolvedPathState.Complete)}).ToArray();
        var circuits=new[]{new EawCircuitView(hc,EawTechnicalService.SpaceHeating,heating.DesignFlowTemperatureCelsius,heating.DesignReturnTemperatureCelsius,ids,new[]{gen},Array.Empty<string>(),new[]{plant}),new EawCircuitView(dc,EawTechnicalService.DomesticHotWater,null,null,ids,new[]{gen},new[]{tank},new[]{plant})};
        var owner=new EawBuildingOwnershipView("REF14B",paths,equipment,circuits,Array.Empty<EawOwnershipFinding>());
        var carrier=generator.Fuel switch {H5056BoilerFuel.Gas=>H5056EnergyCarrier.NaturalGas,H5056BoilerFuel.Solid=>H5056EnergyCarrier.Biomass,_=>throw new ArgumentException("Shared operator supports gas and biomass only.")};
        var shared=new H5056SharedMonthlyPlan(owner,building,new B.CommonPhysical(heating,main,riser,dhw,heatBoundary,waterBoundary,storageBoundary),generator,auxiliary,emissions,Array.Empty<double>(),0,source){HeatingPumpRating=new(gen,heatingServiceKw,source),FuelCarrier=carrier,CalculateBothActualClimates=true,IncludeReferenceVentilation=true,UseZoneBasedReferenceTopology=true};
        ValidateShared(shared);
        return MonthlyEquipmentAuthoring.SerializeShared(shared);
    }
    public static void ValidateShared(H5056SharedMonthlyPlan p)
    {
        static bool N(double x)=>double.IsFinite(x)&&x>=0;
        static bool Positive(double x)=>double.IsFinite(x)&&x>0;
        static bool Location(H5056PipeLocation x)=>x is H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned;
        var ids=p.Emissions.Select(e=>e.Id).ToHashSet();if(ids.Count!=p.Emissions.Count)throw new ArgumentException("Duplicate local emitter.");var top=B.ResolveTopology(p.Owner,p.BuildingId,ids.ToArray());
        var h=p.Physical.HeatingNetwork;var d=p.Physical.DhwNetwork;var g=p.Generator;var a=p.Auxiliary;
        if(g.Route!=H5056HeatingGenerationRoute.CombinedBoiler||g.SystemUnitCount!=1||!g.Modulating||!g.Eq114PrintedStorageTemperatureIsDefined||!Positive(g.NominalPowerPerSystemKilowatts)||g.Fuel is not (H5056BoilerFuel.Gas or H5056BoilerFuel.Solid))throw new ArgumentException("One modulating combined gas or biomass boiler with indirect DHW storage is required.");
        if(h.SystemUnitCount!=1||h.SharedTwoPipeDistribution||h.CircuitControlMode!=H5056HeatingCircuitControlMode.Constant||!Positive(h.DesignReturnTemperatureCelsius)||!Positive(h.DesignFlowTemperatureCelsius)||h.DesignFlowTemperatureCelsius<=h.DesignReturnTemperatureCelsius||h.DesignFlowTemperatureCelsius>120||!Location(h.DistributionLocation)||!Location(h.RiserLocation)||!N(p.Physical.MainLengthMetres)||!N(p.Physical.RiserLengthMetres)||p.Emissions.Any(e=>e.Emission.EmitterType!=h.EmitterType)||h.EmitterType is not(H5056EmitterType.RadiatorOrIndividualHeater or H5056EmitterType.SurfaceHeating))throw new ArgumentException("Shared heating requires a single constant-temperature hydronic circuit and consistent emitters.");
        if(d.SystemUnitCount!=1||d.LocalStorageUnitCount is not null||d.GrossFloorAreaPerSystemSquareMetres is not null||d.StorageType!=H5056DhwStorageType.IndirectPost1994||d.StorageHasElectricImmersionHeater||d.StorageHasSolarRegister||!d.DistributionAndRiserApplicable||!Location(d.DistributionLocation)||!Location(d.RiserLocation)||!Location(d.StorageLocation)||d.BranchLengthMetres!=0||d.StorageVolumeLitres is not double litres||!Positive(litres)||new[]{d.DistributionLengthMetres,d.RiserLengthMetres,d.CirculationDistributionLengthMetres,d.CirculationRiserLengthMetres}.Any(x=>!x.HasValue||!N(x.Value))||(!d.HasCirculation&&(d.CirculationDistributionLengthMetres>0||d.CirculationRiserLengthMetres>0)))throw new ArgumentException("Explicit DHW pipe lengths and one indirect cylinder are required; local branch or immersion/solar topology is unsupported here.");
        if(a.HasDhwCirculationPump!=d.HasCirculation||a.HasHeatingStorageChargingPump||a.HasFanCoilEmission||a.HasDhwHeatExchangerChargingPump)throw new ArgumentException("Shared pump topology is inconsistent.");
        if(p.HeatingPumpRating is {} rating && (!Positive(rating.Kilowatts)||rating.Kilowatts>g.NominalPowerPerSystemKilowatts||rating.GeneratorPhysicalId!=top.Generator.Id||!a.HasHydronicHeatingDistributionPump||p.HeatingPumpHours.Count!=0))throw new ArgumentException("Heating-service rating must be positive, no larger than the combined boiler rating and attached to its physical owner.");
        void Boundary(B.ComponentBoundary b,bool requiresRecipient){if(string.IsNullOrWhiteSpace(b.Source)||b.Shares.Count!=ids.Count||!b.Shares.Select(s=>s.ZoneId).ToHashSet().SetEquals(ids)||b.Shares.Any(s=>!N(s.Fraction))||Math.Abs(b.Shares.Sum(s=>s.Fraction)-1)>1e-8||b.HeatRecipient is ZoneId z&&!ids.Contains(z)||requiresRecipient&&!b.HeatRecipient.HasValue)throw new ArgumentException("Every common component needs conservative zone shares and an explicit conditioned heat recipient when applicable.");}
        Boundary(p.Physical.HeatingCircuit,h.DistributionLocation==H5056PipeLocation.Conditioned&&p.Physical.MainLengthMetres>0||h.RiserLocation==H5056PipeLocation.Conditioned&&p.Physical.RiserLengthMetres>0);
        Boundary(p.Physical.DhwCircuit,d.DistributionLocation==H5056PipeLocation.Conditioned||d.RiserLocation==H5056PipeLocation.Conditioned);
        Boundary(p.Physical.DhwStorage,d.StorageLocation==H5056PipeLocation.Conditioned);
    }

    public sealed record Field(string Section,string Path,string Name,string Unit,string Value,bool Editable,string Status);
    private static readonly IReadOnlyDictionary<string,(string Name,string Unit)> Names=new Dictionary<string,(string,string)>(StringComparer.Ordinal){
        ["nominalHeatPumpKilowatts"]=("Heat pump rated thermal power","kW"),["backupBoilerKilowatts"]=("Backup boiler rated thermal power","kW"),["fanPowerKilowatts"]=("Fan power","kW"),["heatingBufferLitres"]=("Heating buffer volume","l"),["dhwStorageLitres"]=("DHW cylinder volume","l"),["nominalHeatingPowerKilowatts"]=("Nominal thermal power","kW"),["localStorageUnitCount"]=("Number of local DHW cylinders",""),["nominalPowerPerSystemKilowatts"]=("Nominal generator power","kW"),["storageVolumeLitres"]=("DHW cylinder volume","l"),["mainLengthMetres"]=("Heating main length","m"),["riserLengthMetres"]=("Riser length","m"),["distributionLengthMetres"]=("Distribution length","m"),["circulationDistributionLengthMetres"]=("Circulation main length","m"),["circulationRiserLengthMetres"]=("Circulation riser length","m"),["branchLengthMetres"]=("Branch length","m"),["designFlowTemperatureCelsius"]=("Design supply temperature","°C"),["designReturnTemperatureCelsius"]=("Design return temperature","°C"),["siteDesignOutdoorTemperatureCelsius"]=("Design outdoor temperature","°C"),["kilowatts"]=("Heating-service rating","kW"),["distributionInsulation"]=("Main pipe insulation",""),["riserInsulation"]=("Riser insulation",""),["branchInsulation"]=("Branch insulation",""),["distributionFittingsInsulated"]=("Main fittings insulated",""),["riserFittingsInsulated"]=("Riser fittings insulated",""),["branchFittingsInsulated"]=("Branch fittings insulated",""),["componentAge"]=("Auxiliary equipment age",""),["storageLocation"]=("Cylinder location",""),["distributionLocation"]=("Main pipe location",""),["riserLocation"]=("Riser location",""),["generatorKind"]=("Generator technology",""),["carrier"]=("Energy carrier","")};
    private static string Section(string path)
    {
        if(path.StartsWith(PhysicalPropertyBinding.HpRoot,StringComparison.Ordinal))return path.EndsWith("Litres",StringComparison.Ordinal)?"Storage":"Generation";
        if(path.Contains("/owner/",StringComparison.Ordinal)||path.Contains("/referencePlantCandidates/",StringComparison.Ordinal)||path.Contains("/referencePipeAllocation/",StringComparison.Ordinal))return "Ownership & details";
        if(path.Contains("/emissions/",StringComparison.Ordinal)||path.Contains("/emission/",StringComparison.Ordinal))return "Zone & details";
        if(path.Contains("solar",StringComparison.OrdinalIgnoreCase)||path.Contains("photovoltaic",StringComparison.OrdinalIgnoreCase)||path.Contains("/pvPartition",StringComparison.OrdinalIgnoreCase)||path.Contains("electricalStorage",StringComparison.OrdinalIgnoreCase))return "Renewables";
        if(path.Contains("storage",StringComparison.OrdinalIgnoreCase))return "Storage";
        if(path.Contains("/distribution",StringComparison.OrdinalIgnoreCase)||path.Contains("/heatingNetwork",StringComparison.OrdinalIgnoreCase)||path.Contains("/dhwNetwork",StringComparison.OrdinalIgnoreCase)||path.Contains("/dhwTopology",StringComparison.OrdinalIgnoreCase)||path.Contains("/dhw/",StringComparison.OrdinalIgnoreCase)||path.Contains("lengthMetres",StringComparison.OrdinalIgnoreCase)||path.Contains("/heatingCircuit",StringComparison.OrdinalIgnoreCase)||path.Contains("/dhwCircuit",StringComparison.OrdinalIgnoreCase))return "Distribution";
        if(path.StartsWith("/overrides/nominalHeatingPower",StringComparison.Ordinal)||path.Contains("/generator",StringComparison.OrdinalIgnoreCase)||path.Contains("/generation",StringComparison.OrdinalIgnoreCase)||path.Contains("/auxiliar",StringComparison.OrdinalIgnoreCase)||path.Contains("/heatingPumpRating",StringComparison.OrdinalIgnoreCase)||path=="/equipment/carrier"||path=="/equipment/services"||path.EndsWith("/siteDesignOutdoorTemperatureCelsius",StringComparison.Ordinal))return "Generation";
        return "Ownership & details";
    }
    private const string FullLoad="/declaredBoilerFullLoadEfficiency";
    private const string PartLoad="/declaredBoilerPartLoadEfficiency";
    private const string MainLength="/declaredHeatingMainLength";
    private const string RiserLength="/declaredHeatingRiserLength";
    private const string BranchLength="/declaredHeatingBranchLength";
    internal static bool IsSharedPipeInsulationProperty(string path)=>new[]{"/sharedMonthly/physical/heatingNetwork/distributionInsulation","/sharedMonthly/physical/heatingNetwork/riserInsulation","/sharedMonthly/physical/dhwNetwork/distributionInsulation","/sharedMonthly/physical/dhwNetwork/riserInsulation"}.Any(x=>path==x||path.StartsWith("/groups/",StringComparison.Ordinal)&&path.EndsWith(x,StringComparison.Ordinal));
    internal static IReadOnlyList<H5056PipeInsulationRatio> SharedPipeInsulationChoices()=>new[]{H5056PipeInsulationRatio.ThreeThirds,H5056PipeInsulationRatio.TwoThirds,H5056PipeInsulationRatio.OneHalf,H5056PipeInsulationRatio.OneThird,H5056PipeInsulationRatio.None};
    internal static bool IsDeclaredProperty(string key)=>key is FullLoad or PartLoad or MainLength or RiserLength or BranchLength;
    private static bool BoilerEditable(H5056InstalledPhysicalSelection? p)=>p is {Overrides:null,DhwTopology:null} &&
        p.Equipment.Generation is {Route:H5056HeatingGenerationRoute.CombinedBoiler,Modulating:true,SystemUnitCount:1} &&
        p.Equipment.Distribution is not null && !p.Equipment.Services.HasFlag(H5056SystemFeature.HeatPump) && !p.Equipment.Services.HasFlag(H5056SystemFeature.SolarThermal);
    private static bool MainApplicable(H5056InstalledPhysicalSelection p)=>p.Equipment.Generation!.HasDhwStorage && p.Equipment.Distribution?.SharedTwoPipeDistribution!=true;
    private static string NumberOrBlank(double? x)=>x?.ToString("R",System.Globalization.CultureInfo.InvariantCulture)??"";
    public static IReadOnlyList<Field> Fields(string text)
    {
        if(IndependentPlantAuthoring.IsContract(text))return IndependentPlantAuthoring.Fields(text);
        bool shared=MonthlyEquipmentAuthoring.IsShared(text);bool t59=T59AuthoringRuntime.IsContract(text);
        var single=!shared&&!t59?InstalledEquipmentAuthoring.Parse(text):null;
        bool sharedEditable=false;
        if(shared)try{ValidateShared(MonthlyEquipmentAuthoring.ParseShared(text));sharedEditable=true;}catch(ArgumentException){}catch(InvalidOperationException){}
        var conventional=single is {Overrides:null,HeatingDistribution:null,DhwTopology:null}&&single.Equipment.Generation is {Route:H5056HeatingGenerationRoute.CombinedBoiler,Modulating:true,SystemUnitCount:1}&&!single.Equipment.Services.HasFlag(H5056SystemFeature.HeatPump)&&!single.Equipment.Services.HasFlag(H5056SystemFeature.SolarThermal);
        var singleGas=conventional&&single!.Equipment.Generation is {Fuel:H5056BoilerFuel.Gas,HasDhwStorage:false};
        var absorption=single?.Equipment.GeneratorKind==H5056GeneratorKind.GasHeatPump&&single.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{LocalStorageUnitCount:>0,DistributionAndRiserApplicable:false}}&&single.HeatingDistribution is {DistributionLengthMetres:0,RiserLengthMetres:0}&&single.Overrides is {NominalHeatingPowerKilowatts:>0};
        bool Editable(string path)=>shared?sharedEditable && (IsSharedPipeInsulationProperty(path)||path is "/sharedMonthly/generator/nominalPowerPerSystemKilowatts" or "/sharedMonthly/physical/mainLengthMetres" or "/sharedMonthly/physical/riserLengthMetres" or "/sharedMonthly/physical/dhwNetwork/storageVolumeLitres" or "/sharedMonthly/heatingPumpRating/kilowatts" or "/sharedMonthly/physical/dhwNetwork/distributionLengthMetres" or "/sharedMonthly/physical/dhwNetwork/riserLengthMetres" or "/sharedMonthly/physical/heatingNetwork/designFlowTemperatureCelsius" or "/sharedMonthly/physical/heatingNetwork/designReturnTemperatureCelsius"):
            PhysicalPropertyBinding.Editable(single,path) || absorption && path=="/dhwTopology/lossInput/localStorageUnitCount" || singleGas&&single!.ClimateAndAssessment.SiteDesignOutdoorTemperatureCelsius.HasValue&&path=="/climateAndAssessment/siteDesignOutdoorTemperatureCelsius";
        var fields=EquipmentFieldEditor.Read(text).Select(f=>{var name=f.Path.Split('/')[^1];var desc=Names.TryGetValue(name,out var n)?n:(Regex.Replace(name,"([a-z0-9])([A-Z])","$1 $2"),"");bool edit=!f.ReadOnly&&Editable(f.Path);
            bool hpMirror=single?.ClimateAndAssessment.LocalHeatPumpEquipment is not null&&(f.Path=="/overrides/nominalHeatingPowerKilowatts"||single.Equipment.GeneratorKind==H5056GeneratorKind.BivalentHeatPump&&(f.Path=="/heatingStorage/explicitVolumeLitres"||f.Path=="/dhwTopology/lossInput/storageVolumeLitres"));
            return new Field(hpMirror?"Ownership & details":Section(f.Path),f.Path,desc.Item1,desc.Item2,f.Value,edit,hpMirror?"Synchronized mirror; edit the canonical HP rating or storage property":edit?"Declared value; existing physical operator":"Inspect only; existing source retained");}).ToList();
        if(BoilerEditable(single))
        {
            var p=single!;var b=p.Equipment.Generation!;var h=p.HeatingDistribution;
            var baseline=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056PhysicalOperatorResolution.ResolveDirect(p.Equipment)).Generation!;
            string Ef(double a,double slope,double ba,double bs)=>a==ba&&slope==bs?"":NumberOrBlank(a/100.0);
            fields.Add(new("Generation",FullLoad,"Declared full-load test efficiency (η100)","1",Ef(b.EfficiencyA,b.EfficiencyB,baseline.EfficiencyA,baseline.EfficiencyB),true,"Blank = normative Table 67/68 coefficients; declared test-point efficiency, not seasonal efficiency"));
            fields.Add(new("Generation",PartLoad,"Declared 30% load test efficiency (η30)","1",Ef(b.EfficiencyC,b.EfficiencyD,baseline.EfficiencyC,baseline.EfficiencyD),true,"Blank = normative default; declared test-point efficiency"));
            if(MainApplicable(p))
            {
                fields.Add(new("Distribution",MainLength,"Heating main length (declared)","m",NumberOrBlank(h?.DistributionLengthMetres),true,"Blank = existing normative length; separate heating circuit"));
                fields.Add(new("Distribution",RiserLength,"Heating riser length (declared)","m",NumberOrBlank(h?.RiserLengthMetres),true,"Blank = existing normative length; separate heating circuit"));
            }
            fields.Add(new("Distribution",BranchLength,"Heating branch length (declared)","m",NumberOrBlank(h?.BranchLengthMetres),true,"Blank = existing normative length"));
        }
        return fields.ToArray();
    }
    public static string Apply(string text,IReadOnlyDictionary<string,string> edits)
    {
        if(IndependentPlantAuthoring.IsContract(text))return IndependentPlantAuthoring.Apply(text,edits);
        var fields=Fields(text).ToDictionary(f=>f.Path,StringComparer.Ordinal);
        foreach(var (path,value) in edits)if(!fields.TryGetValue(path,out var f)||(!f.Editable&&f.Value!=value))throw new ArgumentException("Field is not an admitted Building editor override: "+path);
        foreach(var (path,value) in edits.Where(kv=>IsSharedPipeInsulationProperty(kv.Key)&&fields[kv.Key].Value!=kv.Value))
            if(!Enum.TryParse<H5056PipeInsulationRatio>(value,false,out var insulation)||!SharedPipeInsulationChoices().Contains(insulation)||insulation.ToString()!=value)throw new ArgumentException("Choose a supported normative pipe insulation ratio.");
        if(edits.All(kv=>fields[kv.Key].Value==kv.Value))return MonthlyEquipmentAuthoring.Canonical(text);
        var normal=edits.Where(kv=>!IsDeclaredProperty(kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value,StringComparer.Ordinal);
        var result=normal.Count==0?text:EquipmentFieldEditor.Apply(text,normal);
        result=PhysicalPropertyBinding.Synchronize(result,normal.Where(kv=>fields[kv.Key].Value!=kv.Value).Select(kv=>kv.Key));
        if(edits.Any(kv=>IsDeclaredProperty(kv.Key)&&fields[kv.Key].Value!=kv.Value))
        {
            var p=InstalledEquipmentAuthoring.Parse(result);
            if(!BoilerEditable(p))throw new ArgumentException("No applicable declared boiler owner.");
            var b=p.Equipment.Generation!;var baseline=H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056PhysicalOperatorResolution.ResolveDirect(p.Equipment)).Generation!;
            var h=p.HeatingDistribution??new H5056HeatingDistributionAuthoringDefinition(SourceId:p.SourceId);
            foreach(var kv in edits.Where(kv=>IsDeclaredProperty(kv.Key)&&fields[kv.Key].Value!=kv.Value))
            {
                double? value=string.IsNullOrWhiteSpace(kv.Value)?null:double.Parse(kv.Value,System.Globalization.CultureInfo.InvariantCulture);
                if(value is double v&&(!double.IsFinite(v)||v<0))throw new ArgumentException("Finite nonnegative physical property required.");
                if(kv.Key is FullLoad or PartLoad)
                {
                    if(value is double eta&&(eta<=0||eta>1.2))throw new ArgumentException("Declared boiler test efficiency must be in (0,1.2].");
                    if(kv.Key==FullLoad)b=b with{EfficiencyA=value.HasValue?100*value.Value:baseline.EfficiencyA,EfficiencyB=value.HasValue?0:baseline.EfficiencyB};
                    else b=b with{EfficiencyC=value.HasValue?100*value.Value:baseline.EfficiencyC,EfficiencyD=value.HasValue?0:baseline.EfficiencyD};
                }
                else
                {
                    if((kv.Key is MainLength or RiserLength)&&!MainApplicable(p))throw new ArgumentException("No separate heating main/riser in this topology.");
                    h=kv.Key switch {MainLength=>h with{DistributionLengthMetres=value},RiserLength=>h with{RiserLengthMetres=value},BranchLength=>h with{BranchLengthMetres=value},_=>h};
                }
            }
            p=p with{Equipment=p.Equipment with{Generation=b},HeatingDistribution=h==new H5056HeatingDistributionAuthoringDefinition(SourceId:h.SourceId)?null:h};
            H5056PhysicalOperatorResolution.ValidateBoundRows(p.Materialize());
            result=InstalledEquipmentAuthoring.Serialize(p);
        }
        if(MonthlyEquipmentAuthoring.IsShared(result))
        {
            var plan=MonthlyEquipmentAuthoring.ParseShared(result);
            // Temperatures are one physical circuit property. Keep its ownership view
            // synchronized atomically rather than exposing a second editable copy.
            if(edits.Keys.Any(k=>k is "/sharedMonthly/physical/heatingNetwork/designFlowTemperatureCelsius" or "/sharedMonthly/physical/heatingNetwork/designReturnTemperatureCelsius"))
            {
                var top=B.ResolveTopology(plan.Owner,plan.BuildingId,plan.Emissions.Select(e=>e.Id).ToArray());
                var h=plan.Physical.HeatingNetwork;
                var circuits=plan.Owner.Circuits.Select(c=>c.Id==top.HeatingCircuit.Id?c with{DesignSupplyCelsius=h.DesignFlowTemperatureCelsius,DesignReturnCelsius=h.DesignReturnTemperatureCelsius}:c).ToArray();
                plan=plan with{Owner=plan.Owner with{Circuits=circuits}};
                result=MonthlyEquipmentAuthoring.SerializeShared(plan);
            }
            ValidateShared(plan);
        }
        else if(!T59AuthoringRuntime.IsContract(result)){var local=InstalledEquipmentAuthoring.Parse(result);if(local.Equipment.GeneratorKind==H5056GeneratorKind.GasHeatPump && (local.Overrides?.NominalHeatingPowerKilowatts is not double kw||!double.IsFinite(kw)||kw<=0||local.DhwTopology?.LossInput.LocalStorageUnitCount is not >0))throw new ArgumentException("Central absorption requires positive capacity and local cylinder count.");}
        return result;
    }
}

/// <summary>Conventional single-zone physical starter form. Locked catalog characteristics are
/// disclosed by the existing review table. Explicit project inputs are separate from base rows.</summary>
public sealed class ConventionalPlantDraft
{
    public enum Technology { PelletLowTemperature, GasInstantaneous, DistrictSecondaryResidential, SolidStoveElectricDhw, PelletCondensing, DistrictSecondaryMfh, GasRoomHeaterElectricDhw, WoodStoveElectricDhw, DistrictTertiary, DistrictTertiaryTwoPipe, GasCombinationMfh, GasCondensingMfh, DistrictSecondaryOffice }
    public enum DhwOwner { Base, SharedGenerator, IndependentElectric }
    [Browsable(false)] public Technology EquipmentTechnology {get;set;}
    [Category("Assessment and source"), DisplayName("Physical declaration source")] public string Source {get;set;}="";
    [Category("Assessment and source"), DisplayName("Assessment benchmark")] public H5050AllowableHwbDiagnostic.DesignBenchmark AssessmentBenchmark {get;set;}=H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding;
    [Category("Assessment and source"), DisplayName("Site design outdoor temperature [°C]"), Description("Declare site design temperature where required; an absent value retains the existing unresolved/default authority. Gas instantaneous requires a declared value.")] public double? DesignOutdoorTemperatureCelsius {get;set;}
    [Category("Building unit allocation"), DisplayName("Actual dwelling units")] public int? DwellingUnits {get;set;}
    [Category("Building unit allocation")] public bool AllowVirtualDwellingCount {get;set;}=true;
    [Category("Building unit allocation"), DisplayName("Virtual reference area [m²]")] public double VirtualDwellingAreaSquareMetres {get;set;}=125;
    [Category("Heating distribution")] public H5056PipeInsulationRatio? HeatingMainInsulation {get;set;}
    [Category("Heating distribution")] public H5056PipeInsulationRatio? HeatingRiserInsulation {get;set;}
    [Category("Heating distribution")] public double? HeatingMainLengthMetres {get;set;}
    [Category("Heating distribution")] public double? HeatingRiserLengthMetres {get;set;}
    [Category("DHW ownership and distribution")] public DhwOwner DomesticHotWaterOwner {get;set;}
    [Category("DHW ownership and distribution")] public H5056PipeInsulationRatio? DhwMainInsulation {get;set;}
    [Category("DHW ownership and distribution")] public H5056PipeInsulationRatio? DhwRiserInsulation {get;set;}
    [Category("DHW ownership and distribution")] public bool? DhwMainAndRiserApplicable {get;set;}
    [Category("Independent climate source")] public string ReferenceClassesFile {get;set;}="";
    [Category("Independent climate source")] public string ReferenceClassesSource {get;set;}="";
    [Category("Independent climate source")] public ClimateAuthority.Format ReferenceClimateFormat {get;set;}
    [Category("Independent climate source")] public string SiteClassesFile {get;set;}="";
    [Category("Independent climate source")] public string SiteClassesSource {get;set;}="";
    [Category("Independent climate source")] public ClimateAuthority.Format SiteClimateFormat {get;set;}
    public static H5056PhysicalEquipmentCharacteristics Characteristics(Technology t)=>H5056PhysicalOperatorResolution.DescribeLegacyOperator(t switch {
        Technology.PelletLowTemperature=>H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
        Technology.GasInstantaneous=>H5056HeatingDhwPreset.EfhGasCombination70_55,
        Technology.DistrictSecondaryResidential=>H5056HeatingDhwPreset.EfhDistrictHeating70_55,
        Technology.SolidStoveElectricDhw=>H5056HeatingDhwPreset.EfhWorstCase,
        Technology.PelletCondensing=>H5056HeatingDhwPreset.MfhPelletCondensing70_55,
        Technology.DistrictSecondaryMfh=>H5056HeatingDhwPreset.MfhDistrictHeating,
        Technology.GasRoomHeaterElectricDhw=>H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler,
        Technology.WoodStoveElectricDhw=>H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler,
        Technology.DistrictTertiary=>H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,
        Technology.DistrictTertiaryTwoPipe=>H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,
        Technology.GasCombinationMfh=>H5056HeatingDhwPreset.MfhGasCombinationPost1994,
        Technology.GasCondensingMfh=>H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,
        Technology.DistrictSecondaryOffice=>H5056HeatingDhwPreset.NwgDistrictHeating60_35,
        _=>throw new ArgumentOutOfRangeException(nameof(t))});
    public static string Label(Technology t)=>t switch {
        Technology.PelletLowTemperature=>"Pellet low-temperature boiler + indirect DHW, 70/55 °C",
        Technology.GasInstantaneous=>"Gas combination appliance + instantaneous DHW, 70/55 °C",
        Technology.DistrictSecondaryResidential=>"District heat — secondary transfer, 70/55 °C",
        Technology.SolidStoveElectricDhw=>"Solid-fuel stove / cooker before 1985 + electric DHW",
        Technology.PelletCondensing=>"Pellet condensing boiler + indirect DHW, 70/55 °C",
        Technology.DistrictSecondaryMfh=>"District heat — common secondary transfer",
        Technology.GasRoomHeaterElectricDhw=>"Gas room heaters + individual electric DHW cylinders",
        Technology.WoodStoveElectricDhw=>"Individual wood stoves before 1985 + electric DHW cylinders",
        Technology.DistrictTertiary=>"District heat — local tertiary transfer + DHW",
        Technology.DistrictTertiaryTwoPipe=>"District heat — tertiary transfer, shared two-pipe system",
        Technology.GasCombinationMfh=>"Gas combination appliances, post-1994",
        Technology.GasCondensingMfh=>"Gas condensing boiler, improved post-1999 + DHW",
        Technology.DistrictSecondaryOffice=>"District heat — secondary transfer, 60/35 °C",
        _=>throw new ArgumentOutOfRangeException(nameof(t))};
    public static IReadOnlyList<Technology> Choices(EawZoneAssignmentPlan plan)=>plan.IsPlaceholder||plan.Rows.Count!=1?Array.Empty<Technology>():Enum.GetValues<Technology>().Where(t=>Characteristics(t).UsageProfileId==plan.Rows[0].UseProfileId).ToArray();
    public string Build(EawZoneAssignmentPlan plan)
    {
        if(!Choices(plan).Contains(EquipmentTechnology))throw new InvalidOperationException("Select equipment compatible with the one resolved zone profile.");
        if(string.IsNullOrWhiteSpace(Source))throw new ArgumentException("Declare equipment provenance.");
        var nat=DesignOutdoorTemperatureCelsius;
        if(EquipmentTechnology==Technology.GasInstantaneous&&!nat.HasValue)throw new ArgumentException("Declare site design outdoor temperature for instantaneous gas.");
        if(!Enum.IsDefined(DomesticHotWaterOwner))throw new ArgumentException("Invalid DHW connection.");
        var e=Characteristics(EquipmentTechnology);var z=new ZoneId(plan.Rows[0].ZoneId);
        var hasClasses=!string.IsNullOrWhiteSpace(ReferenceClassesFile)||!string.IsNullOrWhiteSpace(SiteClassesFile);
        var needsClasses=H5050ReferenceComparisonMethod.NeedsClimateClasses(new H5056HeatingDhwDefinition(z,H5056PhysicalOperatorResolution.ResolveDirect(e),Source));
        if(needsClasses!=hasClasses)throw new ArgumentException(needsClasses?"This operator requires independently declared RK and SK temperature classes.":"This operator does not consume independent temperature-class inputs; clear both files.");
        var rk=hasClasses?ClimateAuthority.Read(ReferenceClassesFile,ReferenceClassesSource,ClimateBasis.Reference,ReferenceClimateFormat):null;
        var sk=hasClasses?ClimateAuthority.Read(SiteClassesFile,SiteClassesSource,ClimateBasis.Site,SiteClimateFormat):null;
        if(rk!=null&&sk!=null)ClimateAuthority.RequireIndependent(rk,sk);
        var dw=DwellingUnits.HasValue?new H5056DwellingUnitContext(DwellingUnits,AllowVirtualDwellingCount,VirtualDwellingAreaSquareMetres):null;
        var heat=HeatingMainInsulation.HasValue||HeatingRiserInsulation.HasValue||HeatingMainLengthMetres.HasValue||HeatingRiserLengthMetres.HasValue
            ?new H5056HeatingDistributionAuthoringDefinition(DistributionInsulation:HeatingMainInsulation,RiserInsulation:HeatingRiserInsulation,DistributionLengthMetres:HeatingMainLengthMetres,RiserLengthMetres:HeatingRiserLengthMetres,SourceId:Source):null;
        if(heat!=null&&e.Distribution==null)throw new ArgumentException("No installed hydronic distribution.");
        if(e.Generation is {Route:H5056HeatingGenerationRoute.CombinedBoiler,HasDhwStorage:false} && (HeatingMainLengthMetres is >0||HeatingRiserLengthMetres is >0))
            throw new ArgumentException("This local instantaneous boiler has no separate heating main/riser; use its branch or select a different physical circuit.");
        H5056DhwPhysicalTopology? dhw=null;
        if(DomesticHotWaterOwner!=DhwOwner.Base){
            var d=e.Dhw??throw new ArgumentException("No installed DHW source row.");
            var connection=DomesticHotWaterOwner==DhwOwner.SharedGenerator?H5056DhwGeneratorConnection.SharedHeatingGenerator:H5056DhwGeneratorConnection.IndependentDirectElectric;
            if(connection==H5056DhwGeneratorConnection.IndependentDirectElectric&&!d.StorageHasElectricImmersionHeater)throw new ArgumentException("Independent electric DHW requires an electric cylinder.");
            if(connection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&e.Generation?.Route==H5056HeatingGenerationRoute.RoomHeaterOrStove)throw new ArgumentException("Room heater cannot own a shared DHW circuit.");
            d=d with {DistributionInsulation=DhwMainInsulation??d.DistributionInsulation,RiserInsulation=DhwRiserInsulation??d.RiserInsulation,DistributionAndRiserApplicable=DhwMainAndRiserApplicable??d.DistributionAndRiserApplicable,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source=Source};
            dhw=new H5056DhwPhysicalTopology(d,connection,(connection==H5056DhwGeneratorConnection.SharedHeatingGenerator?"GEN-":"DHW-")+z.Value,Source);
        }else if(DhwMainInsulation.HasValue||DhwRiserInsulation.HasValue||DhwMainAndRiserApplicable.HasValue)throw new ArgumentException("Declare DHW ownership before overriding network properties.");
        var selected=new H5056InstalledPhysicalSelection(z,Source,e,new H5056InstalledCatalogInputs(Source,AssessmentBenchmark,nat,rk,sk),DwellingUnitContext:dw,DhwTopology:dhw,HeatingDistribution:heat);
        H5056PhysicalOperatorResolution.ValidateBoundRows(selected.Materialize());
        return InstalledEquipmentAuthoring.Serialize(selected);
    }
}
