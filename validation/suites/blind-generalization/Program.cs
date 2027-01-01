using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

if (args.Length != 1)
    throw new ArgumentException("Supply an evidence output directory.");

const string gas = "GAS_CONDENSING_BOILER";
const string electric = "DIRECT_ELECTRIC";
const string district = "DISTRICT_HEATING";
const string airHp = "AIR_WATER_HEAT_PUMP";
const string waterHp = "GROUNDWATER_HEAT_PUMP";
const string dx = "AIR_COOLED_ROOM_COMPRESSION";
const string hr = "MECHANICAL_AIR_RENEWAL";
const string noHr = "MECHANICAL_AIR_RENEWAL_NO_HR";

// Each pair has a defined physical comparison. Inputs below are synthetic design
// declarations or public equipment selector values. No validation corpus is read.
BuildingCase[] cases =
[
    new("boiler-light", gas, 10, 9, 2.8, WallInsulation: .08),
    new("boiler-insulated", gas, 10, 9, 2.8, WallInsulation: .18),
    new("boiler-local", gas, 13, 9, 3.1, HeatingMain: 0),
    new("boiler-long-main", gas, 13, 9, 3.1, HeatingMain: 28),
    new("electric-compact", electric, 7, 9, 2.65),
    new("electric-deep", electric, 7, 16, 2.65),
    new("oil-radiator", "OIL_CONDENSING_BOILER", 11, 12, 2.9),
    new("pellet-radiator", "PELLET_BOILER", 12, 11, 2.9),
    new("air-source", airHp, 9, 11, 2.75, Rating: 32, Quality: .36),
    new("air-source-improved", airHp, 9, 11, 2.75, Rating: 32, Quality: .42),
    new("groundwater", waterHp, 10, 11, 2.85, Rating: 30, Quality: .43),
    new("groundwater-altitude", waterHp, 10, 11, 2.85, Altitude: 990, Rating: 30, Quality: .43),
    new("district-local", district, 11, 14, 2.9),
    new("district-dual-pavilion", district, 11, 14, 2.9, Zones: 2),
    new("district-dhw-dead-leg", district, 15, 9, 2.85, DhwMain: 12),
    new("district-dhw-loop", district, 15, 9, 2.85, DhwMain: 12, Circulation: true),
    new("hygienic-natural", gas, 12, 9, 2.7),
    new("hygienic-extract", gas, 12, 9, 2.7, Ventilation: noHr),
    new("hygienic-recovery", gas, 12, 9, 2.7, Ventilation: hr),
    new("hygienic-recovery-cold", gas, 12, 9, 2.7, Altitude: 1010, Ventilation: hr),
    new("cooling-dx", district, 14, 11, 3.2, Profile: "OFFICE", Cooling: dx, CoolingRating: 32),
    new("cooling-dx-ventilated", district, 14, 11, 3.2, Profile: "OFFICE", Cooling: dx, CoolingRating: 32, Ventilation: hr),
    new("mixed-central-cooling", gas, 16, 13, 3.5, Zones: 2, Profile: "OFFICE", Cooling: "WATER_COOLED_CENTRAL_COMPRESSION", CoolingRating: 48, Ventilation: hr),
    new("mixed-district-cooling", district, 15, 12, 3.35, Zones: 2, Profile: "OFFICE", Cooling: "DISTRICT_COOLING", CoolingRating: 52, Ventilation: noHr),
    new("solar-dhw-small", gas, 10, 12, 2.85, Cylinder: 260, CollectorArea: 4.5, SolarLoop: "Connected"),
    new("solar-dhw-large", gas, 10, 12, 2.85, Cylinder: 500, CollectorArea: 8.5, SolarLoop: "Connected"),
    new("storage-compact", gas, 13, 10, 2.8, Cylinder: 180),
    new("storage-large", gas, 13, 10, 2.8, Cylinder: 380),
    new("bivalent-alternative", gas, 14, 10, 2.95, Rating: 26, Bivalence: -4),
    new("bivalent-parallel", gas, 14, 10, 2.95, Rating: 26, Bivalence: -1, Parallel: true),
    new("chp-dhw", gas, 15, 13, 3.1, Rating: 36, Cylinder: 420, ChpThermal: 10),
    new("chp-mixed", gas, 17, 14, 3.3, Profile: "OFFICE", Rating: 48, Cylinder: 580, ChpThermal: 15, Cooling: dx, CoolingRating: 24, Ventilation: hr),
];

var evidence = Path.GetFullPath(args[0]);
Directory.CreateDirectory(evidence);
var results = new Dictionary<string, Observation>(StringComparer.Ordinal);
foreach (var input in cases)
{
    var observation = Execute(input);
    results.Add(input.Name, observation);
    Console.WriteLine($"{input.Name} {observation.Stage}: {observation.States.Count(s => s.Energy is not null)}/6");
}

var negatives = new[]
{
    Execute(cases[14] with { Name = "negative-disconnected-circulation", InvalidCirculation = true }),
    Execute(cases[28] with { Name = "negative-absent-bivalence-threshold", MissingBivalence = true }),
    Execute(cases[8] with { Name = "negative-undersized-heat-pump", Rating = 16 })
};
var qualification = new Qualification();
var solarWrongOwner = Execute(cases.Single(c => c.Name == "solar-dhw-small") with
    { Name = "negative-solar-wrong-owner", SolarZoneOverride = "unconnected-zone", SolarLoop = null });
