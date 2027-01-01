using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Orchestration;
using T=IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService;

const string scope="OPERATOR_FIXTURE:M01_CAPACITY_SUFFICIENT_NOT_F01_ADMISSION";
var repository=new At2025ClimateDataRepository();
var profiles=new At2025UsageProfileService(repository);
var profile=profiles.Resolve(new UsageProfileId("OFFICE"));
var climateService=new At2025ClimateService(repository);
var rk=climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Reference,67612,750));
var sk=climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Site,67612,750));
var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
var usage=profile.MonthlyUsageDays.ToArray();
var daily=profile.DailyRltHours!.Value;
var ids=new[]{"Z1","Z2","Z3","Z4"};
var zones=ids.Select(id=>new EawUseZone(new ZoneId(id),id,profile.Id,50,150,ConstructionMassClass.Medium,null,true,true)).ToArray();
int checks=0;
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);checks++;}
bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
var negatives=new List<string>();
void Hold(Action a,string expected)
{
    try{a();}
    catch(Exception e) when(e is InvalidOperationException or ArgumentException)
    {
        Check(e.Message.Contains(expected,StringComparison.Ordinal),"wrong hold: "+e.Message);
        negatives.Add(e.Message);return;
    }
    throw new InvalidOperationException("missing hold: "+expected);
}
(EawProject Project,H5057RltDefinition[] Definitions,H5057OperatingPeriodSchedule[] Schedules) Build(
    double ratingA,double ratingB,double recoveryA=.5,double sfpA=1500)
{
    var vents=new List<VentilationDefinition>();var definitions=new List<H5057RltDefinition>();var schedules=new List<H5057OperatingPeriodSchedule>();
    for(int i=0;i<2;i++)
    {
        var owner=i==0?"AHU-A":"AHU-B";var zoneIds=ids.Skip(2*i).Take(2).ToArray();
        var rating=i==0?ratingA:ratingB;var recovery=i==0?recoveryA:.5;
        var start=i==0?6d:8d;
        IReadOnlyList<IReadOnlyList<H5057CavOperatingInterval>> intervals=usage.Select(n=>
            (IReadOnlyList<H5057CavOperatingInterval>)Enumerable.Range(0,(int)n)
            .Select(d=>new H5057CavOperatingInterval(d*24+start,d*24+start+daily)).ToArray()).ToArray();
        var calendar=new H5057CommonCavCalendar(scope+":DECLARED_NORMATIVE_INTERVALS:"+owner,
            zoneIds.Select(z=>new H5057CavBranchCalendar(z,intervals)).ToArray());
        var shared=new H5057SharedFanOwner("RLT:AHU:"+owner,2*rating,zoneIds){CommonCavCalendar=calendar};
        var heater=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,
            H5057AirDistributionLossKind.InsideConditionedZone,1,.95,SourceInputsClosed:true,
            SourceNote:scope+":DECLARED_INDIRECT_HEATER");
        // Test-only declared upstream dHeiz (not a calculated H5056 period).
        // Different monthly shares between owners, identical within each owner.
        var heating=i==0?new double[]{31,28,31,15,0,0,0,0,10,31,30,31}:
            new double[]{31,28,20,10,0,0,0,0,5,20,30,31};
        foreach(var zoneId in zoneIds)
        {
            var id=new VentilationId("AHU:VENT:"+owner+":"+zoneId);
            vents.Add(new VentilationDefinition(id,new[]{new ZoneId(zoneId)},VentilationMode.Mechanical,
                profile.HygienicAirChangePerHour,rating,recovery,false,false,EvidenceType.UserDeclared,
                heatRecoveryMoistureEfficiency:0,mechanicalVentilatedVolumeFraction:1));
            definitions.Add(new H5057RltDefinition(id,H5057SystemKind.ConstantVolumeProcess,
                H5057ConditioningKind.HeatingHumidificationCooling,scope+":DECLARED_PHYSICAL_BRANCH",rating,
                i==0?sfpA:1400,900,Humidifier:H5057HumidifierDefinition.None,
                HeatRecoveryKind:H5057HeatRecoveryKind.Heat,HeatRecoveryFraction:recovery,MoistureRecoveryFraction:0)
                {SharedFanOwner=shared,AirHeating=heater});
            schedules.Add(new H5057OperatingPeriodSchedule(new ZoneId(zoneId),days,usage,heating,true,
                scope+":EXPLICIT_TYPED_DHEIZ_TEST_INPUT_NOT_CALCULATED_H5056").Validate());
        }
    }
    var project=new EawProject(EawProjectSchema.Current,new ProjectId("M01-VENTILATION-OPERATOR"),
        new ProjectMetadata(scope,null,null,new DateTimeOffset(2026,12,14,0,0,0,TimeSpan.Zero)),
        new RegulatoryContext("AT","ST",new NormativeProfileId("AT-OIB6-2025"),"2025",new DateOnly(2026,12,14),
            AssessmentType.NewBuilding,BuildingCategory.NonResidentialBuilding),
        new ClimateLocation("M01",null,750,ClimateRegion.SouthEastSouth,67612),
        new BuildingDefinition("B",200,600,80,1),zones,null,null,null,null,null,vents,null);
    return(project,definitions.ToArray(),schedules.ToArray());
}
H5057RltResult Run((EawProject Project,H5057RltDefinition[] Definitions,H5057OperatingPeriodSchedule[] Schedules) f,ClimateResult climate)
{
    // Fixed supply-temperature characteristic route never consumes building demand.
    // These are test-only unused B8110 placeholders, not ordinary Calculate or native qualification.
    var e=MonthlyValues<EnergyKWh>.Zero;var t=MonthlyValues<TimeConstantHours>.Zero;var g=MonthlyValues<DimensionlessFraction>.Zero;
    var labels=Enumerable.Repeat("NOT_CALCULATED_OPERATOR_FIXTURE",12).ToArray();
    var demandRows=f.Project.UseZones.Select(z=>new ZoneMonthlyDemandResult(z.Id,climate.Basis,
        e,e,e,e,t,t,g,g,g,g,g,g,g,e,e,0,0,labels,labels)).ToArray();
    var demand=new MonthlyDemandResult(BuildingCategory.NonResidentialBuilding,climate.Basis,
        CoolingDemandBalancePolicy.Iso52016Reconciled,Equation95ZeroPolicy.RejectUndefined,e,e,0,0,
        demandRows,new CalculationTrace(Array.Empty<CalculationTraceEntry>()));
    var calc=new H5057RltCalculator();
    return calc.CompletePostBalance(f.Project,f.Definitions,calc.CalculatePreBalance(f.Project,f.Definitions,profiles),
        demand,climate,profiles,f.Schedules);
}
// Reuse the B3 monthly rig with one zero process demand. The heating
// volume alone exceeds the hygienic floor. Night volume is additional.
var vvsInput = new H5057VvsMonthInput(30,20,12,8,10,10,1000,1500,0,200,0,
    20,26,35,17,.5,5000,20,1000,1800,900,.2,.8);
