using IVANCALC.Eaw.BuildingIntegration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage J.6: a fail-closed, READ-ONLY comparison of already executed AHU useful
/// operations with independently executed source and canonical carrier receipts.
/// Neither cooling COP nor humidifier efficiency/fuel is generated here.
/// An H5058 monthly aggregate alone is NEVER an executed hourly chiller source.
/// </summary>
public static class NativeConditioningClosure
{
    public enum Service { Cooling, SteamHumidifier, EvaporativeHumidifier, AuxiliaryElectricity }
    public sealed record FrozenClaim(string AhuId, Service Kind, string SourceId,
        string CircuitId, string CanonicalComponentId, string ZoneManagerEvidence);
    public sealed record ExistingSourceHour(string AhuId, Service Kind, string Climate,
        int YearHour, string SourceId, string CircuitId, string CanonicalComponentId,
        double UsefulKwh, double WaterKg, double FinalInputKwh, string ExecutedSourceEvidence);
    /// <summary>Exact, already materialized, unique H5056/H5058/H5050 carrier component.
    /// An aggregated monthly total with mixed source identities is NOT accepted.</summary>
    public sealed record ExistingCarrierMonth(string CanonicalComponentId, Service Kind,
        string SourceId, string CircuitId, int Month, double FinalInputKwh,
        string CanonicalH5050Evidence);
    public sealed record Closure(int AnnualHours, int SourceCount,
        double CoolingUsefulKwh, double SteamUsefulKwh, double CondensateKg,
        double HumidificationWaterKg, double ReconciledCarrierInputKwh,
        string Status);

