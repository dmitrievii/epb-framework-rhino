using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Orchestration;
/// <summary>Validation-only H5050-1 §7.2.6. Source benchmark selection is explicit; never infer a compliance path from HEB.</summary>
public static class H5050AllowableHwbDiagnostic
{
    public enum DesignBenchmark { MajorRenovation, TightenedNewBuilding }
    public sealed record Receipt(DesignBenchmark Benchmark,double CharacteristicLengthMetres,double Bgf,double GrossVolume,double HeightFactor,double TargetHwb,double InitialLt,double Lv,double CapacityWhPerK,double[] TransmissionLossAtInitialLt,double[] VentilationLoss,double[] BaseGainsWithoutDhw,double[] MonthlyUsefulHeating,H5050TransmissionIterationResult Iteration,double BisectionLt,double BisectionHwb,bool NwgAnalogue,bool StatutoryAdmission);
    public static Receipt Calculate(EawOrchestrationResult run,DesignBenchmark benchmark,IUsageProfileService profiles,bool validationOnly,string mode="b9a-category",bool prepareNwgAirReference=false)
    {
        if(!validationOnly || run.Climate?.Basis!=ClimateBasis.Reference || run.EffectiveProject.UseZones.Count!=1 || !Enum.IsDefined(benchmark)) throw new InvalidOperationException("B9A requires single-zone reference validation and explicit design benchmark.");
        var physical=run.EffectiveProject;
        var view=prepareNwgAirReference?H5050ScenarioMaterializer.ResolveReferenceDemandView(physical,profiles):H5050ReferenceDemandConventions.CreateReferenceDemandView(physical);
        var realNwg=view.IsNwgResidentialAnalogue && (mode is "b9a-nwg-real" or "b9a-both" or "b9a-stop-01-real" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar");
        var project=(realNwg?physical:view.CalculationProject) with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
        var prepared=EawProjectPreparationService.Prepare(project);
        if(!prepared.IsReadyForCalculation) throw new InvalidOperationException("B9A reference iteration project invalid");
        var p=run.Request.Policies;
        var transmission=run.Transmission!;
        var ventilation=H5050ReferenceVentilationCalculator.Resolve(run.Ventilation!,physical,profiles,project.RegulatoryContext.BuildingCategory);
        var lv=ventilation.TotalConductanceHeating[0];
        var lt=transmission.TotalTransmissionConductanceHeatingWattsPerKelvin;
        if(lv<=0 || lt<=0 || Enumerable.Range(0,12).Any(i=>Math.Abs(ventilation.TotalConductanceHeating[i]-lv)>1e-9)) throw new InvalidOperationException("Invalid B9A conductance boundary");
        var area=physical.Building.ConditionedGrossFloorAreaSquareMetres;
        var volume=physical.Building.ConditionedGrossVolumeCubicMetres;
        var lc=run.Geometry!.CharacteristicLengthMetres;
        var target=OibRl6_2025Requirements.AllowableReferenceHeatingDemandForBuilding(physical.RegulatoryContext.BuildingCategory,benchmark==DesignBenchmark.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding,OibCompliancePath.Path1DesignReferenceDemand,lc,area,volume,benchmark==DesignBenchmark.TightenedNewBuilding);
        var losses=H5050ScenarioMaterializer.Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(prepared,run.Climate,transmission,ventilation,new MonthlyHeatLossCalculationOptions(p.HeatingTransmissionPolicy,true)),"B9A losses").Zones.Single();
        var ig=realNwg?run.InternalGains!:H5050ScenarioMaterializer.Require<InternalHeatGainResult>(new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,options:new InternalHeatGainCalculationOptions(p.LightingRoomLoadFactorPolicy,true,true,p.InternalGainTimeBasis)),"B9A internal gains");
        var sg=(realNwg || (view.IsNwgResidentialAnalogue && mode=="b9a-stop-01-nwg-actual-solar-benchmark"))?run.SolarGains!:H5050ScenarioMaterializer.Require<SolarHeatGainResult>(new B8110SolarHeatGainCalculator().Calculate(prepared,run.Climate,opaqueSolarInputs:run.Request.OpaqueSolarInputs),"B9A solar gains");
        var gains=H5050ScenarioMaterializer.Require<TotalHeatGainResult>(new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,run.Climate,transmission,ig,sg,new TotalHeatGainCalculationOptions(p.ReversedFlowGainPolicy,p.InternalGainBasis,true)),"B9A base gains").Zones.Single().TotalGainsHeating.ToArray();
        if(realNwg){var z=run.MonthlyDemand!.Zones.Single();var pre=run.H5056DhwPreBalance!.Zones.Single();gains=Enumerable.Range(0,12).Select(i=>z.HeatGainsHeating[i]-pre.RecoverableDhwLossesKilowattHours[i]).ToArray();}
        if(view.IsNwgResidentialAnalogue && (mode is "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar"))
        {
            var pr=physical.UseZones.Single().ResolveUsageProfile(profiles);
            var actualLight=run.InternalGains!.Zones.Single().LightingGainsHeating;
            double[] days={31,28,31,30,31,30,31,31,30,31,30,31};
            gains=Enumerable.Range(0,12).Select(i=>gains[i]-actualLight[i]+.25*IVANCALC.Eaw.Normative.At2025.H5059_1.H5059LightingCatalog.BenchmarkBelEb(pr.Id)*area*(mode.EndsWith("calendar")?days[i]/365:pr.MonthlyUsageDays[i]/pr.MonthlyUsageDays.AnnualSum)).ToArray();
        }
        var capacity=H5050ScenarioMaterializer.Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(prepared,transmission,ventilation),"B9A capacity").Zones.Single().EffectiveHeatCapacityWattHoursPerKelvin;
        var qt=losses.TransmissionHeatTransferHeating.ToArray(); var qv=losses.VentilationHeatTransferHeating.ToArray();
        double[] Monthly(double candidate)=>Enumerable.Range(0,12).Select(i=>H5050EquationKernel.AllowableMonthlyUsefulHeating(qt[i]*candidate/lt+qv[i],gains[i],1+capacity/(candidate+lv)/15)).ToArray();
        double Specific(double candidate)=>Monthly(candidate).Sum()/area;
        var iteration=H5050EquationKernel.SolveMaximumTransmissionConductance(lt,lv,target,Specific,maxIterations:500,relativeDemandTolerance:mode=="b9a-stop-relative"?0.001:1e-11,absoluteDemandTolerance:mode=="b9a-stop-001"?0.001:(mode is "b9a-stop-01" or "b9a-stop-01-modern" or "b9a-stop-01-real" or "b9a-stop-01-ledger" or "b9a-stop-01-light" or "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-height-light" or "b9a-stop-01-nwg-ref-solar" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar" or "b9a-stop-01-nwg-fixed-light-month" or "b9a-stop-01-nwg-real-gamma" or "b9a-stop-01-nwg-actual-solar-benchmark" or "b9a-stop-01-nwg-inverse-height-light" or "b9a-stop-01-nwg-actual-gains")?0.01:1e-10);
        if(!iteration.Converged) throw new InvalidOperationException("B9A Eq10 did not converge: "+iteration.FailureReason);
        double lo=0,hi=lt; while(Specific(hi)<target && hi<lt*1024) hi*=2;
        if(Specific(lo)>target || Specific(hi)<target) throw new InvalidOperationException("B9A benchmark not bracketed");
        for(int i=0;i<100;i++){var mid=(lo+hi)/2;if(Specific(mid)<target)lo=mid;else hi=mid;}
        var b=(lo+hi)/2;
        if(!mode.StartsWith("b9a-stop-",StringComparison.Ordinal) && Math.Abs(iteration.TransmissionConductanceWattsPerKelvin-b)>1e-5) throw new InvalidOperationException("B9A independent root mismatch");
        return new(benchmark,lc,area,volume,view.AllowableBenchmarkHeightFactor,target,lt,lv,capacity,qt,qv,gains,Monthly(iteration.TransmissionConductanceWattsPerKelvin),iteration,b,Specific(b),view.IsNwgResidentialAnalogue && !realNwg,false);
    }
}
