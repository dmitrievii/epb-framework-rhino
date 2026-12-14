using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Bind calculated H5057 owner receipts to physical sources and reuse the H5056
/// indirect-air operator. This is the air-side boundary, not a generator inlet or H5050 result.
/// Missing source evidence is represented by null, never by a fabricated zero.</summary>
public static class H5057OwnerMonthlyHandoff
{
    public sealed record Branch(string ZoneId,string VentilationId,
        MonthlyValues<EnergyKWh>? HeatingFan,MonthlyValues<EnergyKWh>? CoolingFan,
        MonthlyValues<EnergyKWh>? UsefulHeating,MonthlyValues<EnergyKWh>? UsefulCooling,
        MonthlyValues<EnergyKWh>? UsefulSteam,H5056AirHeatingCalculation? AirHeating,
        bool SourceClosed,IReadOnlyList<string> Blockers);
    public sealed record Owner(string AhuId,string? HeatingGeneratorId,string? CoolingGeneratorId,
        IReadOnlyList<Branch> Branches)
    {
        public bool SourceClosed=>Branches.Count>0&&Branches.All(b=>b.SourceClosed)&&
            Branches.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()==Branches.Count&&
            Branches.Select(b=>b.VentilationId).Distinct(StringComparer.Ordinal).Count()==Branches.Count;
    }
    public sealed record Receipt(ClimateBasis Climate,IReadOnlyList<Owner> Owners)
    {
        public bool SourceClosed=>Owners.Count>0&&Owners.All(o=>o.SourceClosed)&&
            Owners.Select(o=>o.AhuId).Distinct(StringComparer.Ordinal).Count()==Owners.Count&&
            Owners.SelectMany(o=>o.Branches).Select(b=>b.VentilationId).Distinct(StringComparer.Ordinal).Count()==Owners.Sum(o=>o.Branches.Count);
        public bool StatutoryAdmission=>false;
    }
    static void Need(bool condition,string message)
    { if(!condition)throw new InvalidOperationException("EAW-AHU-MONTHLY-OWNER: "+message); }
    static MonthlyValues<EnergyKWh> Vector(IEnumerable<double> x)=>new(x);
    static bool Nonnegative(MonthlyValues<EnergyKWh> x)=>x.ToArray().All(v=>double.IsFinite(v)&&v>=0);
    static bool Close(double a,double b)=>Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);

    public static Receipt Calculate(EawCalculationRequest request,H5057RltResult result)
        =>CalculateCore(request,result,null);

    /// <summary>Bind the actual, freshly calculated common steam air result to
    /// resolved physical heating/cooling generator paths. This cannot turn a
    /// saved diagnostic, a forged closed flag or a different climate into a
    /// downstream source. No energy is posted here.</summary>
    public static Receipt BindCalculatedSynchronizedSteam(EawOrchestrationResult state,
        H5057RltCalculator.SynchronizedSteamSource source)
    {
        ArgumentNullException.ThrowIfNull(state);ArgumentNullException.ThrowIfNull(source);
        var request=state.Request;
        Need(state.Exception is null&&state.H5050FinalEnergy is null&&state.H5056HeatingDhw is null&&
            state.H5058Cooling is null&&state.AhuMonthlyHandoff is null&&state.VerifiedSynchronizedSteamSource is null&&
            state.Climate is not null&&source.Climate==request.ClimateBasis&&
            request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null&&
            !request.EnableApEquivalentRltCoolingComparison&&!request.EnableApEquivalentH5050Settlement&&
            source.Matches(state.EffectiveProject,state.MonthlyDemand,state.Climate,state.H5056HeatingPeriods,request.RltDefinitions),
            "different or already settled calculated air state");
        var receipt=CalculateCore(request,source.Result,source);
        Need(receipt.SourceClosed&&receipt.Owners.All(o=>o.HeatingGeneratorId is not null&&o.CoolingGeneratorId is not null),
            "verified synchronized steam requires complete physical heat and cold owner connections");
        // Commit atomically only after every physical branch is verified.
        state.H5057Rlt=source.Result;
        state.AhuMonthlyHandoff=receipt;
        state.VerifiedSynchronizedSteamSource=source;
        return receipt;
    }

    /// <summary>Downstream uses the bound definitions, not an edited request
    /// or a source-open authoring projection. Recheck exact state identity.</summary>
    internal static IReadOnlyList<H5057RltDefinition> DefinitionsForCalculatedState(EawOrchestrationResult state)
    {
        var request=state.Request;
        if(!request.RltDefinitions.Any(d=>d.SharedFanOwner is not null))return request.RltDefinitions;
        var source=state.VerifiedSynchronizedSteamSource;
        Need(source is not null&&ReferenceEquals(source.Result,state.H5057Rlt)&&
            source.Climate==request.ClimateBasis&&state.AhuMonthlyHandoff is {SourceClosed:true}&&
            source.Matches(state.EffectiveProject,state.MonthlyDemand,state.Climate,state.H5056HeatingPeriods,request.RltDefinitions),
            "shared downstream state has no verified common air source");
        return source!.Definitions;
    }

    private static Receipt CalculateCore(EawCalculationRequest request,H5057RltResult result,
        H5057RltCalculator.SynchronizedSteamSource? verified)
    {
        var graph=request.GroupedCanonicalGraph??throw new InvalidOperationException("Canonical graph required for AHU monthly handoff.");
        var services=new[]{EawTechnicalService.AirHeating,EawTechnicalService.AirCooling}
            .Where(s=>graph.ZoneEmissionAssignments.Any(a=>a.Service==s)).ToArray();
        Need(services.Length>0,"no air-side physical service paths");
        var links=H505xMonthlyGeneratorRequests.ResolveGraphConnections(graph,services);
        var groups=links.GroupBy(x=>x.Link.OwnerId,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal);
        var expected=new HashSet<VentilationId>();var seenZones=new HashSet<ZoneId>();var owners=new List<Owner>();
        var ownerKeys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var group in groups)
        {
            var owner=group.Key;var key="RLT:AHU:"+Uri.EscapeDataString(owner);ownerKeys.Add(key);
            string? Source(EawTechnicalService service)
            {
                var ids=group.Where(x=>x.Path.Service==service).Select(x=>x.Link.GeneratorId).Distinct(StringComparer.Ordinal).ToArray();
                Need(ids.Length<=1,"multiple generators behind one AHU service need dispatch allocation: "+owner);
                return ids.SingleOrDefault();
            }
            var heating=Source(EawTechnicalService.AirHeating);var cooling=Source(EawTechnicalService.AirCooling);
            var zones=group.Select(x=>x.Path.ZoneId).Distinct().OrderBy(x=>x.Value,StringComparer.Ordinal).ToArray();
            foreach(var service in services.Where(s=>group.Any(x=>x.Path.Service==s)))
            {
                var rows=group.Where(x=>x.Path.Service==service).ToArray();
                Need(rows.Length==zones.Length&&rows.Select(x=>x.Path.ZoneId).ToHashSet().SetEquals(zones),"incomplete or duplicate physical service branches: "+owner);
            }
            var shared=zones.Length>1;
            var fan=result.SharedFanCandidates?.SingleOrDefault(c=>c.OwnerKey==key);
            var treatment=result.SharedTreatmentCandidates?.SingleOrDefault(c=>c.OwnerKey==key);
            if(fan is not null)
            {
                Need(shared&&fan.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12)),"invalid common fan months: "+owner);
                Need(fan.Months.All(m=>Close(m.SupplyKwh+m.ExtractKwh,m.Branches.Sum(b=>b.HeatingKwh+b.CoolingKwh))),"nonconservative fan receipt: "+owner);
            }
            if(treatment is not null)
            {
                Need(shared&&fan is not null&&treatment.Months.Select(m=>m.Index).SequenceEqual(Enumerable.Range(0,12)),"common treatment without common fan or complete calendar: "+owner);
                Need(treatment.Months.All(m=>Close(m.HeatingKwh,m.Branches.Sum(b=>b.HeatingKwh))&&Close(m.CoolingKwh,m.Branches.Sum(b=>b.CoolingKwh))&&Close(m.SteamUsefulKwh,m.Branches.Sum(b=>b.SteamUsefulKwh))&&Close(m.HeatingCorrectionKwh,m.Branches.Sum(b=>b.HeatingCorrectionKwh))),"nonconservative treatment receipt: "+owner);
            }
            var branches=new List<Branch>();
            foreach(var zone in zones)
            {
                var id=new VentilationId("AHU:VENT:"+Uri.EscapeDataString(owner)+":"+Uri.EscapeDataString(zone.Value));
                var v=request.Project.VentilationDefinitions.Single(x=>x.Id==id);
                var d=(verified?.Definitions??request.RltDefinitions).Single(x=>x.VentilationId==id);
                var z=result.Zones.Single(x=>x.VentilationId==id&&x.ZoneId==zone);
                Need(expected.Add(id)&&seenZones.Add(zone)&&v.ZoneIds.Count==1&&v.ZoneIds[0]==zone&&z.SystemKind==d.SystemKind&&z.Conditioning==d.Conditioning,"owner/branch mismatch: "+id.Value);
                Need(shared?d.SharedFanOwner is {} f&&f.OwnerKey==key&&f.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(zones.Select(q=>q.Value)):d.SharedFanOwner is null,"fan ownership mismatch: "+id.Value);
                var blockers=new List<string>();
                MonthlyValues<EnergyKWh>? fh=null,fc=null,qh=null,qc=null,qs=null;
                H5056AirHeatingCalculation? air=null;
                if(shared&&verified is not null)
                {
                    Need(result.SourceSurfaceClosed&&result.IsCalculated&&ReferenceEquals(result,verified.Result)&&
                        z.SourceInputsClosed&&d.SourceInputsClosed&&fan is null&&treatment is null&&
                        result.OperatingPeriods.Count(p=>p.ZoneId==zone&&p.SourceInputsClosed)==1&&
                        d.SystemKind==H5057SystemKind.ConstantVolumeProcess&&
                        d.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                            SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true},
                        "unverified synchronized steam branch "+id.Value);
                    fh=z.FanFinalEnergyHeating;fc=z.FanFinalEnergyCooling;qh=z.UsefulHeatingConditioning;
                    qc=z.UsefulCoolingConditioning;qs=z.UsefulHumidification;
                    if(heating is not null)air=H5056AirHeatingCalculator.Resolve(z,d);
                }
                else if(shared)
                {
                    if(fan is null)blockers.Add("COMMON_FAN_CANDIDATE_UNAVAILABLE");
                    else {var allocations=fan.Months.Select(m=>m.Branches.Single(b=>b.VentilationId==id.Value)).ToArray();fh=Vector(allocations.Select(b=>b.HeatingKwh));fc=Vector(allocations.Select(b=>b.CoolingKwh));}
                    if(treatment is null)blockers.Add("COMMON_TREATMENT_CANDIDATE_UNAVAILABLE");
                    else
                    {
                        var b=treatment.Months.Select(m=>m.Branches.Single(x=>x.VentilationId==id.Value)).ToArray();
                        qh=Vector(b.Select(x=>x.HeatingKwh));qc=Vector(b.Select(x=>x.CoolingKwh));qs=Vector(b.Select(x=>x.SteamUsefulKwh));
                        if(heating is not null)try{air=H5056AirHeatingCalculator.ResolveSharedNonPosting(z with{UsefulHeatingConditioning=qh,AirHeatingDemandCorrection=Vector(b.Select(x=>x.HeatingCorrectionKwh)),SourceInputsClosed=false},d);}
                        catch(InvalidOperationException ex){blockers.Add("INDIRECT_HEATING_CANDIDATE_HOLD:"+ex.Message);}
                        blockers.Add("COMMON_FAN_AND_TREATMENT_SOURCE_OPEN");
                    }
                }
                else
                {
                    // A singleton VAV with an open source is not equivalent to a converged VAV receipt.
                    if(!z.SourceInputsClosed||!d.SourceInputsClosed)blockers.Add("INDEPENDENT_H5057_SOURCE_OPEN");
                    else
                    {
                        fh=z.FanFinalEnergyHeating;fc=z.FanFinalEnergyCooling;qh=z.UsefulHeatingConditioning;qc=z.UsefulCoolingConditioning;qs=z.UsefulHumidification;
                        if(heating is not null)try{air=H5056AirHeatingCalculator.Resolve(z,d);}
                        catch(InvalidOperationException ex){blockers.Add("INDIRECT_HEATING_SOURCE_HOLD:"+ex.Message);}
                    }
                }
                foreach(var value in new[]{fh,fc,qh,qc,qs})Need(value is null||Nonnegative(value),"negative service vector: "+id.Value);
                Need(heating is not null||qh is null||qh.AnnualSum==0,"positive heating without physical source: "+id.Value);
                Need(cooling is not null||qc is null||qc.AnnualSum==0,"positive cooling without physical source: "+id.Value);
                var closed=(!shared||verified is not null)&&blockers.Count==0&&z.SourceInputsClosed&&d.SourceInputsClosed&&(heating is null||air is {SourceClosed:true})&&request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null;
                if(!closed&&blockers.Count==0)blockers.Add("CLIMATE_OR_DEMAND_SOURCE_OPEN");
                branches.Add(new(zone.Value,id.Value,fh,fc,qh,qc,qs,air,closed,blockers.AsReadOnly()));
            }
            var ids=branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal);
            if(fan is not null)Need(fan.Months.All(m=>m.Branches.Count==ids.Count&&m.Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal).SetEquals(ids)),"unexpected fan branch: "+owner);
            if(treatment is not null)Need(treatment.Months.All(m=>m.Branches.Count==ids.Count&&m.Branches.Select(b=>b.VentilationId).ToHashSet(StringComparer.Ordinal).SetEquals(ids)),"unexpected treatment branch: "+owner);
            owners.Add(new(owner,heating,cooling,branches.AsReadOnly()));
        }
        Need(expected.SetEquals(request.RltDefinitions.Select(x=>x.VentilationId))&&expected.Count==request.RltDefinitions.Count,"unconsumed or duplicate RLT definitions");
        Need(result.Zones.Count==expected.Count&&result.Zones.Select(z=>z.VentilationId).ToHashSet().SetEquals(expected),"unconsumed or duplicate calculated RLT rows");
        Need((result.SharedFanCandidates??[]).All(c=>ownerKeys.Contains(c.OwnerKey))&&(result.SharedTreatmentCandidates??[]).All(c=>ownerKeys.Contains(c.OwnerKey)),"unconsumed common owner receipt");
        return new(request.ClimateBasis,owners.AsReadOnly());
    }
}
