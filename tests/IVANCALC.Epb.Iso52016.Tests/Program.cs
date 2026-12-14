using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Performance;
using IVANCALC.Epb.Iso52016;

var pass=0;
void Require(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);pass++;}
void Near(double actual,double expected,double tol,string name){if(!double.IsFinite(actual)||Math.Abs(actual-expected)>tol)throw new Exception($"FAIL: {name}: actual={actual:R}, expected={expected:R}, tol={tol:R}");pass++;}
void Throws<T>(Action action,string name) where T:Exception{try{action();}catch(T){pass++;return;}throw new Exception("FAIL expected "+typeof(T).Name+": "+name);}

Require(Iso52016Standard.Descriptor.Id=="EN_ISO_52016_1","standard id");
foreach(var mr in new[]{
    new EpbModuleReference(EpbModule.M2Building,2),new EpbModuleReference(EpbModule.M2Building,3),new EpbModuleReference(EpbModule.M2Building,6),
    new EpbModuleReference(EpbModule.M3Heating,3),new EpbModuleReference(EpbModule.M4Cooling,3),new EpbModuleReference(EpbModule.M6Humidification,3),new EpbModuleReference(EpbModule.M7Dehumidification,3)})
    Require(Iso52016Standard.Descriptor.Modules.Contains(mr),"module "+mr);
Require(Iso52016NormativeCoverage.EquationFormulaProcedureRows==608,"608 audit rows");
Require(Iso52016NormativeCoverage.UnresolvedRows==0,"zero unresolved inventory rows");
Require(Iso52016NormativeCoverage.ExternalReferenceRequired.Count==5,"five external-reference-required routes");
Require(Iso52016ValidationClaims.Best600CachedXlsmHourlyEquivalence,"BEST600 hourly freeze");
Require(Iso52016ValidationClaims.Best940CachedXlsmMonthlyEquivalence,"BEST940 monthly freeze");
Require(!Iso52016ValidationClaims.FinalMultiCaseClause72Validation,"no final Clause 7.2 overclaim");

var opaqueD=Iso52016HourlyNodeProperties.OpaqueNodeHeatCapacitiesEq44To47(80_000,Iso52016MassDistributionClass.D);
Near(opaqueD.Sum(),80_000,1e-9,"opaque Eq44-47 capacity conservation");
var groundD=Iso52016HourlyNodeProperties.GroundNodeHeatCapacitiesEq50(80_000,120_000,Iso52016MassDistributionClass.D);
Near(groundD[0],0,1e-12,"ground Eq50 virtual node zero capacity");
Near(groundD[1],120_000,1e-9,"ground Eq50 fixed-ground capacity at pl2");
Near(groundD[2],20_000,1e-9,"ground Eq50 D pl3");
Near(groundD[3],40_000,1e-9,"ground Eq50 D pl4");
Near(groundD[4],20_000,1e-9,"ground Eq50 D pl5");
var groundH=Iso52016HourlyNodeProperties.GroundNodeConductancesEq48(2,1);
Near(groundH[0],2,1e-12,"ground Eq48 hpl1");
Near(groundH[1],1,1e-12,"ground Eq48 hpl2");
Near(Iso52016HourlyNodeProperties.VirtualGroundCombinedConductanceEq49(2),.5,1e-12,"ground Eq49");

// 24-hour managed-port discriminator against the frozen Python time-loop route.
const int n=24;
var boundary=new Iso52016HourlyBoundaryInput(
    Enumerable.Repeat(3600d,n).ToArray(),Enumerable.Repeat(0d,n).ToArray(),Enumerable.Repeat(0d,n).ToArray(),Enumerable.Repeat(20d,n).ToArray(),
    Enumerable.Repeat(200d,n).ToArray(),Enumerable.Repeat(20d,n).ToArray(),Enumerable.Repeat(26d,n).ToArray(),
    new Dictionary<string,IReadOnlyList<double>>{{"S",Enumerable.Repeat(0d,n).ToArray()}},Enumerable.Repeat(1,n).ToArray());
