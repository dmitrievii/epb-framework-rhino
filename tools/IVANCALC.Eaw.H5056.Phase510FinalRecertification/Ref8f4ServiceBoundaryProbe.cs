using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

// Read-only audit of a completed ordinary calculation. The counterfactual is never posted.
internal static class Ref8f4ServiceBoundaryProbe
{
    internal static void Record(string id,string label,EawOrchestrationResult run,H5056ZoneHeatingDhwSystemResult zone,Action<bool,string> check)
    {
        var period=run.H5056HeatingPeriods!.Zones.Single();
        var gen=zone.HeatingGeneration!.Months;
        var dhw=zone.DhwLosses!;
        var distribution=zone.HeatingDistribution!.Months;
        var baseCalendar=new double[12]; var equipmentCalendar=new double[12];
        var fH=new double[12]; var fullQH=new double[12]; var actualQH=new double[12];
        var recoveredH=new double[12]; var baseDemand=new double[12]; var eq74=new double[12];
        for(int i=0;i<12;i++)
        {
            var p=period.Months[i];
            double a=p.NumericalParameterHeating!.Value;
            double loss=p.HeatTransferHeatingKilowattHours, gain=p.BaseHeatGainsHeatingKilowattHours;
            baseDemand[i]=H5050EquationKernel.AllowableMonthlyUsefulHeating(loss,gain,a);
            var equipmentDemand=H5050EquationKernel.AllowableMonthlyUsefulHeating(loss,gain+p.RecoverableDhwLossesKilowattHours,a);
            baseCalendar[i]=baseDemand[i]>1e-12?p.CalendarDays:0;
            equipmentCalendar[i]=equipmentDemand>1e-12?p.CalendarDays:0;
            fH[i]=H5056HeatingPeriodEquations.Equations62And63(period.Months[(i+11)%12].ResolvedGammaH,p.ResolvedGammaH,period.Months[(i+1)%12].ResolvedGammaH,a).HeatingFraction;
            check(Math.Abs(fH[i]-p.HeatingFraction!.Value)<1e-12,"REF8F4 Eq60-63 production identity");
            check(Math.Abs(equipmentDemand-p.UsefulHeatingDemandForMonthStateKilowattHours!.Value)<1e-8,"REF8F4 equipment demand replay");
            check(equipmentCalendar[i]==p.HeatingDays,"REF8F4 Eq59 calendar identity");
            check(baseCalendar[i]==equipmentCalendar[i],"REF8F4 T6 DHW removal does not change active calendar");
            double emit=zone.Ledger.HeatingEmissionLosses[i],dist=zone.Ledger.HeatingDistributionLosses[i],store=zone.Ledger.HeatingStorageLosses[i];
            check(store==0,"REF8F4 storage-free heating fixture");
            recoveredH[i]=emit+distribution[i].ConditionedDistributionLossKilowattHours;
            double Eval(double f){double l=Math.Max(0,loss*f),g=Math.Max(0,gain*f);double gamma=H5056NormativeEquationKernel.Eq19HeatingGainLossRatio(l,g,recoveredH[i],dhw.RecoverableLosses[i],0,0);double eta=double.IsPositiveInfinity(gamma)?0:H5056NormativeEquationKernel.Eq17To18UtilizationFactor(gamma,a);return H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(l,emit,dist,store,0,0,eta,g,recoveredH[i],dhw.RecoverableLosses[i]);}
            actualQH[i]=gen[i].RequiredHeatingKilowattHours;eq74[i]=Eval(fH[i]);fullQH[i]=Eval(baseCalendar[i]>0?1:0);
            check(Math.Abs(actualQH[i]-eq74[i])<1e-8,"REF8F4 Eq74 inlet replay");
            check(!gen[i].Eq114PrintedStorageTemperatureIsDefined,"REF8F4 no invented storage temperature authority");
            check(Math.Abs(gen[i].CombinedCyclingLossKilowattHours-.6*(gen[i].HeatingCyclingLossKilowattHours+gen[i].DhwCyclingLossKilowattHours))<1e-8,"REF8F4 Eq118");
        }
        check(!zone.CompleteHeatingEnergyDemandCalculated,"REF8F4 no statutory promotion");
        Console.WriteLine("REF8F4_BOUNDARY,"+JsonSerializer.Serialize(new {id,label,period=period.Months,baseCalendar,equipmentCalendar,baseDemand,fH,fullQH,actualQH,eq74,recoveredH,heatingEmission=zone.Ledger.HeatingEmissionLosses.ToArray(),heatingDistribution=zone.Ledger.HeatingDistributionLosses.ToArray(),heatingStorage=zone.Ledger.HeatingStorageLosses.ToArray(),gen,heb=zone.HeatingEnergyDemandKilowattHours.ToArray(),strict=zone.CompleteHeatingEnergyDemandCalculated}));
    }
}
