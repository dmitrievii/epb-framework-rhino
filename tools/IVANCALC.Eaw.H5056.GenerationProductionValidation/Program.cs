using IVANCALC.Eaw.Core.Calculation.Transmission;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.50-phase3.14-tertiary-twopipe-production";
const string interpretation = "AT2025-H5056-QHWB-NO-STORAGE-TSD-ZERO-LIMIT-v1";
const string qhStarInterpretation = "AT2025-H5056-EQ94-QHSTAR-UNWEIGHT-BY-FH-v1";
const string dedicatedEq94Interpretation = "AT2025-H5056-EQ94-ROOM-HEATER-SUPERSEDES-EQ64-v1";
const string noStorageTemperatureInterpretation = "AT2025-H5056-QHWB-EQ114-NO-STORAGE-EQ48-ANALOGY-v1";
var root=FindRoot();
var outDir=args.Length>0?Path.GetFullPath(args[0]):Path.Combine(root,"artifacts","phase3.5-h5056-generation-production"); Directory.CreateDirectory(outDir);
var opts=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};
var corpus=JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(root,"validation","H5056_2_2025","full","h5056-2-numerical-closure-corpus.json")),opts)!;
var selected=corpus.Cases.Where(x=>x.UpstreamStatus=="READY_REAL_RK").OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray();
if(selected.Length!=10) throw new InvalidOperationException($"Expected 10 cases, got {selected.Length}.");
var rows=Rows(); var profileService=new At2025UsageProfileService(new At2025ClimateDataRepository()); var results=new List<CaseResult>();
foreach(var c in selected){
  var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.FixtureId,$"heating-{c.B8110HeatingCaseNumber}.json")));
  var zone=project.UseZones.Single(); var preset=Enum.Parse<H5056HeatingDhwPreset>(c.Preset); var row=rows[c.Id];
  var metadata=H5056HeatingDhwCatalog.Metadata(preset); var legacyDefaults=H5056NormativeDefaults.Resolve(metadata);
  var req=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{new H5056HeatingDhwDefinition(zone.Id,preset,$"Phase3.5 {c.Id}")},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
  var calc=new At2025EawCalculationOrchestrator().Calculate(req); var z=calc.H5056HeatingDhw?.Zones.SingleOrDefault()??throw new InvalidOperationException(c.Id+": no H5056 zone: "+string.Join(" | ",calc.Diagnostics.Select(x=>x.Code+":"+x.Message)));
  var diag=z.HeatingGeneration??throw new InvalidOperationException(c.Id+": generation diagnostics missing.");
  var profile=profileService.Resolve(zone.UsageProfileId); var dHeiz=z.HeatingPeriod!.MonthlyHeatingDays!.ToArray(); var fH=z.HeatingPeriod.MonthlyHeatingFractions!.ToArray(); var dNutz=profile.MonthlyUsageDays.ToArray();
  var qhRaw=z.UsefulSpaceHeatingDemandKilowattHours.ToArray();
  var qhRoom=Enumerable.Range(0,12).Select(i=>row.Route=="RoomHeaterOrStove"?H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(qhRaw[i],fH[i]):qhRaw[i]).ToArray();
  var thetaH=diag.Months.Select(x=>Math.Max(40.0,0.0)).ToArray(); // reconstructed from production month fields below; source temperature enters only boiler qbb
  var outdoor=calc.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(); var expected=Reconstruct(row,diag.RequiredHeatingEnergy.ToArray(),diag.RequiredDhwEnergy.ToArray(),qhRoom,dHeiz,dNutz,
      diag.Months.ToArray(),ResolveBF(project,zone),profile.DailyDhwHeatDemandWhPerSquareMetre,profile.HeatingSetpointCelsius,outdoor);
  var actualH=z.Ledger.HeatingGenerationLosses.ToArray(); var actualTw=z.Ledger.DhwGenerationLosses.ToArray();
  var oldH=new double[12]; var oldTw=new double[12];
  for(int i=0;i<12;i++){
    if(metadata.GeneratorKind==H5056GeneratorKind.DistrictHeating){oldH[i]=.005*diag.RequiredHeatingEnergy[i];oldTw[i]=.005*diag.RequiredDhwEnergy[i];}
    else {oldH[i]=LegacyConventionalLoss(diag.RequiredHeatingEnergy[i],legacyDefaults);oldTw[i]=LegacyConventionalLoss(diag.RequiredDhwEnergy[i],legacyDefaults);}
  }
  var oldProxyMax=Enumerable.Range(0,12).Max(i=>Math.Max(Math.Abs(oldH[i]-expected.H[i]),Math.Abs(oldTw[i]-expected.Tw[i])));
  var months=new MonthResult[12]; int pass=0;
  for(int i=0;i<12;i++){var dh=actualH[i]-expected.H[i];var dt=actualTw[i]-expected.Tw[i];var p=Math.Abs(dh)<=1e-9&&Math.Abs(dt)<=1e-9;if(p)pass++;var pd=diag.Months[i];months[i]=new MonthResult(i+1,expected.H[i],actualH[i],dh,expected.Tw[i],actualTw[i],dt,p,pd.RequiredHeatingKilowattHours,pd.RequiredDhwKilowattHours,pd.LoadFactor,pd.RuntimeHours,pd.StandbyHours,pd.Branch,c.ExpectedMonthlyHEBKWh[i],z.HeatingEnergyDemandKilowattHours[i],z.HeatingEnergyDemandKilowattHours[i]-c.ExpectedMonthlyHEBKWh[i]);}
  var mapping=diag.Route.ToString()==row.Route.ToString()&&diag.SystemUnitCount==row.Units&&diag.NoStorageInterpretationId==interpretation&&diag.NoStorageCombinedTemperatureInterpretationId==noStorageTemperatureInterpretation&&diag.RoomHeaterQhStarInterpretationId==qhStarInterpretation&&diag.RoomHeaterDedicatedLossRouteInterpretationId==dedicatedEq94Interpretation;
  var maxHeb=months.Max(x=>Math.Abs(x.HebDelta)); var annual=z.HeatingEnergyDemandKilowattHours.AnnualSum/c.GrossFloorAreaM2; var annualDelta=annual-c.ExpectedAnnualSpecificHEBKWhM2a;
  results.Add(new(c.Id,c.Preset,row.Source,mapping,pass==12,pass,actualH.Sum(),expected.H.Sum(),actualTw.Sum(),expected.Tw.Sum(),months.Max(x=>Math.Max(Math.Abs(x.HDelta),Math.Abs(x.TwDelta))),oldProxyMax,maxHeb,annualDelta,months));
}
var worstOld=results.OrderByDescending(x=>x.MaxRemovedProxyDelta).First();
var summary=new Summary(10,results.Count(x=>x.MappingPass),results.Count(x=>x.GenerationPass),results.Sum(x=>x.MonthCellsPassed),results.Max(x=>x.MaxGenerationDelta),worstOld.MaxRemovedProxyDelta,worstOld.Id,10,results.Count(x=>x.MaxHebDelta<=corpus.Tolerances.MonthlyDisplayAbsoluteKWh&&Math.Abs(x.HebAnnualSpecificDelta)<=corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a),results.Max(x=>x.MaxHebDelta),results.Max(x=>Math.Abs(x.HebAnnualSpecificDelta)),BranchControls());
var report=new Report("1.0",release,"ÖNORM H 5056-1:2025-10 Eq.(38),(43)-(44),(52)-(57),(73)-(122),(325)-(327), Tables 19-21,35-40,65-67; H5056-2 equipment rows",new[]{interpretation,noStorageTemperatureInterpretation,qhStarInterpretation,dedicatedEq94Interpretation},"Conditional production QH,WB/Qkom,WB equation-and-routing acceptance for the ten reference-climate cases on frozen upstream monthly vectors; QTW,WA/QTW,WV/QTW,WS, auxiliaries and final HEB remain separate gates.",results.ToArray(),summary);
File.WriteAllText(Path.Combine(outDir,"h5056-generation-production-validation.json"),JsonSerializer.Serialize(report,opts),new UTF8Encoding(false)); WriteCsv(Path.Combine(outDir,"h5056-generation-production-monthly.csv"),report); WriteMd(Path.Combine(outDir,"H5056_GENERATION_PRODUCTION_VALIDATION.md"),report);
if(summary.MappingCasesPassed!=10||summary.GenerationCasesPassed!=10||summary.MonthlyCellsPassed!=120||summary.MaxGenerationDelta>1e-9||!summary.BranchControlsPass) throw new InvalidOperationException("Phase3.5 QH,WB gate failed.");
Console.WriteLine($"H5056 QH,WB production: {summary.GenerationCasesPassed}/10 cases, {summary.MonthlyCellsPassed}/120 monthly cells, max |delta|={summary.MaxGenerationDelta:R} kWh");
Console.WriteLine($"Removed legacy generation proxy: max monthly |delta|={summary.MaxRemovedProxyDelta:R} kWh ({summary.MaxRemovedProxyCase})");
Console.WriteLine($"Full HEB diagnostic: {summary.FullHebPassed}/10 accepted, max monthly |delta|={summary.MaxHebDelta:R} kWh");

