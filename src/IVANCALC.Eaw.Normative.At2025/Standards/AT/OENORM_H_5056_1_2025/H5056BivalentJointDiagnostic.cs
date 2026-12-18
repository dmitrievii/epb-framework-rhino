using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056BivalentJointCell(int Month,int DailyClass,int HourlyClass,double CalendarHours,
    double HeatingCapacity,double DhwCapacity,double HeatingFullLoadHours,double DhwFullLoadHours,
    double ModulationDegree,double ModulationFactor,double HeatingRuntime,double DhwRuntime,double LoadFactor,double PartLoad,
    double HeatingHeat,double DhwHeat,double HeatingElectricity,double DhwElectricity);

public enum H5056BivalenceClassOwner { HeatPump, AdditionalGenerator }

/// <summary>Validation-only sufficient calendar witness; not source-closed §9.3/9.4.1.
/// Preserve service energy margins, reserve one shared calendar, then modulate at a common cell degree.
/// The exact bivalence class has one declared owner; the historical entry point assigns it to HP.
/// DHW remains with HP at all temperatures in this source-open diagnostic.
/// </summary>
public static class H5056BivalentJointDiagnostic
{
    public const string Profile = "B11G_MODULATING_JOINT_CELL_SOURCE_OPEN";
    public static IReadOnlyList<H5056BivalentJointCell> Calculate(int month,
        IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,IReadOnlyDictionary<int,double> heatingDayCounts,
        IReadOnlyDictionary<int,double> hourCounts,double requiredH,double requiredTw,double sinkH,double sinkTw,
        double indoor,double f0,double nominal,double bufferLitres,double bivalence,double heatingDays,double dailyHeatingHours,Func<int,double>? heatingSinkByClass=null) =>
        CalculateWithBoundary(month,calendar,heatingDayCounts,hourCounts,requiredH,requiredTw,sinkH,sinkTw,indoor,f0,nominal,bufferLitres,bivalence,heatingDays,dailyHeatingHours,H5056BivalenceClassOwner.HeatPump,heatingSinkByClass);

    /// <summary>Explicit diagnostic alternative; neither equality policy is normative-admitted.</summary>
    public static IReadOnlyList<H5056BivalentJointCell> CalculateWithBoundary(int month,
        IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,IReadOnlyDictionary<int,double> heatingDayCounts,
        IReadOnlyDictionary<int,double> hourCounts,double requiredH,double requiredTw,double sinkH,double sinkTw,
        double indoor,double f0,double nominal,double bufferLitres,double bivalence,double heatingDays,double dailyHeatingHours,
        H5056BivalenceClassOwner exactClassOwner,Func<int,double>? heatingSinkByClass=null) =>
        CalculateClasses(month,calendar,heatingDayCounts,hourCounts,requiredH,requiredTw,sinkH,sinkTw,indoor,f0,nominal,bufferLitres,bivalence,heatingDays,dailyHeatingHours,exactClassOwner,heatingSinkByClass,null);