var smallSolar = cases.Single(c => c.Name == "solar-dhw-small");
foreach(var invalid in new[]{smallSolar with {SolarLoop="Wrong cylinder"}, cases.Single(c=>c.Name=="solar-dhw-large") with {Cylinder=260,SolarLoop=null}})
{
    var held=Execute(invalid);
    qualification.Check(held.Diagnostics.Contains("EAW-STAGED-ST-431") && held.States.All(s=>s.Energy is null),
        invalid.Name+": wrong cylinder or absent circuit rejected");
}
var solarLoopNegatives = new[] { "Absent register", "Disconnected return" }
    .Select(mode => Execute(smallSolar with { Name = "negative-solar-" + mode.Replace(' ', '-'), SolarLoop = mode })).ToArray();
foreach (var negative in solarLoopNegatives)
    qualification.Check(negative.States.All(s => s.Energy is null)
        && negative.Diagnostics.Contains("matching zone and register connections", StringComparison.Ordinal),
        negative.Input.Name + ": incomplete solar charging loop rejected");
qualification.Check(solarWrongOwner.States.All(s => s.Energy is null)
    && solarWrongOwner.Diagnostics.Contains("EAW-STAGED-ST-432", StringComparison.Ordinal),
    "Solar collector cannot charge a cylinder in a zone outside its authored connection");
qualification.Check(results.Count == 32, "32 distinct independently authored models");
qualification.Check(results.Values.Count(r => r.States.Count(s => s.Energy is not null) == 6) >= 25,
    "At least 25 models retain six ordinary comparative energy states");
foreach (var result in results.Values.Where(r => r.Input.CollectorArea.HasValue))
{
    qualification.Check(result.Diagnostics.Contains("EAW-STAGED-ST-100", StringComparison.Ordinal)
        && !result.Diagnostics.Contains("EAW-STAGED-ST-005", StringComparison.Ordinal),
        result.Input.Name + ": physical collector geometry and catalog input reach authoring");
    qualification.Check(result.Input.SolarLoop is null
        ? result.Diagnostics.Contains("requires a declared solar register", StringComparison.Ordinal)
        : result.SolarCollector?.DhwChargingLoop is { RegisterId: not null }
            && result.States.Length==6 && result.States.All(s=>s.Energy is not null && !s.SourceClosed),
        result.Input.Name + ": solar loop authoring and execution are independently classified");
}
foreach (var run in results.Values.Where(r=>r.Input.ChpThermal.HasValue))
{
    qualification.Check(run.States.Length==6 && run.States.All(s=>s.Energy is not null && !s.SourceClosed),run.Input.Name+": comparative CHP");
    foreach(var state in run.States.Where(s=>s.Energy is not null))
    {
        var metrics=state.Energy!.SystemFlowMetrics;
        if(state.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)
        {
            qualification.Check(!metrics.ContainsKey("SYS.CHP.FUEL_HHV"),run.Input.Name+": no installed CHP in Allowable");
            continue;
        }
        for(int i=0;i<12;i++)
        {
            double Q(string name)=>metrics["SYS.CHP."+name][i];
            var heat=Q("SPACE")+Q("DHW");
            foreach(var (service,quantity) in new[]{("HEATING","SPACE"),("DHW","DHW")})
            {
                double Service(string name)=>metrics["SYS."+service+"."+name][i];
                qualification.Check(Math.Abs(Service("GENERATOR_FINAL")-Service("GENERATOR_USEFUL")
                    -Service("GENERATION_LOSS")-Q(quantity)*(1.11/.60-1))<1e-8,
                    run.Input.Name+"/"+state.Scenario+"/"+i+": "+service+" backup plus HHV fuel");
            }
            qualification.Check(Math.Abs(Q("FUEL_HHV")-heat/.60*1.11)<1e-8 &&
                Math.Abs(Q("GROSS_ELECTRICITY")-.45*heat)<1e-8 &&
                Math.Abs(Q("AUXILIARY")-.12*heat/run.Input.ChpThermal!.Value)<1e-8 &&
                Math.Abs(Q("FUEL_HHV")-heat-Q("LOSS")-Q("GROSS_ELECTRICITY"))<1e-8,
                run.Input.Name+"/"+state.Scenario+"/"+i+": CHP HHV and gross coproduct");
        }
    }
}
var partLoad = Execute(results["chp-dhw"].Input with {TwoPointChp=true});
qualification.Check(partLoad.Stage=="Calculate" && partLoad.States.Length==6 &&
    partLoad.States.All(s=>s.Energy is not null && !s.SourceClosed) &&
    partLoad.States.Count(s=>s.Energy?.SystemFlowMetrics.ContainsKey("SYS.CHP.GROSS_ELECTRICITY")==true)==4,
    "physical two-point CHP runs on installed plants only");