var zone=new Iso52016ZoneInput("ZT1",50,500000,5,.4,.1,1,1,10000,10000);
var element=new Iso52016ElementInput("wall",Iso52016ElementKind.OpaqueExterior,100,2,null,100000,Iso52016MassDistributionClass.D,.6,0,2.5,5.13,20,4.14,.5,"S");
var input=new Iso52016HourlySolverInput(zone,new[]{element},boundary,0,24,20,Iso52016Standard.Source("6.5"));
var hourly=Iso52016HourlySolver.Calculate(input);
Near(hourly.SignedLoadWatts[0],362.4154905815397,1e-6,"hour 1 load parity");
Near(hourly.SignedLoadWatts[^1],1241.4922334773225,1e-6,"hour 24 load parity");
Near(hourly.AnnualHeatingNeedKilowattHours,22.129594479971267,1e-6,"24h heating energy parity");
Near(hourly.OperativeTemperatureCelsius[0],20,1e-8,"hour 1 setpoint");
Near(hourly.OperativeTemperatureCelsius[^1],20,1e-8,"hour 24 setpoint");
Near(hourly.AnnualCoolingNeedKilowattHours,0,1e-12,"no cooling");

// Monthly Eq.95-105 + 127-139 wrapper smoke.
var months=Enumerable.Range(1,12).Select(m=>new Iso52016MonthlyPreprocessedMonth(
    m,80,20,15,25,40,10,50,30,8_250_000,100,20,30,80,15,25,1,15,1,15,.8,false)).ToArray();
var monthly=Iso52016Monthly.CalculateFromPreprocessedTerms(months);
Require(monthly.Months.Count==12,"12 monthly outputs");
Near(monthly.Months[0].HeatingNeedKilowattHours,64.02890264664819,1e-10,"monthly heating v0.96 parity");
Near(monthly.Months[0].CoolingNeedKilowattHours,30.562588840189076,1e-10,"monthly cooling v0.96 parity");
Near(monthly.AnnualHeatingNeedKilowattHours,768.3468317597783,1e-9,"annual monthly heating v0.96 parity");
Near(monthly.AnnualCoolingNeedKilowattHours,366.7510660822689,1e-9,"annual monthly cooling v0.96 parity");
Throws<NotSupportedException>(()=>Iso52016Monthly.CalculateFromPreprocessedTerms(months.Select((x,i)=>i==0?x with{HasLongUnoccupiedPeriod=true}:x).ToArray()),"long unoccupied fails closed");

// Shared monthly parent-method kernel: the Austrian profile reuses these equations but keeps
// its f_corr outside the ISO owner.
var sharedHeating=Iso52016MonthlyBalanceKernel.CalculateHeating(100,50,.5,3);
Near(sharedHeating.UtilizationFactor,0.9333333333333333,1e-12,"shared monthly heating eta");
Near(sharedHeating.NeedKilowattHours,53.333333333333336,1e-12,"shared monthly heating balance");
var sharedCooling=Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(100,200,2,5);
Near(sharedCooling.UtilizationFactor,0.9841269841269841,1e-12,"shared monthly cooling eta");
Near(sharedCooling.UnadjustedNeedKilowattHours,101.5873015873016,1e-12,"shared monthly cooling Eq101 base");
Near(.8*sharedCooling.UnadjustedNeedKilowattHours,81.26984126984128,1e-12,"ISO aC,red applies only as reduction");
Near(1.4*sharedCooling.UnadjustedNeedKilowattHours,142.22222222222223,1e-12,"NAD f_corr remains separate profile multiplier");

