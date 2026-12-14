using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.50-phase3.14-tertiary-twopipe-production";
const double tol = 1e-9;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root,"artifacts","phase3.14-h5056-tertiary-twopipe");
Directory.CreateDirectory(outDir);
var corpusPath=Path.Combine(root,"validation","H5056_2_2025","full","h5056-2-numerical-closure-corpus.json");
using var doc=JsonDocument.Parse(File.ReadAllText(corpusPath));
var c=doc.RootElement.GetProperty("cases").EnumerateArray().Single(x=>x.GetProperty("id").GetString()=="MFH-V2.2-A7-F1");
var target=c.GetProperty("expectedMonthlyHEBKWh").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
var fixture=c.GetProperty("fixtureId").GetString()!;
var hcase=c.GetProperty("b8110HeatingCaseNumber").GetInt32();
var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",fixture,$"heating-{hcase}.json")));
var zone=project.UseZones.Single();
var preset=H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe;
var request=new EawCalculationRequest(project,ClimateBasis.Reference,
    Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
    EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),
    Array.Empty<EawLightingSystemDefinition>(),
    new[]{new H5056HeatingDhwDefinition(zone.Id,preset,"Phase3.14 A7")},
    EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
var calc=new At2025EawCalculationOrchestrator().Calculate(request);
var z=calc.H5056HeatingDhw?.Zones.Single() ?? throw new InvalidOperationException("missing H5056 zone");
var dhw=z.DhwLosses ?? throw new InvalidOperationException("missing DHW diagnostics");
var tp=dhw.TwoPipe ?? throw new InvalidOperationException("missing two-pipe diagnostics");
var gen=z.HeatingGeneration ?? throw new InvalidOperationException("missing generation diagnostics");
var power=gen.CombinedHeatExchangerPowerResolution ?? throw new InvalidOperationException("missing combined exchanger power");
var aux=z.AuxiliaryEnergy ?? throw new InvalidOperationException("missing auxiliary diagnostics");
var baseline=LoadBaseline(Path.Combine(root,"artifacts","phase3.13-h5056-combined-dhw-allocation","residual-classification-regression","h5056-residual-classification-monthly.csv"));
var rows=new List<MonthRow>();
var maxEq3=0.0; var maxEq120=0.0; var maxPower=0.0;
for(int i=0;i<12;i++){
    var gm=gen.Months[i];
    var actual=z.HeatingEnergyDemandKilowattHours[i];
    var old=baseline[("MFH-V2.2-A7-F1",i+1)];
    var eq120=gm.SecondaryHeatExchangerLossKilowattHours+gm.TertiaryHeatExchangerLossKilowattHours;
    var eq120Delta=gm.BoilerOrHeatExchangerLossKilowattHours-eq120;
    var powerDelta=Math.Max(Math.Abs(tp.CombinedHeatExchangerPowerPerSystemKilowatts-power.CombinedTransferPowerPerSystemKilowatts),Math.Abs(power.IdentityDeltaKilowatts));
    // Eq.(3) fixed-point replay from the production diagnostics: r = (Qh + QTW*)/(Pkom*tM).
    // QTW* is reconstructed from the weighted-loss result by adding back the 0.5 pump credits.
    var final=z.FinalBalance ?? throw new InvalidOperationException("missing final balance");
    var qtwStar=z.UsefulDhwHeatDemandKilowattHours[i]+z.Ledger.DhwEmissionLosses[i]+z.Ledger.DhwDistributionLosses[i]+z.Ledger.DhwStorageLosses[i]
        -0.5*(final.DhwDistributionAuxiliaryRecoveryKilowattHours[i]+final.DhwHeatExchangerAuxiliaryRecoveryKilowattHours[i]);
    var monthHours=new[]{31,28,31,30,31,30,31,31,30,31,30,31}[i]*24.0;
    var eq3=(z.UsefulSpaceHeatingDemandKilowattHours[i]+qtwStar)/(power.CombinedTransferPowerPerSystemKilowatts*powerUnitCount(z)*monthHours);
    var eq3Delta=tp.RuntimeFractions[i]-Math.Clamp(eq3,0,1);
    var dhwAuxiliaryRecoveryCredits = 0.5 * (final.DhwDistributionAuxiliaryRecoveryKilowattHours[i]
        + final.DhwHeatExchangerAuxiliaryRecoveryKilowattHours[i]);
    var noDhwAuxiliaryRecoveryHeb = actual + dhwAuxiliaryRecoveryCredits;
    maxEq3=Math.Max(maxEq3,Math.Abs(eq3Delta)); maxEq120=Math.Max(maxEq120,Math.Abs(eq120Delta)); maxPower=Math.Max(maxPower,powerDelta);
    rows.Add(new MonthRow(i+1,target[i],old,old-target[i],actual,actual-target[i],tp.RuntimeFractions[i],eq3,eq3Delta,
        gm.RequiredHeatingKilowattHours,gm.RequiredDhwKilowattHours,power.CombinedTransferPowerPerSystemKilowatts,
        gm.SecondaryHeatExchangerLossKilowattHours,gm.TertiaryHeatExchangerLossKilowattHours,gm.BoilerOrHeatExchangerLossKilowattHours,eq120Delta,
        z.Ledger.DhwDistributionLosses[i],z.Ledger.HeatingGenerationLosses[i],z.Ledger.DhwGenerationLosses[i],aux.TotalSection13Auxiliary[i],
        dhwAuxiliaryRecoveryCredits,noDhwAuxiliaryRecoveryHeb,noDhwAuxiliaryRecoveryHeb-target[i]));
}
var otherMaxChange=ComputeOtherCaseChange(root,doc,baseline);
var formalPass=maxEq3<=tol && maxEq120<=tol && maxPower<=tol && tp.PowerSourceStatus==H5056CombinedHeatExchangerPowerSourceStatus.SourceExactCombinedExchangerUsesDhwPower && otherMaxChange<=1e-8;
var report=new {
    schemaVersion="AT2025-H5056-Phase3.14-v1",release,formalPass,
    normativeBasis="H 5056-1:2025 section 8.5.7 Pkom=PTW,WT, Eq.(43), Eq.(120)-(122), Table 40; H 5056-2:2025 section 5.2.17 Eq.(1)-(3), Table 18 and Table 36.",
    claimBoundary="PASS covers source-exact Pkom,WT=PTW,WT, one shared power contract for H5056-2 Eq.(3) and H5056-1 Eq.(108)/(122), and Eq.(120)=Eq.(121)+Eq.(122). It does not claim strict reproduction of the published Table-36 HEB vector.",
    power, twoPipePower=new {tp.PowerInterpretationId,tp.PowerSourceStatus,tp.HeatingHeatExchangerPowerPerSystemKilowatts,tp.DhwHeatExchangerPowerPerSystemKilowatts,tp.CombinedHeatExchangerPowerPerSystemKilowatts,tp.PowerIdentityDeltaKilowatts},
    summary=new {eq3CellsPassed=rows.Count(x=>Math.Abs(x.Eq3Delta)<=tol),eq120CellsPassed=rows.Count(x=>Math.Abs(x.Eq120Delta)<=tol),maxEq3Delta=maxEq3,maxEq120Delta=maxEq120,maxPowerDelta=maxPower,otherNineMaxChange=otherMaxChange,alpha49MaxAbsResidual=rows.Max(x=>Math.Abs(x.Alpha49Delta)),productionMaxAbsResidual=rows.Max(x=>Math.Abs(x.ProductionDelta)),governingMonth=rows.OrderByDescending(x=>Math.Abs(x.ProductionDelta)).First().Month,
        zeroHeatingMaxResidual=rows.Where(x=>x.Month is >=5 and <=9).Max(x=>Math.Abs(x.ProductionDelta)),
        zeroHeatingNoDhwAuxRecoveryMaxResidual=rows.Where(x=>x.Month is >=5 and <=9).Max(x=>Math.Abs(x.NoDhwAuxiliaryRecoveryDelta))},
    rows
};
var opts=new JsonSerializerOptions{WriteIndented=true};
File.WriteAllText(Path.Combine(outDir,"h5056-tertiary-twopipe-validation.json"),JsonSerializer.Serialize(report,opts)+Environment.NewLine,new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir,"h5056-tertiary-twopipe-monthly.csv"),rows);
WriteMd(Path.Combine(outDir,"H5056_TERTIARY_TWOPIPE_VALIDATION.md"),report,rows,power,maxEq3,maxEq120,otherMaxChange,formalPass);
File.WriteAllText(Path.Combine(outDir,"FORMAL_PHASE3_14_H5056_TERTIARY_TWOPIPE_PASS.json"),JsonSerializer.Serialize(new{schemaVersion="AT2025-H5056-Phase3.14-Formal-v1",release,generatedUtc=DateTimeOffset.UtcNow,formalPass,maxEq3Delta=maxEq3,maxEq120Delta=maxEq120,maxPowerDelta=maxPower,otherNineMaxChange=otherMaxChange,strictHebAccepted=rows.All(x=>Math.Abs(x.ProductionDelta)<=0.011)},opts)+Environment.NewLine,new UTF8Encoding(false));
Console.WriteLine($"Phase3.14 Pkom,WT per system: {power.CombinedTransferPowerPerSystemKilowatts:R} kW ({power.SourceStatus})");
Console.WriteLine($"Eq3 / Eq120: {rows.Count(x=>Math.Abs(x.Eq3Delta)<=tol)}/12 / {rows.Count(x=>Math.Abs(x.Eq120Delta)<=tol)}/12; max {maxEq3:R} / {maxEq120:R}");
Console.WriteLine($"A7 max HEB |delta|: {rows.Max(x=>Math.Abs(x.Alpha49Delta)):0.######} -> {rows.Max(x=>Math.Abs(x.ProductionDelta)):0.######} kWh");
Console.WriteLine(formalPass?"FORMAL PHASE3.14 H5056 TERTIARY TWO-PIPE PASS":"FORMAL PHASE3.14 H5056 TERTIARY TWO-PIPE FAIL");
Environment.ExitCode=formalPass?0:1;