foreach (var state in partLoad.States.Where(s=>s.Energy?.SystemFlowMetrics.ContainsKey("SYS.CHP.FUEL_HHV")==true))
{
    var flows = state.Energy!.SystemFlowMetrics;
    for (var month=0;month<12;month++)
    {
        double Read(string key)=>flows["SYS.CHP."+key][month];
        var heat=Read("SPACE")+Read("DHW");
        var hours=Read("AUXILIARY")/.12;
        var fullHeat=2*heat-hours*partLoad.Input.ChpThermal!.Value;
        var halfHeat=heat-fullHeat;
        qualification.Check(fullHeat>=-1e-8 && halfHeat>=-1e-8 &&
            Math.Abs(Read("FUEL_HHV")-1.11*(fullHeat/.60+halfHeat/.55))<1e-8 &&
            Math.Abs(Read("GROSS_ELECTRICITY")-.45*fullHeat-halfHeat*.23/.55)<1e-8 &&
            Math.Abs(Read("FUEL_HHV")-heat-Read("LOSS")-Read("GROSS_ELECTRICITY"))<1e-8,
            $"two-point CHP carrier balance {state.Scenario}/{month+1}");
    }
}
foreach (var result in cases.Where(c=>c.ChpThermal.HasValue).Select(c=>Execute(c with {LateChp=true})))
    qualification.Check(result.Stage == "EPB Model" && result.States.Length == 0
        && result.Diagnostics.Contains("EAW-STATIC-CHP-902", StringComparison.Ordinal),
        result.Input.Name + ": a CHP declaration outside the frozen service graph is rejected at EPB Model");
foreach (var result in results.Values)
    qualification.Verify(result);
qualification.Compare(results);
qualification.VerifySharedDistrict(results["district-dual-pavilion"]);
var mixedDistrict = results["mixed-district-cooling"];
qualification.Check(mixedDistrict.Stage == "Calculate" && mixedDistrict.States.Length == 6
    && mixedDistrict.States.All(s => s.Energy is null && !s.SourceClosed)
    && mixedDistrict.Diagnostics.Contains("DISTRICT-COOLING-UNRATED", StringComparison.Ordinal)
    && !mixedDistrict.Diagnostics.Contains("EAW-H5056-REF9I-OWNER", StringComparison.Ordinal),
    "A district plant with unresolved common ownership cannot publish an exclusive-zone or reclassified cooling ledger");
var districtTransfer = Execute(mixedDistrict.Input with {DistrictTransferPump=true});
qualification.Check(districtTransfer.Stage=="Calculate" && districtTransfer.States.Length==6 &&
    districtTransfer.States.All(s=>s.Energy is null && !s.SourceClosed) &&
    districtTransfer.Diagnostics.Contains("Building-side Eq61 static pump=",StringComparison.Ordinal) &&
    districtTransfer.Diagnostics.Contains("Conversion requires independent authority",StringComparison.Ordinal),
    "Declared common district transfer pump executes through Calculate while national conversion remains held");
var seasonalDistrict = Execute(mixedDistrict.Input with {DistrictTransferPump=true, SeasonalPump=true});
qualification.Check(seasonalDistrict.Stage=="Calculate" && seasonalDistrict.States.Length==6 &&
    seasonalDistrict.States.All(s=>s.Energy is null && !s.SourceClosed) &&
    seasonalDistrict.Diagnostics.Contains("Building-side Eq61 static pump=",StringComparison.Ordinal) &&
    seasonalDistrict.Diagnostics.Contains("Conversion requires independent authority",StringComparison.Ordinal),
    "Table 15 seasonal district pump reaches Calculate and retains supplier hold");
// Independent joint-interval rig. Capacities at the water and heating sinks
// are 8 and 12 kW. The common interval is one hour, with DHW priority.
foreach(var design in cases.Where(c=>c.Bivalence.HasValue))
{
    var t=design.Bivalence!.Value;
    var rig=new H5056HeatingDhwDefinition(new("joint"),H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,
        "Joint interval engineering control",new H5056SystemOverrides(HeatPumpBivalenceTemperatureCelsius:t));
    var graph=IVANCALC.Eaw.Normative.At2025.H505xTechnicalSystemBootstrap.Materialize([rig]).Model;
    var policy=graph.DispatchPolicies.Single();
    var topology=EawTechnicalSystemTopologyResolver.Resolve(graph with {DispatchPolicies=[policy with
        {Mode=design.Parallel?EawDispatchMode.BivalentParallel:EawDispatchMode.BivalentAlternative}]});
    H5056BivalentInterval.Settlement Step(double temperature,double water,double heat)=>
        H5056BivalentInterval.WaterFirst(topology,temperature,false,1,water,heat,8,12,design.Rating);
    var cold=Step(t-1,4,15);
    qualification.Check(cold.WaterKwh==4 && cold.CompressorHeatKwh==(design.Parallel?6:0)
        && cold.BoilerHeatKwh==(design.Parallel?9:15) && cold.CompressorLoad<=1,design.Name+": joint cold dispatch");
    qualification.Check(Step(t,4,7) is {CompressorHours:1,BoilerHours:0,UnservedHeatingKwh:1}
        && Step(t+1,0,0) is {CompressorHours:0,BoilerHours:0}
        && Step(t+1,9,2) is {UnservedWaterKwh:1,UnservedHeatingKwh:2}, design.Name+": equality, idle and saturation");
}
var equipmentControls = qualification.VerifyEquipmentControls(cases);
foreach (var design in cases.Where(c=>c.CollectorArea.HasValue))
{
    var higherPump=Execute(design with {SolarPumpWatts=35});
    foreach (var state in results[design.Name].States)
    {
        var changed=higherPump.States.Single(s=>s.Scenario==state.Scenario);
        var delta=changed.Energy!.SystemFlowMetrics["SYS.DHW.AUXILIARY"].AnnualSum-
            state.Energy!.SystemFlowMetrics["SYS.DHW.AUXILIARY"].AnnualSum;
        var allowable=state.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
        qualification.Check(Math.Abs(delta-(allowable?0:10))<1e-8,design.Name+"/"+state.Scenario+": 10 W pump increment posted once");
    }
}
var solarControls = qualification.VerifySolarCollectors(results.Values);
qualification.Check(negatives[0].States.All(s => s.Energy is null)
    && negatives[0].Stage == "EPB Model", "Disconnected circulation fails model admission");