var vvsFlow = H5057VvsMonthlyDiagnostic.EvaluateProcessVolume(vvsInput);
var expectedVolume = 1300*1000/(200*.34*15)*120+20000;
var branchFlow = H5057VvsMonthlyDiagnostic.Evaluate(vvsInput);
Check(Near(branchFlow.IntegratedVolume,expectedVolume+500*80) &&
    Near(branchFlow.CoolingMonthlyAch,vvsFlow.CoolingMonthlyAch) &&
    Near(branchFlow.HeatingMonthlyAch,vvsFlow.HeatingMonthlyAch),
    "coupled operating-flow diagnostic includes the inactive process minimum without changing ACH");
Check(Near(vvsFlow.IntegratedVolume,expectedVolume) &&
    Near(vvsFlow.HeatingFanEnergy+vvsFlow.CoolingFanEnergy,vvsFlow.SupplyEnergy+vvsFlow.ExtractEnergy),
    "Eq66 applies the hygiene floor once across the process periods");
Check(Near(H5057VvsMonthlyDiagnostic.EvaluateProcessVolume(vvsInput with {HeatingDemand=0}).IntegratedVolume,120000),
    "night flow survives a hygiene-limited month");
Check(H5057VvsMonthlyDiagnostic.EvaluateProcessVolume(vvsInput with {DesignFlow=1000}).CapacityLimited,
    "limited VVS retains the shortfall");
var vvsFixture = Build(5000,5000);
var vvsDefinitions = vvsFixture.Definitions.Select(d=>d with {
    SystemKind=H5057SystemKind.VariableVolumeProcess,SharedFanOwner=null,
    DailyRltHoursOverride=16,SourceInputsClosed=true }).ToArray();
var vvsResult = Run((vvsFixture.Project,vvsDefinitions,vvsFixture.Schedules),rk);
var firstVvs = vvsResult.Zones.First();
Check(firstVvs.UsefulHeatingAirRenewal[0]>0 && !firstVvs.SourceInputsClosed &&
    Near(firstVvs.MonthlyFanReceipts[0].IntegratedVolume,
        profile.HygienicAirChangePerHour*firstVvs.EffectiveAirVolumeCubicMetres*profile.DailyUsageHours*usage[0]),
    "postbalance VVS uses climate-corrected LE and hygienic hours without closing an uncoupled prebalance");
H5057RltDefinition[] Group(H5057RltDefinition[] definitions,string owner)=>definitions
    .Where(d=>d.SharedFanOwner!.OwnerKey=="RLT:AHU:"+owner).ToArray();
(H5057CommonFanSettlement.Candidate Fan,H5057CommonAirTreatmentSettlement.Candidate Treatment) Settle(
    (EawProject Project,H5057RltDefinition[] Definitions,H5057OperatingPeriodSchedule[] Schedules) f,H5057RltResult result,string owner)
{
    var d=Group(f.Definitions,owner);var o=d[0].SharedFanOwner!;
    return(H5057CommonFanSettlement.EvaluateSynchronizedCav(o,f.Project,d,result),
        H5057CommonAirTreatmentSettlement.EvaluateSynchronizedDryCav(o,f.Project,d,result,rk,profiles));
}
Check(Near(profile.RltAirChangePerHour!.Value,2)&&Near(daily,14)&&Near(50*.8*2.6*profile.RltAirChangePerHour.Value,208),"frozen OFFICE flow derivation");
var frozen=Build(200,150);var frozenRlt=Run(frozen,rk);
foreach(var owner in new[]{"AHU-A","AHU-B"})
{
    var d=Group(frozen.Definitions,owner);var o=d[0].SharedFanOwner!;
    Check(H5057CommonFanSettlement.EvaluateSynchronizedCav(o,frozen.Project,d,frozenRlt).AnnualKwh>0,"rated fan independently calculable "+owner);
    Hold(()=>H5057CommonAirTreatmentSettlement.EvaluateSynchronizedDryCav(o,frozen.Project,d,frozenRlt,rk,profiles),
        "normative process flow exceeds physical branch rating");
}
var fixture=Build(220,250);var actual=Run(fixture,rk);
var a=Settle(fixture,actual,"AHU-A");var b=Settle(fixture,actual,"AHU-B");
var evidence=new List<object>();
foreach(var owner in new[]{"AHU-A","AHU-B"})
{
    var x=owner=="AHU-A"?a:b;
    Check(x.Fan.Months.Count==12&&x.Treatment.Months.Count==12&&x.Fan.AnnualKwh>0&&
        x.Treatment.AnnualHeatingKwh>0&&x.Treatment.AnnualCoolingKwh>0&&x.Treatment.AnnualSteamUsefulKwh==0,
        "positive new owner results "+owner);
    Check(!x.Fan.SourceInputsClosed&&!x.Treatment.SourceInputsClosed&&!actual.SourceSurfaceClosed,"no statutory source promotion");
    var residuals=Enumerable.Range(0,12).Select(m=>
    {
        var fan=x.Fan.Months[m];var q=x.Treatment.Months[m];
        var fr=fan.SupplyKwh+fan.ExtractKwh-fan.Branches.Sum(y=>y.HeatingKwh+y.CoolingKwh);
        var hr=q.HeatingKwh-q.Branches.Sum(y=>y.HeatingKwh);
        var cr=q.CoolingKwh-q.Branches.Sum(y=>y.CoolingKwh);
        var qr=q.HeatingCorrectionKwh-q.Branches.Sum(y=>y.HeatingCorrectionKwh);
        Check(Near(fr,0)&&Near(hr,0)&&Near(cr,0)&&Near(qr,0),"monthly owner/branch balances");
        return new{Month=m+1,Fan=fr,Heating=hr,Cooling=cr,Correction=qr};
    }).ToArray();
    var handoff=Group(fixture.Definitions,owner).Select(d=>
    {
        var z=actual.Zones.Single(y=>y.VentilationId==d.VentilationId);
        var rows=x.Treatment.Months.Select(m=>m.Branches.Single(y=>y.VentilationId==d.VentilationId.Value)).ToArray();
        var air=H5056AirHeatingCalculator.ResolveSharedNonPosting(z with{
            UsefulHeatingConditioning=new MonthlyValues<EnergyKWh>(rows.Select(y=>y.HeatingKwh)),
            AirHeatingDemandCorrection=new MonthlyValues<EnergyKWh>(rows.Select(y=>y.HeatingCorrectionKwh))},d);
        Check(!air.SourceClosed&&air.DirectSupply.AnnualSum==0,"indirect handoff remains nonposting");
        var r=Enumerable.Range(0,12).Select(m=>air.IndirectSupply[m]-air.UsefulAirHeating[m]-
            air.EmissionLoss[m]-air.DistributionLoss[m]-air.TransferLoss[m]).ToArray();
        Check(r.All(y=>Near(y,0)),"Eq188 correction cancellation; no double counting");
        return new{Zone=z.ZoneId.Value,Ventilation=d.VentilationId.Value,Indirect=air.IndirectSupply.ToArray(),
            Correction=air.AirHeatingCorrection.ToArray(),Recoverable=air.RecoverableLoss.ToArray(),Residuals=r};
    }).ToArray();
    evidence.Add(new{Owner=owner,Fan=x.Fan,Treatment=x.Treatment,Residuals=residuals,IndirectHeating=handoff});
    Console.WriteLine($"{owner}: fan={x.Fan.AnnualKwh:R} kWh heat={x.Treatment.AnnualHeatingKwh:R} kWh cool={x.Treatment.AnnualCoolingKwh:R} kWh");
}
string Fingerprint((H5057CommonFanSettlement.Candidate Fan,H5057CommonAirTreatmentSettlement.Candidate Treatment) x)=>JsonSerializer.Serialize(new{x.Fan,x.Treatment});
var changed=Build(220,250,.60,1600);var changedResult=Run(changed,rk);
var aa=Settle(changed,changedResult,"AHU-A");var bb=Settle(changed,changedResult,"AHU-B");
Check(Fingerprint(b)==Fingerprint(bb)&&aa.Fan.AnnualKwh>a.Fan.AnnualKwh&&
    !Near(aa.Treatment.AnnualHeatingKwh,a.Treatment.AnnualHeatingKwh),"independent owner perturbation");
