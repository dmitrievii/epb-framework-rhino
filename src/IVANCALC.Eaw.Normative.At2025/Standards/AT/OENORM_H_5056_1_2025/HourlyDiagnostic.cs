using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using static IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpIntervalEquations;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record HourlyDiagnosticMonth(int Month,string Mode,double[] Hours,double HeatPumpHeating,double HeatPumpDhw,double BoilerHeating,double BoilerDhw,double DriveHeating,double DriveDhw,double HeatingRuntime,double DhwRuntime,double BoilerRuntime,double BoilerLoss,double SourcePump,double Fan,double HydronicPump,double BufferPump,double MaxFc);
internal static class HourlyDiagnostic
{
    internal static H5056HeatPumpGenerationCalculation Calculate(H5056HeatingDhwPreset preset,ClimateResult climate,H5056HeatPumpTemperatureFrequencyInput freq,H5056HeatingDistributionDiagnostics distribution,IReadOnlyList<double> heat,IReadOnlyList<double> water,IReadOnlyList<double> days,H5056ExecutionContext context,double indoor,double area)
    {
        bool gw=preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
        string mode=context.HourlyDiagnosticMode!;
        if(mode is not ("floor" or "center" or "replay" or "midpoint" or "midpoint-mean") || (mode=="replay")!=(context.HourlyDiagnosticReplayHours is not null) || indoor!=20) throw new InvalidOperationException("REF5W input contract");
        var means=(freq.DiagnosticFrequencyMonthlyMeans??climate.MonthlyOutdoorTemperatureCelsius).ToArray();
        var da=freq.MonthlyDailyTemperatureAmplitudeKelvin.ToArray();var ma=freq.MonthlyTemperatureAmplitudeKelvin.ToArray();
        bool midpoint=mode is "midpoint" or "midpoint-mean";
        var year=mode is "center" or "midpoint-mean"?B8110_5SemiSyntheticTemperatureCalculator.MaterializeMeanCenteredDiagnostic(means,da,ma):B8110_5SemiSyntheticTemperatureCalculator.Materialize(means,da,ma);
        var equipment=context.LocalHeatPumpEquipment?.Validate(gw);
        var nom=equipment?.NominalHeatPumpKilowatts??(gw?12d:8d);var f0=gw?.4:.3;
        var heatingBuffer=equipment?.HeatingBufferLitres??(gw?0d:200d);
        var waterBuffer=equipment?.DhwStorageLitres??(gw?0d:384d);
        var backup=equipment?.BackupBoilerKilowatts??8d;
        var fanPower=equipment?.FanPowerKilowatts??(192*2.6*.8*.28*1500/3600/1000);
        var pumpArea=equipment is null?153.6:area;
        var family=gw?H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater:H5056HeatPumpSourceSinkFamily.OutdoorAirToWater;
        double[] genH=new double[12],genW=new double[12],envH=new double[12],envW=new double[12],elH=new double[12],elW=new double[12],solidH=new double[12],solidW=new double[12],hpH=new double[12],woodH=new double[12],rt=new double[12];
        var receipts=new List<HourlyDiagnosticMonth>();
        for(int m=0;m<12;m++){
            var ym=year.Months[m]; var hist=mode=="replay"?context.HourlyDiagnosticReplayHours![m].ToArray():new double[66];
            if(mode!="replay")foreach(var daily in ym.DailyMeanOutdoorTemperatureCelsius)for(int hour=1;hour<=24;hour++){
                var temp=B8110_5SemiSyntheticTemperatureCalculator.HourlyMeanOutdoorTemperatureCelsius(daily,da[m],hour);
                int cls=midpoint?(int)Math.Round(temp,MidpointRounding.AwayFromZero):(int)Math.Floor(temp);
                if(cls < -30 || cls > 35)throw new InvalidOperationException("REF5W class domain exceeded");hist[cls+30]++;
            }
            if(hist.Length!=66||hist.Any(x=>!double.IsFinite(x)||x<0))throw new InvalidOperationException("REF5W histogram contract");
            double sum=hist.Sum(),hgt=Enumerable.Range(0,66).Sum(i=>Math.Max(0,50-i)*hist[i]);
            if(hist.Length!=66||hist.Any(x=>!double.IsFinite(x)||x<0)||sum!=24*ym.CalendarDays||days[m]!=0&&days[m]!=ym.CalendarDays||heat[m]<0||water[m]<0||heat[m]>0&&hgt<=0)throw new InvalidOperationException("REF5W calendar/load contract");
            double wh=0,ww=0,hh=0,hw=0,eh=0,ew=0,rh=0,rw=0,maxfc=0;
            var c=distribution.Months[m]; double limit=c.HeatingLimitTemperatureCelsius??20,normal=c.NormalOutdoorTemperatureCelsius;
            for(int i=0;i<66;i++){
                double t=i-30,n=hist[i];if(n<=0)continue;double h=heat[m]>0?heat[m]*Math.Max(0,20-t)*n/hgt:0,w=gw?0:water[m]*n/sum;
                if(!gw&&t< -2){wh+=h;ww+=w;continue;}
                double source=Table45SourceTemperatureCelsius(gw?SourceTemperatureKind.Groundwater:SourceTemperatureKind.OutdoorAir,t+(midpoint?0:.5));
                double sink=heat[m]>0?20+20*Math.Pow(Math.Max(0,(limit-t)/(limit-normal)),1/1.3):20;
                double th=h>0?h/Table43CapacityKilowatts(family,nom,sink,source):0,tw=w>0?w/Table43CapacityKilowatts(family,nom,45,source):0;
                double mg=gw?1:Math.Max(.5,th/n),fc=(th/mg+tw)/n;if(fc>1+1e-12||mg>1+1e-12)throw new InvalidOperationException("REF5W interval capacity exceeded");maxfc=Math.Max(fc,maxfc);
                if(h>0)eh+=CalculateEnergy(h,f0,sink,source,Table44PartLoadFactor(false,fc,heatingBuffer,nom),1+.2*(1-mg)).DriveEnergyKilowattHours;
                if(w>0)ew+=CalculateEnergy(w,f0,45,source,Table44PartLoadFactor(false,fc,waterBuffer,nom),1).DriveEnergyKilowattHours;
                hh+=h;hw+=w;rh+=th/mg;rw+=tw;
            }
            if(Math.Abs(hh+wh-heat[m])>1e-8||!gw&&Math.Abs(hw+ww-water[m])>1e-8)throw new InvalidOperationException("REF5W service conservation");
            double q=wh+ww,tK=q==0?0:q/backup;
            if(equipment is not null && q>0 && tK>sum+1e-12)throw new InvalidOperationException("REF7D: backup boiler capacity exceeded.");
            double loss=q>1e-10?q*(1.08/.73-1)+backup*.04*(38-20)/45*(sum-tK):0;
            genH[m]=q>1e-10?loss*wh/q:0;genW[m]=gw?H5056NormativeEquationKernel.Eq54DirectElectricDhwGenerationLoss(water[m]):q>1e-10?loss*ww/q:0;
            envH[m]=hh-eh;envW[m]=hw-ew;elH[m]=eh;elW[m]=gw?water[m]+genW[m]:ew;solidH[m]=wh+genH[m];solidW[m]=gw?0:ww+genW[m];hpH[m]=hh;woodH[m]=wh;rt[m]=rh;
            var sourcePump=gw?.18*nom/(f0*(273.15+35)/(35-10))*rh:0;
            double fan=fanPower*days[m]*24;
            double hyd=(.045+.000110*pumpArea)*(rh+tK),buffer=gw?0:(.044+.000076*pumpArea)*(rh+tK);
            receipts.Add(new(m+1,mode,hist,hh,hw,wh,ww,eh,ew,rh,rw,tK,loss,sourcePump,fan,hyd,buffer,maxfc));
        }
        return H5056HeatPumpGenerationCalculation.Create(genH,genW,envH,envW,elH,elW,null,null,solidH,solidW,hpH,woodH,false,"REF5W hourly dispatch validation only; "+mode+"; source open") with {HourlyDiagnosticMonths=receipts,GroundwaterHeatingOnlyAuxiliaryBasis=gw?new(nom,f0,rt):null};
    }
    internal static H5056AuxiliaryEnergyCalculation ReconcileAuxiliary(H5056AuxiliaryEnergyCalculation old,IReadOnlyList<HourlyDiagnosticMonth> rows,double area,bool explicitlyRated=false)
    {
        if((explicitlyRated ? !double.IsFinite(area)||area<=0 : Math.Abs(area-153.6)>1e-8)||rows.Count!=12)throw new InvalidOperationException("REF5W auxiliary scope");
        var d=old.Diagnostics;
        MonthlyValues<EnergyKWh> V(Func<HourlyDiagnosticMonth,double> f)=>new(rows.Select(f));
        var h=V(x=>x.HydronicPump+x.BufferPump+x.Fan);var hp=V(x=>x.SourcePump);var total=V(x=>h[x.Month-1]+hp[x.Month-1]+d.DhwTotalAuxiliary[x.Month-1]);
        var md=d.Months.Select((x,i)=>x with {HeatingEmissionAuxiliaryKilowattHours=0,HeatingHydronicDistributionAuxiliaryKilowattHours=rows[i].HydronicPump,HeatingStorageAuxiliaryKilowattHours=rows[i].BufferPump,HeatingAirDistributionAuxiliaryKilowattHours=rows[i].Fan,HeatingBoilerAuxiliaryKilowattHours=0,HeatingOilPreheatingAuxiliaryKilowattHours=0,HeatingBiomassFeedAuxiliaryKilowattHours=0,HeatingTotalAuxiliaryKilowattHours=h[i],HeatPumpAuxiliaryKilowattHours=hp[i],SolarAuxiliaryKilowattHours=0,TotalSection13AuxiliaryKilowattHours=total[i],HeatingPumpRecoveredHeatKilowattHours=.5*(rows[i].HydronicPump+rows[i].BufferPump),HeatingRuntimeHours=rows[i].HeatingRuntime,CombinedGeneratorRuntimeHours=rows[i].BoilerRuntime,HydronicDistributionRuntimeBasis=H5056HydronicRuntimeBasis.CompressorAndBoilerRuntimeDiagnostic,HydronicDistributionRuntimeHours=rows[i].HeatingRuntime+rows[i].BoilerRuntime,HydronicDistributionRuntimeExceedsCalendar=rows[i].HeatingRuntime+rows[i].BoilerRuntime>x.HydronicDistributionCalendarHours+1e-8,GroundwaterHydronicPumpRuntimeHours=x.GroundwaterHydronicPumpRuntimeHours.HasValue?rows[i].HeatingRuntime:null,GroundwaterHydronicPumpRuntimeBasis=x.GroundwaterHydronicPumpRuntimeHours.HasValue?"REF5W conditional compressor runtime":null,GroundwaterHydronicPumpRuntimeSourceClosed=false,HeatPumpActualRuntimeHours=rows[i].HeatingRuntime}).ToArray();
        d=d with {Source=d.Source+"; REF5W conditional separate source/hydronic/fan owners",SourceClosed=false,HeatingEmissionAuxiliary=MonthlyValues<EnergyKWh>.Zero,HeatingHydronicDistributionAuxiliary=V(x=>x.HydronicPump),HeatingAirDistributionAuxiliary=V(x=>x.Fan),HeatingStorageAuxiliary=V(x=>x.BufferPump),HeatingGenerationAuxiliary=MonthlyValues<EnergyKWh>.Zero,HeatingTotalAuxiliary=h,HeatPumpAuxiliary=hp,SolarAuxiliary=MonthlyValues<EnergyKWh>.Zero,TotalSection13Auxiliary=total,HeatingPumpRecoveredHeat=V(x=>.5*(x.HydronicPump+x.BufferPump)),Months=md};
        return old with {AggregateHeatingAuxiliary=V(x=>h[x.Month-1]+hp[x.Month-1]),Diagnostics=d};
    }
}