qualification.Check(negatives[1].States.All(s => s.Energy is null)
    && negatives[1].Diagnostics.Contains("R7C-018", StringComparison.Ordinal), "Missing bivalence threshold rejected");
qualification.Check(negatives[2].States is { Length: 6 }
    && negatives[2].States.Where(s => s.Energy is null).Select(s => s.Scenario).ToHashSet().SetEquals(
        [H5050ScenarioKind.RealSiteClimate, H5050ScenarioKind.ReferenceVentilationSiteClimate])
    && negatives[2].States.Where(s => s.Energy is null).All(s => s.Holds.Any(h => h.Contains("EAW-H5056-HP-", StringComparison.Ordinal)))
    && negatives[2].HasNormativeRequirement == false && negatives[2].States.All(s => !s.SourceClosed),
    "An undersized heat pump holds the affected state while retaining valid sibling states");
var options = new JsonSerializerOptions
{
    Converters = { new JsonStringEnumConverter() }
};
File.WriteAllText(Path.Combine(evidence, "blind-generalization.json"),
    JsonSerializer.Serialize(new
    {
        Configurations = results.Values.Select(ProjectEvidence),
        NegativeControls = negatives.Append(solarWrongOwner).Concat(solarLoopNegatives).Select(ProjectEvidence),
        EquipmentControls = equipmentControls, SolarCollectorControls = solarControls,
        qualification.Checks, qualification.Failures, qualification.MaxEnergyResidualKwh
    }, options));
var published = results.Values.Sum(r => r.States.Count(s => s.Energy is not null));
Console.WriteLine($"BLIND configurations={results.Count} published={published} requested={results.Count * 6} checks={qualification.Checks} failed={qualification.Failures.Count}");
foreach (var failure in qualification.Failures.Take(35))
    Console.Error.WriteLine(failure);
return qualification.Failures.Count == 0 ? 0 : 1;

static object ProjectEvidence(Observation result) => new
{
    result.Input, result.Stage, result.Diagnostics, result.Paths, result.OpaqueUa, result.Route, result.CacheHit, result.HasNormativeRequirement,
    SolarLoop = result.SolarCollector?.DhwChargingLoop,
    District = result.District is { } district ? new
    {
        district.UsefulWater, district.TransmissionWattsPerKelvin, district.PublishedLedgerMatches,
        States = district.States.Select(s => new { s.Scenario, s.Settlement.GeneratorId, s.Settlement.Zones, s.Settlement.Months })
    } : null,
    States = result.States.Select(s => new
    {
        s.Scenario, s.Status, s.SourceClosed, s.PlantAuthority, s.Holds,
        Energy = s.Energy is { } e ? new
        {
            e.StateIdentity, e.FinalEnergyDemand, e.PrimaryEnergyDemand, e.CarbonDioxideEquivalentKilograms,
            e.HeatingEnergyDemand, e.CoolingEnergyDemand, e.BuildingDemandState, e.SystemFlowMetrics,
            Flows = e.Ledger.Flows.Select(f => new { f.Use, f.Carrier, f.EnergyKilowattHours, f.SourceId, f.IsExport })
        } : null
    })
};

