using System.Text.Json;
using System.Text.Json.Serialization;
using System.Reflection;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Core.Primitives;

/// <summary>Strict executable acceptance entry for the actual four-zone M01-F01-R2
/// EPB Model produced by ordinary authoring. The model work package supplies this
/// object; this test deliberately does not create another model or a calculation route.
/// The two-zone control exercises the wrong-model negative until M01 is materialized.
/// A caller must invoke Run with the real model to qualify M01; compilation is not admission.</summary>
public static class MasterM01Acceptance
{
    static void Need(bool condition,string message)
    { if(!condition)throw new InvalidOperationException("M01 ACCEPTANCE HOLD: "+message); }
    static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    static JsonSerializerOptions Options()=>new(){WriteIndented=true,Converters={new JsonStringEnumConverter()}};
    static void Save(string directory,string name,object value)
    {Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,name+".json"),JsonSerializer.Serialize(value,Options()));}

    // R2 installed service choices. This does not assign energy or infer a normative
    // service from a preset; it checks the actual published ledger. Ref/Zul may
    // independently select different normative equipment.
    internal static void VerifyR2ActualServices(IReadOnlyList<H5050MonthlyEnergyFlow> flows)
    {
        foreach(var use in new[]{H5050EnergyUse.DomesticHotWater,H5050EnergyUse.Humidification})
        {
            var rows=flows.Where(f=>f.Use==use&&!f.IsExport).ToArray();
            Need(rows.Length>0&&rows.Sum(f=>f.EnergyKilowattHours.AnnualSum)>0&&
                rows.All(f=>f.Carrier==H5050EnergyCarrier.Electricity&&
                    f.EnergyKilowattHours.ToArray().All(v=>double.IsFinite(v)&&v>=0)),
                "R2 requires actual positive electric "+use+" without competing carrier");
        }
        Need(!flows.Any(f=>f.Use==H5050EnergyUse.SharedHeatingDhwPlant),
            "R2 independent electric DHW must not be posted as shared gas heating/DHW");
        foreach(var use in new[]{H5050EnergyUse.Lighting,H5050EnergyUse.OperationalElectricity})
            Need(flows.Where(f=>f.Use==use&&!f.IsExport&&f.Carrier==H5050EnergyCarrier.Electricity)
                .Sum(f=>f.EnergyKilowattHours.AnnualSum)>0,"R2 OFFICE requires positive "+use);
    }

    public static void Run(EawModelGoo model,string directory,bool requireStatutory=false)
    {
        ArgumentNullException.ThrowIfNull(model);
        var m=model.Value;
        var project=m.CoreProject??throw new InvalidOperationException("M01 ACCEPTANCE HOLD: missing ordinary core project");
        var zones=new[]{"Z1","Z2","Z3","Z4"};
        Need(project.UseZones.Count==4&&project.UseZones.Select(z=>z.Id.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones),
            "expected the four ordinary OFFICE zones");
        Need(Near(project.Building.ConditionedGrossFloorAreaSquareMetres,200),"incorrect gross floor area");
        Need(m.IsAuthoringReady&&!m.IsPlaceholder&&m.AuthoringRoute=="AT_NORMATIVE"&&m.CalculationClimateOverride is null&&m.MonthlyEnergyNeedOverride is null,
            "ordinary resolved model and normative climate/demand required");
        var graph=m.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph
            ??throw new InvalidOperationException("M01 ACCEPTANCE HOLD: missing canonical graph");
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsTopologicallyResolved&&topology.Paths.All(p=>p.IsComplete&&p.GeneratorUnitIds.Count==1),
            "unresolved or competing physical service source");
        var heat=topology.Paths.Where(p=>p.Service==EawTechnicalService.AirHeating).ToArray();
        var cold=topology.Paths.Where(p=>p.Service==EawTechnicalService.AirCooling).ToArray();
        var rooms=topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating).ToArray();
        Need(new[]{heat,cold,rooms}.All(rows=>rows.Length==4&&rows.Select(p=>p.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(zones)),
            "incomplete room/air service roster");
        Need(!topology.Paths.Any(p=>p.Service==EawTechnicalService.SpaceCooling),"M01 RLT-only must have no static cooler");
        var hotIds=heat.Concat(rooms).SelectMany(p=>p.GeneratorUnitIds).Distinct(StringComparer.Ordinal).ToArray();
        var coldIds=cold.SelectMany(p=>p.GeneratorUnitIds).Distinct(StringComparer.Ordinal).ToArray();
        Need(hotIds.Length==1&&coldIds.Length==1&&hotIds[0]!=coldIds[0],"one shared hot and one shared cold source required");
        string Owner(EawResolvedTechnicalServicePath p)
        {
            var c=graph.Circuits.Where(x=>p.CircuitIds.Contains(x.Id)&&x.Services.HasFlag(p.Service)&&!string.IsNullOrWhiteSpace(x.ScopeReferenceId)).ToArray();
            Need(c.Length==1,"one explicit AHU circuit owner required");
            return c[0].ScopeReferenceId!;
        }
        var expected=new Dictionary<string,string>{{"Z1","AHU-A"},{"Z2","AHU-A"},{"Z3","AHU-B"},{"Z4","AHU-B"}};
        Need(heat.Concat(cold).All(p=>Owner(p)==expected[p.ZoneId.Value]),"incorrect AHU owner/zone assignment");
        Save(directory,"M01-input",new{Status="ORDINARY_MODEL_BEFORE_CALCULATE",m.ValueFingerprint,Zones=project.UseZones,
            Graph=graph,HeatingGeneratorId=hotIds[0],CoolingGeneratorId=coldIds[0]});
        // Inspect both independent native component calculations on the exact
        // ordinary EPB Model request, even while strict six-state acceptance is held.
        // This is the same PrepareNativeRequest and Calculate used by the component.
        var prepare=typeof(EnergyAssessmentWorker).GetMethod("PrepareNativeRequest",
            BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(EawModel)},null)
            ??throw new InvalidOperationException("Missing EnergyAssessmentWorker.PrepareNativeRequest(EawModel) boundary");
        EawCalculationRequest request;
        try
        {
            request=(EawCalculationRequest)(prepare.Invoke(null,new object[]{m})??throw new InvalidOperationException("Missing native request"));
        }
        catch(TargetInvocationException ex) when(ex.InnerException is not null)
        {
            // Preserve the actual production request failure in CI evidence.
            Save(directory,"M01-native-request-failure",new{Status="REQUEST_PREPARATION_FAILED",Exception=ex.InnerException.ToString()});
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
        Need(request.CommonMonthlyHeatingSource?.ModelFingerprint==m.ValueFingerprint,"common monthly model fingerprint");
        var installedHeat=request.CommonMonthlyHeatingSource!;
        Need(request.HeatingDhwDefinitions.Count==4&&request.HeatingDhwDefinitions.All(d=>
            d.NativeGeneratorIdentity is {ServesHeating:true,ServesDhw:false} h&&h.SystemId==installedHeat.PlantId&&
            h.GeneratorId==hotIds[0]&&h.ZoneId==d.ZoneId&&
            d.DhwTopology is {GeneratorConnection:IVANCALC.Eaw.Normative.At2025.H5056_1.H5056DhwGeneratorConnection.IndependentDirectElectric} w&&
            w.GeneratorPhysicalId!=h.GeneratorId)&&
            request.HeatingDhwDefinitions.Select(d=>d.DhwTopology!.GeneratorPhysicalId).Distinct(StringComparer.Ordinal).Count()==4,
            "actual native request retains one heating owner and four distinct electric DHW owners");
        Save(directory,"M01-native-request",new{Status="NATIVE_REQUEST_PREPARED",Source=installedHeat,
            request.HeatingDhwDefinitions,request.RltDefinitions,request.CoolingDefinitions});
        bool oldRejected=false;
        try{_=En15316Part4NativeH5056Runtime.Bind(m.Systems,m.HeatingDhwDefinitions);}
        catch(InvalidOperationException ex) when(ex.Message=="RC2HF3-H5056-OWNER: competing DHW owner"){oldRejected=true;}
        Need(oldRejected,"old grouped EN15316 route must still reject independent local DHW");
        Console.WriteLine("PASS ordinary native request preserves shared heating and independent DHW identity; old route remains held");
        // Eq82 must be invariant to subdivision into homogeneous OFFICE
        // zones. The same operator is called by historical and native paths.
        var commonLimit=H5050AnnualOfficeRequirement.ResolveCoolingLimit(request.Project,request.CoolingDefinitions);
        var firstZone=request.Project.UseZones.First();
        var legacyProject=request.Project with{UseZones=new[]{firstZone}};
        var legacyCold=request.CoolingDefinitions.Single() with{ZoneIds=new[]{firstZone.Id},GeneratorMachines=null};
        var legacyLimit=H5050AnnualOfficeRequirement.ResolveCoolingLimit(legacyProject,new[]{legacyCold});
        Need(commonLimit is not null&&commonLimit==legacyLimit&&Near(commonLimit.SpecificAnnualLimit,19.95),
            "historical single-zone and native common-zone Eq82 use one identical operator");
        Need(H5050AnnualOfficeRequirement.ResolveCoolingLimit(request.Project,new[]{legacyCold}) is null,
            "incomplete physical cooling roster must not inherit the homogeneous annual limit");
        var checkMatrix=new List<object>();
        var failures=new List<string>();
        var failedGroups=new HashSet<string>(StringComparer.Ordinal);
        void Probe(string name,Action test,params string[] prerequisites)
        {
            var blocked=prerequisites.Where(failedGroups.Contains).ToArray();
            if(blocked.Length>0)
            {
                failedGroups.Add(name);
                failures.Add(name+": blocked by "+string.Join(", ",blocked));
                checkMatrix.Add(new{Check=name,Status="BLOCKED",Dependencies=blocked,Error=(string?)null});
            }
            else try
            {
                test();
                checkMatrix.Add(new{Check=name,Status="PASS",Dependencies=prerequisites,Error=(string?)null});
            }
            catch(Exception ex)
            {
                failedGroups.Add(name);
                failures.Add(name+": "+ex.Message);
                checkMatrix.Add(new{Check=name,Status="FAIL",Dependencies=prerequisites,Error=ex.ToString()});
                Console.WriteLine("CHECK FAIL "+name+": "+ex.Message);
            }
            Save(directory,"M01-check-matrix",new{Status=failures.Count==0?"IN_PROGRESS":"FAIL_OR_BLOCKED",Checks=checkMatrix});
        }
        var componentRuns=new List<EawOrchestrationResult>();
        foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
        {
            EawOrchestrationResult? calculatedRun=null;
            string key=basis.ToString()+"/";
            Probe(key+"execute",()=>{
                calculatedRun=new At2025EawCalculationOrchestrator().Calculate(request with{ClimateBasis=basis});
                componentRuns.Add(calculatedRun);
                Save(directory,"M01-reference-services-"+basis,new{calculatedRun.CommonMonthlyReferencePair,calculatedRun.CommonMonthlyAnnualCoolingLimit,calculatedRun.Diagnostics});
                Save(directory,"M01-native-components-"+basis,new{Status="NATIVE_COMPONENT_TRACE",calculatedRun.Stage,
                    Exception=calculatedRun.Exception?.ToString(),calculatedRun.Diagnostics,calculatedRun.H5056DhwPreBalance,calculatedRun.H5056HeatingPeriods,
                    calculatedRun.H5057Rlt,calculatedRun.AhuMonthlyHandoff,calculatedRun.H5056HeatingDhw,calculatedRun.CommonMonthlyHeatingGeneration,calculatedRun.CommonMonthlyCoolingGeneration,
                    calculatedRun.CommonMonthlyActualEnergy,HasFinalEnergy=calculatedRun.H5050FinalEnergy is not null});
                Need(calculatedRun.Exception is null,"calculated state exception: "+calculatedRun.Exception);
            });
            if(calculatedRun is null)
            {
                foreach(var group in new[]{"actual-pair","thermal","mixed-topology","mixed-heating","hp-intervals","installed-reference","annual-cooling","zul-air","annual-requirement","reference-fans","independent-reference"})
                    Probe(key+group,()=>{},key+"execute");
                continue;
            }
            var run=calculatedRun;
            var mixedBenchmark=run.CommonMonthlyMixedReferenceBenchmark;
            var referenceThermal=run.CommonMonthlyReferenceThermal;
            Probe(key+"actual-pair",()=>{
            Need(run.CommonMonthlyActualPair is {Count:2}&&run.CommonMonthlyActualPair.All(e=>!e.IsComplete)&&
                run.CommonMonthlyActualPair.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate}),
                "one ordinary transaction calculates both distinct Actual climate candidates");
            });
            Probe(key+"thermal",()=>{
            // Eq75/76 select by REAL gamma, not the independently recalculated
            // reference gamma. A reference gamma above two can still have
            // positive Eq77 heat in a real heating month.
            var activeReference=H5050B12LGainBoundary.CalculateForReference(9,100,150,140,100,300,2);
            var expectedEta=(1d-9d)/(1d-27d);
            Need(activeReference.Branch=="Eq77"&&Near(activeReference.Utilization,expectedEta)&&
                Near(activeReference.RequiredHeat,100-expectedEta*300)&&activeReference.RequiredHeat>0&&
                H5050EquationKernel.AllowableMonthlyUsefulHeating(100,300,2)==0,
                "reference month must not apply the generic HWB gamma>2 gate");
            var inactiveReference=H5050B12LGainBoundary.CalculateForReference(9,100,250,240,100,50,2);
            Need(inactiveReference.Branch=="Eq76"&&inactiveReference.RequiredHeat==0,
                "real gamma above two selects no heating even with low reference gamma");
            var signedReference=H5050B12LGainBoundary.CalculateForReference(9,-100,50,40,-80,30,2);
            Need(signedReference.Branch=="Eq75"&&signedReference.RequiredHeat==0&&Near(signedReference.Utilization,-80d/30d),
                "signed Eq73 and Eq75 reference heat boundary");
            var signedBase=H5050B12LGainBoundary.CalculateForReference(9,100,10,-10,100,-10,2);
            Need(signedBase.Branch=="Eq77"&&Near(signedBase.Utilization,1)&&Near(signedBase.RequiredHeat,110),
                "real base gains and gains including recovery have distinct sign and ratio roles");
            if(referenceThermal is null)throw new InvalidOperationException("Missing independent Ref/Zul thermal baselines");
            if(mixedBenchmark is null)throw new InvalidOperationException("Missing independent mixed reference benchmark");
            Need(referenceThermal.Count==4&&referenceThermal.All(x=>
                x.Value.Zones.Count==4&&x.Key is not (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)),
                "independent four Ref/Zul thermal baselines, no reuse of Actual energy");
            Save(directory,"M01-reference-thermal-"+basis,referenceThermal);
            Save(directory,"M01-mixed-reference-benchmark-"+basis,new{run.CommonMonthlyMixedReferenceBenchmark,run.Diagnostics});
            Need(ReferenceEquals(referenceThermal,mixedBenchmark.ReferenceThermal)&&
                referenceThermal[H5050ScenarioKind.AllowableReferenceClimate].HeatingDemand.ToArray()
                    .SequenceEqual(mixedBenchmark.ConventionalHeating.Reference.MonthlyHwbKilowattHours)&&
                referenceThermal[H5050ScenarioKind.AllowableSiteClimate].HeatingDemand.ToArray()
                    .SequenceEqual(mixedBenchmark.ConventionalHeating.Site.MonthlyHwbKilowattHours)&&
                Near(referenceThermal[H5050ScenarioKind.AllowableReferenceClimate].AnnualHeatingDemandKilowattHours/
                    mixedBenchmark.ConventionalHeating.GrossAreaSquareMetres,mixedBenchmark.ConventionalHeating.Iteration.AchievedAnnualHeatingDemand),
                "one canonical Eq10 thermal iteration and shared fixed RK LT for reference equipment and reporting");
            });
            Probe(key+"mixed-topology",()=>{
            if(mixedBenchmark is null)throw new InvalidOperationException("Missing mixed reference benchmark");
            Need(!mixedBenchmark.StatutoryAdmission&&mixedBenchmark.HeatPumpDhwTopology.HasCirculation&&
                mixedBenchmark.ReferenceDhw.SystemUnitCount==1&&mixedBenchmark.SiteDhw.SystemUnitCount==1&&
                Near(mixedBenchmark.ReferenceDhw.StorageVolumePerSystemLitres,mixedBenchmark.SiteDhw.StorageVolumePerSystemLitres)&&
                mixedBenchmark.HeatPumpCombinedRatingKw>0&&mixedBenchmark.ReferenceDhw.RecoverableLosses.AnnualSum>0&&
                mixedBenchmark.SiteDhw.RecoverableLosses.AnnualSum>0,"independent direct-electric DHW reference topology and RK/SK recovery");
            Need(mixedBenchmark.ConventionalHeating.ReferenceEnergy is {Scenario.IsComplete:false}&&
                mixedBenchmark.ConventionalHeating.SiteEnergy is {Scenario.IsComplete:false},
                "independently settled conventional RH benchmark pair: "+mixedBenchmark.ConventionalHeating.EnergyHold);
            Console.WriteLine("PASS independent conventional RH benchmark and separate HP DHW prebalance; no mixed Zul posting");
            });
            Probe(key+"mixed-heating",()=>{
            if(mixedBenchmark is null)throw new InvalidOperationException("Missing mixed reference benchmark");
            Need(mixedBenchmark.ReferenceHeatPump is {StatutoryAdmission:false}&&mixedBenchmark.SiteHeatPump is {StatutoryAdmission:false},
                "independent reference HP generation RK/SK: "+mixedBenchmark.HeatPumpHold);
            var selectedReference=mixedBenchmark.ReferenceMixedHeating??throw new InvalidOperationException(
                "Missing RK mixed-service selection: "+mixedBenchmark.HeatPumpHold);
            var selectedSite=mixedBenchmark.SiteMixedHeating??throw new InvalidOperationException(
                "Missing SK mixed-service selection: "+mixedBenchmark.HeatPumpHold);
            Need(selectedReference.Scenario==H5050ScenarioKind.AllowableReferenceClimate&&
                selectedSite.Scenario==H5050ScenarioKind.AllowableSiteClimate,
                "independent mixed reference heating/DHW scenario identity");
            foreach(var selected in new[]{selectedReference,selectedSite})
            {
                var isRk=selected.Scenario==H5050ScenarioKind.AllowableReferenceClimate;
                var gas=(isRk?mixedBenchmark.ConventionalHeating.ReferenceEnergy:mixedBenchmark.ConventionalHeating.SiteEnergy)!.Energy;
                var hpEnergy=(isRk?mixedBenchmark.ReferenceHeatPump:mixedBenchmark.SiteHeatPump)!.Energy;
                Need(!selected.StatutoryAdmission&&selected.Ledger.Flows.Count==4&&
                    selected.Ledger.Flows.All(f=>!f.IsExport)&&
                    selected.Ledger.Flows.Count(f=>f.Use==H5050EnergyUse.SpaceHeating&&f.Carrier==H5050EnergyCarrier.GaseousFossil)==1&&
                    selected.Ledger.Flows.Count(f=>f.Use==H5050EnergyUse.DomesticHotWater&&f.Carrier==H5050EnergyCarrier.Electricity)==1,
                    "no hypothetical gas DHW or HP space heat duplicated");
                var gasZones=(isRk?mixedBenchmark.ConventionalHeating.ReferenceEnergy:mixedBenchmark.ConventionalHeating.SiteEnergy)!.Zones;
                var hpZones=(isRk?mixedBenchmark.ReferenceHeatPump:mixedBenchmark.SiteHeatPump)!.Zones;
                foreach(var balances in new[]{gasZones,hpZones})
                {
                    Need(balances.Count==4&&balances.All(z=>z.AirHeating is not null&&z.HeatingInletWithoutAir is not null),
                        "independent gas/HP reference Eq74 air boundary");
                    Need(balances.Any(z=>Enumerable.Range(0,12).Any(m=>!Near(z.HeatingInlet[m],z.HeatingInletWithoutAir![m]))),
                        "air loss/recovery must reach reference generator, not only downstream ledger");
                    var period=ReferenceEquals(balances,gasZones)?
                        (isRk?mixedBenchmark.ConventionalHeating.ReferenceEnergy:mixedBenchmark.ConventionalHeating.SiteEnergy)!.Period:
                        (isRk?mixedBenchmark.ReferenceHeatPump:mixedBenchmark.SiteHeatPump)!.Period;
                    foreach(var zone in balances)
                    {
                        var trace=zone.HeatingBalance??throw new InvalidOperationException("Missing native reference Eq74 monthly trace.");
                        var calculated=period.Zones.Single(p=>p.ZoneId==zone.Id);
                        Need(trace.Count==12,"reference Eq74 exact twelve month trace");
                        for(int month=0;month<12;month++)
                        {
                            var row=trace[month];var p=calculated.Months[month];
                            Need(row.Month==month+1&&Near(row.HeatingDays,p.HeatingDays!.Value)&&
                                Near(row.HeatingFraction,p.HeatingFraction!.Value)&&
                                Near(row.Transfer,Math.Max(0,p.HeatTransferHeatingKilowattHours*row.HeatingFraction))&&
                                Near(row.BaseGains,Math.Max(0,p.BaseHeatGainsHeatingKilowattHours*row.HeatingFraction))&&
                                Near(row.UnclippedInlet,row.Transfer+row.Emission+row.DistributionAndStorage+row.AirLoss-
                                    row.Utilization*(row.BaseGains+row.RecoverableHeating+row.RecoverableDhw+row.RecoverableAir))&&
                                Near(row.UnrestrictedEq74Heat,Math.Max(0,row.UnclippedInlet))&&
                                Near(row.Inlet,row.HeatingDays>0?row.UnrestrictedEq74Heat:0)&&
                                Near(row.HeatingCalendarExcludedHeat,row.UnrestrictedEq74Heat-row.Inlet)&&
                                Near(row.Inlet+row.HeatingCalendarExcludedHeat,row.UnrestrictedEq74Heat)&&
                                Near(row.Inlet,zone.HeatingInlet[month])&&
                                (!row.CalendarConflict||row.HeatingDays==0&&row.HeatingFraction>0&&row.HeatingCalendarExcludedHeat>0),
                                "reference native Eq59–63 timebase, Eq74 raw balance and explicit inactive-calendar residual");
                            if(row.CalendarConflict)
                                Console.WriteLine($"REFERENCE CALENDAR CONFLICT {selected.Scenario}/{zone.Id.Value}/{month+1}: fH={row.HeatingFraction:R}, Eq74 unallocated={row.HeatingCalendarExcludedHeat:R} kWh; nonposting");
                        }
                    }
                }
                for(int month=0;month<12;month++)
                {
                    Need(Near(selected.HeatingEnergyDemand[month],gas.HeatingFuel[month]+gas.HeatingPump[month]+gas.Burner[month]+
                        gas.HeatingBufferPump[month]+gas.BiomassBlower[month]+hpEnergy.DhwDrive[month]+hpEnergy.DhwAuxiliary[month])&&
                        Near(selected.HeatingEnergyDemand[month],selected.Ledger.Flows.Sum(f=>f.EnergyKilowattHours[month])),
                        "independent mixed RH/TW monthly carrier selection");
                }
                Console.WriteLine($"PASS mixed reference {selected.Scenario} HEB including indirect air losses, excluding fans: {selected.AnnualHeatingEnergyDemand:R} kWh/a");
            }
            });
            Probe(key+"hp-intervals",()=>{
            if(mixedBenchmark is null||mixedBenchmark.ReferenceHeatPump is null||mixedBenchmark.SiteHeatPump is null)
                throw new InvalidOperationException("Missing independent reference HP intervals");
            foreach(var hp in new[]{mixedBenchmark.ReferenceHeatPump!,mixedBenchmark.SiteHeatPump!})
            {
                Need(hp.Zones.Count==4&&hp.Energy.Intervals.Count>0&&hp.DhwExpenditure.UsefulDemandKwh>0&&
                    hp.DhwExpenditure.ReferenceFinalEnergyKwh>0&&hp.DhwExpenditure.ReferenceAuxiliaryKwh>0,
                    "independent reference HP four-zone upstream, interval conversion and DHW expenditure");
                Need(hp.Energy.StorageAndAuxiliaryVerified&&
                    Near(hp.Dhw.StorageVolumePerSystemLitres,Math.Max(250,2.5*hp.Dhw.TotalReferenceFloorAreaSquareMetres))&&
                    Near(hp.Dhw.StorageDailyStandbyLossPerSystemKilowattHours,0.4+0.2*Math.Pow(hp.Dhw.StorageVolumePerSystemLitres,0.4))&&
                    Near(hp.Dhw.StorageMeanTemperatureCelsius,60)&&Near(hp.Dhw.StorageConnectionLossPerSystemWattsPerKelvin,0.66),
                    "HP reference indirect storage and applicable auxiliary source quantities independently verified");
                Need(Near(hp.Energy.DesignRatingKw,mixedBenchmark.HeatPumpCombinedRatingKw)&&
                    hp.Energy.ExecutedRatingKw>=hp.Energy.DesignRatingKw&&hp.Energy.ExecutedRatingKw>hp.Energy.MinimumJointRatingKw&&
                    hp.Energy.Intervals.All(i=>i.HeatingHours>=0&&i.DhwHours>=0&&i.HeatingHours+i.DhwHours<=i.CalendarHours+1e-8),
                    "independent HP joint calendar and explicit capacity sizing");
                var sizing=hp.Energy.SizingEvidence??throw new InvalidOperationException("Missing independent reference HP sizing reconstruction");
                Need(sizing.Months.Select(m=>m.Month).SequenceEqual(Enumerable.Range(1,12))&&
                    Near(sizing.MinimumRequiredKw,sizing.Months.Max(m=>m.RequiredMinimumKw))&&
                    Near(sizing.MinimumRequiredKw,hp.Energy.MinimumJointRatingKw)&&
                    Near(sizing.ExecutedNominalKw,Math.Max(sizing.DesignCandidateKw,sizing.MinimumRequiredKw*(1+1e-8)+1e-9))&&
                    Near(sizing.ExecutedNominalKw,hp.Energy.ExecutedRatingKw)&&sizing.ExecutedNominalKw<=400,
                    "independent monthly minimum and exact deterministic reference sizing policy");
                Console.WriteLine($"PASS HP Eq103 design={hp.Energy.DesignRatingKw:R}, independently reconstructed joint minimum={hp.Energy.MinimumJointRatingKw:R}, executed={hp.Energy.ExecutedRatingKw:R} kW");
                for(int month=0;month<12;month++)
                    Need((hp.Period.Zones[0].MonthlyHeatingDays![month]>0||
                            hp.Energy.RequiredHeating[month]==0&&hp.Energy.Intervals.Where(i=>i.Month==month+1).All(i=>i.HeatingHours==0))&&
                        Near(hp.Energy.RequiredHeating[month],hp.Zones.Sum(z=>z.HeatingInlet[month]))&&
                        Near(hp.Energy.RequiredHeating[month],hp.Energy.HeatingDrive[month]+hp.Energy.HeatingEnvironmentalHeat[month])&&
                        Near(hp.Energy.RequiredDhw[month],hp.Energy.DhwDrive[month]+hp.Energy.DhwEnvironmentalHeat[month]),
                        "reference HP monthly service conversion closure");
                Console.WriteLine($"PASS independent HP DHW expenditure: {hp.DhwExpenditure.AllowableElectricityKwh:R} kWh/a");
            }
            });
            Probe(key+"installed-reference",()=>{
            var referencePair=run.CommonMonthlyReferencePair??throw new InvalidOperationException("M01 missing reference-ventilation service calculation");
            Need(referencePair.Count==2&&referencePair.All(e=>!e.IsComplete)&&
                referencePair.Select(e=>e.Scenario).ToHashSet().SetEquals(new[]{H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate}),
                "independent installed-equipment reference-ventilation comparison RK/SK: "+string.Join("; ",run.Diagnostics.Select(d=>d.Code+":"+d.Message)));
            foreach(var candidate in referencePair)
            {
                VerifyR2ActualServices(candidate.Ledger.Flows);
                for(int month=0;month<12;month++)
                    Need(Near(candidate.FinalEnergyDemand[month],candidate.Ledger.Flows.Where(f=>!f.IsExport&&f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[month])),
                        "independent Ref candidate carrier balance "+candidate.Scenario+"/"+(month+1));
                Console.WriteLine($"PASS Ref installed-equipment comparison {candidate.Scenario}: EEB={candidate.FinalEnergyDemand.AnnualSum:R}");
            }
            });
            Probe(key+"annual-cooling",()=>{
            Need(run.CommonMonthlyAnnualCoolingLimit is {} limit&&Near(limit.DefaultCoolingDemand,50)&&Near(limit.TechnologyFactor,.3)&&Near(limit.SpecificAnnualLimit,19.95),
                "H5050 Eq82 OFFICE compression annual RK cooling limit");
            });
            Probe(key+"annual-requirement",()=>{
            if(mixedBenchmark is null||mixedBenchmark.ReferenceAllowable is null)throw new InvalidOperationException("Missing RK allowable energy");
            var zulRk=mixedBenchmark.ReferenceAllowable;
            foreach(var pair in new[]{(mixedBenchmark.ReferenceAllowable,mixedBenchmark.ReferenceHeatPump),(mixedBenchmark.SiteAllowable,mixedBenchmark.SiteHeatPump)})
            {
                var state=pair.Item1??throw new InvalidOperationException("Missing independent allowable scenario");
                var hp=pair.Item2??throw new InvalidOperationException("Missing independent allowable HP");
                var bound=state.Energy.ReferenceRequirementBoundary??throw new InvalidOperationException("Missing reference requirement boundary");
                var plant=bound.IndependentPlant??throw new InvalidOperationException("Missing independently executed reference plant");
                Need(bound.Plans.Count==4&&bound.Plans.Select(p=>p.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(new[]{"Z1","Z2","Z3","Z4"})&&
                    bound.Plans.All(p=>p.ReferenceGenerator==H5050ReferenceGenerator.GasCondensing&&p.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true})&&
                    ReferenceEquals(bound,state.ReferenceServiceBinding)&&
                    bound.IndependentConventionalPlant is {ReferenceTechnology:"GasCondensing",FuelHeating:{Length:12} gas,AuxiliaryHeating:{Length:12} rhAux}&&
                    bound.CalculatedServiceAllowanceKwh is double allowance&&Near(allowance,hp.DhwExpenditure.AllowableElectricityKwh)&&
                    plant.ReferenceDhwService is {} service&&Near(service.AllowableElectricityKwh,hp.DhwExpenditure.AllowableElectricityKwh)&&
                    plant.ElectricityDhw is {Length:12} drive&&plant.AuxiliaryDhw is {Length:12} aux&&
                    Enumerable.Range(0,12).All(m=>Near(drive[m],hp.Energy.DhwDrive[m])&&Near(aux[m],hp.Energy.DhwAuxiliary[m])&&
                        Near(gas[m],state.Energy.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating).Sum(f=>f.EnergyKilowattHours[m]))&&
                        Near(rhAux[m]+aux[m],state.Energy.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.HeatingAuxiliary).Sum(f=>f.EnergyKilowattHours[m]))),
                    "independent conventional RH and combined HP TW plans and selected monthly carrier receipts must bind to each allowable climate");
            }
            Need(mixedBenchmark.AnnualReferenceRequirement is {} annual&&
                Near(annual.HeatingIncludingHeatingFan,zulRk.Energy.HeatingEnergyDemand.AnnualSum/zulRk.Energy.GrossFloorAreaSquareMetres)&&
                Near(annual.AnnualCoolingLimit,19.95)&&Near(annual.AnnualAllowableEeb,
                    annual.HeatingIncludingHeatingFan+annual.AnnualCoolingLimit+annual.LightingBenchmarkComponent+annual.OperationalElectricity),
                "independent annual RK Eq84 reference requirement including heating fan");
            });
            Probe(key+"zul-air",()=>{
            if(mixedBenchmark is null)throw new InvalidOperationException("Missing mixed reference benchmark");
            var zulRk=mixedBenchmark.ReferenceAllowable??throw new InvalidOperationException("Zul RK air service: "+mixedBenchmark.AllowableAirHold);
            var zulSk=mixedBenchmark.SiteAllowable??throw new InvalidOperationException("Zul SK air service: "+mixedBenchmark.AllowableAirHold);
            Need(zulRk.Energy.Scenario==H5050ScenarioKind.AllowableReferenceClimate&&zulSk.Energy.Scenario==H5050ScenarioKind.AllowableSiteClimate,
                "independent Zul monthly scenario identity");
            foreach(var zul in new[]{zulRk,zulSk})
            {
                Need(!zul.StatutoryAdmission&&!zul.Energy.IsComplete&&!zul.Ventilation.SourceSurfaceClosed&&
                    zul.Ventilation.Zones.All(z=>!z.SourceInputsClosed&&z.CoolingCharacteristicReceipts.Where(x=>x is {SourceSupported:false}).All(x=>
                        x!.RawCharacteristic<0&&double.IsFinite(x.RawCharacteristic)&&x.CandidateEnergy==0))&&
                    zul.Ventilation.Zones.Count==4&&zul.Cooling.Branches.Count==4&&zul.Steam.Count==2&&
                    zul.Cooling.GeneratorId==request.CoolingDefinitions.Single().GeneratorMachines!.Single().Id&&
                    zul.Cooling.PumpId==zul.PhysicalPumpId&&
                    zul.Cooling.SourceInputsClosed==zul.Ventilation.Zones.All(z=>z.SynchronizedTreatmentEquationsVerified)&&
                    !zul.Cooling.StatutoryAdmission&&
                    !string.IsNullOrWhiteSpace(zul.PhysicalPumpId),
                    "independent Zul air owner and comparative ledger");
                Need(zul.Ventilation.Zones.All(z=>z.SynchronizedTreatmentEquationsVerified==
                    (z.CoolingCharacteristicReceipts.Count==12&&z.CoolingCharacteristicReceipts.All(x=>x is not {SourceSupported:false}))),
                    "scoped CAV verification must distinguish supported and unsupported raw characteristic rows");
                for(int month=0;month<12;month++)
                {
                    Need(Near(zul.Energy.FinalEnergyDemand[month],zul.Energy.Ledger.Flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[month]))&&
                        Near(zul.Energy.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[month]),zul.HeatingFan[month]+zul.CoolingFan[month])&&
                        Near(zul.Energy.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Cooling).Sum(f=>f.EnergyKilowattHours[month]),zul.Cooling.ServiceEnergy.CoolingElectricity[month])&&
                        Near(zul.Energy.CoolingEnergyDemand[month],zul.Cooling.Final.MonthlyCoolingEnergyDemand[month]),
                        "Zul monthly service and once-only air transport settlement");
                }
                Console.WriteLine($"PASS independent Zul monthly comparison {zul.Energy.Scenario}: EEB={zul.Energy.FinalEnergyDemand.AnnualSum:R}");
            }
            });
            Probe(key+"reference-fans",()=>{
            if(mixedBenchmark is null)throw new InvalidOperationException("Missing mixed reference benchmark");
            var rkFan=mixedBenchmark.ReferenceFan??throw new InvalidOperationException("Missing reference RK fan boundary: "+mixedBenchmark.ReferenceFanHold);
            var skFan=mixedBenchmark.SiteFan??throw new InvalidOperationException("Missing reference SK fan boundary: "+mixedBenchmark.ReferenceFanHold);
            Need(rkFan.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate&&skFan.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate,
                "H5050 Eq58–67 independent RK/SK reference fan identity");
            foreach(var fan in new[]{rkFan,skFan})
            {
                var pre=fan.ReferenceRecovery??throw new InvalidOperationException("Missing independent reference TW recovery receipt");
                var independentHp=mixedBenchmark.IndependentReference??throw new InvalidOperationException("Missing independent reference equipment");
                var hp=fan.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate?independentHp.ReferenceHp:independentHp.SiteHp;
                Need(fan.RecoveryAndCalendarVerified&&pre.IsCalculated&&pre.Zones.Count==4&&!fan.StatutoryAdmission,
                    "reference TW recovery and CAV calendar source evidence independent of HP capacity");
                foreach(var zone in fan.Zones)
                    for(int month=0;month<12;month++)
                        Need(Near(zone.ReferenceDhwRecovery[month],pre.Zones.Single(z=>z.ZoneId==zone.Id).RecoverableDhwLossesKilowattHours[month])&&
                            Near(zone.ReferenceDhwRecovery[month],hp.Zones.Single(z=>z.Id==zone.Id).RecoverableDhw[month]),
                            "same canonical Eq21 recovery for reference fan and independent reference HP");
                var physical=(run.CommonMonthlyActualPair??throw new InvalidOperationException("Missing actual pair")).Single(e=>e.Scenario==fan.ActualWithReferenceFanClassification.Scenario);
                Need(!fan.StatutoryAdmission&&!fan.ActualWithReferenceFanClassification.IsComplete&&fan.Zones.Count==4&&fan.Period.ExecutableHeatingPeriodClosed,
                    "independent reference DHW gain and reference fan calendar");
                foreach(var zone in fan.Zones)
                    for(int month=0;month<12;month++)
                        Need(Near(fan.Demand.Zones.Single(z=>z.ZoneId==zone.Id).HeatGainsHeating[month],zone.RealBaseGains[month]+zone.ReferenceDhwRecovery[month]),
                            "Eq60 real gain plus independent TW recovery");
                for(int month=0;month<12;month++)
                    Need(Near(fan.HeatingFan[month]+fan.CoolingFan[month],physical.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours[month]))&&
                        Near(fan.ActualWithReferenceFanClassification.FinalEnergyDemand[month],physical.FinalEnergyDemand[month])&&
                        Near(fan.ActualWithReferenceFanClassification.PrimaryEnergyDemand[month],physical.PrimaryEnergyDemand[month]),
                        "reference fan reclassification conserves actual energy purchase");
                Console.WriteLine($"PASS H5050 {fan.Scenario} reference TW fan calendar; heating={fan.HeatingFan.AnnualSum:R}, cooling={fan.CoolingFan.AnnualSum:R} kWh/a");
            }
            });
            Probe(key+"independent-reference",()=>{
            if(mixedBenchmark is null)throw new InvalidOperationException("Missing mixed reference benchmark");
            var independent=mixedBenchmark.IndependentReference??throw new InvalidOperationException("Independent real-envelope Ref: "+mixedBenchmark.IndependentReferenceHold);
            Need(independent.Conventional.UsesRealReferenceTransmission&&
                Near(independent.Conventional.EquipmentDesignTransmission,run.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin)&&
                !independent.StatutoryAdmission&&independent.Conventional.FullReferenceEnergyAvailable&&
                independent.Reference.Energy.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate&&
                independent.Site.Energy.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate,
                "independent Ref real LT, independent gas/HP equipment, exact RK/SK states");
            foreach(var pair in new[]{(Air:independent.Reference,Hp:independent.ReferenceHp),(Air:independent.Site,Hp:independent.SiteHp)})
            {
                var e=pair.Air.Energy;
                Need(pair.Air.ReferenceServiceBinding is {IndependentPlant:{},IndependentConventionalPlant:{},CalculatedServiceAllowanceKwh:{}} binding&&
                    binding.Plans.All(p=>p.ReferenceGenerator==H5050ReferenceGenerator.GasCondensing)&&
                    e.ReferenceRequirementBoundary is null,"Ref service receipt must be independent of Zul requirement admission");
                Need(!e.IsComplete&&pair.Hp.Energy.StorageAndAuxiliaryVerified&&pair.Hp.Zones.Count==4&&pair.Hp.Energy.Intervals.Count>0&&
                    e.Ledger.Flows.Any(f=>f.Use==H5050EnergyUse.DomesticHotWater&&f.Carrier==H5050EnergyCarrier.Electricity&&f.EnergyKilowattHours.AnnualSum>0)&&
                    e.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.DomesticHotWater).All(f=>f.Carrier==H5050EnergyCarrier.Electricity),
                    "independent Ref mixed equipment settlement, not installed DHW");
                for(int month=0;month<12;month++)
                    Need(Near(e.FinalEnergyDemand[month],e.Ledger.Flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[month]))&&
                        Near(pair.Hp.Energy.RequiredDhw[month],pair.Hp.Energy.DhwDrive[month]+pair.Hp.Energy.DhwEnvironmentalHeat[month]),
                        "Ref independent monthly carrier and HP conversion balance");
                Console.WriteLine($"PASS independent real-envelope {e.Scenario}: EEB={e.FinalEnergyDemand.AnnualSum:R}");
            }
            });
        }
        Need(EawCalculateCompleteComponent.AvailableCalculationModels(m).SequenceEqual(new[]{"MONTHLY"}),
            "ordinary common AHU exposes only native MONTHLY");
        var disabled=new GH_TestDataAccess().WithInput(0,model).WithInput(1,false).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(disabled);
        var disabledData=(disabled.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Need(disabledData is {Status:"NotRun",IsComplete:false,SixStateProduction:null},"common native MONTHLY Run=false cannot calculate");
        var wrongRoute=new GH_TestDataAccess().WithInput(0,model).WithInput(1,true).WithInput(2,"ISO52016");
        new EawCalculateCompleteComponent().TestSolve(wrongRoute);
        var wrongData=(wrongRoute.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Need(wrongData is {Status:"Failed",IsComplete:false,SixStateProduction:null},"common native MONTHLY rejects hourly fallback");
        Console.WriteLine("PASS ordinary common AHU Calculate route, disabled execution and no hourly fallback");
        var da=new GH_TestDataAccess().WithInput(0,model).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(da);
        var data=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        if(data is null)
        {
            Save(directory,"M01-result",new{Status="NO_CALCULATE_RESULT"});
            throw new InvalidOperationException("M01 ACCEPTANCE HOLD: no ordinary Calculate result");
        }
        var receipt=data.SixStateProduction;
        Save(directory,"M01-result",new{data.Status,data.IsComplete,data.SourceModelFingerprint,data.Diagnostics,Receipt=receipt,NativeRhino="NOT_RUN"});
        Need(data.SourceModelFingerprint==m.ValueFingerprint,"Calculate did not execute on the ordinary model: "+string.Join("; ",data.Diagnostics.Select(d=>d.Code+":"+d.Message)));
        foreach(var run in componentRuns)
            Probe(run.Request.ClimateBasis+"/native-chain",()=>Need(run.Exception is null&&run.H5057Rlt is {SourceSurfaceClosed:true}&&run.AhuMonthlyHandoff is {SourceClosed:true}&&
                run.H5056HeatingDhw is {Zones.Count:4},"native component chain "+run.Request.ClimateBasis+" / "+run.Stage+
                ": "+run.Exception?.Message+" "+string.Join("; ",run.Diagnostics.Select(d=>d.Code+":"+d.Message))));
        foreach(var run in componentRuns)
        {
            Probe(run.Request.ClimateBasis+"/actual-heating-and-cooling",()=>{
            var g=run.CommonMonthlyHeatingGeneration?.Single()??throw new InvalidOperationException("M01 missing combined generator receipt");
            var combined=g.CombinedInlets??throw new InvalidOperationException("M01 missing combined Eq74 inlets");
            var hs=run.H5056HeatingDhw!.Zones;
            Need(run.H5056HeatingDhw.NormativelyClosed&&hs.All(z=>z.Readiness.EquationChainRecertified&&
                z.Readiness.SourceInputsClosed&&!z.Readiness.Part2NumericallyAccepted&&
                z.Readiness.ProfileId=="AT2025-H5056-NativeCommonGasLocalElectricDhw-v1"&&z.Readiness.OpenFindings.Count==0),
                "native H5056 equation-chain readiness is established independently of H5050 and Part-2");
            Need(g.GeneratorId==hotIds[0]&&g.LocalInlets.Count==0&&!g.HasIndependentServicePartition&&
                !g.StatutoryAdmission&&combined.Count==4&&combined.Select(c=>c.Owner.ZoneId.Value).ToHashSet().SetEquals(zones),
                "one combined boiler with no fabricated physical service allocation");
            foreach(var c in combined)
            {
                var z=hs.Single(x=>x.ZoneId==c.Owner.ZoneId);
                for(int month=0;month<12;month++)
                    Need(Near(c.PreparedCombined[month],z.RequiredHeatingGeneratorInletKilowattHours![month])&&
                        Near(c.IndirectAirReference[month],z.AirHeating!.IndirectSupply[month])&&
                        Near(c.SignedRoomBalance[month],c.PreparedCombined[month]-c.IndirectAirReference[month]),
                        "exact native Eq74/Eq188 accounting difference "+run.Request.ClimateBasis);
            }
            for(int month=0;month<12;month++)
                Need(Near(g.RequiredHeat[month],combined.Sum(x=>x.PreparedCombined[month]))&&
                    Near(g.AhuHeat[month],combined.Sum(x=>x.IndirectAirReference[month]))&&
                    Near(g.ZoneHeat[month]+g.AhuHeat[month],g.RequiredHeat[month])&&
                    Near(g.GasFuel[month],g.RequiredHeat[month]+g.GenerationLoss[month])&&
                    Near(g.GasFuel[month],hs.Sum(x=>x.Ledger.GenerationFinalEnergyGaseousHeating[month]))&&
                    Near(g.LocalAuxiliary[month],combined.Sum(x=>x.LocalAuxiliary[month])),
                    "one common boiler normative heat/fuel/auxiliary conservation "+run.Request.ClimateBasis);
            if(run.Request.ClimateBasis==ClimateBasis.Site)
            {
                var deficits=combined.SelectMany(c=>Enumerable.Range(0,12).Where(month=>c.SignedRoomBalance[month]< -1e-8)
                    .Select(month=>(Zone:c.Owner.ZoneId.Value,Month:month,Row:c))).ToArray();
                Need(deficits.Length==2&&deficits.Select(x=>x.Zone).ToHashSet().SetEquals(new[]{"Z1","Z2"})&&
                    deficits.All(x=>x.Month==6&&Near(x.Row.PreparedCombined[6],55.78403261640137)&&
                        Near(x.Row.IndirectAirReference[6],81.76067086391885)&&Near(x.Row.SignedRoomBalance[6],-25.976638247517478)),
                    "SK July regression: preserve original calculated Eq74, Eq188 and signed difference");
            }
            else Need(Near(g.GasFuel.AnnualSum,13700.034705326303),"RK previous qualified numerical component parity");
            Console.WriteLine($"PASS actual {run.Request.ClimateBasis} combined Eq74 boiler: annual heat={g.RequiredHeat.AnnualSum:R}, gas={g.GasFuel.AnnualSum:R}; no independent physical allocation");
            var coolingReceipt=run.CommonMonthlyCoolingGeneration??throw new InvalidOperationException("M01 missing actual common H5058 component receipt");
            Need(coolingReceipt.SourceInputsClosed&&!coolingReceipt.StatutoryAdmission&&coolingReceipt.GeneratorId==coldIds[0]&&
                coolingReceipt.Generation.Machines.Count==1&&coolingReceipt.Generation.Machines[0].Id==coldIds[0]&&
                coolingReceipt.PumpId==request.CoolingDefinitions.Single().IndependentPumps!.Single().Id&&
                coolingReceipt.Branches.Count==4&&coolingReceipt.Branches.Select(b=>b.ZoneId.Value).ToHashSet().SetEquals(zones),
                "actual common chiller and once-only physical pump roster");
            var coverage=coolingReceipt.Coverage;
            Need(Near(coverage.UnallocatedKilowattHours,coolingReceipt.Branches.Sum(b=>b.Ledger.UnallocatedCorrectedCooling.AnnualSum))&&
                Near(coverage.ZeroPeriodUnallocatedKilowattHours,coverage.UnallocatedKilowattHours)&&
                Near(coverage.Months.Sum(x=>x.InPeriodShortfall),0)&&coverage.UnallocatedKilowattHours>0,
                "M01 Actual cooling: independently verified outside-period demand is not in-period equipment shortfall");
            // A common physical generator does not require coincident room
            // cooling periods. Exercise a synthetic second zone's verified
            // positive period without changing the installed equipment.
            var inactiveBranch=coolingReceipt.Branches[0];
            var activeBranch=coolingReceipt.Branches[1];
            var activeLedger=activeBranch.Ledger;
            var zero=MonthlyValues<EnergyKWh>.Zero;
            var fActive=H5058EquationKernel.CoolingPeriodFractionsFromEq8Inputs(activeLedger.ModifiedCoolingGains.ToArray(),
                zero.ToArray(),activeLedger.CoolingNumericalParameter.ToArray());
            var dActive=new double[]{31,28,31,30,31,30,31,31,30,31,30,31}.Select((d,i)=>H5058EquationKernel.Eq4CoolingDays(d,fActive[i]));
            var changed=activeBranch with{Ledger=activeLedger with{
                CoolingLosses=zero,CoolingPeriodFraction=new MonthlyValues<DimensionlessFraction>(fActive),
                CoolingDays=new MonthlyValues<DaysPerMonth>(dActive),RltCoolingAtSite=zero,RltRoomCooling=zero,StaticUsefulCooling=zero,
                UnallocatedCorrectedCooling=activeLedger.CorrectedCoolingDemand}};
            var heterogeneous=H5058CoolingAllocationReceipt.VerifyCommonRltOnly(new[]{inactiveBranch,changed});
            Need(Near(heterogeneous.ZeroPeriodUnallocatedKilowattHours,inactiveBranch.Ledger.UnallocatedCorrectedCooling.AnnualSum)&&
                Near(heterogeneous.InPeriodShortfallKilowattHours,activeLedger.CorrectedCoolingDemand.AnnualSum)&&
                heterogeneous.Zones[0].Allocation.Months.All(x=>x.CoolingDays==0)&&
                heterogeneous.Zones[1].Allocation.Months.All(x=>x.CoolingDays>0),
                "common coverage must generalize to independent zone periods without summing days");
            var split=coolingReceipt.ServiceEnergy;
            for(int month=0;month<12;month++)
                Need(Near(coolingReceipt.Final.MonthlyCoolingEnergyDemand[month],split.CoolingElectricity[month]+split.VentilationElectricity[month])&&
                    Near(split.VentilationElectricity[month],run.H5057Rlt!.FanFinalEnergyCooling[month])&&
                    Near(split.CoolingElectricity[month],coolingReceipt.Final.MonthlyCompressionMachineElectricity[month]+
                        coolingReceipt.Final.MonthlyHeatRejectionElectricity[month]+coolingReceipt.Final.MonthlyRltPumpElectricity[month]),
                    "H5058 Eq61 and once-only cooling fan balance "+run.Request.ClimateBasis);
            var actual=run.CommonMonthlyActualEnergy??throw new InvalidOperationException("M01 missing calculated Actual H5050 carrier ledger");
            Need(!actual.IsComplete&&actual.Scenario==(run.Request.ClimateBasis==ClimateBasis.Reference?
                H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate),"actual carrier candidate has exact climate/state and no premature admission");
            VerifyR2ActualServices(actual.Ledger.Flows);
            for(int month=0;month<12;month++)
            {
                var imports=actual.Ledger.Flows.Where(f=>!f.IsExport).ToArray();
                Need(Near(actual.FinalEnergyDemand[month],imports.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[month]))&&
                    Near(actual.PrimaryEnergyDemand[month],imports.Sum(f=>f.EnergyKilowattHours[month]*H5050ConversionFactorCatalog.Resolve(f.Carrier).PrimaryTotal)),
                    "actual monthly H5050 EEB excludes steam, PEB includes steam "+run.Request.ClimateBasis);
            }
            Console.WriteLine($"PASS actual {run.Request.ClimateBasis} H5050 candidate EEB={actual.FinalEnergyDemand.AnnualSum:R}; PEB={actual.PrimaryEnergyDemand.AnnualSum:R}");
            // The one live operator now distinguishes period coverage
            // from source closure. A committed transaction still rejects a
            // second owner; an uncommitted source must reproduce the result.
            if(run.H5050FinalEnergy is null)
            {
                var replay=H5058CommonRltLiveBoundary.Calculate(run);
                Need(replay.SourceInputsClosed&&Near(replay.Final.AnnualCoolingEnergyDemandKilowattHours,coolingReceipt.Final.AnnualCoolingEnergyDemandKilowattHours)&&
                    Near(replay.Coverage.UnallocatedKilowattHours,coverage.UnallocatedKilowattHours),
                    "ordinary and independently verified local-DHW entry points use identical cooling coverage semantics");
            }
            else
            {
                bool duplicateRejected=false;
                try{_=H5058CommonRltLiveBoundary.Calculate(run);}
                catch(InvalidOperationException ex) when(ex.Message.Contains("competing or nonnormative calculated state")){duplicateRejected=true;}
                Need(duplicateRejected,"single-owner guard remains held");
            }
            Console.WriteLine($"PASS actual {run.Request.ClimateBasis} common cooling: electricity={split.CoolingElectricity.AnnualSum:R}, cooling-period fans={split.VentilationElectricity.AnnualSum:R}; no H5050 posting");
            });
        }
        // Independently verify the ordinary Results/Export binding before
        // the unchanged source-closed acceptance gate. Partial publication
        // cannot be mistaken for successful M01 normative acceptance.
        Need(receipt is {AllSixPublished:true}&&data.Scenarios.Count==6,
            "ordinary Calculate must publish six independently calculated engineering ledgers");
        var engineeringReport=H5050ProductionReporting.Build(data)??throw new InvalidOperationException("Missing ordinary engineering report");
        // Source-exact fan classification must reach the ordinary published
        // actual states; passing the calculation-only receipt is insufficient.
        foreach(var stateRun in componentRuns)
        {
            var mixed=stateRun.CommonMonthlyMixedReferenceBenchmark??throw new InvalidOperationException("Missing independent reference fan calculation");
            var actualPair=stateRun.CommonMonthlyActualPair??throw new InvalidOperationException("Missing physical actual pair");
            foreach(var fan in new[]{mixed.ReferenceFan!,mixed.SiteFan!})
            {
                var corrected=fan.ActualWithReferenceFanClassification;
                var raw=actualPair.Single(e=>e.Scenario==corrected.Scenario);
                var published=receipt!.States.Single(s=>s.Scenario==corrected.Scenario).PublishedEnergy!;
                Need(raw.BuildingDemandState is {ExternalCoolingDemandKilowattHoursPerCubicMetreYear:not null}&&raw.TechnicalEnergyState is not null&&
                    published.BuildingDemandState==raw.BuildingDemandState&&published.TechnicalEnergyState is not null&&
                    published.SystemFlowMetrics.ContainsKey("SYS.COOLING.UNALLOCATED"),
                    "actual building, external cooling and technical indicators survive reference fan reclassification");
                Need(published.IsComplete&&receipt.States.Single(s=>s.Scenario==corrected.Scenario).SourceClosed&&
                    ReferenceEquals(raw.Ledger,corrected.Ledger),
                    "independently verified Actual source closure does not depend on Ref/Zul generator or normative limit admission");
                for(int month=0;month<12;month++)
                    Need(Near(published.HeatingEnergyDemand[month],corrected.HeatingEnergyDemand[month])&&
                        Near(published.CoolingEnergyDemand[month],corrected.CoolingEnergyDemand[month])&&
                        Near(published.FinalEnergyDemand[month],raw.FinalEnergyDemand[month])&&
                        Near(published.PrimaryEnergyDemand[month],raw.PrimaryEnergyDemand[month])&&
                        Near(published.CarbonDioxideEquivalentKilograms[month],raw.CarbonDioxideEquivalentKilograms[month]),
                        "H5050 reference fan classification is used in ordinary Actual publication");
            }
        }
        foreach(var state in receipt!.States)
        {
            var allocation=state.PublishedCoolingCoverage??throw new InvalidOperationException("Missing state cooling coverage: "+state.Scenario);
            Need(allocation.Months.Count==12&&allocation.Zones.Count==4&&allocation.UnallocatedKilowattHours>0&&
                Near(allocation.UnallocatedKilowattHours,allocation.ZeroPeriodUnallocatedKilowattHours+allocation.Months.Sum(x=>x.InPeriodShortfall)),
                "all six independently published cooling coverage receipts preserve period distinction");
            var e=state.PublishedEnergy!;
            var row=engineeringReport.States.Single(x=>x.State==H5050ProductionReporting.Label(state.Scenario));
            Need(row.Eeb is double ee&&Near(ee,e.FinalEnergyKilowattHoursPerSquareMetreYear)&&
                row.Keb is double ke&&Near(ke,e.CoolingEnergyDemand.AnnualSum/e.GrossFloorAreaSquareMetres)&&
                !row.AutomaticCompliance,
                "ordinary engineering Results/Export projection: "+state.Scenario);
        }
        File.WriteAllText(Path.Combine(directory,"M01-engineering-states.csv"),H5050ProductionReporting.StateCsv(engineeringReport));
        Console.WriteLine("PASS six independently calculated engineering ledgers committed and Results/Export reconciled; normative admission checked separately");
        // Compact evidence is deliberately saved before the final assertion;
        // the runner can omit large raw reference reports without losing any
        // independent source-admission blocker.
        var findings=receipt!.CommonClosureFindings??throw new InvalidOperationException("Missing scoped common monthly closure findings");
        Save(directory,"M01-closure-findings",new{receipt.AllSixPublished,receipt.AllSixSourceClosed,data.IsComplete,Findings=findings,
            States=receipt.States.Select(s=>new{s.Scenario,s.Status,s.SourceClosed,s.PlantAuthority,s.MethodologyAdmission,
                s.PublishedReferenceHeatPumpSizing,CoolingShortfall=s.PublishedCoolingCoverage?.InPeriodShortfallKilowattHours})});
        foreach(var f in findings)
            Console.WriteLine($"{(f.BlocksSourceClosure?"HOLD":"SCOPE")} {f.Scenario?.ToString()??"Transaction"} {f.Code}: {f.Detail}");
        Need(!receipt.AllSixSourceClosed||findings.All(f=>!f.BlocksSourceClosure),
            "no source-closed admission with unresolved scoped authority");
        var statutory=data.IsComplete&&receipt is {AllSixPublished:true,AllSixSourceClosed:true};
        Save(directory,"M01-statutory",new{Status=statutory?"PASS":"HOLD",receipt.AllSixSourceClosed,
            data.IsComplete,Blockers=findings.Where(x=>x.BlocksSourceClosure).ToArray()});
        Console.WriteLine("Statutory source admission: "+(statutory?"PASS":"HOLD"));
        if(requireStatutory)
            Probe("source-admission",()=>Need(data.IsComplete&&receipt is {AllSixPublished:true,AllSixSourceClosed:true},
            "ordinary Calculate or exact six-state source closure incomplete; "+string.Join("; ",findings.Where(f=>f.BlocksSourceClosure).Select(f=>f.Scenario+"/"+f.Code))));
        Probe("engineering-balance",()=>{
            Need(receipt.EngineeringCalculationVerified==true&&receipt.AllSixPublished&&
                data.Diagnostics.All(d=>!string.Equals(d.Severity,"Error",StringComparison.OrdinalIgnoreCase)),
                "independent balance, rating and service proof or underlying calculation failed");
            Need(statutory||(!data.IsComplete&&receipt.RkRequirement is {NormativeLimitAvailable:false,AllowableEeb:null}&&
                engineeringReport.States.All(x=>!x.AutomaticCompliance)&&findings.Any(x=>x.BlocksSourceClosure)),
                "engineering results must preserve statutory holds, missing limits and disabled compliance");
        });
        Probe("engineering-negative-controls",()=>{
            var missing=receipt with{States=receipt.States.Skip(1).ToArray()};
            var unknown=receipt with{CommonClosureFindings=findings.Append(
                new H5050SixStateProductionReceipt.ClosureFinding(null,"UNRESOLVED_INPUT","test","missing input",true)).ToArray()};
            var noRating=receipt with{States=receipt.States.Select(x=>x with{PublishedReferenceHeatPumpSizing=null}).ToArray()};
            var noCoverage=receipt with{States=receipt.States.Select(x=>x with{PublishedCoolingCoverage=null}).ToArray()};
            var noAnnual=receipt with{CommonClosureFindings=findings.Where(x=>x.Code!="ANNUAL_EQ84_VERIFIED").ToArray()};
            Need(new[]{missing,unknown,noRating,noCoverage,noAnnual}.All(x=>x.EngineeringCalculationVerified==false),
                "incomplete, unverified or conflicting evidence must fail engineering acceptance");
        });
        var report=H5050ProductionReporting.Build(data)??throw new InvalidOperationException("M01 ACCEPTANCE HOLD: result report missing");
        var ledgers=receipt!.States.Select(s=>s.PublishedEnergy!).ToArray();
        double maximumResidual=0;
        foreach(var state in receipt.States)
        {
            Probe("final-ledger/"+state.Scenario,()=>{
            var e=state.PublishedEnergy!;
            Need(e.Scenario==state.Scenario&&!string.IsNullOrWhiteSpace(state.PlantAuthority),
                "state identity or independently materialized plant authority missing: "+state.Scenario);
            Need(e.Ledger.Flows.All(f=>!f.IsExport&&f.EnergyKilowattHours.ToArray().Length==12&&f.EnergyKilowattHours.ToArray().All(v=>double.IsFinite(v)&&v>=0)),
                "invalid carrier ledger or unexpected export: "+state.Scenario);
            for(int month=0;month<12;month++)
            {
                // H5050-1 Eq78/81/83 excludes humidification from EEB;
                // it is an imported carrier and remains in PEB and CO2.
                var total=e.Ledger.Flows.Where(f=>f.Use!=H5050EnergyUse.Humidification).Sum(f=>f.EnergyKilowattHours[month]);
                maximumResidual=Math.Max(maximumResidual,Math.Abs(total-e.FinalEnergyDemand[month]));
                Need(Near(total,e.FinalEnergyDemand[month]),"monthly EEB reconciliation: "+state.Scenario+"/"+(month+1));
            }
            var projected=report.States.Single(x=>x.State==H5050ProductionReporting.Label(state.Scenario));
            Need(projected.Eeb is double ee&&Near(ee,e.FinalEnergyKilowattHoursPerSquareMetreYear),
                "Results/Export mismatch: "+state.Scenario);
            if(state.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)
            {
                Need(e.HeatingEnergyDemand.AnnualSum>0&&e.CoolingEnergyDemand.AnnualSum>0,
                    "positive actual heating and RLT cooling required");
                Need(e.Ledger.Flows.Where(f=>f.Use==H5050EnergyUse.Ventilation).Sum(f=>f.EnergyKilowattHours.AnnualSum)>0,
                    "positive actual ventilation fan electricity required");
                VerifyR2ActualServices(e.Ledger.Flows);
                Need(state.PublishedReferenceHeatPumpSizing is null,"no reference sizing receipt on Actual");
            }
            else
            {
                Need(componentRuns.Count==2,"both climate executions required for independent reference checks");
                foreach(var climateRun in componentRuns)
                {
                    var baseline=climateRun.CommonMonthlyReferenceThermal![state.Scenario];
                    Need(e.BuildingDemandState is {IsNwgResidentialAnalogue:true} building&&
                        building.Scenario==state.Scenario&&building.RawHeatingDemand.ToArray().SequenceEqual(baseline.HeatingDemand.ToArray())&&
                        Near(building.H5050ReferenceHeatingDemandKilowattHoursPerSquareMetreYear,
                            building.RawHeatingDemandKilowattHoursPerSquareMetreYear*building.ComputedReferenceHeightFactor)&&
                        projected.Hwb is double hwb&&Near(hwb,baseline.AnnualHeatingDemandKilowattHours/e.GrossFloorAreaSquareMetres),
                        "independent certificate HWB must reach the same published Ref/Zul result and report");
                }
                var coverage=state.PublishedCoolingCoverage??throw new InvalidOperationException("Missing published reference coverage");
                Need(e.SystemFlowMetrics.TryGetValue("SYS.COOLING.UNALLOCATED_IN_PERIOD",out var unmet)&&
                    Near(unmet.AnnualSum,coverage.InPeriodShortfallKilowattHours)&&
                    e.SystemFlowMetrics.TryGetValue("SYS.COOLING.CORRECTED",out var corrected)&&
                    Enumerable.Range(0,12).All(m=>Near(corrected[m],coverage.Months[m].CorrectedDemand)),
                    "reference cooling demand and shortfall must reach the published system-flow model");
                var proof=state.PublishedReferenceHeatPumpSizing??throw new InvalidOperationException("Missing independently reconstructed HP reference sizing");
                Need(proof.Months.Count==12&&Near(proof.MinimumRequiredKw,proof.Months.Max(m=>m.RequiredMinimumKw)),
                    "exact reference sizing proof belongs to published state");
                if(!state.SourceClosed&&state.PublishedCoolingCoverage is {InPeriodShortfallKilowattHours:>1e-8})
                    Need(state.MethodologyAdmission=="EQUIPMENT_ENERGY_WITH_SHORTFALL","unserved cooling must remain visible alongside sizing");
                else if(!state.SourceClosed&&proof.UsesCapacityExtension)
                    Need(state.MethodologyAdmission==(state.Scenario is H5050ScenarioKind.AllowableSiteClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate?
                        "ENGINEERING_SITE_SIZING_EXTENSION":"ENGINEERING_REFERENCE_SIZING_EXTENSION"),"reference rating extension must remain visible");
            }
            });
        }
        Probe("final-state-roster",()=>Need(ledgers.Select(e=>e.Scenario).Distinct().Count()==6,"six distinct state ledgers required"));
        Save(directory,"M01-check-matrix",new{Status=failures.Count==0?"PASS":"FAIL",Checks=checkMatrix,Failures=failures});
        File.WriteAllText(Path.Combine(directory,"M01-states.csv"),H5050ProductionReporting.StateCsv(report));
        if(failures.Count>0)throw new InvalidOperationException("M01 full check matrix: "+string.Join(" | ",failures));
        Save(directory,"M01-acceptance",new{Status=statutory?"MANAGED_M01_SIX_STATE_SOURCE_CLOSED":"MANAGED_M01_ENGINEERING_VERIFIED",receipt.EngineeringCalculationVerified,StatutoryAdmission=statutory,MaximumMonthlyCarrierResidualKwh=maximumResidual,
            receipt.AllSixPublished,receipt.AllSixSourceClosed,NativeRhino="NOT_RUN"});
    }
}