// Phase 7.10 unified thermal-balance facade and Phase 7.11 validation-closure gates.
var monthlyFacade=Iso52016ThermalBalanceFacade.CalculateMonthly("ZT1",months);
Require(monthlyFacade.Method==IVANCALC.Epb.Core.Building.EpbThermalBalanceMethod.Monthly,"thermal balance monthly method");
Require(monthlyFacade.Zones.Count==1&&monthlyFacade.Zones[0].Months.Count==12,"thermal balance monthly 12 rows");
Near(monthlyFacade.AnnualHeatingNeedKilowattHours,monthly.AnnualHeatingNeedKilowattHours,1e-12,"thermal balance monthly facade heating parity");
Near(monthlyFacade.AnnualCoolingNeedKilowattHours,monthly.AnnualCoolingNeedKilowattHours,1e-12,"thermal balance monthly facade cooling parity");
Require(monthlyFacade.Zones[0].Months.All(x=>x.CoolingIntermittencyReductionFactor==.8),"ISO aC,red is explicit in common contract");
Require(monthlyFacade.Zones[0].Months.All(x=>x.NationalCoolingCorrectionFactor is null),"generic ISO facade has no national cooling factor");
var hourlyFacade=Iso52016ThermalBalanceFacade.CalculateHourly(input);
Require(hourlyFacade.Method==IVANCALC.Epb.Core.Building.EpbThermalBalanceMethod.Hourly,"thermal balance hourly method");
Near(hourlyFacade.AnnualHeatingNeedKilowattHours,hourly.AnnualHeatingNeedKilowattHours,1e-12,"hourly facade annual heating parity");
Require(Iso52016ValidationClosure.AllAvailableValidationRoutesClassified,"validation closure classified");
Require(Iso52016ValidationClosure.At2025SharedMonthlyRawReplayPass,"AT2025 shared monthly raw replay gate");
Require(!Iso52016ValidationClosure.FinalClause72PassClaimAllowed,"Clause 7.2 overclaim remains blocked");

// Performance P1 regression: original pre-optimization solver reference values.
// The frozen 48-hour, 20-element fixtures cover heating, cooling, no-load and
// mixed operating periods. Reusing a fixed matrix factorization must not alter
// annual energy, including cases that cross from heating into cooling.
foreach(var (kind, expectedHeat, expectedCool) in new[]{
    ("heating",27.290839219282827d,1.023007498145478d),
    ("cooling",0d,101.00381709806985d),
    ("free",0d,0d),
    ("mixed",10.192969613670027d,34.7488315436345d)})
{
    const int hours=48;
    var outdoors=Enumerable.Range(0,hours).Select(i=>kind=="heating"?0d:kind=="cooling"?39d:kind=="free"?23d:(i%24<12?0d:36d)).ToArray();
    var lower=Enumerable.Repeat(kind=="free"?-100d:20d,hours).ToArray();
    var upper=Enumerable.Repeat(kind=="free"?100d:26d,hours).ToArray();
    var perfBoundary=new Iso52016HourlyBoundaryInput(Enumerable.Repeat(3600d,hours).ToArray(),outdoors,
        outdoors,Enumerable.Repeat(20d,hours).ToArray(),Enumerable.Repeat(200d,hours).ToArray(),lower,upper,
        new Dictionary<string,IReadOnlyList<double>>{{"S",Enumerable.Range(0,hours).Select(i=>i%24>8&&i%24<18?350d:0d).ToArray()}},
        Enumerable.Repeat(1,hours).ToArray());
    var perfZone=new Iso52016ZoneInput("ZT1",500,500000,5,.4,.1,1,1,100000,100000);
    var perfElements=Enumerable.Range(0,12).Select(i=>new Iso52016ElementInput("W"+i,
        Iso52016ElementKind.OpaqueExterior,8,2,null,100000,Iso52016MassDistributionClass.D,
        .6,0,2.5,5.13,20,4.14,.5,"S"))
        .Concat(Enumerable.Range(0,8).Select(i=>new Iso52016ElementInput("WIN"+i,
            Iso52016ElementKind.TransparentExterior,2,null,1.2,0,Iso52016MassDistributionClass.D,
            0,.5,2.5,5.13,20,4.14,.5,"S"))).ToArray();
    var perfInput=new Iso52016HourlySolverInput(perfZone,perfElements,perfBoundary,0,hours,20,Iso52016Standard.Source("6.5"));
    var perf=Iso52016HourlySolver.Calculate(perfInput);
    Near(perf.AnnualHeatingNeedKilowattHours,expectedHeat,1e-7,$"P1 fixed-matrix reference heating {kind}");
    Near(perf.AnnualCoolingNeedKilowattHours,expectedCool,1e-7,$"P1 fixed-matrix reference cooling {kind}");
}