static Observation Execute(BuildingCase input)
{
    var stage = "Authoring";
    var sourceMessages = "";
    var planMessages = "";
    var opaqueUa = 0d;
    EawSolarThermalSystemGoo? solar = null;
    try
    {
        var source = new EpbSourceReference("BLIND:" + input.Name, "1",
            EvidenceStatus: EpbSourceEvidenceStatus.ValidationFixture, Note: "Independent synthetic physical design");
        var (building, construction, ua) = Envelope(input, source);
        opaqueUa = ua;
        var climateData = new GH_TestDataAccess().WithInput(0, "AT_NORMATIVE").WithInput(2, 67612).WithInput(3, input.Altitude);
        new ClimateComponent().TestSolve(climateData);
        var manager = new ZoneManagerComponent();
        void AuthorSolar(double area)
        {
            var surface = new CollectorSurface(area, 0, -Math.Sin(38 * Math.PI / 180), Math.Cos(38 * Math.PI / 180),
                source.StandardId + ":collector");
            var solarData = new GH_TestDataAccess().WithInput(0, new object[] { surface }).WithInput(1, "HIGH_SELECTIVE")
                .WithInput(2, "DHW_ONLY").WithInput(3, 0d).WithInput(4, 15d)
                .WithInput(5, input.SolarZoneOverride ?? building.Zones[0].ZoneId);
            if (input.SolarLoop is { } topology)
            {
                string zone = building.Zones[0].ZoneId;
                string? register = topology == "Absent register" ? null : zone + ":solar-register";
                solarData.WithInput(6, new EawSolarDhwLoop(zone, topology=="Wrong cylinder" ? "another-tank" : H5056SolarDhwCircuit.CylinderFor(zone), register,
                    topology == "Disconnected return" ? null : register, input.Cylinder!.Value,
                    5, 10, .22, 380, 150, input.SolarPumpWatts, 8, 4, 20, ColdShutdownOnFullDisplacement:true));
            }
            new SolarThermalComponent().TestSolve(solarData);
            sourceMessages = Diagnostics(solarData);
            solar = solarData.Data.GetValueOrDefault(0) as EawSolarThermalSystemGoo
                ?? throw new InvalidOperationException("Solar authoring returned no collector contract. " + sourceMessages);
        }
        EawChpSystemGoo? engine=null;
        EawZoneAssignmentPlan Solve(bool connectSolar = false)
        {
            var data = new GH_TestDataAccess().WithInput(0, building);
            if (connectSolar && solar is not null)
                data.WithInput(1, new[] { solar });
            if(engine is not null)data.WithInput(6,engine);
            manager.TestSolve(data);
            planMessages = Diagnostics(data);
            return data.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan
                ?? throw new InvalidOperationException("Zone Manager returned no plan. " + Diagnostics(data));
        }

        _ = Solve();
        void Edit(string command, params object?[] values)
        {
            var method = typeof(ZoneManagerComponent).GetMethod(command, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingMethodException(command);
            method.Invoke(manager, values);
        }

        Edit("ActivateSet", "Default");
        Edit("SetProfile", input.Profile);
        Edit("SetMode", "Systems");
        Edit("ActivateSet", "Default");
        Edit("SetSystemService", "Heating", input.Heating);
        Edit("SetSystemService", "Cooling", input.Cooling);
        Edit("SetSystemService", "Ventilation", input.Ventilation);
        Edit("SetDefaultDhw", "SAME_AS_HEATING");
        if (input.Quality is double quality)
            Edit("SetHeatingNumeric", "HeatingHeatPumpF0", quality);
        else if (input.Zones == 1)
            Edit("SetHeatingNumeric", "HeatingGeneratorMaxAvailable", input.Rating);
        if (input.HeatingMain is double length)
            Edit("SetHeatingCircuitNumeric", "HeatingDistributionLength", length);
        if (input.DhwMain is double dhwMain)
        {
            Edit("SetDhwDimension", "DhwDistributionLength", dhwMain);
            Edit("SetDhwDimension", "DhwRiserLength", 0d);
            Edit("SetDhwOption", "DhwCirculation", input.Circulation ? "True" : "False");
            Edit("SetDhwDimension", "DhwCirculationDistributionLength", input.Circulation || input.InvalidCirculation ? dhwMain : 0d);
            Edit("SetDhwDimension", "DhwCirculationRiserLength", 0d);
        }
        if (input.Cylinder is double volume)
        {
            Edit("SetDhwOption", "DhwStorageType", "IndirectPost1994");
            Edit("SetDhwOption", "DhwStorageLocation", "Unconditioned");
            Edit("SetDhwOption", "DhwConnectionsInsulated", "True");
            Edit("SetDhwDimension", "DhwStorageVolume", volume);
        }
        if (input.CoolingRating is double coolingRating)
        {
            var coolingEquipment=new EawCoolingPhysicalEquipment(coolingRating);
            if(input.DistrictTransferPump)
                coolingEquipment=coolingEquipment with {
                    StaticPump=new(H5058PumpComponent.WaterWaterHeatExchanger,H5058PumpValveKind.ContinuousThrottleAuthority04,
                        H5058PumpComponent.CoolingCeilingOrConvector,DeclaredNominalElectricalPowerKilowatts:.35,
                        DeclaredDesignPressurePascal:26000,DeclaredDesignVolumeFlowCubicMetresPerSecond:.002,
                        SourceNote:"Declared engineering building-side transfer duty and pump nameplate")
                        {DistrictTransferDesignCoolingKilowatts=50},
                    DistrictTransferPumpOperatingTime=input.SeasonalPump ? H5058CoolingOperatingTimeKind.SeasonalShutdown : H5058CoolingOperatingTimeKind.YearRound};
            Edit("SetCoolingPhysicalEquipment",coolingEquipment);
        }

        var plan = Solve();
        if (input.CollectorArea is double area)
        {
            AuthorSolar(area);
            plan = Solve(connectSolar: true);
        }
        if (input.Quality.HasValue)
        {
            Edit("EditEquipmentProperty", "Generation", "HeatingGeneratorNominal", input.Rating);
            plan = Solve();
        }
        if (input.Bivalence.HasValue)
        {
            var circuit = plan.CanonicalTechnicalSystems?.Topology.Paths
                .Single(x => x.Service == EawTechnicalService.SpaceHeating).CircuitIds.Single()
                ?? throw new InvalidOperationException("Heating circuit identity missing.");
            Edit("ApplyGenerationPlant", input.CreateBivalentPlant(circuit));
            plan = Solve();
        }
        if (input.ChpThermal is double thermal && plan.Systems is { } systems)
        {
            var chp = new EawChpData("OttoEngine", H5056EnergyCarrier.NaturalGas, thermal, thermal * .45,
                null, "Fixed", "HeatLed", false, "Declared nameplate, indirect DHW cylinder and boiler retained");
            if(input.LateChp)
                plan = plan with { Systems = systems with { Chp = [new("Declared CHP", source.StandardId, false) { Data = chp }] } };
            else
            {
                // Synthetic engineering nameplate on LHV basis. Fixed full load,
                // cold shutdown, 1 h/day available. No half-load point inferred.
                var unit=new H5056ChpPhysicalDispatch.Equipment(input.Name+":otto","Engineering declaration",thermal,
                    new(.87,.27,.60),null,1.11,0,.12);
                if (input.TwoPointChp)
                {
                    unit=unit with {Half=new(.78,.23,.55)};
                    chp=chp with {LoadControl="Modulating"};
                }
                engine=new(new EawChpSystem("Heat-led Otto",source.StandardId,false)
                    {Data=chp with {Plant=new(unit,building.Zones[0].ZoneId,input.Cylinder!.Value,input.TwoPointChp?12:1)
                        {UseDeclaredTwoPointControl=input.TwoPointChp}}});
                plan=Solve();
            }
        }

        stage = "EPB Model";
        var modelData = new GH_TestDataAccess().WithInput(0, climateData.Data[0]!)
            .WithInput(1, building).WithInput(2, construction).WithInput(3, plan);
        new EpbModelComponent().TestSolve(modelData);
        var model = modelData.Data.GetValueOrDefault(0) as EawModelGoo;
        if (model is null || model.Value.IsPlaceholder)
            return new(input, stage, JoinMessages(Diagnostics(modelData), planMessages, sourceMessages), [], ua, [],
                SolarCollector: solar?.Value.Data);

        stage = "Calculate";
        var calculate = new GH_TestDataAccess().WithInput(0, model).WithInput(1, true).WithInput(2, "MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(calculate);
        var result = (calculate.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        var states = result?.SixStateProduction?.States.Select(s => new ScenarioObservation(s.Scenario, s.Status,
            s.PlantAuthority, s.SourceClosed, s.Holds, s.PublishedEnergy)).ToArray() ?? [];
        var paths = plan.CanonicalTechnicalSystems?.Topology.Paths.Select(p => new OwnerPath(p.ZoneId.Value, p.Service.ToString(),
            p.EmissionId, p.CircuitIds, p.StorageUnitIds, p.GeneratorUnitIds)).ToArray() ?? [];
        var district = result?.SixStateProduction is { AllSixPublished: true }
            && input.Heating == "DISTRICT_HEATING" && input.Zones > 1
            ? InspectDistrict(model.Value, states) : null;
        var resultMessages = result is null ? "" : string.Join(" | ", result.Diagnostics.Select(d => d.Code + ": " + d.Message));
        return new(input, stage, JoinMessages(Diagnostics(modelData), Diagnostics(calculate), sourceMessages, resultMessages),
            states, ua, paths, result?.SixStateProduction?.Route, result?.WasCacheHit,
            result?.SixStateProduction?.RkRequirement?.NormativeLimitAvailable == true, district, solar?.Value.Data);
    }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or TargetInvocationException)
    {
        return new(input, stage, JoinMessages((ex.InnerException ?? ex).Message, sourceMessages, planMessages), [], opaqueUa, [],
            SolarCollector: solar?.Value.Data);
    }
}

// Supplement the component result with the managed district operator's own
// receipts from the same materialized model. The two executions must agree.
static DistrictObservation InspectDistrict(EawModel model, IReadOnlyList<ScenarioObservation> states)
{
    var request = new EawCalculationRequest(model.CoreProject!, model.ClimateBasis, model.OpaqueSolarInputs, null,
        model.LightingDefinitions, model.HeatingDhwDefinitions, EawCalculationPolicies.Production(model.ThermalBridgeMethod),
        12, null, model.RltDefinitions, model.CoolingDefinitions, null, model.CalculationClimateOverride, model.MonthlyEnergyNeedOverride)
    { OrdinaryDistrictEvidence = model.OrdinaryDistrictEvidence };
    var run = new At2025EawCalculationOrchestrator().Calculate(request);
    if (run.Exception is { } error)
        throw new InvalidOperationException("District operator receipt unavailable.", error);
    var water = run.H5056DhwPreBalance!.Zones;
    return new(run.OrdinaryDistrictStates ?? [],
        Enumerable.Range(0, 12).Select(m => water.Sum(z => z.UsefulDhwHeatDemandKilowattHours[m])).ToArray(),
        run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin,
        states.All(s => s.Energy is { } e && run.SixStateProduction.States.Single(r => r.Scenario == s.Scenario).PublishedEnergy is { } direct
            && e.Ledger.Flows.Count == direct.Ledger.Flows.Count
            && e.Ledger.Flows.Zip(direct.Ledger.Flows).All(p => p.First.Use == p.Second.Use
                && p.First.Carrier == p.Second.Carrier && p.First.IsExport == p.Second.IsExport
                && p.First.EnergyKilowattHours.ToArray().SequenceEqual(p.Second.EnergyKilowattHours.ToArray()))));
}

static string Diagnostics(GH_TestDataAccess data) => string.Join(" | ", data.Data.Values
    .OfType<EawDiagnosticsGoo>().SelectMany(d => d.Value.Entries).Select(d => d.Code + ": " + d.Message));

static string JoinMessages(params string[] sources) => string.Join(" | ", sources
    .SelectMany(s => s.Split(" | ", StringSplitOptions.RemoveEmptyEntries)).Distinct(StringComparer.Ordinal));

static (BuildingModelSnapshot, EawConstructionAssignment, double) Envelope(BuildingCase input, EpbSourceReference source)
{
    var zoneIds = Enumerable.Range(1, input.Zones).Select(i => $"{input.Name}:Z{i}").ToArray();
    var floorArea = input.Width * input.Depth;
    var zoneVolume = floorArea * input.Height;
    var faces = new[]
    {
        ("N", BoundaryRole.Wall, SurfaceElementKind.OpaqueWall, input.Width * input.Height, 90d, 0d),
        ("E", BoundaryRole.Wall, SurfaceElementKind.OpaqueWall, input.Depth * input.Height, 90d, 90d),
        ("S", BoundaryRole.Wall, SurfaceElementKind.OpaqueWall, input.Width * input.Height, 90d, 180d),
        ("W", BoundaryRole.Wall, SurfaceElementKind.OpaqueWall, input.Depth * input.Height, 90d, 270d),
        ("R", BoundaryRole.Roof, SurfaceElementKind.OpaqueRoof, floorArea, 0d, 0d),
        ("F", BoundaryRole.Floor, SurfaceElementKind.OpaqueFloor, floorArea, 180d, 0d)
    };
    var boundaries = zoneIds.SelectMany(z => faces.Select(f => new BoundaryRecord
    {
        BoundaryId = z + ":" + f.Item1, BuildingId = input.Name, StoreyId = "S", ZoneId = z, GeometryRevision = z + ":" + f.Item1,
        Role = f.Item2, Condition = BoundaryConditionKind.Outdoors, ThermalTreatment = ThermalBoundaryTreatment.External,
        GrossAreaM2 = f.Item4, NetOpaqueAreaM2 = f.Item4, TiltDegrees = f.Item5, AzimuthDegrees = f.Item6,
        MinimumElevationM = f.Item2 == BoundaryRole.Roof ? input.Height : 0,
        MaximumElevationM = f.Item2 == BoundaryRole.Floor ? 0 : input.Height
    })).ToArray();
    var building = new BuildingModelSnapshot
    {
        ModelId = input.Name, IsValid = true, GroundElevationM = 0,
        Buildings = [new() { BuildingId = input.Name, GeometryRevision = input.Name, VolumeM3 = zoneVolume * input.Zones, ZoneIds = zoneIds }],
        Storeys = [new() { StoreyId = "S", BuildingId = input.Name, LevelIndex = 0, BottomElevationM = 0, TopElevationM = input.Height, ZoneIds = zoneIds }],
        Zones = zoneIds.Select((z, i) => new ZoneRecord
        {
            ZoneId = z, BuildingId = input.Name, StoreyId = "S", GeometryRevision = z, ComponentIndex = i,
            LevelIndex = 0, ExternalKey = z, VolumeM3 = zoneVolume, FloorAreaM2 = floorArea
        }).ToArray(),
        Boundaries = boundaries,
        SurfaceElements = boundaries.Select((b, i) => new SurfaceElementRecord
        {
            SurfaceElementId = b.BoundaryId + ":opaque", ParentBoundaryId = b.BoundaryId, BuildingId = b.BuildingId,
            StoreyId = b.StoreyId, ZoneId = b.ZoneId, GeometryRevision = b.GeometryRevision, SurfaceDomainId = b.BoundaryId,
            Kind = faces[i % faces.Length].Item3, Condition = b.Condition, AreaM2 = b.GrossAreaM2,
            TiltDegrees = b.TiltDegrees, AzimuthDegrees = b.AzimuthDegrees
        }).ToArray(),
        Openings = [], Validation = []
    };

    const double masonryResistance = .18 / .60;
    const double insulationConductivity = .040;
    const double outsideResistance = .04;
    var wallU = 1 / (.13 + masonryResistance + input.WallInsulation / insulationConductivity + outsideResistance);
    var roofU = 1 / (.10 + masonryResistance + .22 / insulationConductivity + outsideResistance);
    var floorU = 1 / (.17 + masonryResistance + .16 / insulationConductivity + outsideResistance);
    var ua = input.Zones * (2 * (input.Width + input.Depth) * input.Height * wallU + floorArea * (roofU + floorU));

    EawAssignedOpaqueConstruction Assembly(EawConstructionRole role, double insulation)
    {
        var masonry = new EpbMaterialLayer("masonry", "Masonry", .18, new EpbMaterialThermalProperty(.60, null, source), source)
            { DynamicProperty = new EpbMaterialDynamicProperty(1650, 880, source) };
        var outer = new EpbMaterialLayer("insulation", "Insulation", insulation,
            new EpbMaterialThermalProperty(insulationConductivity, null, source), source)
            { DynamicProperty = new EpbMaterialDynamicProperty(35, 1000, source) };
        var construction = new EpbOpaqueConstruction(role.ToString(), role.ToString(), [outer, masonry], source);
        EpbDirectionalThermalPerformance Direction(EpbHeatFlowDirection direction, double inside)
        {
            var layers = masonryResistance + insulation / insulationConductivity;
            var total = inside + layers + outsideResistance;
            return new(direction, inside, outsideResistance, layers, total, 1 / total, 0, 1 / total);
        }
        var performance = new EpbConstructionThermalPerformance("EN_ISO_6946",
            Direction(EpbHeatFlowDirection.Upward, .10), Direction(EpbHeatFlowDirection.Horizontal, .13),
            Direction(EpbHeatFlowDirection.Downward, .17), EpbThermalTransmittanceSourceKind.CalculatedByStandard, source, []);
        return new(role, role.ToString(), construction, performance, Iso52016MassDistributionClass.D,
            EawLayerAuthoringDirection.ExteriorToInterior, EawSurfaceColourClass.Intermediate, .6, "Outdoors", source,
            .18 * 1650 * 880 + insulation * 35 * 1000, "DECLARED_LAYERS");
    }
    return (building, ConstructionAssignmentMaterializer.Create(building,
        [Assembly(EawConstructionRole.ExternalWall, input.WallInsulation), Assembly(EawConstructionRole.Roof, .22),
            Assembly(EawConstructionRole.FloorOverOutdoorAir, .16)]), ua);
}

internal sealed record BuildingCase(string Name, string Heating, double Width, double Depth, double Height,
    int Zones = 1, string Profile = "WG_1_2", string Cooling = "NOT_INSTALLED", double? CoolingRating = null,
    string Ventilation = "NATURAL", double Altitude = 810, double WallInsulation = .13, double Rating = 28,
    double? Quality = null, double? HeatingMain = null, double? DhwMain = null, bool Circulation = false,
    double? Cylinder = null, double? CollectorArea = null, double? Bivalence = null, bool Parallel = false,
    double? ChpThermal = null, bool InvalidCirculation = false, bool MissingBivalence = false, string? SolarZoneOverride = null,
    string? SolarLoop = null, double SolarPumpWatts = 25, bool LateChp=false, bool DistrictTransferPump=false, bool SeasonalPump=false, bool TwoPointChp=false)
{
    public PhysicalGenerationPlant CreateBivalentPlant(string circuit)
    {
        var primary = new PhysicalGenerator(Name + ":HP", GeneratorTechnology.HeatPump, GeneratorService.Heating,
            new(GeneratorPerformanceMethod.Constant, 12, 3.4, null,
                GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries, "Declared performance"), null)
            { HeatingCircuitId = circuit };
        var backup = new PhysicalGenerator(Name + ":BOILER", GeneratorTechnology.Boiler, GeneratorService.Heating,
            new(GeneratorPerformanceMethod.Constant, Rating, .91, null,
                GeneratorEnergyBoundary.FuelLowerHeatingValue, "Declared performance"), null)
            { HeatingCircuitId = circuit, InstalledBoilerSource = new("Gaseous","Condensing",2025,Rating,null,"Declared condensing gas backup")
                { ExactFuelCarrierId="NaturalGas" } };
        return new PhysicalGenerationPlant([primary, backup],
            Parallel ? GeneratorArrangement.BivalentParallel : GeneratorArrangement.BivalentAlternative,
            Parallel ? GeneratorDispatchStrategy.MinimiseCarrierInput : GeneratorDispatchStrategy.CapacityBased,
            "Declared outdoor-temperature changeover")
        { PrimaryGeneratorId = primary.Id, BivalenceOutdoorCelsius = MissingBivalence ? null : Bivalence };
    }
}

internal sealed record CollectorSurface(double AreaDocumentUnitsSquared, double NormalX, double NormalY, double NormalZ,
    string GeometrySignature) : IEawSurfaceGeometryProxy;

internal sealed record ScenarioObservation(H5050ScenarioKind Scenario, string Status, string? PlantAuthority,
    bool SourceClosed, IReadOnlyList<string> Holds, H5050ScenarioResult? Energy);

internal sealed record OwnerPath(string Zone, string Service, string Emitter, IReadOnlyList<string> Circuits,
    IReadOnlyList<string> Storage, IReadOnlyList<string> Generators)
{
    public bool EmittablePath => !string.IsNullOrWhiteSpace(Emitter) && Generators.Count > 0
        && Generators.Distinct(StringComparer.Ordinal).Count() == Generators.Count;
}

internal sealed record Observation(BuildingCase Input, string Stage, string Diagnostics, ScenarioObservation[] States,
    double OpaqueUa, OwnerPath[] Paths, string? Route = null, bool? CacheHit = null, bool? HasNormativeRequirement = null,
    DistrictObservation? District = null, EawSolarThermalData? SolarCollector = null);

internal sealed record DistrictObservation(IReadOnlyList<H5050OrdinaryDistrictProduction.StateReceipt> States,
    IReadOnlyList<double> UsefulWater, double TransmissionWattsPerKelvin, bool PublishedLedgerMatches);