var reverse=(fixture.Project with{UseZones=fixture.Project.UseZones.Reverse().ToArray(),
    VentilationDefinitions=fixture.Project.VentilationDefinitions.Reverse().ToArray()},
    fixture.Definitions.Reverse().ToArray(),fixture.Schedules.Reverse().ToArray());
var reversed=Run(reverse,rk);
Check(Fingerprint(a)==Fingerprint(Settle(reverse,reversed,"AHU-A"))&&
    Fingerprint(b)==Fingerprint(Settle(reverse,reversed,"AHU-B")),"permutation stable");
var da=Group(fixture.Definitions,"AHU-A");var oa=da[0].SharedFanOwner!;
Hold(()=>H5057CommonFanSettlement.EvaluateSynchronizedCav(oa with{CommonCavCalendar=null},fixture.Project,da,actual),
    "explicit interval rows");
Hold(()=>H5057CommonFanSettlement.EvaluateSynchronizedCav(oa,fixture.Project,new[]{da[0],da[0]},actual),
    "exact disjoint definition roster");
var noSfp=da.Select(d=>d with{SupplySpecificFanPowerWattsPerCubicMetrePerSecond=null}).ToArray();
Hold(()=>H5057CommonFanSettlement.EvaluateSynchronizedCav(oa,fixture.Project,noSfp,actual),"missing common fan SFP");
var badPeriod=actual with{OperatingPeriods=actual.OperatingPeriods.Select(p=>p.ZoneId.Value=="Z1"?p with{SourceInputsClosed=false}:p).ToArray()};
Hold(()=>H5057CommonFanSettlement.EvaluateSynchronizedCav(oa,fixture.Project,da,badPeriod),"typed H5056 operating period");
var badFan=actual with{Zones=actual.Zones.Select(z=>z.ZoneId.Value=="Z1"?z with{
    MonthlyFanReceipts=z.MonthlyFanReceipts.Select((m,i)=>i==0?m with{SupplyEnergy=m.SupplyEnergy+1}:m).ToArray()}:z).ToArray()};
Hold(()=>H5057CommonFanSettlement.EvaluateSynchronizedCav(oa,fixture.Project,da,badFan),"branch rated fan receipt inconsistent");
var badCalendar=oa.CommonCavCalendar! with{Branches=oa.CommonCavCalendar!.Branches.Select((z,i)=>i==0?z:z with{
    Months=z.Months.Select(m=>(IReadOnlyList<H5057CavOperatingInterval>)m.Select(t=>new H5057CavOperatingInterval(t.StartHour+1,t.EndHour+1)).ToArray()).ToArray()}).ToArray()};
var asyncOwner=oa with{CommonCavCalendar=badCalendar};
var asyncDefs=da.Select(d=>d with{SharedFanOwner=asyncOwner}).ToArray();
Hold(()=>H5057CommonFanSettlement.EvaluateSynchronizedCav(asyncOwner,fixture.Project,asyncDefs,actual),"common CAV duration");
var site=Run(fixture,sk);
Check(H5057CommonFanSettlement.EvaluateSynchronizedCav(oa,fixture.Project,da,site).AnnualKwh>0,
    "independent native site climate fan calculation");
Hold(()=>H5057CommonAirTreatmentSettlement.EvaluateSynchronizedDryCav(oa,fixture.Project,da,site,sk,profiles),
    "site common treatment Eq.99");
