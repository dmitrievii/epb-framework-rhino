using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF12H5: independently authored reference heating network. Reuses Eq9, Eq10,
/// B8110 heat transfer/storage, REF9O reference network and the existing H5056 demand kernels.
/// No CHP fuel or electricity is inferred from the historical AP heat subtotal.</summary>
public static class H5050T59ReferenceHeating
{
    public sealed record Month(int MonthNumber,double HeatTransfer,double BaseGains,double NumericalParameter,
        double BuildingHwb,double HwbWithDhwRecovery,double HeatingDays,double MeanCircuitCelsius,
        double Emission,double MainLoss,double RiserLoss,double BranchLoss,double RecoverableHeating,
        double RequiredHeating,double ChpAvailableHeatUpperBound);
    public sealed record Receipt(string StateAuthority,double TransmissionWK,double VentilationWK,double DesignCelsius,
        double ChpThermalRatingKw,IReadOnlyList<Month> Months,string CalendarAuthority,string CarrierHold);

    internal static Receipt Calculate(H5050T59ReferencePlantCandidate plant,EawOrchestrationResult run,
        IReadOnlyList<H5050T59ReferencePlantCandidate.DhwMonth> water,double? fixedAllowableLt,
        double gross,double net,double design,CancellationToken token)
    {
        if(plant.ReferenceHeatingNetwork!=H5050T59ReferencePlantCandidate.HeatingNetworkAuthority.OibPre2025Radiator || plant.StateAuthority is not ("Ref" or "Zul") || (plant.StateAuthority=="Zul")!=fixedAllowableLt.HasValue)
            throw new InvalidOperationException("REF12H5: explicit reference boundary required");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var project=run.EffectiveProject;
        var transmission=run.Transmission!;
        var realLt=transmission.TotalTransmissionConductanceHeatingWattsPerKelvin;
        var lt=fixedAllowableLt??realLt;
        if(!double.IsFinite(lt)||lt<=0||!double.IsFinite(design)||design>=20)throw new InvalidOperationException("REF12H5: invalid reference thermal boundary");
        if(fixedAllowableLt.HasValue)transmission=H5050ScenarioMaterializer.ScaleTransmission(transmission,lt/realLt);
        var ventilation=H5050ReferenceVentilationCalculator.Resolve(run.Ventilation!,project,profiles,project.RegulatoryContext.BuildingCategory);
        var losses=H5050ScenarioMaterializer.Require<MonthlyHeatLossResult>(new B8110MonthlyHeatLossCalculator(profiles).Calculate(run.Prepared!,run.Climate!,transmission,ventilation,new MonthlyHeatLossCalculationOptions(run.Request.Policies.HeatingTransmissionPolicy,true)),"REF12H5 reference transfer").Zones.Single();
        var storage=H5050ScenarioMaterializer.Require<ThermalStorageResult>(new B8110ThermalStorageCalculator().Calculate(run.Prepared!,transmission,ventilation),"REF12H5 reference storage").Zones.Single();
        var rows=H5056SharedReferenceEquipment.Materialize(true,net,plant.HeatingFlowCelsius,plant.HeatingReturnCelsius,plant.HeatingDistributionMetres,plant.HeatingRiserMetres,plant.HeatingBranchMetres,plant.DhwLossInput.DistributionLengthMetres!.Value,plant.DhwLossInput.RiserLengthMetres!.Value,plant.DhwLossInput.BranchLengthMetres!.Value,0,0,plant.DhwLossInput.StorageVolumeLitres!.Value);
        var specific=K.Eq65SpecificHeatingEmissionLoss(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.ZoneRoomThermostatWithTimeControl),H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(H5056EmitterType.RadiatorOrIndividualHeater),H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(H5056HeatingCostAccountingType.Individual));
        var periods=run.H5056HeatingPeriods!.Zones.Single().Months;
        var result=new List<Month>();
        var chpRating=plant.ChpBaseRatingKw*plant.ChpShare;
        for(int i=0;i<12;i++){
            token.ThrowIfCancellationRequested();
            var p=periods[i];var w=water[i];var ql=losses.TotalHeatTransferHeating[i];var qg=p.BaseHeatGainsHeatingKilowattHours;
            var tau=storage.TimeConstantHeatingHours[i];var a=1+tau/15.0;
            var hwb=H5050EquationKernel.AllowableMonthlyUsefulHeating(ql,qg,a);
            var hw=H5050EquationKernel.AllowableMonthlyUsefulHeating(ql,qg+w.Recoverable,a);
            // AP binary calendar convention from REF12C/T59; no fractional/source-closure claim.
            var days=hw>0?(double)p.CalendarDays:0;
            var limit=K.Eq6HeatingLimitTemperature(20,tau,qg,w.Recoverable,lt+ventilation.TotalConductanceHeating[i],p.CalendarDays);
            var load=K.Eq5HeatingCircuitLoad(limit,p.MonthlyMeanOutdoorTemperatureCelsius,design);
            var mean=K.Eq2MeanHeatingCircuitTemperature(K.Eq3Or4SlidingCircuitTemperature(load,1.3,plant.HeatingFlowCelsius,20,20),K.Eq3Or4SlidingCircuitTemperature(load,1.3,plant.HeatingReturnCelsius,20,20));
            var emission=K.Eq64MonthlyHeatingEmissionLoss(specific,days,24,net);
            var pipe=H5056SharedReferenceEquipment.HeatingLoss(rows,gross,mean,p.MonthlyMeanOutdoorTemperatureCelsius,20,days,24);
            var recovered=K.Eq20RecoverableHeatingLosses(emission,pipe.Conditioned,0);
            var required=days>0?K.Eq74RequiredHeatingEnergy(ql,emission,pipe.Total,0,0,0,K.Eq17To18UtilizationFactor(K.Eq19HeatingGainLossRatio(ql,qg,recovered,w.Recoverable,0,0),a),qg,recovered,w.Recoverable):0;
            if(new[]{hwb,hw,mean,emission,pipe.Total,recovered,required}.Any(x=>!double.IsFinite(x)||x<0))throw new InvalidOperationException("REF12H5 invalid heating balance");
            result.Add(new(p.MonthNumber,ql,qg,a,hwb,hw,days,mean,emission,pipe.Main,pipe.Riser,pipe.Branch,recovered,required,chpRating*days*24));
        }
        return new(plant.StateAuthority,lt,ventilation.TotalConductanceHeating[0],design,chpRating,result.AsReadOnly(),"AP-compatible binary calendar candidate; own reference heat boundary, no source-closure claim","CHP modulation/backup/fuel/electricity schedule not established for this independent plant; no heating HEB or carrier posting.");
    }
}