// Performance P1: an interactive controller modifying only internal gains
// MUST reuse the identical coefficient matrix within each hour, yet preserve
// all hourly temperatures and energy (no cross-hour cache, no epsilon matching).
using (var session=EpbExecutionProfiler.Begin("P1-DYNAMIC-MATRIX",EpbProfileMode.Standard))
{
    var withControl=Iso52016HourlySolver.Calculate(input with{
        InteractiveInternalGainsController=new P1IdentityInternalGainsController()
    });
    for(var i=0;i<n;i++)
    {
        Near(withControl.SignedLoadWatts[i],hourly.SignedLoadWatts[i],1e-8,"controlled load numerical parity hour "+i);
        Near(withControl.OperativeTemperatureCelsius[i],hourly.OperativeTemperatureCelsius[i],1e-8,"controlled T numerical parity hour "+i);
    }
    var report=session.Complete();
    Console.WriteLine($"P1 controlled 24-hour matrix: factorizations={report.Counters.GetValueOrDefault("matrix.factorizations_dynamic")}, reuse={report.Counters.GetValueOrDefault("matrix.factorization_reuse_dynamic")}, solves={report.Counters.GetValueOrDefault("matrix.total_solve_calls")}");
    Require(report.Counters.GetValueOrDefault("matrix.factorization_reuse_dynamic")>0,
        "dynamic matrix factorization reuse actually exercised");
    Require(report.Counters.GetValueOrDefault("matrix.factorizations_dynamic")<=n,
        "at most one factorization per unchanged matrix per hour");
}

// Performance P4: run the same solver with the P4 caches disabled and enabled.
// This is an executable equation-parity test, not a comparison of two estimates.
// It alternates duration-independent ventilation/glazing states, solar input,
// internal gains and signed source-owned heat, exercising heating and cooling.
var p4Boundary=boundary with
{
    OutdoorAirTemperatureCelsius=Enumerable.Range(0,n).Select(i=>i%8<4?-6d:39d).ToArray(),
    SupplyAirTemperatureCelsius=Enumerable.Range(0,n).Select(i=>i%8<4?4d:26d).ToArray(),
    VentilationHeatTransferCoefficientWattsPerKelvin=Enumerable.Range(0,n).Select(i=>i%6<3?15d:35d).ToArray(),
    InternalHeatGainsWatts=Enumerable.Range(0,n).Select(i=>i%5<2?80d:500d).ToArray(),
    IncidentSolarIrradianceByOrientationWattsPerSquareMetre=new Dictionary<string,IReadOnlyList<double>>
    {
        ["S"]=Enumerable.Range(0,n).Select(i=>i%8<4?0d:420d).ToArray()
    },
    AdditionalSystemConvectiveHeatWatts=Enumerable.Range(0,n).Select(i=>i%3==0?25d:-5d).ToArray(),
    AdditionalSystemRadiantHeatWatts=Enumerable.Range(0,n).Select(i=>i%4==0?75d:-10d).ToArray(),
};
var p4Window=new Iso52016ElementInput("P4-WIN",Iso52016ElementKind.TransparentExterior,4,null,1.2,0,
    Iso52016MassDistributionClass.D,0,.56,2.5,5.13,20,4.14,.5,"S");
var p4States=Enumerable.Range(0,n).Select(i=>new Iso52016HourlyTransparentState(
    i%8<4?"HIGH_U":"LOW_U",i%8<4?1.4d:0.9d,i%8<4?.52d:.18d,.40d,
    Iso52016Standard.Source("6.5"))).ToArray();