    private static void Need(bool yes,string why)
    {if(!yes)throw new InvalidOperationException("STAGEJ6-SOURCE-HOLD: "+why);}
    private static bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static bool Valid(double a)=>double.IsFinite(a)&&a>=0;
    private static bool Source(string s)=>!string.IsNullOrWhiteSpace(s)&&
        (s.StartsWith("MODEL:EXECUTED:",StringComparison.Ordinal)||
         s.StartsWith("MEASURED:",StringComparison.Ordinal));
    private static bool Frozen(string s)=>!string.IsNullOrWhiteSpace(s)&&
        s.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal);

    /// <remarks>
    /// Complete frozen rosters and exact 8760/8784 hourly source receipts are
    /// required. Only service-specific, EXCLUSIVELY owned already-materialized
    /// H5050 carrier rows qualify; no pro-rata source sharing is inferred.
    /// No H5050 posting occurs: the preexisting carrier entries remain owner.
    /// </remarks>
    public static Closure Reconcile(
        IReadOnlyList<En16798Part51ClosedLoop.ThermalOperation> operations,
        IReadOnlyList<En16798Part51ClosedLoop.HourReceipt> hourReceipts,
        IReadOnlyList<FrozenClaim> frozen,
        IReadOnlyList<ExistingSourceHour> existing,
        IReadOnlyList<ExistingCarrierMonth> national,
        IReadOnlyList<int> monthOfYearHour,
        string climate,int annualHours)
    {
        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(hourReceipts);
        ArgumentNullException.ThrowIfNull(frozen);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(national);
        ArgumentNullException.ThrowIfNull(monthOfYearHour);
        Need(annualHours is 8760 or 8784 && climate is "SITE" or "REFERENCE" &&
             monthOfYearHour.Count==annualHours && monthOfYearHour.All(m=>m is >=1 and <=12),
             "physical ISO calendar or climate is missing");
        var ahus=operations.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).ToArray();
        Need(ahus.Length>0 && operations.Count==ahus.Length*annualHours &&
             operations.Select(x=>(x.AhuId,x.YearHour)).Distinct().Count()==operations.Count &&
             operations.All(x=>x.YearHour>=0&&x.YearHour<annualHours&&x.Scenario==climate),
             "AHU useful-operation chronology incomplete");
        var op=operations.ToDictionary(x=>(x.AhuId,x.YearHour));
        var selected=hourReceipts.OrderBy(x=>x.PreparedStep).TakeLast(annualHours).ToArray();
        Need(selected.Length==annualHours && selected.Select(x=>x.PreparedStep).Distinct().Count()==annualHours &&
             Enumerable.Range(1,annualHours-1).All(i=>selected[i].PreparedStep==selected[0].PreparedStep+i),
             "executed ISO annual steps missing or not consecutive");
        var receipt=selected.GroupBy(x=>x.YearHour).ToDictionary(x=>x.Key,x=>x.ToArray());
        Need(Enumerable.Range(0,annualHours).All(h=>receipt.TryGetValue(h,out var rr)&&rr.Length==1),
            "executed AHU auxiliary electricity receipts incomplete or duplicated");
        Need(frozen.Select(x=>(x.AhuId,x.Kind)).Distinct().Count()==frozen.Count &&
             frozen.All(x=>ahus.Contains(x.AhuId,StringComparer.Ordinal) &&
              !string.IsNullOrWhiteSpace(x.SourceId)&&!string.IsNullOrWhiteSpace(x.CircuitId)&&
              !string.IsNullOrWhiteSpace(x.CanonicalComponentId)&&Frozen(x.ZoneManagerEvidence)),
             "frozen physical identity absent or duplicate");
        Need(frozen.Select(x=>x.CanonicalComponentId).Distinct(StringComparer.Ordinal).Count()==frozen.Count &&
             frozen.Select(x=>(x.SourceId,x.CircuitId,x.Kind)).Distinct().Count()==frozen.Count,
             "source/circuit or H5050 carrier is shared without physical allocation");
        var claims=frozen.ToDictionary(x=>(x.AhuId,x.Kind));
        Need(existing.Count==frozen.Count*annualHours &&
             existing.Select(x=>(x.AhuId,x.Kind,x.YearHour)).Distinct().Count()==existing.Count,
             "source-executed hourly roster incomplete");
        var native=existing.ToDictionary(x=>(x.AhuId,x.Kind,x.YearHour));
        double cooling=0,steam=0,condensate=0,water=0,carrier=0;
        var byMonth=new Dictionary<(string,int),double>();
        foreach(var ahu in ahus)
        for(var h=0;h<annualHours;h++)
        {
            var t=op[(ahu,h)];
            Need(Valid(t.HeatingUsefulKwh)&&Valid(t.CoolingUsefulKwh)&&Valid(t.CoolingCondensateKg)&&
                 Valid(t.HumidifierWaterKg)&&Valid(t.SteamHumidificationUsefulKwh)&&
                 Valid(t.EvaporativeHumidityHeatKwh),"nonphysical AHU thermodynamic operation");
            cooling+=t.CoolingUsefulKwh;steam+=t.SteamHumidificationUsefulKwh;
            condensate+=t.CoolingCondensateKg;water+=t.HumidifierWaterKg;
            var aux=receipt[h][0].SupplyByAhu.TryGetValue(ahu,out var s)
                ? s.AuxiliaryElectricKwh : double.NaN;
            Need(Valid(aux),"AHU auxiliary receipt missing");
            foreach(var kind in Enum.GetValues<Service>())
            {
                var nonzero=kind switch {
                    Service.Cooling=>t.CoolingUsefulKwh>1e-9 || t.CoolingCondensateKg>1e-9,
                    Service.SteamHumidifier=>t.SteamHumidificationUsefulKwh>1e-9,
                    Service.EvaporativeHumidifier=>t.HumidifierWaterKg>1e-9 && t.SteamHumidificationUsefulKwh<=1e-9,
                    _=>aux>1e-9};
                var has=claims.TryGetValue((ahu,kind),out var claim);
                Need(!nonzero || has,"nonzero AHU conditioning/auxiliary has no canonical owner: "+ahu+"/"+kind);
                if(!has)continue;
                Need(native.TryGetValue((ahu,kind,h),out var n),"source-executed hour missing");
                Need(n!.Climate==climate && n.AhuId==ahu&&n.Kind==kind&&n.YearHour==h &&
                     n.SourceId==claim!.SourceId && n.CircuitId==claim.CircuitId &&
                     n.CanonicalComponentId==claim.CanonicalComponentId && Source(n.ExecutedSourceEvidence) &&
                     Valid(n.UsefulKwh)&&Valid(n.WaterKg)&&Valid(n.FinalInputKwh),
                     "existing source hour has no proven identity or physical values");
                var useful=kind switch {
                    Service.Cooling=>t.CoolingUsefulKwh,
                    Service.SteamHumidifier=>t.SteamHumidificationUsefulKwh,
                    Service.EvaporativeHumidifier=>t.EvaporativeHumidityHeatKwh,
                    _=>aux};
                var mass=kind switch {
                    Service.Cooling=>t.CoolingCondensateKg,
                    Service.SteamHumidifier=>t.HumidifierWaterKg,
                    Service.EvaporativeHumidifier=>t.HumidifierWaterKg,
                    _=>0d};
                Need(Equal(n.UsefulKwh,useful)&&Equal(n.WaterKg,mass),
                     "generator useful service / condensate differs from executed AHU");
                Need((kind!=Service.EvaporativeHumidifier || Equal(n.FinalInputKwh,0)) &&
                     (useful<1e-9 || kind==Service.EvaporativeHumidifier || n.FinalInputKwh>0),
                     "no invented final-energy conversion; evaporative phase change is not carrier input");
                var key=(n.CanonicalComponentId,monthOfYearHour[h]);
                byMonth[key]=byMonth.GetValueOrDefault(key)+n.FinalInputKwh;
                carrier+=n.FinalInputKwh;
            }
        }
        Need(national.Count==frozen.Count*12 &&
             national.Select(x=>(x.CanonicalComponentId,x.Month)).Distinct().Count()==national.Count,
             "H5050 canonical carrier month not independently materialized exactly once");
        foreach(var month in national)
        {
            var claim=frozen.SingleOrDefault(x=>x.CanonicalComponentId==month.CanonicalComponentId);
            Need(claim is not null && month.Kind==claim.Kind && month.SourceId==claim.SourceId &&
                 month.CircuitId==claim.CircuitId && month.Month is >=1 and <=12 &&
                 Source(month.CanonicalH5050Evidence) && Valid(month.FinalInputKwh) &&
                 Equal(month.FinalInputKwh,byMonth.GetValueOrDefault((month.CanonicalComponentId,month.Month))),
                 "executed carrier energy differs from unique existing H5050 month");
        }
        return new Closure(annualHours,existing.Count,cooling,steam,condensate,water,carrier,
            "PHYSICAL_AHU_SOURCE_AND_EXISTING_H5050_CARRIER_MATCHED_READ_ONLY");
    }
}
