using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;

var tests=new List<(string Name,Action Run)>
{
    ("SIA office exposes source ventilation runtime",TestOfficeRuntime),
    ("runtime schedule preserves source weekday factors",TestExactSourceFactors),
    ("all-zero source ventilation remains unresolved",TestZeroScheduleSuppressed),
    ("monthly modifier applies to ventilation runtime",TestMonthlyModifier),
    ("use-profile runtime scales system design airflow only",TestDesignFlowScaling),
    ("use-profile mode fails closed without resolved factor",TestMissingFactorFailsClosed),
    ("runtime profile does not own fan or heat recovery",TestOwnershipBoundary),
    ("AT-like profile without ventilation runtime retains null factor",TestNoRuntimeProfileBackwardCompatibility),
    ("runtime profile validates 24 factors and unit range",TestValidation),
};
var passed=0;
foreach(var t in tests)
{
    try{t.Run();Console.WriteLine($"PASS {t.Name}");passed++;}
    catch(Exception ex){Console.WriteLine($"FAIL {t.Name}: {ex.Message}");}
}
Console.WriteLine($"{passed}/{tests.Count} PASS");
return passed==tests.Count?0:1;

static void TestOfficeRuntime()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("3.01 Office (Cellular, Group)");
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Standard);
    Require(p.VentilationRuntimeProfile is not null,"office runtime profile missing");
    Require(p.VentilationRuntimeProfile!.Provenance.EvidenceStatus==IVANCALC.Epb.Core.Provenance.EpbSourceEvidenceStatus.ExternalDependency,"provenance must remain ExternalDependency");
    Require(p.VentilationRuntimeProfile.Basis.Contains("Runtime shape only",StringComparison.Ordinal),"runtime-only ownership basis missing");
}

static void TestExactSourceFactors()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("3.01 Office (Cellular, Group)");
    var source=room.Resolve(Sia2024Scenario.Target).SourceVentilation24;
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Target);
    var runtime=p.VentilationRuntimeProfile??throw new InvalidOperationException("runtime missing");
    for(var hour=1;hour<=24;hour++)
        RequireClose(runtime.Factor(EpbOperationalDayType.Weekday,hour),source[hour-1],$"hour {hour}");
}

static void TestZeroScheduleSuppressed()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("12.11 Cold Storage Room");
    foreach(var scenario in Enum.GetValues<Sia2024Scenario>())
    {
        Require(room.Resolve(scenario).SourceVentilation24.All(x=>Math.Abs(x)<1e-12),$"source should be all-zero for {scenario}");
        var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,scenario);
        Require(p.VentilationRuntimeProfile is null,$"all-zero source must not create runtime for {scenario}");
    }
}

static void TestMonthlyModifier()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("4.01 Classroom");
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Standard);
    var july=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2028,7,3,10,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    RequireClose(p.MonthlyModifier(7),0d,"July monthly modifier");
    RequireClose(july.VentilationRuntimeFactor??double.NaN,0d,"July ventilation runtime");
    var june=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2028,6,5,10,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    Require((june.VentilationRuntimeFactor??0d)>0d,"June runtime should remain positive");
}

static void TestDesignFlowScaling()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("4.01 Classroom");
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Standard);
    var state=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2028,6,5,10,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    var factor=state.VentilationRuntimeFactor??throw new InvalidOperationException("runtime factor missing");
    const double design=0.50;
    var system=MechanicalSystem(design,EawVentilationRuntimeControlMode.UseProfileSchedule);
    var result=EawHourlyVentilationRuntimeController.ResolveBase(system,state,100d);
    RequireClose(result.RuntimeFactor,factor,"runtime factor");
    RequireClose(result.OutdoorAirflowCubicMetresPerSecond,design*factor,"actual airflow");
    RequireClose(system.MechanicalOutdoorAirflowCubicMetresPerSecond??double.NaN,design,"design airflow must remain system-owned and unchanged");
}