static Expected Reconstruct(Row r,double[] qh,double[] qt,double[] qhRoom,double[] dh,double[] du,H5056HeatingGenerationMonthDiagnostic[] prod,double bf,double wwwb,double set,double[] outside){var h=new double[12];var tw=new double[12];int u=r.Units;double bfu=bf/u;double hh=r.Fuel=="Gas"?1.11:r.Fuel=="Solid"?1.08:1;double annualH=qh.Sum()/u,annualD=dh.Sum();double carrier=r.Fuel=="Gas"?.25:r.Fuel=="Oil"?.35:.5,over=r.Mod?.5:.7;double fehH=Math.Min(.5,150/Math.Pow(1.25*bfu,.9));double vol=r.Store?Math.Max(175,1.75*bfu):0;double ptw=r.Store?.1*Math.Pow(bfu/1000*wwwb/.036,.7):wwwb*bfu*6/1000;double ts=r.Power>0?vol*7*60/(ptw*860):0;double lowTw=Math.Min(.8,5/Math.Pow(1.25*bfu,.35));double fehTw=ts>20?0:ts>=5?lowTw*(20-ts)/15:lowTw;double pwt=r.Route.Contains("Tertiary")?ptw:0;double qb=pwt<=35?(r.Ins?.7:1.2):pwt<=100?(r.Ins?.5:.9):pwt<=300?(r.Ins?.3:.6):(r.Ins?.2:.4);
for(int i=0;i<12;i++){double H=qh[i],T=qt[i],C=H+T,rh=C==0?0:H/C,rt=C==0?0:T/C;switch(r.Route){case "RoomHeaterOrStove":h[i]=r.Eaz*qhRoom[i]*1.25;tw[i]=.005*T;break;case "CombinedDistrictSecondary":double ls=.02*C;h[i]=ls*rh;tw[i]=ls*rt;break;case "CombinedDistrictTertiary":double lt=.02*C+u*qb*pwt*45*Math.Max(dh[i],du[i])/1000;h[i]=lt*rh;tw[i]=lt*rt;break;case "CombinedBoiler":double P=r.Power;double lp=Math.Log10(Math.Clamp(P,10,400));double e100=(r.A+r.B*lp)/100,e30=(r.C+r.D*lp)/100,qpb=(r.E-r.F*lp)/100;double av=Math.Max(dh[i],du[i])*24;double q=C/u;double load=av<=0?0:Math.Min(1,q/(av*P));double thetaMean=Math.Max(40,prod[i].MeanHeatingCircuitTemperatureCelsius+(prod[i].DhwTemperatureBasisCelsius-prod[i].MeanHeatingCircuitTemperatureCelsius)*rt);double room=r.Conditioned?set:.5*(outside[i]+set);double qbb=Math.Max(0,qpb*(thetaMean-room)/50);double br=load>.3?(load-.3)/.7*(hh/e100-.3*hh/e30-.7)+.3*hh/e30-.3:load*(hh/e30-1-qbb/.3)+qbb;double boiler=u*Math.Max(0,P*av*br);double cycH=u*carrier*over*fehH*(annualD==0?0:dh[i]/annualD)*annualH;double cycTw=u*carrier*over*fehTw*(T/u);double cyc=.6*(cycH+cycTw);double total=boiler+cyc;h[i]=total*rh;tw[i]=total*rt;break;default:throw new Exception(r.Route);}}return new(h,tw);}
static double LegacyConventionalLoss(double required,H5056SystemDefaultSet d){
 if(required<=0)return 0;var eta=Math.Clamp(.5*(d.GeneratorEfficiencyAtFullLoad+d.GeneratorEfficiencyAtPartLoad),.05,1.20);return Math.Max(0,required*(d.HigherToLowerHeatingValueFactor/eta-1));
}
static bool BranchControls(){
 double P=20,hh=1.11,eta=.9,run=10,qbb=.01,stand=100;
 double actualSeparate=H5056NormativeEquationKernel.Eq77HeatingBoilerOperatingLoss(P,hh,eta,run)+H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(P,qbb,stand);
 double expectedSeparate=P*(hh/eta-1)*run+P*qbb*stand;
 if(Math.Abs(actualSeparate-expectedSeparate)>1e-12)return false;
 double f=.5,e100=.95,e30=.98,av=100;
 double expectedHigh=P*av*((f-.3)/.7*(hh/e100-.3*hh/e30-.7)+.3*hh/e30-.3);
 double actualHigh=H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(P,av,f,hh,e100,e30,qbb);
 double fl=.2;double expectedLow=P*av*(fl*(hh/e30-1-qbb/.3)+qbb);
 double actualLow=H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(P,av,fl,hh,e100,e30,qbb);
 double tertiaryH=H5056NormativeEquationKernel.Eq99TertiaryHeatingHeatExchangerLoss(.7,25,20);
 double tertiaryC=H5056NormativeEquationKernel.Eq122TertiaryCombinedHeatExchangerLoss(.7,25,25);
 return Math.Abs(actualHigh-expectedHigh)<=1e-12&&Math.Abs(actualLow-expectedLow)<=1e-12
   &&Math.Abs(H5056NormativeEquationKernel.Eq91Or117LoadFactor(100,20,10)-.5)<=1e-12
   &&Math.Abs(H5056NormativeEquationKernel.Eq94RoomHeaterOrStoveLoss(.6,100)-75)<=1e-12
   &&Math.Abs(H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(100)-2)<=1e-12
   &&Math.Abs(tertiaryH-15.75)<=1e-12&&Math.Abs(tertiaryC-19.6875)<=1e-12;
}
static Dictionary<string,Row> Rows(){Row R(string route,int u,double p,bool m,string fuel,double a=0,double b=0,double c=0,double d=0,double e=0,double f=0,double eaz=0,bool store=false,bool ins=true,double dhwTemp=60,bool conditioned=false,string src="")=>new(route,u,p,m,fuel,a,b,c,d,e,f,eaz,store,ins,dhwTemp,conditioned,src);return new(){
["EFH-V2-A2-F1"]=R("CombinedBoiler",1,24,true,"Gas",89,1,84,1,1.8,0,dhwTemp:55,conditioned:true,ins:false,src:"H5056-2 Table 2 / H5056-1 Table 65"),
["EFH-V2-A3-F1"]=R("CombinedDistrictSecondary",1,0,false,"District",dhwTemp:55,conditioned:true,src:"H5056-2 Table 3 / Eq.121"),
["MFH-V1-A1-F1"]=R("CombinedBoiler",1,220,true,"Solid",100,1,98,1,1.2,.2,store:true,ins:false,dhwTemp:60,conditioned:false,src:"H5056-2 Table 12 / Table 67"),
["MFH-V1-A5-F1"]=R("RoomHeaterOrStove",36,0,false,"Solid",eaz:.60,store:true,dhwTemp:65,conditioned:true,src:"H5056-2 Table 16 / Table 37"),
["MFH-V2.1-A2-F1"]=R("CombinedDistrictSecondary",1,0,false,"District",dhwTemp:60,conditioned:false,src:"H5056-2 Table 13 / Eq.121"),
["MFH-V2.2-A4-F1"]=R("CombinedBoiler",36,24,true,"Gas",89,1,84,1,1.8,0,ins:false,dhwTemp:55,conditioned:true,src:"H5056-2 Table 15 / Table 65"),
["MFH-V2.2-A7-F1"]=R("CombinedDistrictTertiary",36,0,false,"District",store:true,ins:true,dhwTemp:60,conditioned:true,src:"H5056-2 Table 18 / Eq.122 Tables 39-40"),
["MFH-V2.3-A1-F1"]=R("CombinedBoiler",1,220,true,"Solid",100,1,98,1,1.2,.2,store:true,ins:false,dhwTemp:60,conditioned:false,src:"H5056-2 Table 12 / Table 67"),
["MFH-V2.3-A8-F1"]=R("CombinedBoiler",1,220,true,"Gas",100,1,106.7,1,1.2,.5,store:true,ins:false,dhwTemp:60,conditioned:false,src:"H5056-2 Table 19 / Table 65"),
["NWG-V2-A1-F1"]=R("CombinedDistrictSecondary",1,0,false,"District",dhwTemp:60,conditioned:false,src:"H5056-2 Table 42 / Eq.121")};}
static double ResolveBF(EawProject p,EawUseZone z)=>p.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&z.ConditionedNetFloorAreaSquareMetres is { } n&&n>0?n:.8*z.ConditionedGrossFloorAreaSquareMetres;
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
static void WriteCsv(string p,Report r){var b=new StringBuilder("case,month,required_H,required_TW,expected_QHWB_H,actual_QHWB_H,delta_H,expected_QHWB_TW,actual_QHWB_TW,delta_TW,load_factor,runtime_h,standby_h,branch,pass,removed_proxy_max_delta,HEB_delta\n");foreach(var c in r.Cases)foreach(var m in c.Months)b.AppendLine(string.Join(',',c.Id,m.Month,F(m.RequiredH),F(m.RequiredTw),F(m.ExpectedH),F(m.ActualH),F(m.HDelta),F(m.ExpectedTw),F(m.ActualTw),F(m.TwDelta),F(m.Load),F(m.Runtime),F(m.Standby),m.Branch,m.Pass,F(c.MaxRemovedProxyDelta),F(m.HebDelta)));File.WriteAllText(p,b.ToString(),new UTF8Encoding(false));}
static void WriteMd(string p,Report r){var b=new StringBuilder();b.AppendLine("# H 5056 production generation validation — Phase 3.5\n");b.AppendLine(r.ClaimBoundary+"\n");b.AppendLine($"- QH,WB cases: **{r.Summary.GenerationCasesPassed}/10 PASS**\n- monthly cells: **{r.Summary.MonthlyCellsPassed}/120 PASS**\n- max generation |Δ|: **{r.Summary.MaxGenerationDelta:R} kWh**\n- typed mappings: **{r.Summary.MappingCasesPassed}/10 PASS**\n- scalar separate/combined/secondary/tertiary branch controls: **{(r.Summary.BranchControlsPass?"PASS":"FAIL")}**\n- removed legacy generation proxy max |Δ|: **{r.Summary.MaxRemovedProxyDelta:0.######} kWh** ({r.Summary.MaxRemovedProxyCase})\n- full HEB: **{r.Summary.FullHebPassed}/10**, max monthly |Δ| **{r.Summary.MaxHebDelta:0.######} kWh**\n");b.AppendLine("| Case | route | annual expected H | annual actual H | annual expected TW | annual actual TW | max |Δ| | old proxy max |Δ| | full HEB max |Δ| |");b.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|");foreach(var c in r.Cases)b.AppendLine($"| {c.Id} | {c.Months[0].Branch} | {c.ExpectedAnnualH:0.######} | {c.ActualAnnualH:0.######} | {c.ExpectedAnnualTw:0.######} | {c.ActualAnnualTw:0.######} | {c.MaxGenerationDelta:0.############} | {c.MaxRemovedProxyDelta:0.######} | {c.MaxHebDelta:0.######} |");File.WriteAllText(p,b.ToString(),new UTF8Encoding(false));}
static string F(double x)=>x.ToString("0.###############",CultureInfo.InvariantCulture);
record Row(string Route,int Units,double Power,bool Mod,string Fuel,double A,double B,double C,double D,double E,double F,double Eaz,bool Store,bool Ins,double DhwTemp,bool Conditioned,string Source);record Expected(double[] H,double[] Tw);record MonthResult(int Month,double ExpectedH,double ActualH,double HDelta,double ExpectedTw,double ActualTw,double TwDelta,bool Pass,double RequiredH,double RequiredTw,double Load,double Runtime,double Standby,string Branch,double ExpectedHeb,double ActualHeb,double HebDelta);record CaseResult(string Id,string Preset,string Source,bool MappingPass,bool GenerationPass,int MonthCellsPassed,double ActualAnnualH,double ExpectedAnnualH,double ActualAnnualTw,double ExpectedAnnualTw,double MaxGenerationDelta,double MaxRemovedProxyDelta,double MaxHebDelta,double HebAnnualSpecificDelta,MonthResult[] Months);record Summary(int CaseCount,int MappingCasesPassed,int GenerationCasesPassed,int MonthlyCellsPassed,double MaxGenerationDelta,double MaxRemovedProxyDelta,string MaxRemovedProxyCase,int FullHebExecuted,int FullHebPassed,double MaxHebDelta,double MaxHebAnnualSpecificDelta,bool BranchControlsPass);record Report(string SchemaVersion,string Release,string NormativeBasis,string[] InterpretationIds,string ClaimBoundary,CaseResult[] Cases,Summary Summary);record Corpus(Tolerance Tolerances,ClosureCase[] Cases);record Tolerance(double MonthlyDisplayAbsoluteKWh,double AnnualSpecificDisplayKWhPerM2a);record ClosureCase(string Id,string FixtureId,string Preset,double GrossFloorAreaM2,double[] ExpectedMonthlyHEBKWh,double ExpectedAnnualSpecificHEBKWhM2a,string UpstreamStatus,int? B8110HeatingCaseNumber);