Check(!rk.MonthlyOutdoorTemperatureCelsius.ToArray().SequenceEqual(sk.MonthlyOutdoorTemperatureCelsius.ToArray()),"RK/SK native climate sources distinct");
// R1 real normative duration/flow/total fan quantities. No invented dHeiz is used here.
// The monthly equivalent interval placement is explicitly declared by the synchronized test owner.
var r1=Build(250,220);
var r1Evidence=new List<object>();
foreach(var owner in new[]{"AHU-A","AHU-B"})
{
    var defs=Group(r1.Definitions,owner);var original=defs[0].SharedFanOwner!;
    var calendar=H5057SynchronizedNormativeCav.BuildDeclaredSynchronizedCalendar(r1.Project,profiles,original.ZoneIds,
        "M01-R1:DECLARED_COINCIDENT_MONTHLY_EQUIVALENT:"+owner,owner=="AHU-A"?6:8);
    var physical=original with{CommonCavCalendar=calendar};
    defs=defs.Select(d=>d with{SharedFanOwner=physical}).ToArray();
    var q=H5057SynchronizedNormativeCav.Evaluate(physical,r1.Project,profiles,defs);
    Check(Near(q.AnnualHours,3766)&&Near(q.AnnualAirVolume,416*3766)&&q.Months.Count==12,"R1 exact OFFICE annual calendar and airflow");
    Check(string.Equals(q.HumidityRequirement,"withTolerance",StringComparison.OrdinalIgnoreCase)&&
        q.TreatmentBlockers.Contains("OFFICE_WITH_TOLERANCE_NO_INSTALLED_HUMIDIFIER_TABLE4_UNSUPPORTED"),"preserve OFFICE humidity and exact missing characteristic");
    var rating=owner=="AHU-A"?250:220;
    var sfp=owner=="AHU-A"?1500:1400;
    var expectedFan=2.0*rating*(sfp+900)/3600000.0*3766;
    var independentlyExpected=owner=="AHU-A"?1255.3333333333333:1058.6644444444444;
    Check(Near(expectedFan,independentlyExpected)&&Near(q.AnnualFanKwh,expectedFan),
        $"R1 rated physical fan electricity: actual={q.AnnualFanKwh:R}, expected={independentlyExpected:R}");
    foreach(var m in q.Months)
    {
        Check(Near(m.RuntimeHours,daily*usage[m.Index])&&m.Branches.Count==2&&
            m.Branches.All(b=>Near(b.NormativeFlow,208)&&Near(b.RatedFlow,rating))&&
            Near(m.AirVolume,m.Branches.Sum(b=>b.AirVolume))&&Near(m.SupplyKwh,m.Branches.Sum(b=>b.SupplyKwh))&&
            Near(m.ExtractKwh,m.Branches.Sum(b=>b.ExtractKwh)),"R1 monthly owner/branch quantities");
    }
    var old=Group(frozen.Definitions,owner);
    Hold(()=>H5057SynchronizedNormativeCav.Evaluate(old[0].SharedFanOwner!,frozen.Project,profiles,old),"normative process flow exceeds");
    r1Evidence.Add(new{Owner=owner,Calendar=calendar,Quantities=q});
    Console.WriteLine($"R1 {owner}: runtime={q.AnnualHours:R} h volume={q.AnnualAirVolume:R} m3 fan={q.AnnualFanKwh:R} kWh; treatment HOLD.");
}
foreach(var support in new[]{0.0,.45,.60,.75,.90})
{
    Hold(()=>H5057NormativeDefaults.ResolveProcessVariant(H5057HumidityRequirement.WithTolerance,H5057HumidifierKind.None,
        support==0?H5057HeatRecoveryKind.None:H5057HeatRecoveryKind.Heat,support),"humidity requirement requires an H 5057 humidifier type");
}
Hold(()=>new H5057HumidifierDefinition(H5057HumidifierKind.None,H5057HumidityRequirement.WithTolerance).Validate(),"Humidity requirement requires a humidifier topology");
var emptyOwner=new IVANCALC.Eaw.Orchestration.H5057OwnerMonthlyHandoff.Owner("empty",null,null,[]);
var emptyReceipt=new IVANCALC.Eaw.Orchestration.H5057OwnerMonthlyHandoff.Receipt(ClimateBasis.Reference,[]);
Check(!emptyOwner.SourceClosed&&!emptyReceipt.SourceClosed,"empty owner or receipt cannot close");
Directory.CreateDirectory(args[1]);
File.WriteAllText(Path.Combine(args[1],"M01-R1-normative-cav-evidence.json"),JsonSerializer.Serialize(new{
    Scope="M01-R1: NORMATIVE MONTHLY DURATION/FLOW/FAN QUANTITIES ONLY",Owners=r1Evidence,
    ReferenceOutdoor=rk.MonthlyOutdoorTemperatureCelsius.ToArray(),SiteOutdoor=sk.MonthlyOutdoorTemperatureCelsius.ToArray(),
    ClimateTreatmentCalculated=false,ActualH5056PeriodCalculated=false,SourceClosed=false,StatutoryAdmission=false,
    Blockers=new[]{"TABLE4_OFFICE_WITH_TOLERANCE_DRY_UNSUPPORTED","H5056_ACTUAL_DHEIZ_NOT_EXERCISED","COMMON_SITE_TREATMENT_EQ99_103"}},new JsonSerializerOptions{WriteIndented=true}));
Directory.CreateDirectory(args[1]);
// R2: installed electric steam with authoritative OFFICE requirement; old dry R1
// remains a negative. Use a climate-specific calculated H5056 period, not the R1
// manually supplied dHeiz. Thermal inputs below are explicitly synthetic operator
// boundary inputs, not the ordinary M01 building envelope or final DHW balance.
var r2=Build(250,220);
var r2Defs=r2.Definitions.Select(d=>d with{
    SourceId="M01-R2:DECLARED_TYPED_ELECTRIC_STEAM_OPERATOR:"+d.VentilationId.Value,
    Humidifier=new H5057HumidifierDefinition(H5057HumidifierKind.Steam,H5057HumidityRequirement.WithTolerance,
        HumiditySetpointGramsPerKilogram:8,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true,
        SourceNote:"M01-R2 explicit installed electric steam test topology")}).ToArray();
Check(H5057NormativeDefaults.ResolveProcessVariant(H5057HumidityRequirement.WithTolerance,H5057HumidifierKind.Steam,H5057HeatRecoveryKind.Heat,.45)==25&&
    H5057NormativeDefaults.ResolveProcessVariant(H5057HumidityRequirement.WithTolerance,H5057HumidifierKind.Steam,H5057HeatRecoveryKind.Heat,.60)==26,
    "R2 normative Table4 support variants 25/26");
