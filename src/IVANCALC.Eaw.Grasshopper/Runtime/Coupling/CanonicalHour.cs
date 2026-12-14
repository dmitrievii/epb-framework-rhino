using System.Collections.ObjectModel;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using Store=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageResearchHour;
using B3=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StorageCoupler;
using Inputs=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Research transaction over one hour. Trial returns successor state and signed
/// heat receipts; caller commits only after coupled-zone convergence. No global state.</summary>
public static class CanonicalHour
{
    public enum Execution { Sequential, SimultaneousFourPort }
    // Null zone explicitly means external/unrecovered ambient. Caller supplies thermal zone registry.
    public sealed record Ambient(string StorageId,string? ZoneId,double? ExternalCelsius,string Evidence);
    public sealed record Control(string StorageId,double ChargeOutletCelsius,double? RequestedChargeKw=null,int Priority=0,
        double? MaxPrimaryKgPerHour=null,IReadOnlyList<B3.BranchLimit>? Branches=null,Store.FlowSchedule? SequentialFlow=null);
    public sealed record Substep(double Hours,double OutdoorCelsius,IReadOnlyList<Inputs.TerminalBoundary> Terminals,
        IReadOnlyList<Inputs.CircuitBoundary> Circuits,IReadOnlyList<Control> Controls,IReadOnlyDictionary<string,double> ZoneCelsius,
        IReadOnlyList<Ambient> AmbientBoundaries,Execution Mode,IReadOnlyList<H5.DhwDraw>? Dhw=null) { public IReadOnlyList<CircuitDemand> Coils {get;init;}=[]; public IReadOnlySet<string>? EnabledCoilCircuitIds {get;init;} }
    public sealed class State
    {
        public string Fingerprint {get;}
        public long NextHour {get;}
        public IReadOnlyDictionary<string,Store.State> Tanks {get;}
        [System.Text.Json.Serialization.JsonConstructor]
        internal State(string fingerprint,long nextHour,IReadOnlyDictionary<string,Store.State> tanks)
        {Fingerprint=fingerprint;NextHour=nextHour;Tanks=Freeze(tanks);}
    }
    public sealed record HeatReceipt(string StorageId,string? ZoneId,double AmbientCelsius,double HeatToAmbientKwh);
    public sealed record StepReceipt(double Hours,H5.Hour? Sequential,B3.StepResult? Simultaneous,IReadOnlyList<HeatReceipt> Ambient) { public IReadOnlyList<PhysicalDistributionRuntime.Receipt> Distribution {get;init;}=[]; public IReadOnlyList<CircuitDemand> Coils {get;init;}=[]; }
    public sealed record Trial(State Previous,State Next,IReadOnlyList<StepReceipt> Steps,IReadOnlyDictionary<string,double> ZoneHeatKwh,double ExternalHeatKwh);
    private static IReadOnlyDictionary<string,T> Freeze<T>(IEnumerable<KeyValuePair<string,T>> values)=>new ReadOnlyDictionary<string,T>(values.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal));
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H5C: "+message);}
    private static PhysicalStoragePlant Registry(EquipmentAdmission.Snapshot snapshot)
    {
        Require(snapshot.CanonicalDraft?.Model is not null&&snapshot.Issues.Length==0&&snapshot.CanonicalDraft.Issues.Length==0,"Unresolved canonical snapshot");
        var p=snapshot.Storage??new PhysicalStoragePlant([],"No physical storage authored");if(snapshot.Storage is not null)StorageValidator.Validate(p);return p;
    }
    public static State Initialize(EquipmentAdmission.Snapshot snapshot,long firstHour=0)
    {
        Require(firstHour>=0,"Invalid initial hour");var p=Registry(snapshot);
        return new(snapshot.Fingerprint,firstHour,p.Units.ToDictionary(u=>u.Id,u=>new Store.State(u.InitialCelsius),StringComparer.Ordinal));
    }
    public static Trial Evaluate(IVANCALC.Eaw.Grasshopper.Goo.EawZoneAssignmentPlan plan,State previous,long hour,IReadOnlyList<Substep> schedule)
        =>Evaluate(plan.EquipmentAdmissionSnapshot??throw new InvalidOperationException("R7H5C: missing Zone Manager admission"),previous,hour,schedule);
    public static Trial Evaluate(EquipmentAdmission.Snapshot snapshot,State previous,long hour,IReadOnlyList<Substep> schedule)
    {
        var p=Registry(snapshot);Require(previous.Fingerprint==snapshot.Fingerprint&&previous.NextHour==hour&&hour<long.MaxValue,"Stale or mismatched canonical state/hour");
        Require(schedule.Count>0&&schedule.All(s=>double.IsFinite(s.Hours)&&s.Hours>0&&s.Hours<=1)&&Math.Abs(schedule.Sum(s=>s.Hours)-1)<=1e-10,"Schedule must cover exactly one hour");
        Require(previous.Tanks.Count==p.Units.Count&&p.Units.All(u=>previous.Tanks.ContainsKey(u.Id)),"Missing physical tank state");
        var state=previous.Tanks;var receipts=new List<StepReceipt>();var zoneHeat=new Dictionary<string,double>(StringComparer.Ordinal);double external=0;
        foreach(var step in schedule)
        {
            Require(Enum.IsDefined(step.Mode)&&double.IsFinite(step.OutdoorCelsius)&&step.ZoneCelsius.All(z=>!string.IsNullOrWhiteSpace(z.Key)&&double.IsFinite(z.Value)),"Invalid thermal boundary");
            Require(step.Controls.Count==p.Units.Count&&step.Controls.Select(c=>c.StorageId).Distinct(StringComparer.Ordinal).Count()==p.Units.Count&&step.AmbientBoundaries.Count==p.Units.Count&&step.AmbientBoundaries.Select(a=>a.StorageId).Distinct(StringComparer.Ordinal).Count()==p.Units.Count,"One control and ambient destination per tank required");
            var units=new List<PhysicalStorageUnit>();var seq=new List<H5.Boundary>();var sim=new List<B3.Boundary>();
            foreach(var u in p.Units)
            {
                var a=step.AmbientBoundaries.SingleOrDefault(a=>a.StorageId==u.Id)??throw new InvalidOperationException("R7H5C: missing ambient destination "+u.Id);
                var c=step.Controls.SingleOrDefault(c=>c.StorageId==u.Id)??throw new InvalidOperationException("R7H5C: missing control "+u.Id);
                Require(!string.IsNullOrWhiteSpace(a.Evidence),"Ambient mapping evidence required");
                double ambient;
                if(a.ZoneId is { } z){Require(a.ExternalCelsius is null&&step.ZoneCelsius.ContainsKey(z),"Unknown or ambiguous storage zone: "+z);ambient=step.ZoneCelsius[z];}
                else{Require(a.ExternalCelsius.HasValue&&double.IsFinite(a.ExternalCelsius.Value),"Explicit external temperature required");ambient=a.ExternalCelsius!.Value;}
                units.Add(u with {AmbientCelsius=ambient});
                Require(double.IsFinite(c.ChargeOutletCelsius)&&(c.RequestedChargeKw is null||double.IsFinite(c.RequestedChargeKw.Value)&&c.RequestedChargeKw.Value>=0),"Invalid charging control");
                Require(u.ChargeControl!=StorageChargeControl.ExternalRequest||c.RequestedChargeKw.HasValue,"External charge request must be explicit");
                double requested=Math.Min(u.MaxChargeKw,c.RequestedChargeKw??u.MaxChargeKw);
                if(step.Mode==Execution.SimultaneousFourPort)
                {Require(c.SequentialFlow is null&&c.MaxPrimaryKgPerHour.HasValue&&c.Branches is not null,"Explicit simultaneous hydraulic boundary required");sim.Add(new(u.Id,c.ChargeOutletCelsius,requested,c.MaxPrimaryKgPerHour!.Value,c.Branches!,c.Priority));}
                else {Require(c.MaxPrimaryKgPerHour is null&&c.Branches is null,"Ambiguous sequential hydraulic boundary");seq.Add(new(u.Id,c.ChargeOutletCelsius,requested*step.Hours,c.Priority){HydraulicSchedule=c.SequentialFlow});}
            }
            // Runtime ambient only: retain authored topology, connections and canonical identity.
            var runtime=snapshot with {Storage=p with {Units=units.AsReadOnly()}};
            Require(step.Coils.All(c=>c.Service is GeneratorService.Heating or GeneratorService.Cooling)&&step.Coils.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()==step.Coils.Count&&p.Units.All(u=>!step.Coils.Any(c=>c.Id==u.Id||u.DischargeCircuitIds.Contains(c.Id,StringComparer.Ordinal))),"Invalid or storage-fed coil identity");
            var thermal=Inputs.Materialize(snapshot,step.Hours,step.OutdoorCelsius,step.Terminals,step.Circuits.Select(c=>c.Distribution is null?c:c with {Distribution=PhysicalDistributionRuntime.Resolve(c.Distribution,step.ZoneCelsius)}).ToArray(),step.Coils.Select(c=>c.Id).ToHashSet(StringComparer.Ordinal));
            H5.Hour? sh=null;B3.StepResult? bh=null;var heat=new List<HeatReceipt>();
            if(p.Units.Count==0)
            {
                Require(step.Mode==Execution.Sequential&&(step.Dhw is null||step.Dhw.Count==0),"Direct-only execution requires sequential mode and no DHW storage draw");
                var j=JointCoupler.Step(runtime,step.Hours,step.OutdoorCelsius,thermal.Heating,thermal.Cooling,coils:step.Coils);
                sh=new(j.Generation,j.HeatingCircuits,j.CoolingCircuits,j.CoolingControls,new ReadOnlyDictionary<string,Store.Result>(new Dictionary<string,Store.Result>()));
            }
            else if(step.Mode==Execution.SimultaneousFourPort)
            {Require(step.Dhw is null||step.Dhw.Count==0,"Simultaneous DHW not qualified");bh=B3.Step(runtime,state,new(step.Hours,step.OutdoorCelsius,thermal.Heating,thermal.Cooling,sim){Coils=step.Coils});state=Freeze(bh.Storage.Select(x=>new KeyValuePair<string,Store.State>(x.Key,x.Value.End)));}
            else {sh=H5.Step(runtime,step.Hours,step.OutdoorCelsius,thermal.Heating,thermal.Cooling,state,seq,step.Dhw,step.Coils);state=Freeze(sh.Storage.Select(x=>new KeyValuePair<string,Store.State>(x.Key,x.Value.End)));}
            foreach(var u in units)
            {
                var a=step.AmbientBoundaries.Single(a=>a.StorageId==u.Id);
                double q=-(bh is not null?bh.Storage[u.Id].AmbientGainKwh:sh!.Storage[u.Id].AmbientGainKwh);
                Require(double.IsFinite(q),"Nonfinite ambient receipt");heat.Add(new(u.Id,a.ZoneId,u.AmbientCelsius,q));
                if(a.ZoneId is { } z)zoneHeat[z]=zoneHeat.GetValueOrDefault(z)+q;else external+=q;
            }
            var distribution=(sh is not null?sh.HeatingCircuits.Concat(sh.CoolingCircuits):bh!.Heating.Concat(bh.Cooling)).Select(c=>c.Distribution).OfType<PhysicalDistributionRuntime.Receipt>().ToArray();
            foreach(var r in distribution)foreach(var a in r.AmbientHeat){if(a.ZoneId is { } z)zoneHeat[z]=zoneHeat.GetValueOrDefault(z)+a.SignedKwh;else external+=a.SignedKwh;}
            receipts.Add(new(step.Hours,sh,bh,heat.AsReadOnly()){Distribution=distribution,Coils=step.Coils});
        }
        return new(previous,new State(snapshot.Fingerprint,hour+1,state),receipts.AsReadOnly(),Freeze(zoneHeat),external);
    }
}
