using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage6B6 source gate for a shared heat-pump plant: prove that every
/// generator kWh, compressor kWh, environmental kWh and auxiliary kWh is assigned
/// exactly once to a zone in the SAME original Stage6B3 hourly dispatch.
/// No area/annual-load allocation is permitted. B3 still excludes DHW, and this
/// auditor must reject it rather than disguise DHW heat as space heating.</summary>
public static class En15316Part42SharedAllocationRuntime
{
    /// <summary>Measured, upstream-verified generator-boundary hourly allocation.
    /// The interface deliberately has no zone-weight/percentage parameters.
    /// Must originate from the same committed hourly generator-to-zone source
    /// graph; a user-authored number is not evidence of source identity.</summary>
    public sealed record ZoneHour(int Index,string ZoneId,
        double HeatPumpHeatingKwh,double BackupHeatingKwh,
        double CompressorHeatingKwh,double SourceHeatingKwh,
        double BackupFuelHeatingKwh,double GeneratorAuxiliaryHeatingKwh,
        double HeatPumpDhwKwh,double BackupDhwKwh,
        double CompressorDhwKwh,double SourceDhwKwh,
        double BackupFuelDhwKwh,double GeneratorAuxiliaryDhwKwh,
        string SourceComponentPath);

    public sealed record Result(IReadOnlyList<H5050NativeHeatPumpCandidate> ZoneCandidates,
        H5056SharedHeatPumpPlantEvidence Evidence, int VerifiedHours,
        string Boundary);
    private static void R(bool ok,string code,string reason)
    { if(!ok)throw new InvalidOperationException($"EN4-6B6-SRC-{code}: {reason}"); }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Audit(En15316Part42BivalentHourlyRuntime.Plant physical,
        IReadOnlyList<string> frozenZoneIds,
        IReadOnlyList<ZoneHour> sourceRows,
        IReadOnlyList<int> annualMonthIndexOneBased,
        H5050EnergyCarrier? backupCarrier,
        IReadOnlyList<En15316Part4BoilerMonthlyRuntime.Generator>? independentlyAuditedBoilers = null)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(frozenZoneIds);
        ArgumentNullException.ThrowIfNull(sourceRows);
        ArgumentNullException.ThrowIfNull(annualMonthIndexOneBased);
        R(physical.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY" && physical.Hours.Count>0,
            "100","full annual verified B3 physical plant must exist");
        R(frozenZoneIds.Count>=2 && frozenZoneIds.All(x=>!string.IsNullOrWhiteSpace(x)) &&
            frozenZoneIds.Distinct(StringComparer.Ordinal).Count()==frozenZoneIds.Count,
            "101","shared plant requires two or more unique frozen Zone Manager zone IDs");
        R(annualMonthIndexOneBased.Count==physical.Hours.Count &&
            annualMonthIndexOneBased.All(m=>m>=1&&m<=12) &&
            Enumerable.Range(1,12).All(m=>annualMonthIndexOneBased.Contains(m)),
            "102","complete canonical ISO annual calendar required (initialization excluded)");
        R(sourceRows.Count==physical.Hours.Count*frozenZoneIds.Count &&
            sourceRows.All(r=>r.Index>=0 && r.Index<physical.Hours.Count &&
                frozenZoneIds.Contains(r.ZoneId,StringComparer.Ordinal) &&
                r.SourceComponentPath.StartsWith("STAGEH:VERIFIED_ZONE_GENERATOR_BOUNDARY:",StringComparison.Ordinal)) &&
            sourceRows.Select(x=>(x.Index,x.ZoneId)).Distinct().Count()==sourceRows.Count,
            "103","one independently traced source allocation per zone and hour required");
        R(physical.BackupGeneratorId is null?backupCarrier is null:
            backupCarrier is (H5050EnergyCarrier.GaseousFossil or
                H5050EnergyCarrier.LiquidFossil or H5050EnergyCarrier.SolidBiogenic),
            "104","backup carrier must correspond to an identified fuel generator");
        En15316Part4BoilerMonthlyRuntime.Generator? auditedBoiler=null;
        if(physical.BackupGeneratorId is not null)
        {
            var matches=independentlyAuditedBoilers?.Where(g=>g.SystemId==physical.SystemId &&
                g.GeneratorId==physical.BackupGeneratorId).ToArray() ??
                Array.Empty<En15316Part4BoilerMonthlyRuntime.Generator>();
            R(matches.Length==1 && matches[0].Status=="ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING" &&
                matches[0].Months.Count==12 &&
                matches[0].Months.Select(m=>m.MonthIndexOneBased).Order().SequenceEqual(Enumerable.Range(1,12)) &&
                matches[0].Months.All(m=>m.Complete &&
                    Near(m.UsefulOutputKwh,physical.Hours.Where((h,i)=>
                        annualMonthIndexOneBased[i]==m.MonthIndexOneBased).Sum(h=>h.BackupHeatKwh)) &&
                    Near(m.FuelInputKwh,physical.Hours.Where((h,i)=>
                        annualMonthIndexOneBased[i]==m.MonthIndexOneBased).Sum(h=>h.BackupCarrierInputKwh)) &&
                    double.IsFinite(m.AuxiliaryElectricityKwh) && m.AuxiliaryElectricityKwh>=0),
                "111","one independently audited EN15316-4-1 backup with exact monthly fuel, output and auxiliary is mandatory");
            auditedBoiler=matches[0];
        }
        var monthRows=new Dictionary<(string zone,int month),List<ZoneHour>>();
        foreach(int i in Enumerable.Range(0,physical.Hours.Count))
        {
            var h=physical.Hours[i];
            R(h.Index==i && Near(h.UnmetGeneratorHeatKwh,0) &&
                h.HeatPumpCompressorElectricityKwh is not null &&
                h.HeatPumpSourceHeatKwh is not null &&
                h.HeatPumpAuxiliaryElectricityKwh is not null,
                "105","hourly plant contains missing/unmet source heat or physical values");
            var rows=sourceRows.Where(x=>x.Index==i).ToArray();
            R(rows.Length==frozenZoneIds.Count,"106","hourly zone source graph is not complete");
            foreach(var r in rows)
            {
                var vals=new[]{r.HeatPumpHeatingKwh,r.BackupHeatingKwh,r.CompressorHeatingKwh,
                    r.SourceHeatingKwh,r.BackupFuelHeatingKwh,r.GeneratorAuxiliaryHeatingKwh,
                    r.HeatPumpDhwKwh,r.BackupDhwKwh,r.CompressorDhwKwh,r.SourceDhwKwh,
                    r.BackupFuelDhwKwh,r.GeneratorAuxiliaryDhwKwh};
                R(vals.All(x=>double.IsFinite(x)&&x>=0),"107","nonfinite or negative zone energy");
                R(Near(r.HeatPumpHeatingKwh,r.CompressorHeatingKwh+r.SourceHeatingKwh),
                    "108","per-zone heat-pump first-law failure");
                // Stage6B3 explicitly denies generator DHW heat, sink temperature,
                // and compressor attribution. Positive DHW needs a NEW jointly
                // dispatched HP performance and storage model; cannot certify it here.
                R(vals.Skip(6).All(x=>Near(x,0)),"109",
                    "DHW service is blocked: B3 source has no independent DHW heat-pump sink/auxiliary evidence");
                var key=(r.ZoneId,annualMonthIndexOneBased[i]);
                if(!monthRows.TryGetValue(key,out var list))monthRows[key]=list=new();
                list.Add(r);
            }
            R(Near(rows.Sum(r=>r.HeatPumpHeatingKwh),h.HeatPumpHeatKwh) &&
                Near(rows.Sum(r=>r.BackupHeatingKwh),h.BackupHeatKwh) &&
                Near(rows.Sum(r=>r.CompressorHeatingKwh),h.HeatPumpCompressorElectricityKwh!.Value) &&
                Near(rows.Sum(r=>r.SourceHeatingKwh),h.HeatPumpSourceHeatKwh!.Value) &&
                Near(rows.Sum(r=>r.BackupFuelHeatingKwh),h.BackupCarrierInputKwh) &&
                rows.Sum(r=>r.GeneratorAuxiliaryHeatingKwh)+1e-7 >= h.HeatPumpAuxiliaryElectricityKwh!.Value &&
                (auditedBoiler is not null || Near(rows.Sum(r=>r.GeneratorAuxiliaryHeatingKwh),
                    h.HeatPumpAuxiliaryElectricityKwh!.Value)),
                "110",$"same-hour plant-to-zone physical energy conservation failure hour {i}");
        }
        if(auditedBoiler is not null)
            foreach(var b in auditedBoiler.Months)
                R(Near(sourceRows.Where(r=>annualMonthIndexOneBased[r.Index]==b.MonthIndexOneBased)
                        .Sum(r=>r.GeneratorAuxiliaryHeatingKwh),
                    physical.Hours.Where((h,i)=>annualMonthIndexOneBased[i]==b.MonthIndexOneBased)
                        .Sum(h=>h.HeatPumpAuxiliaryElectricityKwh!.Value)+b.AuxiliaryElectricityKwh),
                    "112","monthly generator auxiliaries must equal audited HP plus backup auxiliary");
        MonthlyValues<EnergyKWh> Plant(Func<En15316Part42BivalentHourlyRuntime.Hour,double> f)=>
            new(Enumerable.Range(1,12).Select(m=>physical.Hours.Where((h,i)=>annualMonthIndexOneBased[i]==m).Sum(f)));
        var candidate=new List<H5050NativeHeatPumpCandidate>();
        foreach(var zone in frozenZoneIds)
        {
            MonthlyValues<EnergyKWh> Part(Func<ZoneHour,double> f)=>
                new(Enumerable.Range(1,12).Select(m=>monthRows.TryGetValue((zone,m),out var rows)?rows.Sum(f):0));
            candidate.Add(new(H5050ScenarioKind.RealSiteClimate,physical.SystemId,
                physical.HeatPumpGeneratorId,physical.BackupGeneratorId,zone,backupCarrier,
                Part(x=>x.HeatPumpHeatingKwh),Part(x=>x.BackupHeatingKwh),
                Part(x=>x.CompressorHeatingKwh),Part(x=>x.SourceHeatingKwh),
                Part(x=>x.BackupFuelHeatingKwh),Part(x=>x.GeneratorAuxiliaryHeatingKwh),
                "EN15316-4-2:PHYSICAL_VERIFIED:Stage6B6 same-source hourly generator-to-zone audit"));
        }
        var proof=new H5056SharedHeatPumpPlantEvidence(H5050ScenarioKind.RealSiteClimate,
            physical.SystemId,physical.HeatPumpGeneratorId,physical.BackupGeneratorId,
            frozenZoneIds.ToArray(),Plant(x=>x.HeatPumpHeatKwh),Plant(x=>x.BackupHeatKwh),
            Plant(x=>x.HeatPumpCompressorElectricityKwh!.Value),Plant(x=>x.HeatPumpSourceHeatKwh!.Value),
            Plant(x=>x.BackupCarrierInputKwh),
            new MonthlyValues<EnergyKWh>(Enumerable.Range(1,12).Select(m=>
                physical.Hours.Where((h,i)=>annualMonthIndexOneBased[i]==m)
                    .Sum(h=>h.HeatPumpAuxiliaryElectricityKwh!.Value)+
                (auditedBoiler?.Months.Single(b=>b.MonthIndexOneBased==m).AuxiliaryElectricityKwh??0))),
            "EN15316-4-2:HOURLY_ZONE_ALLOCATION_AUDITED:Stage6B3 same-hour source totals and complete zone set");
        return new(candidate.AsReadOnly(),proof,physical.Hours.Count,
            "SOURCE_HOURLY_ZONE_EXACT_NO_DHW_NO_INFERRED_WEIGHTS_NO_SECOND_DISPATCH");
    }
}