static double powerUnitCount(H5056ZoneHeatingDhwSystemResult z)=>z.AnnexDAggregation?.UnitCount ?? 1;
static Dictionary<(string,int),double> LoadBaseline(string path){var d=new Dictionary<(string,int),double>();foreach(var line in File.ReadLines(path).Skip(1)){var a=line.Split(',');if(a.Length<7)continue;if(double.TryParse(a[3],NumberStyles.Float,CultureInfo.InvariantCulture,out var actual))d[(a[0].Trim('"'),int.Parse(a[1],CultureInfo.InvariantCulture))]=actual;}return d;}
static double ComputeOtherCaseChange(string root,JsonDocument doc,Dictionary<(string,int),double> baseline){double m=0;foreach(var c in doc.RootElement.GetProperty("cases").EnumerateArray().Where(x=>x.GetProperty("upstreamStatus").GetString()=="READY_REAL_RK"&&x.GetProperty("id").GetString()!="MFH-V2.2-A7-F1")){var id=c.GetProperty("id").GetString()!;var preset=Enum.Parse<H5056HeatingDhwPreset>(c.GetProperty("preset").GetString()!);var fixture=c.GetProperty("fixtureId").GetString()!;var hc=c.GetProperty("b8110HeatingCaseNumber").GetInt32();var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",fixture,$"heating-{hc}.json")));var zone=project.UseZones.Single();var req=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{new H5056HeatingDhwDefinition(zone.Id,preset,"Phase3.14 regression")},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));var z=new At2025EawCalculationOrchestrator().Calculate(req).H5056HeatingDhw!.Zones.Single();for(int i=0;i<12;i++)if(baseline.TryGetValue((id,i+1),out var old))m=Math.Max(m,Math.Abs(z.HeatingEnergyDemandKilowattHours[i]-old));}return m;}
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
static string F(double x)=>x.ToString("0.###############",CultureInfo.InvariantCulture);
static void WriteCsv(string path,List<MonthRow> rows){var b=new StringBuilder("month,target,alpha49,alpha49_delta,production,production_delta,runtime_fraction,eq3_replay,eq3_delta,required_H,required_TW,Pkom_WT,secondary_loss,tertiary_loss,total_WT_loss,eq120_delta,DHW_distribution_loss,H_generation_loss,TW_generation_loss,section13_aux,DHW_aux_recovery_credits,no_DHW_aux_recovery_HEB,no_DHW_aux_recovery_delta\n");foreach(var x in rows)b.AppendLine(string.Join(',',x.Month,F(x.Target),F(x.Alpha49),F(x.Alpha49Delta),F(x.Production),F(x.ProductionDelta),F(x.RuntimeFraction),F(x.Eq3Replay),F(x.Eq3Delta),F(x.RequiredH),F(x.RequiredTw),F(x.PkomWt),F(x.SecondaryLoss),F(x.TertiaryLoss),F(x.TotalWtLoss),F(x.Eq120Delta),F(x.DhwDistributionLoss),F(x.HeatingGenerationLoss),F(x.DhwGenerationLoss),F(x.Section13Aux),F(x.DhwAuxiliaryRecoveryCredits),F(x.NoDhwAuxiliaryRecoveryHeb),F(x.NoDhwAuxiliaryRecoveryDelta)));File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));}
static void WriteMd(string path,object report,List<MonthRow> rows,H5056CombinedHeatExchangerPowerResolution p,double maxEq3,double maxEq120,double other,bool pass){var g=rows.OrderByDescending(x=>Math.Abs(x.ProductionDelta)).First();var b=new StringBuilder();b.AppendLine("# H 5056 tertiary two-pipe validation — Phase 3.14\n");b.AppendLine($"- formal source-route gate: **{(pass?"PASS":"FAIL")}**");b.AppendLine($"- Pkom,WT = PTW,WT: **{p.CombinedTransferPowerPerSystemKilowatts:R} kW/system**");b.AppendLine($"- source status: **{p.SourceStatus}**");b.AppendLine($"- Eq.(3) max replay delta: **{maxEq3:R}**");b.AppendLine($"- Eq.(120) max identity delta: **{maxEq120:R} kWh**");b.AppendLine($"- maximum change in other nine cases: **{other:R} kWh**");b.AppendLine($"- A7 max |ΔHEB|: **{rows.Max(x=>Math.Abs(x.Alpha49Delta)):0.######} → {rows.Max(x=>Math.Abs(x.ProductionDelta)):0.######} kWh**");b.AppendLine($"- governing residual: month **{g.Month}**, Δ = **{g.ProductionDelta:0.######} kWh**");
    b.AppendLine($"- zero-heating May–September max |Δ|: **{rows.Where(x=>x.Month is >=5 and <=9).Max(x=>Math.Abs(x.ProductionDelta)):0.######} kWh**");
    b.AppendLine($"- validation-only omission of Eq.(16) DHW auxiliary recovery credits: **{rows.Where(x=>x.Month is >=5 and <=9).Max(x=>Math.Abs(x.NoDhwAuxiliaryRecoveryDelta)):0.######} kWh**\n");b.AppendLine("| Month | target | alpha.49 Δ | production Δ | rZweileiter | secondary | tertiary | total WT |\n|---:|---:|---:|---:|---:|---:|---:|---:|");foreach(var x in rows)b.AppendLine($"| {x.Month} | {x.Target:0.00} | {x.Alpha49Delta:0.######} | {x.ProductionDelta:0.######} | {x.RuntimeFraction:0.######} | {x.SecondaryLoss:0.######} | {x.TertiaryLoss:0.######} | {x.TotalWtLoss:0.######} |");b.AppendLine("\n## Claim boundary\n");b.AppendLine("H 5056-1 explicitly states Pkom = PTW,WT for combined heat-exchanger operation. Eq. (120) also requires the secondary and tertiary losses to be added. The remaining Table-36 residual is not used to alter either rule and remains a validation-generator snapshot residual pending a separate source clarification.");File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));}
record MonthRow(int Month,double Target,double Alpha49,double Alpha49Delta,double Production,double ProductionDelta,double RuntimeFraction,double Eq3Replay,double Eq3Delta,double RequiredH,double RequiredTw,double PkomWt,double SecondaryLoss,double TertiaryLoss,double TotalWtLoss,double Eq120Delta,double DhwDistributionLoss,double HeatingGenerationLoss,double DhwGenerationLoss,double Section13Aux,double DhwAuxiliaryRecoveryCredits,double NoDhwAuxiliaryRecoveryHeb,double NoDhwAuxiliaryRecoveryDelta);
