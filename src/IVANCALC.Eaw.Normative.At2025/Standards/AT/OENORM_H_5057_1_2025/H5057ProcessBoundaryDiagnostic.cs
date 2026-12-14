namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Non-posting separation of KVS airflow, night volume and thermal conductance.
/// H5057 Eq.10–15; B8110 Eq.42–45. No reference targets or implicit night calendar.
/// Flow m³/h, conductance W/K, time h, ACH 1/h.</summary>
public static class H5057ProcessBoundaryDiagnostic
{
    public sealed record Receipt(double HygienicMonthlyAch,double ProcessMonthlyAch,double NightMonthlyAch,
        double TotalProcessMeanFlow,double ConditioningAch,double HeatingRecovery,double CoolingRecovery,
        double HeatingConductance,double CoolingConductance,double NightUnrecoveredConductance);
    public static Receipt Evaluate(double volume,double hygienicAch,double processAch,double usageHours,double processHours,
        double usageDays,double calendarDays,double nightAch,double nightHours,double nightDays,
        double heatRecovery,double groundHeating,double groundCooling,bool summerBypass)
    {
        var v=new[]{volume,hygienicAch,processAch,usageHours,processHours,usageDays,calendarDays,nightAch,nightHours,nightDays,heatRecovery,groundHeating,groundCooling};
        if(v.Any(x=>!double.IsFinite(x)||x<0)||volume<=0||calendarDays<=0||usageDays>calendarDays||nightDays>calendarDays||usageHours>24||processHours>24||nightHours>24||heatRecovery>1||groundHeating>1||groundCooling>1||processHours*usageDays+nightHours*nightDays>24*calendarDays+1e-8)
            throw new ArgumentException("Invalid explicit monthly process boundary.");
        var le=hygienicAch*usageHours*usageDays/(24*calendarDays);
        var cond=Math.Max(hygienicAch,processAch);
        var process=cond*processHours*usageDays/(24*calendarDays);
        var night=nightAch*nightHours*nightDays/(24*calendarDays);
        var eh=1-(1-heatRecovery)*(1-groundHeating);
        var ec=1-(1-(summerBypass?0:heatRecovery))*(1-groundCooling);
        return new(le,process,night,volume*(process+night),cond,eh,ec,.34*volume*process*(1-eh),.34*volume*process*(1-ec),.34*volume*night);
    }
    /// <summary>B8110 Eq.26/27; use only in the building heat balance, not as sensible recovery in the coil.</summary>
    public static double MoistureAdjustedRecovery(double sensible,double moisture,double ductFactor)
    {
        if(new[]{sensible,moisture,ductFactor}.Any(x=>!double.IsFinite(x)||x<0||x>1)||sensible+.16*moisture>1)
            throw new ArgumentException("Invalid Eq.27 recovery domain.");
        return ductFactor*(sensible+.16*moisture);
    }
    public sealed record KvsTemperatureReceipt(double RawZoneHeating,double RawZoneCooling,double ZoneHeating,double ZoneCooling,
        double HeatingFanRise,double CoolingFanRise,double HeatingAhuOutlet,double CoolingAhuOutlet);
    /// <summary>Eq.31/32 zone inlet; Eq.29/30 subtract supply-fan heat. LE and process volumes are explicit;
    /// no claim that the supplied LE characteristic or night operating calendar is normative.</summary>
    public static KvsTemperatureReceipt KvsTemperature(double heatingDemand,double coolingDemand,double heatingLe,double coolingLe,
        double ordinaryMeanFlow,double totalMeanFlow,double days,double roomH,double roomC,double maxH,double minC,
        double supplyFanH,double supplyFanC)
    {
        if(new[]{heatingDemand,coolingDemand,heatingLe,coolingLe,ordinaryMeanFlow,totalMeanFlow,days,supplyFanH,supplyFanC}.Any(x=>!double.IsFinite(x)||x<0)||ordinaryMeanFlow<=0||totalMeanFlow<ordinaryMeanFlow||days<=0||new[]{roomH,roomC,maxH,minC}.Any(x=>!double.IsFinite(x))||maxH<17||maxH>50||minC<14||minC>28)
            throw new ArgumentException("Invalid explicit KVS temperature boundary.");
        var denom=24*days*.34*ordinaryMeanFlow;
        var rawH=roomH+1000*(heatingDemand-heatingLe)/denom;
        var rawC=roomC-1000*(coolingDemand-coolingLe)/denom;
        var h=Math.Clamp(rawH,17,maxH); var c=Math.Clamp(rawC,minC,28);
        var denFan=24*days*.34*totalMeanFlow;
        var dh=1000*supplyFanH/denFan;var dc=1000*supplyFanC/denFan;
        return new(rawH,rawC,h,c,dh,dc,h-dh,c-dc);
    }
}