static void TestMissingFactorFailsClosed()
{
    var system=MechanicalSystem(0.5,EawVentilationRuntimeControlMode.UseProfileSchedule);
    var state=new EpbHourlyOperatingState(new DateOnly(2028,1,3),10,EpbOperationalDayType.Weekday,1d,1d,1d,null,null,null,null,null,20d,26d,null);
    try
    {
        _=EawHourlyVentilationRuntimeController.ResolveBase(system,state,100d);
        throw new InvalidOperationException("expected fail-closed exception");
    }
    catch(InvalidOperationException ex) when(ex.Message.Contains("no ventilation runtime factor",StringComparison.OrdinalIgnoreCase)) { }
}

static void TestOwnershipBoundary()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("3.01 Office (Cellular, Group)");
    var scenario=room.Resolve(Sia2024Scenario.Standard);
    Require(scenario.ScenarioMetadata.ContainsKey("fanPowerReference"),"source metadata should retain fan-power reference");
    Require(scenario.ScenarioMetadata.ContainsKey("heatRecoveryEfficiencyReference"),"source metadata should retain HR reference");
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Standard);
    var runtime=p.VentilationRuntimeProfile??throw new InvalidOperationException("runtime missing");
    var runtimeType=runtime.GetType();
    Require(runtimeType.GetProperty("FanPower") is null,"runtime profile must not own fan power");
    Require(runtimeType.GetProperty("HeatRecoveryEfficiency") is null,"runtime profile must not own heat recovery");
    Require(runtimeType.GetProperty("DesignAirflow") is null,"runtime profile must not own design airflow");
}

static void TestNoRuntimeProfileBackwardCompatibility()
{
    var source=new IVANCALC.Epb.Core.Provenance.EpbSourceReference("TEST",null);
    var day=new EpbHourlyDiversityProfile(Enumerable.Repeat(1d,24).ToArray(),Enumerable.Repeat(1d,24).ToArray(),Enumerable.Repeat(1d,24).ToArray());
    var p=new EpbOccupancyOperatingProfile("TEST","Test",0,24,0,7,24,8760,null,null,null,null,null,null,null,20,26,20,26,null,null,null,null,null,null,null,day,day,source);
    var state=EawHourlyOperatingProfileResolver.MaterializeHour(p,Sample(new DateTimeOffset(2028,1,3,10,0,0,TimeSpan.Zero)),EpbWeatherTimestampMeaning.IntervalStart);
    Require(p.VentilationRuntimeProfile is null,"generic profile should remain without runtime owner");
    Require(state.VentilationRuntimeFactor is null,"materialized factor must remain null");
}

static void TestValidation()
{
    var source=new IVANCALC.Epb.Core.Provenance.EpbSourceReference("TEST",null);
    try
    {
        var bad=new EpbVentilationRuntimeProfile(EpbVentilationRuntimeProfileKind.SourceSchedule,new[]{1d},Enumerable.Repeat(0d,24).ToArray(),"bad",source);
        bad.Validate();
        throw new InvalidOperationException("length validation did not fail");
    }
    catch(ArgumentException) { }
    try
    {
        var vals=Enumerable.Repeat(0d,24).ToArray(); vals[5]=1.2;
        var bad=new EpbVentilationRuntimeProfile(EpbVentilationRuntimeProfileKind.SourceSchedule,vals,Enumerable.Repeat(0d,24).ToArray(),"bad",source);
        bad.Validate();
        throw new InvalidOperationException("range validation did not fail");
    }
    catch(ArgumentOutOfRangeException) { }
}

static EawHourlyZoneSystemOwnership MechanicalSystem(double design,EawVentilationRuntimeControlMode mode)=>new(
    "Z",false,false,false,true,design,null,false,"TEST",Array.Empty<string>(),
    VentilationRuntimeControl:mode,MinimumOccupiedMechanicalFlowFraction:0d,UnoccupiedMechanicalFlowFraction:0d);

static EpbWeatherSample Sample(DateTimeOffset timestamp)=>new(timestamp,10d,0.5,0d,0d,0d,1d);
static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
static void RequireClose(double actual,double expected,string message){if(Math.Abs(actual-expected)>1e-9)throw new InvalidOperationException($"{message}: {actual} != {expected}");}