    internal static IReadOnlyList<H5056BivalentJointCell> CalculateClasses(int month,
        IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,IReadOnlyDictionary<int,double> heatingDayCounts,
        IReadOnlyDictionary<int,double> hourCounts,double requiredH,double requiredTw,double sinkH,double sinkTw,
        double indoor,double f0,double nominal,double bufferLitres,double bivalence,double heatingDays,double dailyHeatingHours,
        H5056BivalenceClassOwner exactClassOwner,Func<int,double>? heatingSinkByClass,Func<int,bool>? primaryOwns)
    {
        if (!Enum.IsDefined(exactClassOwner)) throw new ArgumentOutOfRangeException(nameof(exactClassOwner));
        bool IsHeatPumpClass(int temperature) => primaryOwns?.Invoke(temperature) ?? !EawGeneratorDispatch.SecondaryOwnsTemperature(temperature,bivalence,exactClassOwner==H5056BivalenceClassOwner.AdditionalGenerator);
        if (dailyHeatingHours!=24 || (heatingDays!=0 && Math.Abs(heatingDays*24-calendar.Values.Sum())>1e-8) ||
            !double.IsFinite(requiredH)||requiredH<0||!double.IsFinite(requiredTw)||requiredTw<0 || !double.IsFinite(bufferLitres)||bufferLitres<0)
            throw new InvalidOperationException("EAW-H5056-B11G: positive finite loads and complete heating calendar required.");
        var hours=calendar.Values.Sum();
        if(month<1||month>12||hours<=0||calendar.Values.Any(x=>x<=0)||!double.IsFinite(heatingDays)||heatingDays<0||
            !double.IsFinite(nominal)||nominal<=0||!double.IsFinite(f0)||f0<=0||!double.IsFinite(sinkH)||!double.IsFinite(sinkTw)||
            !double.IsFinite(indoor)||!double.IsFinite(bivalence)|| (heatingDays==0&&requiredH>0))
            throw new InvalidOperationException("EAW-H5056-B11G: invalid calendar or equipment parameters.");
        var rows=calendar.GroupBy(x=>x.Key.Daily).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Value));
        var cols=calendar.GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Value));
        if(heatingDayCounts.Keys.Except(rows.Keys).Any()||hourCounts.Keys.Except(cols.Keys).Any()||
            rows.Any(x=>!heatingDayCounts.TryGetValue(x.Key,out var d)||!double.IsFinite(d)||Math.Abs(d-x.Value*heatingDays/hours)>1e-8)||
            cols.Any(x=>!hourCounts.TryGetValue(x.Key,out var h0)||!double.IsFinite(h0)||Math.Abs(h0-x.Value)>1e-8))
            throw new InvalidOperationException("EAW-H5056-B11G: calendar margin mismatch.");
        var split=H5056BivalentAlternativeHeatAllocationCalculator.Calculate(heatingDayCounts,indoor,bivalence);
        if(requiredH>0 && split.TotalHeatingDegreeDays<=0) throw new InvalidOperationException("EAW-H5056-B11G: missing heating degree days.");
        // The same physical class selector must govern the numerator and the
        // actual schedule, including graph-owned equality. Retain the original
        // arithmetic for the legacy inclusive boundary when no override exists.
        var hpShare = primaryOwns is null && exactClassOwner == H5056BivalenceClassOwner.HeatPump
            ? split.HeatPumpShare
            : split.TotalHeatingDegreeDays > 0
                ? heatingDayCounts.Where(x=>IsHeatPumpClass(x.Key)).Sum(x=>Math.Max(0,indoor-x.Key)*x.Value)/split.TotalHeatingDegreeDays : 0;
        var totalHours=calendar.Values.Sum();
        double Capacity(double sink,int source)=>H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,nominal,sink,source);
        double Sink(int source)=>heatingSinkByClass?.Invoke(source)??sinkH;
        var h=heatingDayCounts.Where(x=>IsHeatPumpClass(x.Key)&&x.Value>0&&x.Key<indoor&&requiredH>0).ToDictionary(x=>x.Key,x=>requiredH*(indoor-x.Key)*x.Value/split.TotalHeatingDegreeDays/Capacity(Sink(x.Key),x.Key));
        var w=hourCounts.Where(x=>x.Value>0&&requiredTw>0).ToDictionary(x=>x.Key,x=>requiredTw*x.Value/totalHours/Capacity(sinkTw,x.Key));
        // Allocate equivalent full-load time; rescale by the common modulation degree only after reserving the calendar.
        var schedule=H5056JointTimebaseDiagnostic.Allocate(calendar,h,w,1.0);
        var result=new List<H5056BivalentJointCell>();
        foreach(var c in schedule.Cells)
        {
            var full=c.HeatingHours+c.DhwHours;
            var mg=full>0?Math.Max(0.5,full/c.CalendarHours):1.0;
            var mod=1+0.2*(1-mg);
            var rh=c.HeatingHours/mg; var rw=c.DhwHours/mg;
            var fc=(rh+rw)/c.CalendarHours;
            if(fc>1+1e-10) throw new InvalidOperationException("EAW-H5056-B11G: common modulation overload.");
            var pl=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,Math.Min(1,fc),bufferLitres,nominal);
            var ph=c.HeatingHours>0?Capacity(Sink(c.DailyClass),c.DailyClass):0;
            var pw=c.DhwHours>0?Capacity(sinkTw,c.HourlyClass):0;
            var qh=c.HeatingHours*ph; var qw=c.DhwHours*pw;
            var eh=qh>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qh,f0,Sink(c.DailyClass),c.DailyClass,pl,mod).DriveEnergyKilowattHours:0;
            var ew=qw>0?H5056HeatPumpIntervalEquations.CalculateEnergy(qw,f0,sinkTw,c.HourlyClass,pl,mod).DriveEnergyKilowattHours:0;
            result.Add(new(month,c.DailyClass,c.HourlyClass,c.CalendarHours,ph,pw,c.HeatingHours,c.DhwHours,mg,mod,rh,rw,fc,pl,qh,qw,eh,ew));
        }
        EawGeneratorDispatch.RequireBalance(requiredH*hpShare,0,1e-7,result.Select(x=>x.HeatingHeat));
        EawGeneratorDispatch.RequireBalance(requiredTw,0,1e-7,result.Select(x=>x.DhwHeat));
        return result;
    }
}
