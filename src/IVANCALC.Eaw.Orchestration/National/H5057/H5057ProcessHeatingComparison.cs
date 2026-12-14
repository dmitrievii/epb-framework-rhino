using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Separate diagnostic Eq.104 process-heating boundaries. The native
/// kernel is reused for every time basis. No thermal gain, H5056 receipt or
/// carrier ledger is modified. Monthly-mean and operating-flow inputs must not
/// be interchanged; the source question is not adjudicated here.</summary>
public static class H5057ProcessHeatingComparison
{
    public sealed record Value(double? Kwh, string State);
    public sealed record Month(int Index, H5057VvsMonthInput Input, H5057VvsMonthReceipt Flow,
        double NightDays,double Outdoor,double SensibleRecovery,double DayProcessMean,double HygienicMean,
        Value NativeOperating,Value ApMonthlyMean,Value IntegratedMean)
    { public bool SourceInputsClosed=>false; public bool StatutoryAdmission=>false; }

    public static Month Evaluate(int index,H5057VvsMonthInput input,H5057VvsMonthReceipt flow,
        double nightDays,double dailyNightHours,double outdoor,double sensibleRecovery)
    {
        if(index<0||index>=12||!double.IsFinite(nightDays)||nightDays<0||nightDays>input.CalendarDays||
            !double.IsFinite(dailyNightHours)||dailyNightHours<0||dailyNightHours>8||
            input.DailyRltHours+dailyNightHours>24||Math.Abs(nightDays*dailyNightHours-input.NightHours)>1e-8||
            !double.IsFinite(outdoor)||!double.IsFinite(sensibleRecovery)||sensibleRecovery<0||sensibleRecovery>1||
            flow!=H5057VvsMonthlyDiagnostic.Evaluate(input))
            throw new ArgumentException("HF14 inconsistent process flow or night-duty receipt");
        double hygienicFlow=input.HygienicAch*input.ZoneVolume;
        double mean=(flow.IntegratedVolume-flow.NightVolume)/(24*input.CalendarDays);
        double hygieneMean=hygienicFlow*input.DailyUsageHours*input.UsageDays/(24*input.CalendarDays);
        Value Q(double total,double hygienic,double night,double nd,double hours,double days)
        {
            if(input.HeatingUsageDays<=0)return new(0,"NO_HEATING_PERIOD_COMPARISON");
            try{return new(H5057EquationKernel.Eq104AirHeatingDemandCorrection(total,hygienic,night,nd,
                input.CalendarDays,hours,days,input.RoomHeatingTemperature,outdoor,sensibleRecovery),"CANDIDATE_NONPOSTING");}
            catch(InvalidOperationException e){return new(null,e.Message);}
        }
        // This HF14 comparison still uses physical sensible recovery, unlike the
        // complete REF11G path. Share the historical arithmetic without changing it.
        Value HistoricalMean()
        {
            if(input.HeatingUsageDays<=0)return new(0,"NO_HEATING_PERIOD_COMPARISON");
            try{return new(H5057HistoricalValidationRecovery.MonthlyMeanKernel(mean,hygieneMean,input.CalendarDays,input.DailyRltHours,input.UsageDays,input.RoomHeatingTemperature,outdoor,sensibleRecovery),"CANDIDATE_NONPOSTING");}
            catch(InvalidOperationException e){return new(null,e.Message);}
        }
        return new(index,input,flow,nightDays,outdoor,sensibleRecovery,mean,hygieneMean,
            Q(flow.OperatingHeatingFlow,hygienicFlow,input.NightFlow,nightDays,input.DailyRltHours,input.HeatingUsageDays),
            HistoricalMean(),
            Q(mean,hygieneMean,0,0,24,input.CalendarDays));
    }
}
