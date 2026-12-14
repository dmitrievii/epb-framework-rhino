using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var tests=new List<(string Name,Action Run)>
{
    ("SIA census and source SHA",TestCensus),
    ("Hallenbad user correction closes mixed-use template",TestMixClosure),
    ("real calendar weekday/weekend",TestRealCalendar),
    ("monthly modifier zeroes school July",TestMonthlyModifier),
    ("leap-day chronology accepted",TestLeapDay),
    ("reduced tau-v raises lighting same hour",TestTauVAdjustment),
    ("shading can activate lighting from zero daylight baseline",TestZeroBaselineActivation),
    ("night does not invent daylight correction",TestNightNoAdjustment),
    ("higher tau-v never reduces source baseline",TestHigherTauVNoReduction),
    ("lighting correction preserves non-lighting gains",TestNonLightingPreserved),
    ("ISO52016 solver exposes same-hour transparent state to lighting",TestSolverSameHourCoupling),
};
var passed=0;
foreach(var t in tests)
{
    try{t.Run();Console.WriteLine($"PASS {t.Name}");passed++;}
    catch(Exception ex){Console.WriteLine($"FAIL {t.Name}: {ex.Message}");}
}
Console.WriteLine($"{passed}/{tests.Count} PASS");
return passed==tests.Count?0:1;

static void TestCensus()
{
    Require(Sia2024UserCodeProfileLibrary.Profiles.Count==45,"expected 45 profiles");
    Require(Sia2024UserCodeProfileLibrary.BuildingTemplates.Count==20,"expected 20 templates");
    Require(Sia2024UserCodeProfileLibrary.SourceSha256=="7f6225ed32a605aaa8244ef484972144665330449e86918df1da62d9a26f6761","source SHA");
}

static void TestMixClosure()
{
    var pool=Sia2024UserCodeProfileLibrary.BuildingTemplates.Single(x=>x.DisplayName.Contains("Hallenbad",StringComparison.OrdinalIgnoreCase));
    RequireClose(pool.SourceTotalPercent,95d,"Hallenbad frozen Python source total");
    RequireClose(pool.TotalPercent,100d,"Hallenbad corrected total");
    Require(pool.IsAreaClosed,"corrected Hallenbad mix must close to 100%");
    Require(pool.IsCorrected,"Hallenbad correction must remain explicit");
    Require(pool.Entries.Any(x=>x.ProfileId=="SIA2024:3.01"&&Math.Abs(x.FloorAreaPercent-5d)<1e-12),"Hallenbad correction must add 5% cellular/group office");
}

static void TestRealCalendar()
{
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(Sia2024UserCodeProfileLibrary.Resolve("3.01 Office (Cellular, Group)"),Sia2024Scenario.Standard);
    var monday=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2026,8,31,9,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    var sunday=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2026,8,30,9,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    Require(monday.DayType==EpbOperationalDayType.Weekday,"Monday must be weekday");
    Require(sunday.DayType==EpbOperationalDayType.Weekend,"Sunday must be weekend");
    Require(monday.OccupancyFactor>sunday.OccupancyFactor,"office weekday occupancy should exceed source-preserving weekend baseline");
}

static void TestMonthlyModifier()
{
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(Sia2024UserCodeProfileLibrary.Resolve("4.01 Classroom"),Sia2024Scenario.Standard);
    var july=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2028,7,3,10,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    RequireClose(p.MonthlyModifier(7),0d,"school July modifier");
    RequireClose(july.OccupancyFactor,0d,"July occupancy");
    RequireClose(july.ApplianceFactor,0d,"July equipment");
    RequireClose(july.LightingFactor,0d,"July lighting");
}

static void TestLeapDay()
{
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(Sia2024UserCodeProfileLibrary.Resolve("1.01 Residential MFH"),Sia2024Scenario.Standard);
    var leap=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2028,2,29,12,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    Require(leap.Date==new DateOnly(2028,2,29),"leap date must be preserved");
    Require(leap.SourceHour1To24==13,"interval-start noon maps to source hour 13");
}

static void TestTauVAdjustment()
{
    var (controller,obs)=ControllerAndObservation(currentTv:0.35,irradiance:300d,baseTotal:1000d,baseLighting:200d,maxLighting:500d,referenceTv:0.70);
    var result=controller.ResolveInternalHeatGainsWatts(obs);
    Require(controller.LastAdjusted,"lower tau-v must adjust");
    Require(controller.LastResolvedFactor>controller.LastBaselineFactor,"factor must rise");
    Require(result>1000d,"total gains must rise through lighting only");
}

static void TestZeroBaselineActivation()
{
    var (controller,obs)=ControllerAndObservation(currentTv:0.35,irradiance:300d,baseTotal:800d,baseLighting:0d,maxLighting:500d,referenceTv:0.70);
    var result=controller.ResolveInternalHeatGainsWatts(obs);
    Require(controller.LastAdjusted,"daylight loss must activate lighting even when source baseline is zero");
    Require(controller.LastResolvedFactor>0d,"lighting factor must become positive");
    Require(result>800d,"lighting heat must be added to non-lighting base");
}

static void TestNightNoAdjustment()
{
    var (controller,obs)=ControllerAndObservation(currentTv:0.20,irradiance:0d,baseTotal:1000d,baseLighting:200d,maxLighting:500d,referenceTv:0.70);
    var result=controller.ResolveInternalHeatGainsWatts(obs);
    RequireClose(result,1000d,"night result");
    Require(!controller.LastAdjusted,"night must retain source baseline");
}

