using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;

var tests=new List<(string Name,Action Run)>
{
    ("Hallenbad correction overlay is explicit and closes 100 percent",TestHallenbadCorrection),
    ("source library exposes process-load profiles",TestProcessProfileCensus),
    ("restaurant kitchen preserves 190 Wm2 process electricity",TestKitchenProcessReference),
    ("process electricity follows equipment schedule and monthly modifier",TestProcessSchedule),
    ("process electricity is separated from appliance sensible heat",TestProcessNotHeat),
    ("server process load remains 24h source scheduled",TestServerRuntime),
    ("process outdoor air is requirement reference only",TestProcessAirReference),
    ("SIA profile no longer exposes requirement as actual-flow fallback",TestNoLegacyMinimumFlow),
    ("missing actual airflow owner fails closed for SIA requirement",TestNoAirflowOwnerFailsClosed),
    ("installed system still owns design airflow",TestInstalledSystemOwnership),
    ("process and ventilation references remain ExternalDependency",TestProvenance),
    ("reference contracts validate numeric ranges",TestValidation),
};
var passed=0;
foreach(var t in tests)
{
    try{t.Run();Console.WriteLine($"PASS {t.Name}");passed++;}
    catch(Exception ex){Console.WriteLine($"FAIL {t.Name}: {ex.Message}");}
}
Console.WriteLine($"{passed}/{tests.Count} PASS");
return passed==tests.Count?0:1;


static void TestHallenbadCorrection()
{
    var h=Sia2024UserCodeProfileLibrary.ResolveBuildingTemplate("XII Hallenbad");
    RequireClose(h.SourceTotalPercent,95d,"Hallenbad frozen source total");
    RequireClose(h.TotalPercent,100d,"Hallenbad corrected total");
    Require(h.IsCorrected,"Hallenbad correction overlay must be explicit");
    var expected=new Dictionary<string,double>
    {
        ["SIA2024:3.01"]=5d,
        ["SIA2024:11.03"]=60d,
        ["SIA2024:12.01"]=10d,
        ["SIA2024:12.04"]=10d,
        ["SIA2024:12.07"]=5d,
        ["SIA2024:12.08"]=10d,
    };
    Require(h.Entries.Count==expected.Count,"Hallenbad corrected entry count");
    foreach(var e in h.Entries)
    {
        Require(expected.TryGetValue(e.ProfileId,out var pct),$"unexpected Hallenbad entry {e.ProfileId}");
        RequireClose(e.FloorAreaPercent,pct,$"Hallenbad {e.ProfileId}");
    }
    Require(Sia2024UserCodeProfileLibrary.CorrectionSha256=="e69e19c3388778ae198641f47ad71d9b5c23bf341b310b24ef38b01b1a5dccbd","correction SHA");
}

static void TestProcessProfileCensus()
{
    var count=Sia2024UserCodeProfileLibrary.Profiles.Count(x=>x.Resolve(Sia2024Scenario.Standard).ProcessPowerWm2 is >0d);
    Require(count==10,$"expected 10 Standard process profiles, got {count}");
}

static void TestKitchenProcessReference()
{
    var p=Kitchen();
    var process=p.ProcessLoadReference??throw new InvalidOperationException("process reference missing");
    RequireClose(process.ConnectedElectricalPowerWm2,190d,"kitchen process power");
    Require(process.ScheduleKind==EpbProcessLoadScheduleKind.ApplianceSchedule,"process must follow source equipment schedule");
    RequireClose(process.ZoneSensibleHeatGainFraction??double.NaN,0d,"source process heat fraction");
    Require(process.Basis.Contains("excluded from heat_gain_equipment",StringComparison.Ordinal),"source heat-separation basis missing");
}

static void TestProcessSchedule()
{
    var p=Kitchen();
    var state=Hour(p,new DateTimeOffset(2028,1,3,11,0,0,TimeSpan.Zero)); // source hour 12; equipment factor=1, month=.8
    RequireClose(state.ApplianceFactor,0.8d,"appliance factor incl monthly modifier");
    RequireClose(state.ProcessElectricalPowerWm2??double.NaN,152d,"process electrical power");
}

static void TestProcessNotHeat()
{
    var p=Kitchen();
    var state=Hour(p,new DateTimeOffset(2028,1,3,11,0,0,TimeSpan.Zero));
    RequireClose(state.AppliancesGainWm2??double.NaN,8d,"ordinary equipment sensible gain");
    RequireClose(state.ProcessElectricalPowerWm2??double.NaN,152d,"separate process electricity");
    Require((state.AppliancesGainWm2??0d)<(state.ProcessElectricalPowerWm2??0d),"process electricity must not be folded into appliance heat gain");
}