var p4Input=input with
{
    Zone=zone with { HeatingEmissionConvectiveFraction=.55d, CoolingEmissionConvectiveFraction=.20d },
    Elements=new[]{element,p4Window},
    Boundary=p4Boundary,
    DynamicTransparentStatesByElementId=new Dictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>>
    {
        ["P4-WIN"]=p4States
    },
    InteractiveInternalGainsController=new P1IdentityInternalGainsController()
};
Iso52016HourlySolverResult p4Reference;
AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP4MatrixCaches",true);
try
{
    p4Reference=Iso52016HourlySolver.Calculate(p4Input);
}
finally
{
    AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP4MatrixCaches",false);
}
using(var p4Session=EpbExecutionProfiler.Begin("P4-EXACT-MATRIX-PARITY",EpbProfileMode.Standard))
{
    var p4Optimized=Iso52016HourlySolver.Calculate(p4Input);
    for(var i=0;i<n;i++)
    {
        Near(p4Optimized.SignedLoadWatts[i],p4Reference.SignedLoadWatts[i],1e-6,$"P4 HVAC load parity hour {i}");
        Near(p4Optimized.OperativeTemperatureCelsius[i],p4Reference.OperativeTemperatureCelsius[i],1e-8,$"P4 operative-temperature parity hour {i}");
        Near(p4Optimized.AirTemperatureCelsius[i],p4Reference.AirTemperatureCelsius[i],1e-8,$"P4 air-temperature parity hour {i}");
        Near(p4Optimized.MeanRadiantTemperatureCelsius[i],p4Reference.MeanRadiantTemperatureCelsius[i],1e-8,$"P4 radiant-temperature parity hour {i}");
        Near(p4Optimized.FreeFloatingOperativeTemperatureCelsius![i],p4Reference.FreeFloatingOperativeTemperatureCelsius![i],1e-8,$"P4 free-floating parity hour {i}");
    }
    Near(p4Optimized.AnnualHeatingNeedKilowattHours,p4Reference.AnnualHeatingNeedKilowattHours,1e-8,"P4 annual heating parity");
    Near(p4Optimized.AnnualCoolingNeedKilowattHours,p4Reference.AnnualCoolingNeedKilowattHours,1e-8,"P4 annual cooling parity");
    for(var i=0;i<p4Reference.FinalStateSnapshot!.Count;i++)
        Near(p4Optimized.FinalStateSnapshot![i],p4Reference.FinalStateSnapshot![i],1e-8,$"P4 final node-state parity {i}");
    var p4Report=p4Session.Complete();
    Require(p4Report.Counters.GetValueOrDefault("matrix.rhs_only_hvac_solves")>0,
        "P4 RHS-only HVAC solve actually exercised");
    Require(p4Report.Counters.GetValueOrDefault("matrix.factorization_reuse_across_hours")>0,
        "P4 cross-hour bit-identical factorization reuse exercised");
    Require(p4Report.Counters.GetValueOrDefault("matrix.factorizations_dynamic")<n,
        "P4 factorization count decreases under recurring dynamic states");
    Require(p4Report.Counters.GetValueOrDefault("matrix.p41_matrix_assembly_reused")>0,
        "P4.1 avoids dense coefficient-matrix assembly on identical dynamic matrices");
    Console.WriteLine($"P4: rhs-only={p4Report.Counters.GetValueOrDefault("matrix.rhs_only_hvac_solves")}, cross-hour={p4Report.Counters.GetValueOrDefault("matrix.factorization_reuse_across_hours")}, factorizations={p4Report.Counters.GetValueOrDefault("matrix.factorizations_dynamic")}");
}