MonthlyDemandResult R2Demand(ClimateResult climate)
{
    var t=new MonthlyValues<TimeConstantHours>(days.Select(_=>30d));
    var param=new MonthlyValues<DimensionlessFraction>(days.Select(_=>3d));
    var loss=new MonthlyValues<EnergyKWh>(days.Select((d,m)=>0.06*d*24*(profile.HeatingSetpointCelsius-climate.MonthlyOutdoorTemperatureCelsius[m])));
    var lossC=new MonthlyValues<EnergyKWh>(days.Select((d,m)=>0.06*d*24*(profile.CoolingSetpointCelsius!.Value-climate.MonthlyOutdoorTemperatureCelsius[m])));
    // Declared operator-only conductance and gains exercise both heating and cooling periods in SK.
    var gains=new MonthlyValues<EnergyKWh>(days.Select(_=>350d));
    var gainsC=new MonthlyValues<EnergyKWh>(days.Select(_=>350d));
    var gamma=new MonthlyValues<DimensionlessFraction>(days.Select((_,m)=>gains[m]/loss[m]));
    var gammaC=new MonthlyValues<DimensionlessFraction>(days.Select((_,m)=>gainsC[m]/lossC[m]));
    var h=days.Select((_,m)=>IVANCALC.Epb.Iso52016.Iso52016MonthlyBalanceKernel.CalculateHeating(
        loss[m],gains[m],gamma[m],3,IVANCALC.Epb.Iso52016.Iso52016MonthlyBalanceKernel.HeatingGammaZeroPolicy.RejectUndefined,1e-12)).ToArray();
    var c=days.Select((_,m)=>IVANCALC.Epb.Iso52016.Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(
        lossC[m],gainsC[m],gammaC[m],3,1e-12)).ToArray();
    var qh=new MonthlyValues<EnergyKWh>(h.Select(x=>x.NeedKilowattHours));
    // Explicit synthetic cooling demand input to the H5057 boundary; not calibrated B8110 f_corr.
    var qc=new MonthlyValues<EnergyKWh>(c.Select((x,m)=>x.IsZeroDemandBranch?0:Math.Max(0,gainsC[m]-x.UtilizationFactor*lossC[m])));
    var etah=new MonthlyValues<DimensionlessFraction>(h.Select(x=>x.UtilizationFactor));
    var etac=new MonthlyValues<DimensionlessFraction>(c.Select(x=>x.UtilizationFactor));
    var unit=new MonthlyValues<DimensionlessFraction>(days.Select(_=>1d));
    var labels=Enumerable.Repeat("SYNTHETIC_CLIMATE_SPECIFIC_OPERATOR_BOUNDARY",12).ToArray();
    var rz=r2.Project.UseZones.Select(z=>new ZoneMonthlyDemandResult(z.Id,climate.Basis,
        loss,lossC,gains,gainsC,t,t,gamma,gammaC,param,param,etah,etac,unit,qh,qc,qh.AnnualSum,qc.AnnualSum,labels,labels)).ToArray();
    var qhs=new MonthlyValues<EnergyKWh>(qh.ToArray().Select(v=>v*rz.Length));var qcs=new MonthlyValues<EnergyKWh>(qc.ToArray().Select(v=>v*rz.Length));
    return new(BuildingCategory.NonResidentialBuilding,climate.Basis,CoolingDemandBalancePolicy.Iso52016Reconciled,
        Equation95ZeroPolicy.RejectUndefined,qhs,qcs,qhs.AnnualSum,qcs.AnnualSum,rz,new CalculationTrace(Array.Empty<CalculationTraceEntry>()));
}
// Explicit physical owner graph for the cross-package operator qualification.
// This is not the ordinary M01 graph or a statutory calculation.
EawTechnicalSystemModel AirOwnerGraph()
{
    EawEnergyPort Port(string id,string owner,EawEnergyPortDirection direction,T service,EawTransferMedium medium)=>
        new(id,owner,direction,EawEnergyDomain.Thermal,EawEnergyPortRole.UsefulService,service,medium,SourceId:scope);
    var generators=new List<EawGeneratorUnit>();var circuits=new List<EawDistributionCircuit>();
    var emissions=new List<EawEmissionSystem>();var assignments=new List<EawZoneEmissionAssignment>();
    var plants=new List<EawPlant>();var links=new List<EawSystemConnection>();
    foreach(var service in new[]{T.AirHeating,T.AirCooling})
    {
        var generator=service==T.AirHeating?"HOT":"COLD";
        generators.Add(new(generator,"TEST.PHYSICAL_OWNER",service,
            [Port(generator+":OUT",generator,EawEnergyPortDirection.Output,service,EawTransferMedium.Water)],
            [new(service,generator+":OUT",20)],scope));
        var memberIds=new List<string>();
        foreach(var owner in new[]{"AHU-A","AHU-B"})
        {
            var circuit=generator+":"+owner;
            circuits.Add(new(circuit,"AHU.WATER_TO_AIR_COIL",service,EawTransferMedium.Water,
                [Port(circuit+":IN",circuit,EawEnergyPortDirection.Input,service,EawTransferMedium.Water),
                 Port(circuit+":OUT",circuit,EawEnergyPortDirection.Output,service,EawTransferMedium.Air)],
                null,null,EawThermalQualityClass.Unspecified,null,owner,scope));
            memberIds.Add(circuit);
            links.Add(new("LINK:"+circuit,generator+":OUT",circuit+":IN",service,scope));
            foreach(var d in Group(r2Defs,owner))
            {
                var zone=r2.Project.VentilationDefinitions.Single(x=>x.Id==d.VentilationId).ZoneIds.Single();
                var emitter=circuit+":"+zone.Value;
                emissions.Add(new(emitter,"TEST.AIR_EMISSION",service,EawEmissionSupplyMode.AirSystem,
                    [Port(emitter+":IN",emitter,EawEnergyPortDirection.Input,service,EawTransferMedium.Air)],scope));
                assignments.Add(new(zone,emitter,service,EawEmissionAllocationMode.FullService,null,null,scope));
                links.Add(new("LINK:"+emitter,circuit+":OUT",emitter+":IN",service,scope));
            }
        }
        plants.Add(new(generator+":PLANT","TEST.PLANT",service,[generator],[],memberIds,null,scope));
    }
    return new("1",emissions,assignments,circuits,generators,[],plants,links,[],scope);
}
var ownerGraph=AirOwnerGraph();
var r2Evidence=new List<object>();
foreach(var climate in new[]{rk,sk})
{
    var demand=R2Demand(climate);
    var periods=new H5056HeatingPeriodCalculator().Calculate(r2.Project,null,demand,climate);
    Check(periods.Zones.Count==4&&periods.Zones.All(x=>x.ExecutableHeatingPeriodClosed&&x.ClimateBasis==climate.Basis),
        "R2 calculated native H5056 period "+climate.Basis);
    Check(periods.Zones.All(z=>z.MonthlyHeatingDays!.Sum()>0&&z.MonthlyHeatingDays!.Sum()<days.Sum()),
        "R2 computed heating and cooling periods both exercised "+climate.Basis);
    var schedules=periods.Zones.Select(z=>new H5057OperatingPeriodSchedule(z.ZoneId,days,usage,z.MonthlyHeatingDays!,
        z.HeatingDaysSourceClosed,"R2 computed Eq59–63 from synthetic thermal boundary: "+z.SourceNote).Validate()).ToArray();
    var calc=new H5057RltCalculator();
    H5057RltResult Execute(H5057RltDefinition[] defs)=>calc.CompletePostBalance(r2.Project,defs,
        calc.CalculatePreBalance(r2.Project,defs,profiles),demand,climate,profiles,schedules);
    var actualDefs=r2Defs.Select(d=>d with{UseLoadResolvedKvsCharacteristics=true,UseCatalogSiteClimateConversion=true}).ToArray();
    var actualWet=Execute(actualDefs);
    Check(!actualWet.SourceSurfaceClosed&&actualWet.Zones.All(z=>!z.SourceInputsClosed),"R2 shared results remain nonposting");
    // Fresh source-bound component path, using exactly the calculated H5056 periods.
    // The test thermal boundary is synthetic; this does not certify M01 or H5050.
    var freshPre=calc.CalculatePreBalance(r2.Project,actualDefs,profiles);
    var sourceBound=calc.CompleteSynchronizedSteamPostBalance(r2.Project,actualDefs,freshPre,demand,climate,profiles,periods);
    Check(sourceBound.Climate==climate.Basis&&sourceBound.Result.IsCalculated&&sourceBound.Result.SourceSurfaceClosed&&
        sourceBound.Result.Zones.All(z=>z.SourceInputsClosed)&&sourceBound.Definitions.All(d=>d.SourceInputsClosed)&&
        !sourceBound.StatutoryAdmission&&!sourceBound.Result.H5057_2NumericallyAccepted&&actualDefs.All(d=>!d.SourceInputsClosed),
        "R2 fresh owner-reconciled air-side component source "+climate.Basis);
    Check(sourceBound.Result.Zones.All(z=>{
        var d=actualDefs.Single(x=>x.VentilationId==z.VentilationId);
        var fan=actualWet.SharedFanCandidates!.Single(x=>x.OwnerKey==d.SharedFanOwner!.OwnerKey);
        var wet=actualWet.SharedTreatmentCandidates!.Single(x=>x.OwnerKey==d.SharedFanOwner!.OwnerKey);
        return Enumerable.Range(0,12).All(m=>{
            var f=fan.Months[m].Branches.Single(x=>x.VentilationId==z.VentilationId.Value);
            var t=wet.Months[m].Branches.Single(x=>x.VentilationId==z.VentilationId.Value);
            return Near(z.FanFinalEnergyHeating[m],f.HeatingKwh)&&Near(z.FanFinalEnergyCooling[m],f.CoolingKwh)&&
                Near(z.UsefulHeatingConditioning[m],t.HeatingKwh)&&Near(z.UsefulCoolingConditioning[m],t.CoolingKwh)&&
                Near(z.UsefulHumidification[m],t.SteamUsefulKwh)&&Near(z.AirHeatingDemandCorrection[m],t.HeatingCorrectionKwh);
        });
    }),"R2 fresh source-bound branch/owner numerical parity "+climate.Basis);
    var request=new EawCalculationRequest(r2.Project,climate.Basis,null,null,null,null,
        EawCalculationPolicies.Production(default),rltDefinitions:actualDefs){GroupedCanonicalGraph=ownerGraph};
    EawOrchestrationResult AirState(EawCalculationRequest req,ClimateResult climateRow)=>new(){
        Request=req,EffectiveProject=r2.Project,Climate=climateRow,MonthlyDemand=demand,H5056HeatingPeriods=periods,H5057Rlt=freshPre};
    var state=AirState(request,climate);
    var handoff=H5057OwnerMonthlyHandoff.BindCalculatedSynchronizedSteam(state,sourceBound);
    Check(handoff.SourceClosed&&!handoff.StatutoryAdmission&&handoff.Owners.Count==2&&
        handoff.Owners.All(o=>o.HeatingGeneratorId=="HOT"&&o.CoolingGeneratorId=="COLD"&&o.Branches.Count==2&&
            o.Branches.All(b=>b.AirHeating is {SourceClosed:true}&&b.UsefulSteam!.AnnualSum>0))&&
        ReferenceEquals(state.H5057Rlt,sourceBound.Result)&&ReferenceEquals(state.AhuMonthlyHandoff,handoff),
        "R2 H5057 to actual graph-bound H5056 indirect-air handoff "+climate.Basis);
    Check(Near(handoff.Owners.SelectMany(o=>o.Branches).Sum(b=>b.HeatingFan!.AnnualSum+b.CoolingFan!.AnnualSum),
        sourceBound.Result.FanFinalEnergyHeating.AnnualSum+sourceBound.Result.FanFinalEnergyCooling.AnnualSum),
        "R2 graph-bound fan allocation conserved "+climate.Basis);
    Hold(()=>H5057OwnerMonthlyHandoff.BindCalculatedSynchronizedSteam(state,sourceBound),"already settled");
    Hold(()=>H5057OwnerMonthlyHandoff.BindCalculatedSynchronizedSteam(AirState(request,climate.Basis==ClimateBasis.Site?rk:sk),sourceBound),"different");
    var legacy=H5057OwnerMonthlyHandoff.Calculate(request with{RltDefinitions=sourceBound.Definitions},sourceBound.Result);
    Check(!legacy.SourceClosed,"closed flags alone cannot authorize a shared graph handoff");
    var absentGraph=AirState(request with{GroupedCanonicalGraph=null},climate);
    Hold(()=>H5057OwnerMonthlyHandoff.BindCalculatedSynchronizedSteam(absentGraph,sourceBound),"Canonical graph required");
    Check(absentGraph.AhuMonthlyHandoff is null&&ReferenceEquals(absentGraph.H5057Rlt,freshPre),
        "failed graph binding cannot mutate calculated state");
    Hold(()=>calc.CompleteSynchronizedSteamPostBalance(r2.Project,actualDefs,actualWet,demand,climate,profiles,periods),"original prebalance");
    Hold(()=>calc.CompleteSynchronizedSteamPostBalance(r2.Project,actualDefs.Take(3).ToArray(),freshPre,demand,climate,profiles,periods),"roster");
    Hold(()=>calc.CompleteSynchronizedSteamPostBalance(r2.Project,actualDefs,freshPre,demand,climate,profiles,
        periods with{Zones=periods.Zones.Select((z,i)=>i==0?z with{HeatingDaysSourceClosed=false}:z).ToArray()}),"native");

    var ownerEvidence=new List<object>();
    foreach(var owner in new[]{"AHU-A","AHU-B"})
    {
        var ds=Group(actualDefs,owner);var o=ds[0].SharedFanOwner!;
        var fan=H5057CommonFanSettlement.EvaluateSynchronizedCav(o,r2.Project,ds,actualWet);
        Check(Near(fan.AnnualKwh,owner=="AHU-A"?1255.3333333333333:1058.6644444444444),"R2 native climate fan conservation");
        var wet=actualWet.SharedTreatmentCandidates?.SingleOrDefault(x=>x.OwnerKey==o.OwnerKey);
        // Both independently resolved actual climates must now produce positive treatment.
        Check(wet is not null,"R2 actual climate treatment "+climate.Basis+": "+string.Join(";",actualWet.Diagnostics.Where(x=>x.ObjectId==o.OwnerKey).Select(x=>x.Message)));
        if(wet is not null)
        {
            Check(wet.Months.Count==12&&wet.AnnualHeatingKwh>0&&wet.AnnualCoolingKwh>0&&wet.AnnualSteamUsefulKwh>0&&!wet.SourceInputsClosed,
                "R2 positive actual climate wet treatment");
            Check(wet.Months.All(m=>Near(m.HeatingKwh,m.Branches.Sum(b=>b.HeatingKwh))&&Near(m.CoolingKwh,m.Branches.Sum(b=>b.CoolingKwh))&&
                Near(m.SteamUsefulKwh,m.Branches.Sum(b=>b.SteamUsefulKwh))&&Near(m.HeatingCorrectionKwh,m.Branches.Sum(b=>b.HeatingCorrectionKwh))),
                "R2 wet owner/branch treatment conservation");
        }
        if(climate.Basis==ClimateBasis.Reference)
        {
            foreach(var m in new[]{6,7})
            {
                var gh=m==6?-833.28:-416.64;
                var gc=m==6?3407.6150639382045:2946.0947365909947;
                Check(wet!.Months[m].HeatingKwh==0&&wet.Months[m].SteamUsefulKwh==0&&wet.Months[m].HeatingCorrectionKwh==0&&wet.Months[m].CoolingKwh>0,
                    "R2 signed RK summer cooling-only owner");
                foreach(var z in actualWet.Zones.Where(z=>ds.Any(d=>d.VentilationId==z.VentilationId)))
                {
                    var signedClimate=z.SiteCharacteristicCandidates[m];
                    Check(Near(signedClimate.HeatingDegreeHours,gh)&&Near(signedClimate.CoolingDegreeHours,gc)&&signedClimate.SiteHeatingEnergy==0&&signedClimate.SiteSteamEnergy==0&&
                        signedClimate.SiteCoolingEnergy>0&&z.KvsTemperatureReceipts[m] is not null,
                        "R2 signed RK branch Eq102/103 and independently calculated KVS");
                }
            }
        }
        else
        {
            Check(Near(wet!.AnnualHeatingKwh,owner=="AHU-A"?5860.561112176059:5957.839762123942)&&
                Near(wet.AnnualCoolingKwh,owner=="AHU-A"?171.515937267488:175.621736358795)&&
                Near(wet.AnnualSteamUsefulKwh,1882.214067383513)&&Near(wet.AnnualHeatingCorrectionKwh,1519.44526916),
                "R2 HF1 SK frozen numerical comparator unchanged");
        }
        // Preserve the actual degree-hour and supply-temperature receipts even for held months.
        var diag=actualWet.Diagnostics.Where(x=>x.ObjectId==o.OwnerKey).ToArray();
        ownerEvidence.Add(new{Owner=owner,Fan=fan,Treatment=wet,Diagnostics=diag,
            Branches=actualWet.Zones.Where(z=>ds.Any(d=>d.VentilationId==z.VentilationId)).Select(z=>new{
                z.ZoneId,z.SiteCharacteristicCandidates,z.KvsTemperatureReceipts,z.CoolingCharacteristicReceipts,z.CoverageNote})});
        Console.WriteLine($"R2 {climate.Basis} {owner}: fan={fan.AnnualKwh:R}, treatment={(wet is null?string.Join(";",diag.Select(x=>x.Message)):$"heat={wet.AnnualHeatingKwh:R} cooling={wet.AnnualCoolingKwh:R} steam={wet.AnnualSteamUsefulKwh:R}")}");
    }
    if(climate.Basis==ClimateBasis.Reference)
    {
        var native=actualWet.OperatingPeriods.Single(x=>x.ZoneId==zones[0].Id);
        var nativeH=periods.Zones.Single(x=>x.ZoneId==zones[0].Id);
        var building=demand.Zones.Single(x=>x.ZoneId==zones[0].Id);
        const int july=6;
        var outdoor=climate.MonthlyOutdoorTemperatureCelsius[july];
        H5057SiteCharacteristicReceipt Signed(double heat=0,double cool=100,double steam=0,double correction=0,
            H5057ZoneOperatingPeriodResult? r=null,H5056ZoneHeatingPeriodResult? h=null,ZoneMonthlyDemandResult? b=null)
            => H5057SignedCoolingClimate.Evaluate(july,20,outdoor,31,heat,cool,steam,correction,r??native,h??nativeH,b??building,climate.Basis);
        var ok=Signed();
        Check(Near(ok.CoolingDegreeHours,3407.6150639382045)&&Near(ok.SiteCoolingEnergy!.Value,100*3407.6150639382045/1954)&&ok.SiteHeatingEnergy==0,
            "signed Eq103 independent July polynomial and Table5 ratio");
        Check(H5057EquationKernel.SiteCharacteristicCandidate(july,20,outdoor,31,0,100,0).SiteCoolingEnergy is null,"general negative Gh guard unchanged");
        Hold(()=>H5057EquationKernel.CoolingDegreeHoursFromHeatingDegreeHours(-1),"heatingDegreeHours");
        Check(Signed(heat:1).SiteCoolingEnergy is null&&Signed(steam:1).SiteCoolingEnergy is null&&Signed(correction:1).SiteCoolingEnergy is null,
            "signed path rejects positive heating steam or correction");
        Check(Signed(r:native with{SourceInputsClosed=false}).SiteCoolingEnergy is null&&Signed(h:nativeH with{HeatingDaysSourceClosed=false}).SiteCoolingEnergy is null,
            "signed path rejects open periods");
        var badMonths=native.Months.Select((x,i)=>i==july?x with{HeatingDays=31,RltHeatingDays=31,RltCoolingDays=0,UsageDaysHeating=x.UsageDays,UsageDaysCooling=0}:x).ToArray();
        Check(Signed(r:native with{Months=badMonths}).SiteCoolingEnergy is null,"signed path rejects conflicting period");
        var badDemand=building with{HeatingDemand=new MonthlyValues<EnergyKWh>(building.HeatingDemand.ToArray().Select((x,i)=>i==july?1:x))};
        Check(Signed(b:badDemand).SiteCoolingEnergy is null,"signed path rejects positive building heat even with inactive schedule");
        // Preserve the actual July period but evaluate a zero-denominator month at the scalar
        // boundary using an explicit synthetic inactive period receipt. It cannot admit cooling.
        var jan=native.Months[0] with{HeatingDays=0,RltHeatingDays=0,RltCoolingDays=31,UsageDaysHeating=0,UsageDaysCooling=native.Months[0].UsageDays};
        var janH=nativeH.Months[0] with{HeatingDays=0,MonthlyMeanOutdoorTemperatureCelsius=outdoor,UsefulHeatingDemandForMonthStateKilowattHours=0};
        var janR=native with{Months=native.Months.Select((x,i)=>i==0?jan:x).ToArray()};
        var janC=nativeH with{Months=nativeH.Months.Select((x,i)=>i==0?janH:x).ToArray()};
        var janD=building with{HeatingDemand=new MonthlyValues<EnergyKWh>(building.HeatingDemand.ToArray().Select((x,i)=>i==0?0:x))};
        var noDenom=H5057SignedCoolingClimate.Evaluate(0,20,outdoor,31,0,100,0,0,janR,janC,janD,climate.Basis);
        Check(noDenom.SiteCoolingEnergy is null&&noDenom.CoolingDegreeHours>0,"signed path rejects undefined Table5 denominator");
        // One-sided limit at exactly Gh=0. Only the matching climate/period receipt is varied.
        var almost=20+1e-10;
        var limitH=nativeH with{Months=nativeH.Months.Select((x,i)=>i==july?x with{MonthlyMeanOutdoorTemperatureCelsius=almost}:x).ToArray()};
        var left=H5057SignedCoolingClimate.Evaluate(july,20,almost,31,0,100,0,0,native,limitH,building,climate.Basis);
        var zero=H5057EquationKernel.SiteCharacteristicCandidate(july,20,20,31,0,100,0);
        var right=H5057EquationKernel.SiteCharacteristicCandidate(july,20,20-1e-10,31,0,100,0);
        Check(Near(left.CoolingDegreeHours,zero.CoolingDegreeHours)&&Near(right.CoolingDegreeHours,zero.CoolingDegreeHours)&&
            Near(left.SiteCoolingEnergy!.Value,zero.SiteCoolingEnergy!.Value)&&Near(right.SiteCoolingEnergy!.Value,zero.SiteCoolingEnergy!.Value),
            "signed Eq103 continuous at Gh=0");
        // Existing fixed-supply catalog operator as an independent positive wet reference
        // comparator, explicitly not actual RK conversion or statutory posting.
        var catalogRun=Execute(r2Defs);
        foreach(var owner in new[]{"AHU-A","AHU-B"})
        {
            var ds=Group(r2Defs,owner);
            var wet=H5057SynchronizedSteamCav.Evaluate(ds[0].SharedFanOwner!,r2.Project,ds,catalogRun,demand,climate,profiles);
            Check(wet.AnnualHeatingKwh>0&&wet.AnnualSteamUsefulKwh>0&&wet.AnnualCoolingKwh>0&&!wet.SourceInputsClosed,
                "R2 existing wet catalog numerical comparator");
            ownerEvidence.Add(new{Owner=owner,Scope="WORST_CASE_CATALOG_COMPARATOR_NOT_ACTUAL_RK",Treatment=wet});
            Console.WriteLine($"R2 catalog {owner}: H={wet.AnnualHeatingKwh:R} C={wet.AnnualCoolingKwh:R} steam={wet.AnnualSteamUsefulKwh:R}");
        }
    }
    r2Evidence.Add(new{climate.Basis,Outdoor=climate.MonthlyOutdoorTemperatureCelsius.ToArray(),Periods=periods.Zones,Owners=ownerEvidence});
}
File.WriteAllText(Path.Combine(args[1],"M01-R2-wet-cav-evidence.json"),JsonSerializer.Serialize(new{
    Scope="R2 typed steam / calculated H5056 periods, synthetic thermal boundary; no ordinary M01 or actual DHW prebalance",
    PhysicalDesign=new{TargetHumidityKgKg=.008,FeedWaterC=15,WaterCapacityKgH=5,ElectricRatingKw=6,PhysicalCapacityQualification=false},
    Climates=r2Evidence,OrdinaryCalculate=false,StatutoryAdmission=false},new JsonSerializerOptions{WriteIndented=true}));