static void TestServerRuntime()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("12.12 Server Room");
    var p=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Standard);
    var process=p.ProcessLoadReference??throw new InvalidOperationException("server process missing");
    RequireClose(process.ConnectedElectricalPowerWm2,150d,"server process connected power");
    var state=Hour(p,new DateTimeOffset(2028,2,5,2,0,0,TimeSpan.Zero));
    RequireClose(state.ProcessElectricalPowerWm2??double.NaN,120d,"server monthly scheduled power");
}

static void TestProcessAirReference()
{
    var p=Kitchen();
    var r=p.VentilationRequirementReference??throw new InvalidOperationException("ventilation requirement reference missing");
    RequireClose(r.NonPersonOutdoorAirLpsM2??0d,0d,"non-person air");
    RequireClose(r.ProcessOutdoorAirLpsM2??double.NaN,80d/3.6d,"process outdoor air");
    Require(r.PersonOutdoorAirLpsM2 is null,"person/CO2 requirement must remain unresolved because source algorithm overwrites it");
}

static void TestNoLegacyMinimumFlow()
{
    var p=Kitchen();
    Require(p.MinimumVentilationRateLpsM2 is null,"SIA requirement reference must not populate generic actual-flow fallback field");
    var state=Hour(p,new DateTimeOffset(2028,1,3,11,0,0,TimeSpan.Zero));
    Require(state.MinimumVentilationRateLpsM2 is null,"hourly state must keep legacy minimum-flow fallback null");
    Require(state.VentilationRequirementReference is not null,"requirement evidence must still be retained");
}

static void TestNoAirflowOwnerFailsClosed()
{
    var state=Hour(Kitchen(),new DateTimeOffset(2028,1,3,11,0,0,TimeSpan.Zero));
    var system=new EawHourlyZoneSystemOwnership("Z",false,false,false,false,null,null,false,"TEST",Array.Empty<string>());
    try
    {
        _=EawHourlyVentilationRuntimeController.ResolveBase(system,state,100d);
        throw new InvalidOperationException("expected requirement-only fail-closed exception");
    }
    catch(InvalidOperationException ex) when(ex.Message.Contains("requirement reference",StringComparison.OrdinalIgnoreCase)&&ex.Message.Contains("actual airflow owner",StringComparison.OrdinalIgnoreCase)) { }
}

static void TestInstalledSystemOwnership()
{
    var state=Hour(Kitchen(),new DateTimeOffset(2028,1,3,11,0,0,TimeSpan.Zero));
    var factor=state.VentilationRuntimeFactor??throw new InvalidOperationException("SIA runtime factor missing");
    const double design=0.75;
    var system=new EawHourlyZoneSystemOwnership("Z",false,false,false,true,design,null,false,"TEST",Array.Empty<string>(),VentilationRuntimeControl:EawVentilationRuntimeControlMode.UseProfileSchedule);
    var result=EawHourlyVentilationRuntimeController.ResolveBase(system,state,100d);
    RequireClose(result.OutdoorAirflowCubicMetresPerSecond,design*factor,"system-owned design airflow");
    RequireClose(system.MechanicalOutdoorAirflowCubicMetresPerSecond??double.NaN,design,"design airflow unchanged");
}

static void TestProvenance()
{
    var p=Kitchen();
    Require(p.ProcessLoadReference?.Provenance.EvidenceStatus==EpbSourceEvidenceStatus.ExternalDependency,"process provenance");
    Require(p.VentilationRequirementReference?.Provenance.EvidenceStatus==EpbSourceEvidenceStatus.ExternalDependency,"vent requirement provenance");
}

static void TestValidation()
{
    var source=new EpbSourceReference("TEST",null);
    try{new EpbProcessLoadReference(-1,EpbProcessLoadScheduleKind.ApplianceSchedule,0,"bad",source).Validate();throw new InvalidOperationException("negative process power accepted");}catch(ArgumentOutOfRangeException){}
    try{new EpbProcessLoadReference(1,EpbProcessLoadScheduleKind.ApplianceSchedule,1.2,"bad",source).Validate();throw new InvalidOperationException("invalid process heat fraction accepted");}catch(ArgumentOutOfRangeException){}
    try{new EpbVentilationRequirementReference(0,-1,null,"bad",source).Validate();throw new InvalidOperationException("negative process airflow accepted");}catch(ArgumentOutOfRangeException){}
}

static EpbOccupancyOperatingProfile Kitchen()
{
    var room=Sia2024UserCodeProfileLibrary.Resolve("6.03 Kitchen for Restaurant");
    return Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,Sia2024Scenario.Standard);
}
static EpbHourlyOperatingState Hour(EpbOccupancyOperatingProfile p,DateTimeOffset timestamp)=>EawHourlyOperatingProfileResolver.MaterializeHour(p,new EpbWeatherSample(timestamp,10d,0.5,0d,0d,0d,1d),EpbWeatherTimestampMeaning.IntervalStart);
static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
static void RequireClose(double actual,double expected,string message){if(Math.Abs(actual-expected)>1e-9)throw new InvalidOperationException($"{message}: {actual} != {expected}");}
