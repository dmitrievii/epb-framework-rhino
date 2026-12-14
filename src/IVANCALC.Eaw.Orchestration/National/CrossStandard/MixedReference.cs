using IVANCALC.Eaw.Normative.At2025.H5056_1;
namespace IVANCALC.Eaw.Orchestration;
// Validation-only mixed-service projection. Archived climate input, no AP output targets.
public static class MixedReference
{
    public sealed record Cell(int Month,int Lower,double Hours,double Heating,double Dhw,double FC,double PartLoad,double Drive,bool OverCapacity);
    public sealed record Month(int Number,double Drive,double Heat,double Dhw,int OverCapacityCells,double MaximumFC);
    public sealed record Receipt(Month[] Months,Cell[] Cells,bool StatutoryAdmission);
    public static Receipt Calculate(H5050MaximumReferenceDiagnostic.Receipt hp,H5056ComparisonClimateClasses classes,bool midpoint=false,bool siteCapacityTrial=false)
    {
        if(hp.StatutoryAdmission || hp.Mode!="b12k-room-hp") throw new InvalidOperationException("REF5Y isolated mixed reference only");
        var z=hp.Heating.Zones.Single(); var row=z.DhwLosses!; var nominal=hp.CombinedPowerKw; var sink=hp.Definition.Overrides!.DhwMeanTemperatureCelsius!.Value; var flow=hp.Definition.Overrides.HeatingFlowTemperatureCelsius!.Value;
        var f0=hp.Definition.Overrides.HeatPumpThermodynamicQualityFactor!.Value;
        if(!siteCapacityTrial && row.StorageVolumePerSystemLitres/nominal<30) throw new InvalidOperationException("REF5Y only Table44 >=30 L/kW");
        var hist=classes.CopyHours().SelectMany((a,i)=>a.Select((h,k)=>(Month:i+1,Lower:k-30,Hours:h))).ToArray();
        var cells=new List<Cell>();var months=new List<Month>();
        for(int i=0;i<12;i++){
            var d=z.HeatingDistribution!.Months[i];var r=z.FinalBalance!.ServiceBalanceMonths![i];var h=hist.Where(x=>x.Month==i+1&&x.Hours>0).ToArray();var hours=h.Sum(x=>x.Hours);var degree=h.Sum(x=>Math.Max(0,20-x.Lower)*x.Hours);
            if(Math.Abs(hours-d.CalendarDays*24)>1e-8 || (r.RequiredHeating>0&&degree<=0)) throw new InvalidOperationException("REF5Y calendar mismatch");
            foreach(var x in h){
                var qh=r.RequiredHeating>0?r.RequiredHeating*Math.Max(0,20-x.Lower)*x.Hours/degree:0; var qw=r.RequiredDhw*x.Hours/hours;
                var src=H5056HeatPumpIntervalEquations.Table45SourceTemperatureCelsius(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,x.Lower+(midpoint?0:.5));
                var sh=qh>0?H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(d.HeatingLimitTemperatureCelsius!.Value,x.Lower,d.NormalOutdoorTemperatureCelsius),H5056HeatingDistributionCatalog.EmitterExponent(H5056EmitterType.SurfaceHeating),flow,20,20):20;
                var capH=H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,nominal,sh,src);var capW=H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,nominal,sink,src);
                var fc=(qh/capH+qw/capW)/x.Hours;
                if(!double.IsFinite(fc)||fc<0) throw new InvalidOperationException("REF5Y invalid FC");
                // Outside admitted [0,1] range: explicitly extrapolated for source reconstruction ONLY. Never clamp or admit.
                var pl=fc>1? (siteCapacityTrial?0:.888+.222*(fc-.5)):H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,fc,row.StorageVolumePerSystemLitres,nominal);
                // Infeasible trial cells are not posted: their FC alone controls resizing.
                var e=fc>1&&siteCapacityTrial?0:H5056HeatPumpIntervalEquations.CalculateEnergy(qw,f0,sink,src,pl,1).DriveEnergyKilowattHours;
                cells.Add(new(i+1,x.Lower,x.Hours,qh,qw,fc,pl,e,fc>1));
            }
            var c=cells.Where(x=>x.Month==i+1).ToArray();if(Math.Abs(c.Sum(x=>x.Heating)-r.RequiredHeating)>1e-8||Math.Abs(c.Sum(x=>x.Dhw)-r.RequiredDhw)>1e-8)throw new InvalidOperationException("REF5Y load allocation not conserved");
            months.Add(new(i+1,c.Sum(x=>x.Drive),c.Sum(x=>x.Heating),c.Sum(x=>x.Dhw),c.Count(x=>x.OverCapacity),c.Max(x=>x.FC)));
        }
        return new(months.ToArray(),cells.ToArray(),false);
    }
}