File.WriteAllText(Path.Combine(args[1],"M01-operator-evidence.json"),JsonSerializer.Serialize(new{
    Scope=scope,Checks=checks,F01Ratings=new[]{200,150},OperatorFixtureRatings=new[]{220,250},RequiredFlow=208,
    Profile=new{Id=profile.Id.Value,Dataset=profile.DatasetId.Value,DailyRlt=daily,UsageDays=usage,
        profile.HumidityRequirement,profile.DailyDhwHeatDemandWhPerSquareMetre},
    ReferenceOutdoor=rk.MonthlyOutdoorTemperatureCelsius.ToArray(),SiteOutdoor=sk.MonthlyOutdoorTemperatureCelsius.ToArray(),
    Owners=evidence,NegativeControls=negatives,NativeRhino=false,OrdinaryCalculate=false,StatutoryAdmission=false,
    Blockers=new[]{"ORIGINAL_F01_CAPACITY_SUPERSEDED_BY_R1","OFFICE_DRY_HUMIDITY_APPLICABILITY","H5056_ACTUAL_DHEIZ_NOT_EXERCISED",
        "COMMON_SITE_TREATMENT_EQ99_103","SHARED_AIR_HEATING_SOURCE_CLOSURE","MIXED_VAV_NOT_IMPLEMENTED"}},
    new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"PASS {checks} operator assertions; no ordinary/statutory admission.");
