using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2 physical substrate shared by general EN 15316 and national H 505x.
/// Source/carrier receipts remain with GENERATORS, never split among consumers
/// by proportions of mixed-storage draw. No national coefficients occur here.
/// Positive terminal cooling is heat REMOVED from a conditioned room; positive
/// pipe cooling exchange is an additional heat gain to the chilled network.
/// </summary>
public static class SharedThermalServiceLedger
{
    public enum Service { Heating, Cooling, Dhw }

    /// <summary>One immutable circuit / pump / hour, energy in kWh. In a heating
    /// or DHW circuit: input + pump-to-fluid = terminal + distribution loss.
    /// In a chilled circuit: source heat removed = terminal + pipe heat gain
    /// + pump-to-fluid heat. Room pipe heat is not a second generator output.
    /// </summary>
    public sealed record Hour(
        int HourIndex, string CircuitId, Service Service, string TerminalZoneId,
        string DistributionZoneId, string PumpId, double SourceThermalKwh,
        double TerminalUsefulKwh, double DistributionExchangeKwh,
        double DistributionExchangeInZoneKwh, double PumpElectricKwh,
        double PumpHeatToFluidKwh, double PumpHeatToZoneKwh,
        string SourceEvidence, string? PhysicalStorageId = null);

    /// <summary>Independent ISO 52016 accounting boundary, NOT reconstructed
    /// from service receipts. Signed system-zone energy: gains positive,
    /// cooling extraction negative. May aggregate several physical circuits.</summary>
    public sealed record IsoZoneHour(int HourIndex,string ZoneId,double SignedSystemHeatKwh,string Evidence);

    /// <summary>Single measured/computed PHYSICAL device receipt. Electricity is owned
    /// here once, even when several thermal service circuits refer to PumpId.
    /// Heat-to-fluid and heat-to-zone are independently identified physical
    /// contributions in the circuits, not fractions inferred from demand.</summary>
    public sealed record PhysicalPumpHour(int HourIndex, string PumpId,
        double ElectricKwh, double HeatToFluidKwh, double HeatToZoneKwh,
        string PhysicalEvidence);

    public sealed record Plan(int Year,ClimateBasis Climate,string FrozenTopologyEvidence,
        IReadOnlyList<Hour> Circuits, IReadOnlyList<IsoZoneHour>? IndependentIsoZoneHours = null)
    {
        /// <summary>Opt-in physical device-level meter/solver receipts. A non-null
        /// collection replaces every circuit electrical pump posting. An empty
        /// collection cannot be interpreted as evidence of zero pump demand.</summary>
        public IReadOnlyList<PhysicalPumpHour>? PhysicalPumpHours { get; init; }
    }

    public sealed record PhysicalPumpMonth(int MonthIndex, string PumpId,
        double ElectricKwh, double HeatToFluidKwh, double HeatToZoneKwh,
        bool SharedAcrossServices, string PhysicalEvidence);

    public sealed record Month(int MonthIndex,Service Service,double SourceThermalKwh,
        double TerminalUsefulKwh,double DistributionExchangeKwh,
        double PumpElectricKwh,double PumpHeatToFluidKwh,
        double ZoneNetHeatKwh,double StorageHeatInputKwh);

    public sealed record Result(int Year,ClimateBasis Climate,string FrozenTopologyEvidence,
        IReadOnlyList<Month> Months,IReadOnlyDictionary<string,double> AnnualZoneSystemHeatKwh,
        bool IndependentlyVerifiedIsoFeedback,bool NationalH505xPosted,
        IReadOnlyList<string> NationalPostingBlockers)
    {
        /// <summary>Canonical one-device monthly physical receipt. Always NON-ADDITIVE
        /// to Months: on a shared pump the per-service Month has no assigned kWh.
        /// Never infer a national H5050 posting from this physical amount.</summary>
        public IReadOnlyList<PhysicalPumpMonth> PhysicalPumpMonths { get; init; }
            = Array.Empty<PhysicalPumpMonth>();
        public bool IndependentlyReceiptedPhysicalPumps { get; init; }
        public double AnnualPhysicalPumpElectricKwh => PhysicalPumpMonths.Sum(x=>x.ElectricKwh);
    }

