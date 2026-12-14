using IVANCALC.Epb.Core;
using System.Collections.ObjectModel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Iso52016;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Opt-in multizone research route; one ISO matrix and one canonical plant.
/// All state is run-local, and no successor or receipt escapes a failed run.</summary>
public static class CoupledHourlySolver
{
    public sealed record CoilControl(string AhuId,string CircuitId,IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.GeneratorService Service,double TargetSupplyCelsius,double OutletCelsius,double MaximumKw,int Priority=0,double MinimumApproachK=1) { public VentilationWaterSide.Parameters? WaterSide {get;init;} public MoistAirRuntime.WetParameters? Wet {get;init;} public bool Reheat {get;init;} }
    public sealed record Result(Iso52016UnifiedMultizoneMatrix.Result Thermal,H5.State FinalState,IReadOnlyList<H5.Trial> Hours)
    { public IReadOnlyList<CoupledEnvelopeEvaluation.Receipt> Envelope {get;init;}=[]; public IReadOnlyList<BuildingLightingRuntime.Receipt> Lighting {get;init;}=[]; public IReadOnlyList<HourlyComfortEvaluation.Receipt> Comfort {get;init;}=[]; public IReadOnlyList<EnergyLedger.Hour> Ledger {get;init;}=[]; public IReadOnlyList<En16798Part51ClosedLoop.HourReceipt> Ventilation {get;init;}=[]; public IReadOnlyList<VentilationWaterSide.Receipt> CoilWaterSide {get;init;}=[]; }
    public static Result Calculate(EquipmentAdmission.Snapshot snapshot,H5.State previous,
        IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> walls,
        IReadOnlyList<IReadOnlyList<H5.Substep>> schedules,
        IReadOnlyDictionary<string,double> terminalWeights,IReadOnlyDictionary<string,double> storageConvectiveFractions,
        Iso52016CoupledHourSettings? settings=null,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.AirExchange>? airflow=null,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership>? faceOwnership=null,
        Func<VentilationHourlyCouplingAdapter>? ventilationFactory=null,IReadOnlyList<CoilControl>? coils=null,IReadOnlyList<MoistAirRuntime.SteamControl>? steam=null,HourlyComfortEvaluation.Configuration? comfort=null,BuildingLightingRuntime.Configuration? lighting=null,CoupledEnvelopeEvaluation.Configuration? envelope=null,CancellationToken cancellationToken=default)
        =>CalculateCore(snapshot,previous,zones,walls,schedules,terminalWeights,storageConvectiveFractions,settings,airflow,faceOwnership,ventilationFactory,coils,steam,comfort,lighting,envelope,cancellationToken,null);
    public static Result CalculateDiskBacked(AcceptedEvidenceArchive archive,EquipmentAdmission.Snapshot snapshot,H5.State previous,
        IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> walls,
        IReadOnlyList<IReadOnlyList<H5.Substep>> schedules,
        IReadOnlyDictionary<string,double> terminalWeights,IReadOnlyDictionary<string,double> storageConvectiveFractions,
        Iso52016CoupledHourSettings? settings=null,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.AirExchange>? airflow=null,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership>? faceOwnership=null,
        Func<VentilationHourlyCouplingAdapter>? ventilationFactory=null,IReadOnlyList<CoilControl>? coils=null,IReadOnlyList<MoistAirRuntime.SteamControl>? steam=null,HourlyComfortEvaluation.Configuration? comfort=null,BuildingLightingRuntime.Configuration? lighting=null,CoupledEnvelopeEvaluation.Configuration? envelope=null,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(archive);archive.Begin();
        try{var result=CalculateCore(snapshot,previous,zones,walls,schedules,terminalWeights,storageConvectiveFractions,settings,airflow,faceOwnership,ventilationFactory,coils,steam,comfort,lighting,envelope,cancellationToken,archive);archive.Seal();return result;}
        catch{archive.Dispose();throw;}
    }
    private static Result CalculateCore(EquipmentAdmission.Snapshot snapshot,H5.State previous,
        IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> walls,
        IReadOnlyList<IReadOnlyList<H5.Substep>> schedules,
        IReadOnlyDictionary<string,double> terminalWeights,IReadOnlyDictionary<string,double> storageConvectiveFractions,
        Iso52016CoupledHourSettings? settings=null,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.AirExchange>? airflow=null,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership>? faceOwnership=null,
        Func<VentilationHourlyCouplingAdapter>? ventilationFactory=null,IReadOnlyList<CoilControl>? coils=null,IReadOnlyList<MoistAirRuntime.SteamControl>? steam=null,HourlyComfortEvaluation.Configuration? comfort=null,BuildingLightingRuntime.Configuration? lighting=null,CoupledEnvelopeEvaluation.Configuration? envelope=null,CancellationToken cancellationToken=default,AcceptedEvidenceArchive? archive=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("coupled_setup_and_final_reconciliation");
        ValidateConfiguration(snapshot,previous,zones,schedules,airflow,ventilationFactory,coils,steam);
        var ventilation=ventilationFactory is null?null:new CoupledVentilationState(ventilationFactory(),zones,coils,steam,archive);
        // Only the internal adapter and its storage-ambient copies can see the prepared contract.
        var privateSnapshot=Physical.PreparedPlant.Bind(snapshot);
        var adapter=new Adapter(privateSnapshot,previous,zones,schedules,terminalWeights,storageConvectiveFractions,settings??new(),ventilation,archive);
        var comfortRun=comfort is null?null:new HourlyComfortEvaluation.Run(comfort,zones,ventilation,archive);
        var envelopeRun=envelope is null?null:new CoupledEnvelopeEvaluation.Run(envelope,zones,lighting,archive);
        var light=lighting is null||envelopeRun is not null?null:BuildingLightingRuntime.Prepare(lighting,zones);
        Iso52016UnifiedMultizoneMatrix.Result thermal;
        using(CoupledHourlyPerformance.Measure("thermal_matrix_and_iterations"))thermal=archive is null?Iso52016UnifiedMultizoneMatrix.CalculateAdaptive(zones,walls,airflow,physicalHourlySource:ventilation,faceOwnership:faceOwnership,plantFeedback:adapter,operativeControl:comfortRun,lighting:light?.Gains,envelope:envelopeRun,cancellationToken:cancellationToken,phaseScope:CoupledHourlyPerformance.Measure):Iso52016UnifiedMultizoneMatrix.CalculateAdaptiveWithEvidence(archive,zones,walls,airflow,physicalHourlySource:ventilation,faceOwnership:faceOwnership,plantFeedback:adapter,operativeControl:comfortRun,lighting:light?.Gains,envelope:envelopeRun,cancellationToken:cancellationToken,phaseScope:CoupledHourlyPerformance.Measure);
        Require(thermal.Hours.Count==adapter.Ledger.Count,"Accepted matrix/ledger hour mismatch");
        for(int i=0;i<thermal.Hours.Count;i++)
        {
            var h=thermal.Hours[i];var l=adapter.Ledger[i];
            foreach(var z in h.DeliveredHvacWatts.Keys)
            {
                Require(Math.Abs(h.DeliveredHvacWatts[z]/1000-l.ZoneTerminalKwh.GetValueOrDefault(z))<=1e-8,"Matrix/ledger terminal mismatch");
                Require(Math.Abs((h.PhysicalPlantGainWatts![z])/1000-l.ZoneAmbientKwh.GetValueOrDefault(z))<=1e-8,"Matrix/ledger ambient mismatch");
            }
        }
        if(ventilation is not null)
        {
            Require(ventilation.Accepted.Count==adapter.Ledger.Count,"Ventilation/plant hour mismatch");
            for(int i=0;i<adapter.Ledger.Count;i++)adapter.Ledger[i]=adapter.Compact(EnergyLedger.WithVentilation(adapter.Ledger[i],ventilation.Accepted[i],ventilation.CoilOwners,ventilation.SteamOwners));
            var physical=(coils??[]).Where(c=>c.WaterSide is not null).Select(c=>c.CircuitId).ToHashSet(StringComparer.Ordinal);
            // Accepted water rows are appended at each committed hour. Reconcile in
            // chronological order, with a bounded index for the current hour only.
            var rows=new Dictionary<(int Substep,string From),double>();int waterIndex=0;
            foreach(var h in adapter.Ledger)
            {
                rows.Clear();
                foreach(var p in h.Postings)if(p.Type==EnergyLedger.Kind.CoilAirTransfer&&physical.Contains(p.From.Substring("coil/".Length)))
                    Require(rows.TryAdd((p.Substep,p.From),p.SignedKwh),"Duplicate water-side ledger posting");
                while(waterIndex<ventilation.AcceptedWater.Count&&ventilation.AcceptedWater[waterIndex].Hour==h.HourIndex)
                {
                    var r=ventilation.AcceptedWater[waterIndex++];
                    Require(rows.Remove((r.Substep,"coil/"+r.CircuitId),out var q)&&Math.Abs(q-r.SignedKwh)<=1e-9,"Water-side/ledger receipt mismatch");
                }
                Require(rows.Count==0,"Water-side/ledger receipt coverage");
            }
            Require(waterIndex==ventilation.AcceptedWater.Count,"Water-side/ledger receipt coverage");
        }
        for(int i=0;i<adapter.Ledger.Count;i++)
        {
            var row=adapter.Ledger[i];var final=row with {Initialization=i<zones[0].InitializationHours};
            if(envelopeRun is not null)final=final with {EnvelopeFingerprint=envelopeRun.Fingerprint};
            if(envelopeRun?.LightingFingerprint is { } lf)final=EnergyLedger.WithLighting(final,lf,envelopeRun.AcceptedLighting[i],thermal.Hours[i].PhysicalLightingGains!);
            if(light is not null)final=EnergyLedger.WithLighting(final,light.Fingerprint,light.Hours[i],thermal.Hours[i].PhysicalLightingGains??throw new InvalidOperationException("D2B-HOLD: missing matrix lighting receipt"));
            if(envelopeRun?.LightingFingerprint is not null||light is not null)final=adapter.Compact(final);
            if(final!=row)adapter.Ledger[i]=final;
        }
        IReadOnlyList<BuildingLightingRuntime.Receipt> lightingReceipts=[];
        if(envelopeRun is not null||light is not null)
        {
            var source=envelopeRun is not null?envelopeRun.AcceptedLighting.SelectMany(x=>x):light!.Hours.SelectMany(x=>x);
            if(archive is null)lightingReceipts=Array.AsReadOnly(source.ToArray());
            else{var buffer=new AcceptedReceiptBuffer<BuildingLightingRuntime.Receipt>(archive);buffer.AddRange(source);lightingReceipts=buffer.AsReadOnly();}
        }
        return new(thermal,adapter.State,adapter.Accepted.AsReadOnly()){Envelope=envelopeRun is null?[]:envelopeRun.Accepted.AsReadOnly(),Lighting=lightingReceipts,Comfort=comfortRun is null?[]:comfortRun.Accepted.AsReadOnly(),Ledger=adapter.Ledger.AsReadOnly(),Ventilation=ventilation is null?[]:ventilation.Accepted,CoilWaterSide=ventilation is null?[]:ventilation.AcceptedWater.AsReadOnly()};
    }
    // Shared static admission for preflight and execution. No controller or hour is advanced.
    internal static void ValidateConfiguration(EquipmentAdmission.Snapshot snapshot,H5.State previous,
        IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<IReadOnlyList<H5.Substep>> schedules,
        IReadOnlyList<Iso52016UnifiedMultizoneMatrix.AirExchange>? airflow,
        Func<VentilationHourlyCouplingAdapter>? ventilationFactory,IReadOnlyList<CoilControl>? coils,IReadOnlyList<MoistAirRuntime.SteamControl>? steam)
    {
        Require(zones.Count>0&&schedules.Count==zones[0].Boundary.Count&&previous.NextHour==0,"Explicit complete calendar from hour zero required");
        foreach(var zone in zones)
        {
            Require(zone.Boundary.Count==schedules.Count,"Mismatched thermal calendar");
            Require(!(zone.Boundary.AdditionalSystemConvectiveHeatWatts?.Any(x=>x!=0)??false)&&!(zone.Boundary.AdditionalSystemRadiantHeatWatts?.Any(x=>x!=0)??false),"Preposted system heat has ambiguous ownership");
            for(var h=0;h<schedules.Count;h++)Require(schedules[h].All(step=>Math.Abs(step.OutdoorCelsius-zone.Boundary.OutdoorAirTemperatureCelsius[h])<1e-9),"Plant and thermal weather boundaries must match");
        }
        // A physical branch cannot silently gain, lose or change equipment during the run.
        string[] DistributionIdentity(H5.Substep s)=>s.Circuits.Where(c=>c.Distribution is not null).OrderBy(c=>c.CircuitId,StringComparer.Ordinal).SelectMany(c=>new[]{c.CircuitId,c.Distribution!.Supply.Id,c.Distribution.Return.Id,c.Distribution.Circulator.Id}).ToArray();
        var first=schedules.SelectMany(s=>s).FirstOrDefault();
        Require(first is not null&&schedules.SelectMany(s=>s).All(s=>DistributionIdentity(s).SequenceEqual(DistributionIdentity(first),StringComparer.Ordinal)),"Distribution physical identity must be stable across the calendar");
        Require(ventilationFactory is null||airflow is null||airflow.Count==0,"Separate interzone airflow owner is not admitted with Stage J2");
        Require(coils is null||coils.Count==0||ventilationFactory is not null,"Coils require a native AHU owner");
        if(coils is {Count:>0})
        {
            Require(schedules.SelectMany(s=>s).All(s=>s.EnabledCoilCircuitIds is null||s.EnabledCoilCircuitIds.All(id=>coils.Any(c=>c.CircuitId==id))),"Unknown coil schedule identity");
            Require(((snapshot.Storage?.Units.Count??0)==0&&schedules.All(s=>s.Count==1))||coils.All(c=>c.WaterSide is not null),"Storage/subhour coil coupling requires explicit physical water side");
            foreach(var coil in coils)
            {
                var d=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.CircuitDemand(coil.CircuitId,coil.Service,0,coil.OutletCelsius);
                Require(snapshot.Plants.SelectMany(p=>p.Plant.Generators).Any(g=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.BuildingDispatcher.Connected(g,d)),"D1B coil requires an enabled connected generator");
                Require(snapshot.AuthoredGraph?.Circuits.Any(c=>c.Id==coil.CircuitId&&c.Service==coil.Service.ToString()&&Math.Abs(c.Supply-coil.OutletCelsius)<1e-9)==true,"D1B coil water outlet must match authored design supply");
            }
        }
        if(coils is not null)foreach(var reheat in coils.Where(c=>c.Reheat))
        {
            var wet=coils.Single(c=>c.AhuId==reheat.AhuId&&c.Wet is not null);
            Require(schedules.All(s=>s.Count==1&&(s[0].EnabledCoilCircuitIds is null||(s[0].EnabledCoilCircuitIds!.Contains(reheat.CircuitId)&&s[0].EnabledCoilCircuitIds!.Contains(wet.CircuitId)))),"Reheat requires enabled full-hour wet and reheat circuits");
            var g=snapshot.Plants.SelectMany(p=>p.Plant.Generators).ToArray();
            var h=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.CircuitDemand(reheat.CircuitId,reheat.Service,0,reheat.OutletCelsius);
            var c=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.CircuitDemand(wet.CircuitId,wet.Service,0,wet.OutletCelsius);
            Require(!g.Any(x=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.BuildingDispatcher.Connected(x,h)&&IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical.BuildingDispatcher.Connected(x,c)),"Simultaneous wet cooling and reheat require independent generators");
        }
        Require(schedules.SelectMany(x=>x).All(s=>s.Coils.Count==0),"Caller may not prepost coil requests");
        Require(steam is null||steam.Count==0||ventilationFactory is not null,"Steam requires native AHU owner");
        Require(!(coils??[]).Any(c=>c.Wet is not null)||schedules.All(s=>s.Count==1),"D1C wet coil currently requires one full-hour substep");
    }
    private static void Require(bool valid,string message){if(!valid)throw new InvalidOperationException("R7H6A-HOLD: "+message);}
    private sealed class Adapter : IIso52016PhysicalPlantFeedback
    {
        private readonly EquipmentAdmission.Snapshot snapshot;
        private readonly IReadOnlyList<IReadOnlyList<H5.Substep>> schedules;
        private readonly MultiEmitterAuthoring.Instance[] instances;
        private readonly Dictionary<string,MultiEmitterAuthoring.Instance> instancesById;
        private readonly Dictionary<string,double> weights,fractions;
        private readonly string[] ids;
        public H5.State State {get;private set;}
        public AcceptedReceiptBuffer<H5.Trial> Accepted {get;}
        public AcceptedReceiptBuffer<EnergyLedger.Hour> Ledger {get;}
        public Iso52016CoupledHourSettings Settings {get;}
        private readonly CoupledVentilationState? ventilation;
        // Pool only accepted ledger endpoint identities, never physical quantities or trial data.
        private readonly Dictionary<string,string> postingIds=new(StringComparer.Ordinal);
        public EnergyLedger.Hour Compact(EnergyLedger.Hour accepted)
        {
            string CanonicalId(string id){if(postingIds.TryGetValue(id,out var existing))return existing;postingIds.Add(id,id);return id;}
            var postings=new EnergyLedger.Posting[accepted.Postings.Count];
            for(int j=0;j<postings.Length;j++)
            {
                var p=accepted.Postings[j];var from=CanonicalId(p.From);var to=CanonicalId(p.To);
                postings[j]=ReferenceEquals(p.From,from)&&ReferenceEquals(p.To,to)?p:p with {From=from,To=to};
            }
            return accepted with {Postings=Array.AsReadOnly(postings)};
        }
        private H5.Trial? candidate;
        private Iso52016PlantTrial? receipt;
        public Adapter(EquipmentAdmission.Snapshot s,H5.State previous,IReadOnlyList<Iso52016HourlySolverInput> zones,
            IReadOnlyList<IReadOnlyList<H5.Substep>> schedule,IReadOnlyDictionary<string,double> w,IReadOnlyDictionary<string,double> f,Iso52016CoupledHourSettings settings,CoupledVentilationState? ventilation,AcceptedEvidenceArchive? archive=null)
        {
            Accepted=new(archive);Ledger=new(archive,0,new EnergyLedger.ReceiptCodec());
            this.ventilation=ventilation;
            snapshot=s;State=previous;schedules=schedule;Settings=settings;ids=zones.Select(z=>z.Zone.ZoneId).ToArray();
            instances=s.AuthoredProjection?.Instances??throw new InvalidOperationException("R7H6A-HOLD: missing terminal projection");
            instancesById=instances.ToDictionary(i=>i.Id,StringComparer.Ordinal);
            weights=new(w,StringComparer.Ordinal);fractions=new(f,StringComparer.Ordinal);
            Require(instances.All(i=>ids.Contains(i.ZoneId)&&i.Definition.Service is "Heating" or "Cooling")&&weights.Count==instances.Length&&instances.All(i=>weights.TryGetValue(i.Id,out var weight)&&double.IsFinite(weight)&&weight>0),"Invalid terminal allocation");
            foreach(var group in instances.GroupBy(i=>(i.ZoneId,i.Definition.Service)))
            {
                Require(Math.Abs(group.Sum(i=>weights[i.Id])-1)<1e-10,"Terminal allocation weights must sum to one per zone/service");
                var zone=zones.Single(z=>z.Zone.ZoneId==group.Key.ZoneId).Zone;
                var fraction=group.Key.Service=="Heating"?zone.HeatingEmissionConvectiveFraction:zone.CoolingEmissionConvectiveFraction;
                Require(group.All(i=>i.Definition.ConvectiveFraction.HasValue&&Math.Abs(i.Definition.ConvectiveFraction.Value-fraction)<1e-10),"Terminal and matrix emission fractions must match");
            }
            var tanks=s.Storage?.Units??[];
            Require(fractions.Count==tanks.Count&&tanks.All(t=>fractions.TryGetValue(t.Id,out var x)&&double.IsFinite(x)&&x>=0&&x<=1),"Explicit storage convective fractions required");
        }
        private MultiEmitterAuthoring.Instance Instance(string id)=>instancesById.TryGetValue(id,out var i)?i:throw new InvalidOperationException("R7H6A-HOLD: unknown terminal "+id);
        private static IReadOnlyDictionary<string,double> Freeze(Dictionary<string,double> x)=>new ReadOnlyDictionary<string,double>(x);
        public Iso52016PlantTrial Evaluate(int hour,IReadOnlyDictionary<string,double> requested,IReadOnlyDictionary<string,double> air,IReadOnlyDictionary<string,double> radiant)
        {
            using var phase=CoupledHourlyPerformance.Measure("plant_trial_materialization_and_feedback");
            Require(hour==State.NextHour,"Wrong trial hour");
            var steps=schedules[hour].Select(step=>step with {Coils=ventilation?.Requests(step.EnabledCoilCircuitIds)??[],ZoneCelsius=air,Terminals=step.Terminals.Select(t=>{
                var i=Instance(t.InstanceId);var demand=requested[i.ZoneId];
                var dp=ventilation is not null&&i.Definition.Service=="Cooling"?ventilation.DewPoint(i.ZoneId):t.DewPointCelsius;
                var disabled=ventilation is not null&&i.Definition.Service=="Cooling"&&dp>air[i.ZoneId];
                return t with {RoomCelsius=air[i.ZoneId],DewPointCelsius=dp,AvailableOnHours=disabled?0:t.AvailableOnHours,DemandKwh=Math.Max(0,i.Definition.Service=="Heating"?demand:-demand)*weights[i.Id]*step.Hours/1000};
            }).ToArray()}).ToArray();
            H5.Trial trial;using(CoupledHourlyPerformance.Measure("plant_dispatch_storage_distribution"))trial=H5.Evaluate(snapshot,State,hour,steps);
            var delivered=ids.ToDictionary(id=>id,id=>0d,StringComparer.Ordinal);var conv=new Dictionary<string,double>(delivered);var rad=new Dictionary<string,double>(delivered);
            foreach(var step in trial.Steps)
            {
                void Collect(IReadOnlyList<HeatingCoupler.CircuitHour> circuits,double sign)
                {foreach(var t in circuits.SelectMany(c=>c.Terminals)){var i=Instance(t.Id);delivered[i.ZoneId]+=sign*t.DeliveredKwh*1000;}}
                if(step.Sequential is { } seq){Collect(seq.HeatingCircuits,1);Collect(seq.CoolingCircuits,-1);}
                else if(step.Simultaneous is { } sim){Collect(sim.Heating,1);Collect(sim.Cooling,-1);}
                foreach(var r in step.Distribution)foreach(var a in r.AmbientHeat)if(a.ZoneId is { } z){conv[z]+=1000*a.SignedKwh*a.ConvectiveFraction;rad[z]+=1000*a.SignedKwh*(1-a.ConvectiveFraction);}
                foreach(var a in step.Ambient)if(a.ZoneId is { } zone){conv[zone]+=1000*a.HeatToAmbientKwh*fractions[a.StorageId];rad[zone]+=1000*a.HeatToAmbientKwh*(1-fractions[a.StorageId]);}
            }
            candidate=trial;receipt=new(Freeze(delivered),Freeze(conv),Freeze(rad)){Ventilation=ventilation is not null&&ventilation.HasTreatment?ventilation.Apply(hour,trial.Steps):null,MoistureConverged=ventilation?.MoistureConverged??true};return receipt;
        }
        public void Accept(int hour,Iso52016PlantTrial trial)
        {
            using var phase=CoupledHourlyPerformance.Measure("accepted_ledger_and_plant_commit");
            Require(hour==State.NextHour&&ReferenceEquals(trial,receipt)&&candidate is not null,"Stale or foreign candidate");
            var selected=candidate!;var ledger=EnergyLedger.Build(snapshot,selected);Ledger.Add(Compact(ledger));Accepted.Add(selected);State=selected.Next;candidate=null;receipt=null;
        }
    }
}