// P4 production shape: the multizone executor calls Calculate() with ONE hour
// per invocation and passes a persistent per-zone workspace. Validate the
// complete same-hour state and signed loads across repeated invocations.
IReadOnlyList<double>? p4BaselineState=null;
IReadOnlyList<double>? p4WorkspaceState=null;
var p4PersistentWorkspace=new Iso52016HourlySolver.MatrixWorkspace();
using(var p4OneHourSession=EpbExecutionProfiler.Begin("P4-ONE-HOUR-WORKSPACE",EpbProfileMode.Standard))
{
    for(var i=0;i<n;i++)
    {
        var oneBoundary=p4Boundary with
        {
            DurationSeconds=new[]{p4Boundary.DurationSeconds[i]},
            OutdoorAirTemperatureCelsius=new[]{p4Boundary.OutdoorAirTemperatureCelsius[i]},
            SupplyAirTemperatureCelsius=new[]{p4Boundary.SupplyAirTemperatureCelsius[i]},
            VentilationHeatTransferCoefficientWattsPerKelvin=new[]{p4Boundary.VentilationHeatTransferCoefficientWattsPerKelvin[i]},
            InternalHeatGainsWatts=new[]{p4Boundary.InternalHeatGainsWatts[i]},
            HeatingSetpointCelsius=new[]{p4Boundary.HeatingSetpointCelsius[i]},
            CoolingSetpointCelsius=new[]{p4Boundary.CoolingSetpointCelsius[i]},
            IncidentSolarIrradianceByOrientationWattsPerSquareMetre=new Dictionary<string,IReadOnlyList<double>>
            {
                ["S"]=new[]{p4Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre["S"][i]}
            },
            MonthIndexOneBased=new[]{1},
            AdditionalSystemConvectiveHeatWatts=new[]{p4Boundary.AdditionalSystemConvectiveHeatWatts![i]},
            AdditionalSystemRadiantHeatWatts=new[]{p4Boundary.AdditionalSystemRadiantHeatWatts![i]}
        };
        var one=p4Input with
        {
            Boundary=oneBoundary,
            InitializationHours=0,
            AnnualHours=1,
            InitialStateSnapshot=p4BaselineState,
            DynamicTransparentStatesByElementId=new Dictionary<string,IReadOnlyList<Iso52016HourlyTransparentState>>
            {
                ["P4-WIN"]=new[]{p4States[i]}
            }
        };
        Iso52016HourlySolverResult original;
        AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP4MatrixCaches",true);
        try { original=Iso52016HourlySolver.Calculate(one); }
        finally { AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP4MatrixCaches",false); }
        var accelerated=Iso52016HourlySolver.Calculate(one with
        {
            InitialStateSnapshot=p4WorkspaceState,
            MatrixWorkspace=p4PersistentWorkspace
        });
        Near(accelerated.SignedLoadWatts[0],original.SignedLoadWatts[0],1e-6,$"P4 cross-call load hour {i}");
        Near(accelerated.OperativeTemperatureCelsius[0],original.OperativeTemperatureCelsius[0],1e-8,$"P4 cross-call operative hour {i}");
        Near(accelerated.MeanRadiantTemperatureCelsius[0],original.MeanRadiantTemperatureCelsius[0],1e-8,$"P4 cross-call radiant hour {i}");
        Near(original.SignedLoadWatts[0],p4Reference.SignedLoadWatts[i],1e-6,$"P4 sequential-vs-annual reference hour {i}");
        for(var node=0;node<original.FinalStateSnapshot!.Count;node++)
            Near(accelerated.FinalStateSnapshot![node],original.FinalStateSnapshot![node],1e-8,$"P4 cross-call node {node} hour {i}");
        p4BaselineState=original.FinalStateSnapshot;
        p4WorkspaceState=accelerated.FinalStateSnapshot;
    }
    var p4OneHourReport=p4OneHourSession.Complete();
    Require(p4OneHourReport.Counters.GetValueOrDefault("matrix.factorization_reuse_across_hours")>0,
        "P4 shared-zone workspace reuses factorizations across one-hour Calculate invocations");
    Require(p4OneHourReport.Counters.GetValueOrDefault("matrix.rhs_only_hvac_solves")>0,
        "P4 one-hour workspace exercises RHS-only solves");
    Require(p4OneHourReport.Counters.GetValueOrDefault("matrix.p41_matrix_assembly_reused")>0,
        "P4.1 real one-hour executor pattern bypasses full matrix assembly");
}

// P4.1 is independently reversible. Compare the same full coefficient-varying
// fixture against P4-only, not merely against the pre-P4 Gaussian baseline.
AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP41AssemblyReuse",true);
Iso52016HourlySolverResult p41P4Only;
try { p41P4Only=Iso52016HourlySolver.Calculate(p4Input); }
finally { AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP41AssemblyReuse",false); }
using(var p41Session=EpbExecutionProfiler.Begin("P4.1-EXACT-COEFFICIENT-SIGNATURE-PARITY",EpbProfileMode.Standard))
{
    var p41Fast=Iso52016HourlySolver.Calculate(p4Input);
    for(var i=0;i<n;i++)
    {
        Near(p41Fast.SignedLoadWatts[i],p41P4Only.SignedLoadWatts[i],1e-6,$"P4.1 P4-only heat/cool parity {i}");
        Near(p41Fast.OperativeTemperatureCelsius[i],p41P4Only.OperativeTemperatureCelsius[i],1e-8,$"P4.1 P4-only operative parity {i}");
        Near(p41Fast.AirTemperatureCelsius[i],p41P4Only.AirTemperatureCelsius[i],1e-8,$"P4.1 P4-only air parity {i}");
        Near(p41Fast.MeanRadiantTemperatureCelsius[i],p41P4Only.MeanRadiantTemperatureCelsius[i],1e-8,$"P4.1 P4-only radiant parity {i}");
    }
    for(var i=0;i<p41P4Only.FinalStateSnapshot!.Count;i++)
        Near(p41Fast.FinalStateSnapshot![i],p41P4Only.FinalStateSnapshot![i],1e-8,$"P4.1 final thermal node parity {i}");
    var p41Stats=p41Session.Complete();
    Require(p41Stats.Counters.GetValueOrDefault("matrix.p41_matrix_assembly_reused")>0,
        "P4.1 coefficient key finds a repeated combination");
    Console.WriteLine($"P4.1: matrix assembly reused={p41Stats.Counters.GetValueOrDefault("matrix.p41_matrix_assembly_reused")}, factorizations={p41Stats.Counters.GetValueOrDefault("matrix.factorizations_dynamic")}");
}

// Stress cache invalidation for CHANGING static assembly coefficients.
// Reuse the workspace deliberately between different source-defined buildings:
// keys must reject old geometry, surface convection and zone capacitance.
var p41MutationWorkspace=new Iso52016HourlySolver.MatrixWorkspace();
var p41MutationCases=new []
{
    p4Input,
    p4Input with {Zone=p4Input.Zone with {InternalEnvironmentHeatCapacityJoulesPerKelvin=600000d}},
    p4Input with {Elements=new [] {element with {AreaSquareMetres=90d},p4Window}},
    p4Input with {Elements=new [] {element with {InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin=3.1d},p4Window}},
    p4Input with {Boundary=p4Boundary with {VentilationHeatTransferCoefficientWattsPerKelvin=Enumerable.Range(0,n).Select(i=>i%6<3?25d:45d).ToArray()}},
    p4Input,
};
using(var p41MutationSession=EpbExecutionProfiler.Begin("P4.1-VARIABLE-COEFFICIENT-INVALIDATION",EpbProfileMode.Standard))
{
    for(var c=0;c<p41MutationCases.Length;c++)
    {
        var testCase=p41MutationCases[c];
        AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP41AssemblyReuse",true);
        Iso52016HourlySolverResult reference;
        try {reference=Iso52016HourlySolver.Calculate(testCase);}
        finally {AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP41AssemblyReuse",false);}
        var fast=Iso52016HourlySolver.Calculate(testCase with {MatrixWorkspace=p41MutationWorkspace});
        Near(fast.AnnualHeatingNeedKilowattHours,reference.AnnualHeatingNeedKilowattHours,1e-8,$"P4.1 mutation {c} heating");
        Near(fast.AnnualCoolingNeedKilowattHours,reference.AnnualCoolingNeedKilowattHours,1e-8,$"P4.1 mutation {c} cooling");
        for(var h=0;h<n;h++)
        {
            Near(fast.SignedLoadWatts[h],reference.SignedLoadWatts[h],1e-6,$"P4.1 mutation {c} hour {h} HVAC");
            Near(fast.OperativeTemperatureCelsius[h],reference.OperativeTemperatureCelsius[h],1e-8,$"P4.1 mutation {c} hour {h} Toperative");
        }
        for(var node=0;node<reference.FinalStateSnapshot!.Count;node++)
            Near(fast.FinalStateSnapshot![node],reference.FinalStateSnapshot![node],1e-8,$"P4.1 mutation {c} node {node}");
    }
    Require(p41MutationSession.Complete().Counters.GetValueOrDefault("matrix.p41_matrix_assembly_reused")>0,
        "P4.1 coefficient-variant fixture exercises pre-assembly cache hits");
}

// P4.2: exact P4.1 reference with the fast LU/substitution and solar
// RHS lookup switched off. All matrix assembly and control paths remain the
// same; compare complete hourly outputs and the final thermal-node state.
AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP42FastSubstitution",true);
Iso52016HourlySolverResult p42Reference;
try {p42Reference=Iso52016HourlySolver.Calculate(p4Input);}
finally {AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP42FastSubstitution",false);}
using(var p42Session=EpbExecutionProfiler.Begin("P4.2-FAST-SUBSTITUTION-PARITY",EpbProfileMode.Standard))
{
    var p42Fast=Iso52016HourlySolver.Calculate(p4Input);
    Near(p42Fast.AnnualHeatingNeedKilowattHours,p42Reference.AnnualHeatingNeedKilowattHours,1e-8,"P4.2 heating-energy parity");
    Near(p42Fast.AnnualCoolingNeedKilowattHours,p42Reference.AnnualCoolingNeedKilowattHours,1e-8,"P4.2 cooling-energy parity");
    for(var h=0;h<n;h++)
    {
        Near(p42Fast.SignedLoadWatts[h],p42Reference.SignedLoadWatts[h],1e-6,$"P4.2 load hour {h}");
        Near(p42Fast.UnconstrainedRequiredLoadWatts![h],p42Reference.UnconstrainedRequiredLoadWatts![h],1e-6,$"P4.2 required load hour {h}");
        Near(p42Fast.OperativeTemperatureCelsius[h],p42Reference.OperativeTemperatureCelsius[h],1e-8,$"P4.2 operative hour {h}");
        Near(p42Fast.AirTemperatureCelsius[h],p42Reference.AirTemperatureCelsius[h],1e-8,$"P4.2 air hour {h}");
        Near(p42Fast.MeanRadiantTemperatureCelsius[h],p42Reference.MeanRadiantTemperatureCelsius[h],1e-8,$"P4.2 radiant hour {h}");
        Near(p42Fast.FreeFloatingOperativeTemperatureCelsius![h],p42Reference.FreeFloatingOperativeTemperatureCelsius![h],1e-8,$"P4.2 free-floating hour {h}");
    }
    for(var node=0;node<p42Reference.FinalStateSnapshot!.Count;node++)
        Near(p42Fast.FinalStateSnapshot![node],p42Reference.FinalStateSnapshot![node],1e-8,$"P4.2 final node {node}");
    var counters=p42Session.Complete().Counters;
    Require(counters.GetValueOrDefault("matrix.p42_inplace_substitutions")>0,"P4.2 in-place substitution exercised");
    Require(counters.GetValueOrDefault("matrix.p42_preserved_free_rhs_substitutions")>0,"P4.2 preserved free-floating RHS exercised");
}

// P4.2 trial == capped applied load is a bitwise-identical thermal problem.
// This fixture enforces the trial capacity (10 W/m2) as the heating cap.
var p42LimitedInput=input with {
    Zone=zone with {MaximumHeatingPowerWatts=10d*zone.UsefulFloorAreaSquareMetres},
    Boundary=boundary with {
        HeatingSetpointCelsius=Enumerable.Repeat(30d,n).ToArray(),
        CoolingSetpointCelsius=Enumerable.Repeat(45d,n).ToArray()
    }
};
AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP42FastSubstitution",true);
Iso52016HourlySolverResult p42CappedReference;
try {p42CappedReference=Iso52016HourlySolver.Calculate(p42LimitedInput);}
finally {AppContext.SetSwitch("IVANCALC.Epb.Iso52016.DisableP42FastSubstitution",false);}
using(var p42CapSession=EpbExecutionProfiler.Begin("P4.2-IDENTICAL-HVAC-TRIAL-REUSE",EpbProfileMode.Standard))
{
    var fast=Iso52016HourlySolver.Calculate(p42LimitedInput);
    for(var h=0;h<n;h++)
    {
        Near(fast.SignedLoadWatts[h],p42CappedReference.SignedLoadWatts[h],1e-6,$"P4.2 capped HVAC load {h}");
        Near(fast.OperativeTemperatureCelsius[h],p42CappedReference.OperativeTemperatureCelsius[h],1e-8,$"P4.2 capped operative {h}");
    }
    for(var node=0;node<p42CappedReference.FinalStateSnapshot!.Count;node++)
        Near(fast.FinalStateSnapshot![node],p42CappedReference.FinalStateSnapshot![node],1e-8,$"P4.2 capped final node {node}");
    Require(p42CapSession.Complete().Counters.GetValueOrDefault("matrix.p42_identical_hvac_trial_final_reuse")>0,
        "P4.2 exact capped trial/final reuse exercised");
}

Console.WriteLine($"ISO 52016-1 PHASE 7.12 + P1 + P4 + P4.1 + P4.2 PERFORMANCE TESTS PASS: {pass} checks");

internal sealed class P1IdentityInternalGainsController : IIso52016HourlyInternalGainsController
{
    public void BeginSimulation(Iso52016HourlySolverInput input) { }
    public double ResolveInternalHeatGainsWatts(Iso52016HourlyInternalGainsObservation observation)
        => observation.BaseInternalHeatGainsWatts;
    public void CommitStep(Iso52016HourlyInternalGainsObservation finalObservation,double signedLoadWatts) { }
}