    private static void Require(bool condition,string code)
    {
        if(!condition)throw new InvalidOperationException("EN15316-STAGE72-"+code);
    }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Audit(Plan plan,
        IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>? storage = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Require(plan.Year>=1900&&plan.Year<=2200 &&
            (plan.Climate==ClimateBasis.Site||plan.Climate==ClimateBasis.Reference)&&
            !string.IsNullOrWhiteSpace(plan.FrozenTopologyEvidence),"FROZEN");
        var nh=(DateTime.IsLeapYear(plan.Year)?8784:8760);
        Require(plan.Circuits is {Count:>0},"NO_CIRCUITS");
        var circuits=plan.Circuits.ToArray();
        var names=new Dictionary<string,(Service Service,string Terminal,string Distribution,string Pump,string? Storage)>(StringComparer.Ordinal);
        var owners=new HashSet<(int,string)>(new HourCircuitComparer());
        var pumps=new HashSet<(int,string)>(new HourCircuitComparer());
        var independentlyReceipted=plan.PhysicalPumpHours is not null;
        var pumpThermal=new Dictionary<(int Hour,string Pump),(double Fluid,double Zone)>();
        var pumpServices=new Dictionary<string,HashSet<Service>>(StringComparer.Ordinal);
        var pumpEvidence=new Dictionary<string,string>(StringComparer.Ordinal);
        var zone=new Dictionary<(int,string),double>();
        var rows=new double[12,3,8];
        var storageServiceMonth=new Dictionary<(string,int,Service),double>();
        foreach(var x in circuits)
        {
            if(x is null)throw new InvalidOperationException("EN15316-STAGE72-IDENTITY");
            Require(x.HourIndex>=0 && x.HourIndex<nh &&
                !string.IsNullOrWhiteSpace(x.CircuitId)&&!string.IsNullOrWhiteSpace(x.TerminalZoneId)&&
                !string.IsNullOrWhiteSpace(x.DistributionZoneId)&&
                !string.IsNullOrWhiteSpace(x.PumpId)&&
                !string.IsNullOrWhiteSpace(x.SourceEvidence)&&
                Enum.IsDefined(x.Service),"IDENTITY");
            Require(owners.Add((x.HourIndex,x.CircuitId)),"DUPLICATE_CIRCUIT_HOUR");
            var signature=(x.Service,x.TerminalZoneId,x.DistributionZoneId,x.PumpId,x.PhysicalStorageId);
            if(names.TryGetValue(x.CircuitId,out var saved))Require(saved==signature,"MUTABLE_TOPOLOGY");
            else names.Add(x.CircuitId,signature);
            var numbers=new[]{x.SourceThermalKwh,x.TerminalUsefulKwh,x.DistributionExchangeKwh,
                x.DistributionExchangeInZoneKwh,x.PumpElectricKwh,x.PumpHeatToFluidKwh,x.PumpHeatToZoneKwh};
            Require(numbers.All(y=>double.IsFinite(y)&&y>=0),"NONFINITE_OR_NEGATIVE");
            Require(x.DistributionExchangeInZoneKwh<=x.DistributionExchangeKwh+1e-9 &&
                (independentlyReceipted || x.PumpHeatToFluidKwh+x.PumpHeatToZoneKwh<=x.PumpElectricKwh+1e-9),
                "RECOVERY_OR_PUMP_PARTITION");
            if(independentlyReceipted)
            {
                // Circuit thermal partition is still audited by the first law.
                // Device electricity is a distinct receipt, never carried by two
                // circuits and never apportioned by service heat demand.
                Require(x.PumpElectricKwh==0,"PUMP_CIRCUIT_DOUBLE_POSTING");
                var key=(x.HourIndex,x.PumpId);
                var old=pumpThermal.GetValueOrDefault(key);
                pumpThermal[key]=(old.Fluid+x.PumpHeatToFluidKwh,old.Zone+x.PumpHeatToZoneKwh);
                if(!pumpServices.TryGetValue(x.PumpId,out var services))
                    pumpServices.Add(x.PumpId,services=new HashSet<Service>());
                services.Add(x.Service);
            }
            else
            {
                if(x.PumpElectricKwh>1e-10 || x.PumpHeatToFluidKwh>1e-10 || x.PumpHeatToZoneKwh>1e-10)
                    Require(pumps.Add((x.HourIndex,x.PumpId)),"DUPLICATE_PUMP_OWNER");
                else if(pumps.Contains((x.HourIndex,x.PumpId)))Require(false,"DUPLICATE_PUMP_OWNER");
                if(!pumpServices.TryGetValue(x.PumpId,out var services))
                    pumpServices.Add(x.PumpId,services=new HashSet<Service>());
                services.Add(x.Service);
            }
            if(x.Service==Service.Cooling)
            {
                Require(string.IsNullOrWhiteSpace(x.PhysicalStorageId),"COOLING_HOT_TANK");
                Require(Near(x.SourceThermalKwh,
                    x.TerminalUsefulKwh+x.DistributionExchangeKwh+x.PumpHeatToFluidKwh),
                    "COOLING_FIRST_LAW");
            }
            else Require(Near(x.SourceThermalKwh+x.PumpHeatToFluidKwh,
                x.TerminalUsefulKwh+x.DistributionExchangeKwh),"HEAT_FIRST_LAW");

            // Signed energy seen by each conditioned zone. A hot DHW draw is
            // NOT a zone heating emitter, even when its circulation pipe is indoors.
            if(x.Service==Service.Heating)AddZone(zone,(x.HourIndex,x.TerminalZoneId),x.TerminalUsefulKwh);
            if(x.Service==Service.Cooling)AddZone(zone,(x.HourIndex,x.TerminalZoneId),-x.TerminalUsefulKwh);
            var pipeSign=x.Service==Service.Cooling?-1.0:1.0;
            AddZone(zone,(x.HourIndex,x.DistributionZoneId),pipeSign*x.DistributionExchangeInZoneKwh+
                x.PumpHeatToZoneKwh);
            var month=new DateTime(plan.Year,1,1).AddHours(x.HourIndex).Month-1;
            var s=(int)x.Service;
            rows[month,s,0]+=x.SourceThermalKwh;
            rows[month,s,1]+=x.TerminalUsefulKwh;
            rows[month,s,2]+=x.DistributionExchangeKwh;
            rows[month,s,3]+=x.PumpElectricKwh;
            rows[month,s,4]+=x.PumpHeatToFluidKwh;
            rows[month,s,5]+= (x.Service==Service.Heating?x.TerminalUsefulKwh:
                x.Service==Service.Cooling?-x.TerminalUsefulKwh:0)+
                pipeSign*x.DistributionExchangeInZoneKwh+x.PumpHeatToZoneKwh;
            if(!string.IsNullOrWhiteSpace(x.PhysicalStorageId))
            {
                Require(storage is not null && storage.Values.Count(y=>y.PhysicalStorageId==x.PhysicalStorageId)==1,
                    "UNKNOWN_STORAGE_OWNER");
                var key=(x.PhysicalStorageId!,month,x.Service);
                storageServiceMonth[key]=storageServiceMonth.GetValueOrDefault(key)+x.SourceThermalKwh;
                rows[month,s,6]+=x.SourceThermalKwh;
            }
        }
        // Validate one electrical receipt per physical pump and hour in the
        // independent device mode; thermal branches may reference it repeatedly.
        var physicalMonths=new List<PhysicalPumpMonth>();
        if(independentlyReceipted)
        {
            foreach(var g in circuits.GroupBy(x=>(x.HourIndex,x.PumpId)))
                Require(!(g.Any(x=>x.Service==Service.Cooling) &&
                    g.Any(x=>x.Service!=Service.Cooling)),"PUMP_INCOMPATIBLE_HOT_COLD");
            var independent=plan.PhysicalPumpHours!;
            var observed=new Dictionary<(int Hour,string Pump),PhysicalPumpHour>();
            foreach(var p in independent)
            {
                if(p is null)throw new InvalidOperationException("EN15316-STAGE72-PUMP_RECEIPT_INVALID");
                Require(p.HourIndex>=0&&p.HourIndex<nh &&
                    !string.IsNullOrWhiteSpace(p.PumpId)&&
                    !string.IsNullOrWhiteSpace(p.PhysicalEvidence)&&
                    double.IsFinite(p.ElectricKwh)&&p.ElectricKwh>=0&&
                    double.IsFinite(p.HeatToFluidKwh)&&p.HeatToFluidKwh>=0&&
                    double.IsFinite(p.HeatToZoneKwh)&&p.HeatToZoneKwh>=0,
                    "PUMP_RECEIPT_INVALID");
                Require(observed.TryAdd((p.HourIndex,p.PumpId),p),"DUPLICATE_PHYSICAL_PUMP_HOUR");
                Require(pumpThermal.TryGetValue((p.HourIndex,p.PumpId),out var thermal),
                    "PUMP_RECEIPT_UNREFERENCED");
                Require(Near(thermal.Fluid,p.HeatToFluidKwh)&&
                    Near(thermal.Zone,p.HeatToZoneKwh)&&
                    p.HeatToFluidKwh+p.HeatToZoneKwh<=p.ElectricKwh+1e-9,
                    "PUMP_PHYSICAL_HEAT_CLOSURE");
                if(pumpEvidence.TryGetValue(p.PumpId,out var source))
                    Require(source==p.PhysicalEvidence,"PUMP_MUTABLE_EVIDENCE");
                else pumpEvidence.Add(p.PumpId,p.PhysicalEvidence);
            }
            Require(observed.Count==pumpThermal.Count,"PUMP_RECEIPT_MISSING");
            foreach(var (pumpId,services) in pumpServices)
            {
                Require(observed.Count(x=>x.Key.Pump==pumpId)==nh,"PUMP_INCOMPLETE_HOURLY_SERIES");
                var shared=services.Count>1;
                for(int m=0;m<12;m++)
                {
                    var hours=independent.Where(x=>x.PumpId==pumpId &&
                        new DateTime(plan.Year,1,1).AddHours(x.HourIndex).Month==m+1).ToArray();
                    var el=hours.Sum(x=>x.ElectricKwh);
                    physicalMonths.Add(new(m,pumpId,el,hours.Sum(x=>x.HeatToFluidKwh),
                        hours.Sum(x=>x.HeatToZoneKwh),shared,pumpEvidence[pumpId]));
                    // Service-exclusive devices retain the original reporting
                    // semantics. Shared devices stay in the physical pump ledger;
                    // allocating their electricity to heating/DHW by Q shares
                    // would fabricate a second national ownership rule.
                    if(!shared)rows[m,(int)services.Single(),3]+=el;
                }
            }
        }
        else
        {
            foreach(var g in circuits.GroupBy(x=>x.PumpId,StringComparer.Ordinal))
            {
                var shared=pumpServices[g.Key].Count>1;
                for(int m=0;m<12;m++)
                {
                    var a=g.Where(x=>new DateTime(plan.Year,1,1).AddHours(x.HourIndex).Month==m+1).ToArray();
                    physicalMonths.Add(new(m,g.Key,a.Sum(x=>x.PumpElectricKwh),
                        a.Sum(x=>x.PumpHeatToFluidKwh),a.Sum(x=>x.PumpHeatToZoneKwh),
                        shared,"LEGACY_CIRCUIT_LEVEL_UNVERIFIED"));
                }
            }
        }
        // Every physical circuit must have a complete, non-synthesized 8760/8784
        // hourly series. Do not mix a monthly H505x value into an EN hourly path.
        foreach(var name in names.Keys)
            Require(circuits.Count(x=>x.CircuitId==name)==nh,"INCOMPLETE_HOURLY_SERIES");
        if(storage is not null)
        {
            var tanks=storage.Values.ToArray();
            Require(tanks.Select(x=>x.PhysicalStorageId).Distinct(StringComparer.Ordinal).Count()==tanks.Length,
                "DUPLICATE_TANK");
            foreach(var tank in tanks)
            {
                tank.Validate();
                Require(tank.ClimateBasis==plan.Climate&&tank.Year==plan.Year,
                    "STORAGE_CLIMATE_CALENDAR");
                for(int m=0;m<12;m++)
                {
                    var expectedH=tank.Months[m].HeatingDeliveredKwh;
                    var expectedD=tank.Months[m].DhwDeliveredKwh;
                    Require(Near(storageServiceMonth.GetValueOrDefault((tank.PhysicalStorageId,m,Service.Heating)),expectedH) &&
                        Near(storageServiceMonth.GetValueOrDefault((tank.PhysicalStorageId,m,Service.Dhw)),expectedD),
                        "STORAGE_SERVICE_PORT_REPLAY");
                }
            }
        }
        var verified=false;
        if(plan.IndependentIsoZoneHours is { } actual)
        {
            var expectedCount=zone.Count;
            var distinct=new HashSet<(int,string)>(new HourCircuitComparer());
            foreach(var z in actual)
            {
                if(z is null)throw new InvalidOperationException("EN15316-STAGE72-ISO_RECEIPT_IDENTITY");
                Require(z.HourIndex>=0&&z.HourIndex<nh &&
                    !string.IsNullOrWhiteSpace(z.ZoneId)&&!string.IsNullOrWhiteSpace(z.Evidence)&&
                    double.IsFinite(z.SignedSystemHeatKwh)&&distinct.Add((z.HourIndex,z.ZoneId)),
                    "ISO_RECEIPT_IDENTITY");
                Require(zone.TryGetValue((z.HourIndex,z.ZoneId),out var q)&&Near(q,z.SignedSystemHeatKwh),
                    "ISO_CROSS_ZONE_REPLAY");
            }
            Require(distinct.Count==expectedCount,"ISO_ZONE_MISSING");
            verified=true;
        }
        var months=new List<Month>(36);
        for(int m=0;m<12;m++)for(int s=0;s<3;s++)
            months.Add(new(m,(Service)s,rows[m,s,0],rows[m,s,1],rows[m,s,2],
                rows[m,s,3],rows[m,s,4],rows[m,s,5],rows[m,s,6]));
        var annualZone=zone.GroupBy(x=>x.Key.Item2,StringComparer.Ordinal)
            .ToDictionary(x=>x.Key,x=>x.Sum(y=>y.Value),StringComparer.Ordinal);
        var blockers=new List<string>{"NATIONAL_H5056_H5058_H5050_SOURCE_REPLAY_REQUIRED",
            "SHARED_PLANT_SERVICE_FINAL_ENERGY_ALLOCATION_UNPROVEN"};
        if(!verified)blockers.Add("ISO_52016_INDEPENDENT_ZONE_RECEIPTS_MISSING");
        if(!independentlyReceipted)
            blockers.Add("CANONICAL_PHYSICAL_PUMP_HOURLY_RECEIPTS_MISSING");
        return new(plan.Year,plan.Climate,plan.FrozenTopologyEvidence,months.AsReadOnly(),
            annualZone,verified,false,blockers.AsReadOnly())
        {
            PhysicalPumpMonths=physicalMonths.OrderBy(x=>x.PumpId,StringComparer.Ordinal)
                .ThenBy(x=>x.MonthIndex).ToArray(),
            IndependentlyReceiptedPhysicalPumps=independentlyReceipted
        };
    }
    private static void AddZone(Dictionary<(int,string),double> zone,(int,string) key,double value)
    {zone[key]=zone.GetValueOrDefault(key)+value;}
    private sealed class HourCircuitComparer : IEqualityComparer<(int,string)>
    {
        public bool Equals((int,string) x,(int,string) y)=>x.Item1==y.Item1&&
            StringComparer.Ordinal.Equals(x.Item2,y.Item2);
        public int GetHashCode((int,string) v)=>HashCode.Combine(v.Item1,StringComparer.Ordinal.GetHashCode(v.Item2));
    }

}