static void TestHigherTauVNoReduction()
{
    var (controller,obs)=ControllerAndObservation(currentTv:0.80,irradiance:300d,baseTotal:1000d,baseLighting:200d,maxLighting:500d,referenceTv:0.70);
    var result=controller.ResolveInternalHeatGainsWatts(obs);
    RequireClose(result,1000d,"higher tau-v result");
    RequireClose(controller.LastResolvedFactor,0.4d,"baseline factor");
}

static void TestNonLightingPreserved()
{
    var (controller,obs)=ControllerAndObservation(currentTv:0.35,irradiance:300d,baseTotal:1000d,baseLighting:200d,maxLighting:500d,referenceTv:0.70);
    var result=controller.ResolveInternalHeatGainsWatts(obs);
    var resolvedLighting=500d*controller.LastResolvedFactor;
    RequireClose(result-resolvedLighting,800d,"people+equipment unchanged");
}


static void TestSolverSameHourCoupling()
{
    var src=new EpbSourceReference("TEST",null,EvidenceStatus:EpbSourceEvidenceStatus.ExternalDependency);
    var control=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.DaylightResponsive,500d,0d,"test",src){ReferenceVisibleTransmittance=0.70};
    var lighting=new EawSiaDaylightResponsiveLightingController(200d,500d,control);
    var shaded=new Iso52016HourlyTransparentState("SHADED",1d,0.20d,0.35d,src);
    var transparent=new FixedTransparentController(new Dictionary<string,Iso52016HourlyTransparentState>{{"WIN",shaded}});
    var e=new Iso52016ElementInput("WIN",Iso52016ElementKind.TransparentExterior,10d,null,1d,0d,Iso52016MassDistributionClass.M,0d,0.50d,2.5d,5d,20d,5d,0.5d,"ORI",Source:src){DaylightTransmittance=0.70};
    var boundary=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{10d},new[]{10d},new[]{0d},new[]{1000d},new[]{20d},new[]{26d},new Dictionary<string,IReadOnlyList<double>>{{"ORI",new[]{300d}}},new[]{1});
    var zone=new Iso52016ZoneInput("Z",20d,200000d,0d,0.4d,0.1d,0.4d,0.4d,100000d,100000d);
    var input=new Iso52016HourlySolverInput(zone,new[]{e},boundary,0,1,20d,src,InteractiveTransparentStateController:transparent,InteractiveInternalGainsController:lighting);
    var result=Iso52016HourlySolver.Calculate(input);
    Require(result.SignedLoadWatts.Count==1,"solver result count");
    Require(lighting.LastAdjusted,"same-hour shaded tau-v must reach lighting controller");
    RequireClose(lighting.LastCurrentVisibleTransmittance??double.NaN,0.35d,"current tau-v");
}

static (EawSiaDaylightResponsiveLightingController Controller,Iso52016HourlyInternalGainsObservation Observation) ControllerAndObservation(double currentTv,double irradiance,double baseTotal,double baseLighting,double maxLighting,double referenceTv)
{
    var src=new EpbSourceReference("TEST",null,EvidenceStatus:EpbSourceEvidenceStatus.ExternalDependency);
    var control=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.DaylightResponsive,500d,0d,"test",src){ReferenceVisibleTransmittance=referenceTv};
    var controller=new EawSiaDaylightResponsiveLightingController(baseLighting,maxLighting,control);
    var e=new Iso52016ElementInput("WIN",Iso52016ElementKind.TransparentExterior,10d,null,1d,0d,Iso52016MassDistributionClass.M,0d,0.5d,2.5d,5d,20d,5d,0.5d,"ORI",Source:src){DaylightTransmittance=0.7};
    var boundary=new Iso52016HourlyBoundaryInput(new[]{3600d},new[]{10d},new[]{10d},new[]{0d},new[]{baseTotal},new[]{20d},new[]{26d},new Dictionary<string,IReadOnlyList<double>>{{"ORI",new[]{irradiance}}},new[]{1});
    var zone=new Iso52016ZoneInput("Z",20d,200000d,0d,0.4d,0.1d,0.4d,0.4d,100000d,100000d);
    var input=new Iso52016HourlySolverInput(zone,new[]{e},boundary,0,1,20d,src);
    controller.BeginSimulation(input);
    var state=new Iso52016HourlyTransparentState("SHADED",1d,0.2d,currentTv,src);
    var obs=new Iso52016HourlyInternalGainsObservation(0,baseTotal,new Iso52016HourlyControlObservation(0,10d,22d,22d,22d,0d),new Dictionary<string,Iso52016HourlyTransparentState>{{"WIN",state}},null,new Dictionary<string,double>{{"ORI",irradiance}});
    return(controller,obs);
}

static EpbWeatherSample Sample(DateTimeOffset timestamp)=>new(timestamp,10d,0.5,0d,0d,0d,1d);
static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
static void RequireClose(double actual,double expected,string message){if(Math.Abs(actual-expected)>1e-9)throw new InvalidOperationException($"{message}: {actual} != {expected}");}

sealed class FixedTransparentController : IIso52016HourlyTransparentStateController
{
    private readonly IReadOnlyDictionary<string,Iso52016HourlyTransparentState> _states;
    public FixedTransparentController(IReadOnlyDictionary<string,Iso52016HourlyTransparentState> states)=>_states=states;
    public void BeginSimulation(Iso52016HourlySolverInput input) { }
    public IReadOnlyDictionary<string,Iso52016HourlyTransparentState> ResolveStates(Iso52016HourlyControlObservation provisionalObservation)=>_states;
    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts) { }
}
