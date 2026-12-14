using IVANCALC.Epb.Core;
using System.Collections.ObjectModel;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Source-receipt ledger for the qualified R7H6 hydronic plant boundary.
/// Signed thermal flows: cooling transfers negative heat; carrier inputs remain positive.
/// Inventory changes and room gains are not purchased energy. No normative factors.
/// </summary>
public static class EnergyLedger
{
    public enum Kind { Carrier, EnvironmentalHeat, Rejection, ConversionLoss, GeneratorTransfer, StorageDischarge, InventoryChange, CircuitToTerminal, TerminalDelivery, DhwDelivery, PipeTransfer, PipeAmbient, PumpFluid, PumpAmbient, StorageAmbient, VentilationElectricDissipation, CoilAirTransfer, SteamToAir, HumidifierFeedWaterEnthalpy, LightingConvective, LightingRadiant, LightingExternal }
    public sealed record Posting(int Substep,Kind Type,string From,string To,double SignedKwh);
    public sealed record Hour(long HourIndex,string Fingerprint,IReadOnlyList<Posting> Postings,
        IReadOnlyDictionary<string,double> CarrierKwh,IReadOnlyDictionary<string,double> ZoneTerminalKwh,
        IReadOnlyDictionary<string,double> ZoneAmbientKwh,double ExternalAmbientKwh,double MaxNodeResidualKwh)
    { public bool Initialization {get;init;} public string? EnvelopeFingerprint {get;init;} public string? LightingFingerprint {get;init;} public IReadOnlyDictionary<string,double> LightingZoneKwh {get;init;}=new ReadOnlyDictionary<string,double>(new Dictionary<string,double>()); public IReadOnlyDictionary<string,IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.MoistAirBalance> AhuMoistAirBalances {get;init;}=new ReadOnlyDictionary<string,IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.MoistAirBalance>(new Dictionary<string,IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.MoistAirBalance>()); public double FinalCarrierKwh=>CarrierKwh.Values.Sum(); }
    internal sealed class ReceiptCodec : IAcceptedBinaryCodec<Hour>
    {
        public void Write(BinaryWriter w,Hour h)
        {
            w.Write(h.HourIndex);w.Write(h.Fingerprint);w.Write(h.Postings.Count);
            foreach(var p in h.Postings){w.Write(p.Substep);w.Write((int)p.Type);w.Write(p.From);w.Write(p.To);w.Write(p.SignedKwh);}
            AcceptedBinaryFields.Map(w,h.CarrierKwh);AcceptedBinaryFields.Map(w,h.ZoneTerminalKwh);AcceptedBinaryFields.Map(w,h.ZoneAmbientKwh);
            w.Write(h.ExternalAmbientKwh);w.Write(h.MaxNodeResidualKwh);w.Write(h.Initialization);
            AcceptedBinaryFields.OptionalString(w,h.EnvelopeFingerprint);AcceptedBinaryFields.OptionalString(w,h.LightingFingerprint);
            AcceptedBinaryFields.Map(w,h.LightingZoneKwh);AcceptedBinaryFields.JsonField(w,h.AhuMoistAirBalances);
        }
        public Hour Read(BinaryReader r)
        {
            long i=r.ReadInt64();string fingerprint=r.ReadString();int n=AcceptedBinaryFields.Count(r);var rows=new Posting[n];
            for(int j=0;j<n;j++)rows[j]=new(r.ReadInt32(),(Kind)r.ReadInt32(),r.ReadString(),r.ReadString(),r.ReadDouble());
            return new(i,fingerprint,rows,AcceptedBinaryFields.Map(r),AcceptedBinaryFields.Map(r),AcceptedBinaryFields.Map(r),r.ReadDouble(),r.ReadDouble()){
                Initialization=r.ReadBoolean(),EnvelopeFingerprint=AcceptedBinaryFields.OptionalString(r),LightingFingerprint=AcceptedBinaryFields.OptionalString(r),LightingZoneKwh=AcceptedBinaryFields.Map(r),
                AhuMoistAirBalances=AcceptedBinaryFields.JsonField<IReadOnlyDictionary<string,IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.MoistAirBalance>>(r)??throw new InvalidDataException("Missing AHU balances")};
        }
    }
    /// <summary>Add only executed passive AHU purchased energy; ventilation air enthalpy
    /// already enters ISO via the physical flow boundary, never as an extra zone gain.</summary>
    public static Hour WithPassiveVentilation(Hour hour,IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.HourReceipt v) => WithVentilation(hour,v,new Dictionary<string,string>());
    public static Hour WithVentilation(Hour hour,IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.HourReceipt v,IReadOnlyDictionary<string,string> coilToAhu,IReadOnlySet<string>? steamOwners=null)
    {
        Require(hour.HourIndex==v.PreparedStep&&!hour.Postings.Any(p=>p.Type==Kind.VentilationElectricDissipation),"Duplicate or foreign ventilation hour");
        Require(v.ThermalByAhu.Count==v.SupplyByAhu.Count&&v.SupplyByAhu.Count>0,"Missing AHU receipt coverage");
        var coilRows=hour.Postings.Where(p=>p.Type==Kind.CoilAirTransfer).ToArray();
        Require(coilRows.All(p=>coilToAhu.ContainsKey(p.From.Substring("coil/".Length)))&&coilToAhu.Values.All(v.SupplyByAhu.ContainsKey),"Unowned coil transfer");
        foreach(var t in v.ThermalByAhu.Values){var owned=coilRows.Where(p=>coilToAhu[p.From.Substring("coil/".Length)]==t.AhuId).ToArray();Equal(t.HeatingUsefulKwh,owned.Sum(p=>Math.Max(0,p.SignedKwh)),"AHU heating");Equal(t.CoolingUsefulKwh,owned.Sum(p=>Math.Max(0,-p.SignedKwh)),"AHU cooling");if(steamOwners?.Contains(t.AhuId)==true){Nonnegative(t.SteamHumidificationUsefulKwh);if(v.SupplyByAhu[t.AhuId].HumidifierFeedWaterCelsius is null||v.SupplyByAhu[t.AhuId].ExecutedSteam==true)Equal(t.EvaporativeHumidityHeatKwh,0,"Steam only");else Equal(t.SteamHumidificationUsefulKwh,0,"Evaporative only");}else Equal(t.HumidifierWaterKg,0,"Unowned humidification");}
        Equal(v.FanElectricityByDeviceKwh.Values.Sum(),v.FanElectricKwh,"Fan carrier receipt");
        Equal(v.SupplyByAhu.Values.Sum(x=>x.AuxiliaryElectricKwh),v.AuxiliaryElectricKwh,"AHU auxiliary receipt");
        var rows=hour.Postings.ToList();var carriers=new Dictionary<string,double>(hour.CarrierKwh,StringComparer.Ordinal);
        void Buy(string node,double q){Nonnegative(q);Require(!rows.Any(p=>p.From==node||p.To==node),"Duplicate ventilation device");rows.Add(new(-1,Kind.Carrier,"carrier/Electricity",node,q));rows.Add(new(-1,Kind.VentilationElectricDissipation,node,"boundary/ventilation-air-and-surroundings",q));carriers["Electricity"]=carriers.GetValueOrDefault("Electricity")+q;}
        foreach(var f in v.FanElectricityByDeviceKwh)Buy("fan/"+f.Key,f.Value);
        foreach(var a in v.SupplyByAhu){var pre=Nonnegative(a.Value.HumidifierPreheatElectricKwh);var defrost=Nonnegative(a.Value.DefrostElectricKwh);var pump=Nonnegative(a.Value.AtomizationPump?.ElectricKwh??0);Buy("ahu-aux/"+a.Key,a.Value.AuxiliaryElectricKwh-pre-defrost-pump);if(pump>0){Require(steamOwners?.Contains(a.Key)==true,"Unowned atomization pump");Buy("ahu-aux/"+a.Key+"/atomization-pump",pump);}if(defrost>0)Buy("ahu-aux/"+a.Key+"/recovery-defrost",defrost);if(pre>0){Require(steamOwners?.Contains(a.Key)==true,"Unowned humidifier preheat");Buy("ahu-aux/"+a.Key+"/cold-steam-preheat",pre);}}
        foreach(var t in v.ThermalByAhu.Values.Where(t=>steamOwners?.Contains(t.AhuId)==true))
        {var state=v.SupplyByAhu[t.AhuId];var node="steam/"+t.AhuId;var q=Nonnegative(t.SteamHumidificationUsefulKwh);Require(!rows.Any(p=>p.From==node||p.To==node),"Duplicate steam device");var feed=state.HumidifierFeedWaterCelsius is double f?t.HumidifierWaterKg*IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.LiquidEnthalpy(f):0;
            if(state.HumidifierFeedWaterCelsius.HasValue&&state.ExecutedSteam==false){rows.Add(new(-1,Kind.HumidifierFeedWaterEnthalpy,"boundary/feed-water","boundary/supply-air",feed));continue;}
            rows.Add(new(-1,Kind.Carrier,"carrier/Electricity",node,q));if(feed>0)rows.Add(new(-1,Kind.HumidifierFeedWaterEnthalpy,"boundary/feed-water",node,feed));rows.Add(new(-1,Kind.SteamToAir,node,"boundary/supply-air",q+feed));carriers["Electricity"]=carriers.GetValueOrDefault("Electricity")+q;}
        foreach(var a in v.MoistAirByAhu){Require(v.SupplyByAhu.TryGetValue(a.Key,out var state)&&state.FullMoistAirChain,"Foreign moist-air balance");var b=a.Value;var t=v.ThermalByAhu[a.Key];Equal(b.HumidifierPreheatElectricKwh,state!.HumidifierPreheatElectricKwh,"AHU preheat electricity");Equal(b.HeatingKwh,t.HeatingUsefulKwh,"AHU exact heat");Equal(b.CoolingKwh,t.CoolingUsefulKwh,"AHU exact cooling");Equal(b.SteamElectricKwh,t.SteamHumidificationUsefulKwh,"AHU exact steam");Equal(b.CondensateKg,t.CoolingCondensateKg,"AHU condensate");if(b.ExhaustRecoveryDrain is {} drain){Nonnegative(drain.CondensateKg);Nonnegative(drain.EnthalpyKwh);Nonnegative(drain.DrainCelsius);Equal(drain.DrainCelsius,b.ExhaustC,"Recovery drain temperature");Equal(drain.EnthalpyKwh,drain.CondensateKg*IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.LiquidEnthalpy(drain.DrainCelsius),"Recovery drain enthalpy");}Equal(b.Frost?.DefrostElectricKwh??0,state.DefrostElectricKwh,"AHU defrost electricity");if(b.Frost is {} fr){Nonnegative(fr.Before.Kg);Nonnegative(fr.After.Kg);Nonnegative(fr.DepositedKg);Nonnegative(fr.MeltwaterKg);Nonnegative(fr.DefrostElectricKwh);Equal(fr.After.Kg,fr.Before.Kg+fr.DepositedKg-fr.MeltwaterKg,"Frost inventory water");Equal(fr.After.EnthalpyKwh,fr.Before.EnthalpyKwh+fr.DepositedEnthalpyKwh+fr.DefrostElectricKwh,"Frost inventory enthalpy");}Equal(b.AddedWaterKg,t.HumidifierWaterKg,"AHU added water");Equal(b.OutdoorKwh+b.ReturnKwh+b.HeatingKwh-b.CoolingKwh+b.FeedWaterKwh+b.SteamElectricKwh+b.SupplyFanHeatKwh+b.HumidifierPreheatElectricKwh+(b.Frost?.DefrostElectricKwh??0),b.SupplyKwh+b.ExhaustKwh+b.CondensateKwh+(b.ExhaustRecoveryDrain?.EnthalpyKwh??0)+(b.Frost is {} ice?ice.After.EnthalpyKwh-ice.Before.EnthalpyKwh:0),"AHU full enthalpy balance");Equal(b.DryAirResidualKg,b.OutdoorDryKg+b.ReturnDryKg-b.SupplyDryKg-b.ExhaustDryKg,"AHU dry mass receipt");Equal(b.VaporResidualKg,b.OutdoorDryKg*b.OutdoorX+b.ReturnDryKg*b.ReturnX+b.AddedWaterKg-b.SupplyDryKg*b.SupplyX-b.ExhaustDryKg*b.ExhaustX-b.CondensateKg-(b.ExhaustRecoveryDrain?.CondensateKg??0)-(b.Frost is {} fi?fi.MeltwaterKg+fi.After.Kg-fi.Before.Kg:0),"AHU vapor mass receipt");Require(Math.Abs(b.DryAirResidualKg)<=1e-6&&Math.Abs(b.VaporResidualKg)<=1e-7&&Math.Abs(b.EnergyResidualKwh)<=1e-7,"AHU exact balance exceeds physical tolerance");}
        Require(v.MoistAirByAhu.Count==v.SupplyByAhu.Values.Count(s=>s.FullMoistAirChain),"Missing exact AHU balance");
        return hour with {Postings=rows.AsReadOnly(),CarrierKwh=Freeze(carriers),AhuMoistAirBalances=v.MoistAirByAhu};
    }

    public static Hour WithLighting(Hour hour,string fingerprint,IReadOnlyList<BuildingLightingRuntime.Receipt> receipts,
        IReadOnlyDictionary<string,IVANCALC.Epb.Iso52016.Iso52016UnifiedMultizoneMatrix.LightingGain> gains)
    {
        Require(hour.LightingFingerprint is null&&!string.IsNullOrWhiteSpace(fingerprint)&&receipts.Count>0,"Duplicate or missing lighting owner");
        Unique(receipts.Select(r=>r.Energy.CircuitId),"lighting circuits");
        Require(receipts.All(r=>r.Hour==hour.HourIndex&&r.Initialization==hour.Initialization),"Foreign lighting hour");
        Require(receipts.Select(r=>r.Energy.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(gains.Keys),"Lighting matrix zone coverage");
        var rows=hour.Postings.ToList();var carriers=new Dictionary<string,double>(hour.CarrierKwh,StringComparer.Ordinal);var room=new Dictionary<string,double>(StringComparer.Ordinal);double maxResidual=hour.MaxNodeResidualKwh;
        foreach(var group in receipts.GroupBy(r=>r.Energy.ZoneId,StringComparer.Ordinal))
        {
            var gain=gains[group.Key];Equal(gain.ConvectiveWatts,group.Sum(r=>r.Energy.ConvectiveHeatGainW),"Lighting matrix convective receipt");Equal(gain.RadiantWatts,group.Sum(r=>r.Energy.RadiantHeatGainW),"Lighting matrix radiant receipt");
            foreach(var r in group)
            {
                var e=r.Energy;Equal(e.TimeStepHours,1,"Lighting duration");var op=Nonnegative(e.OperationElectricalEnergyKwh);var standby=Nonnegative(e.StandbyElectricalEnergyKwh);var bought=Nonnegative(e.TotalElectricalEnergyKwh);Equal(bought,op+standby,"Lighting operation/standby receipt");
                var conv=Nonnegative(e.ConvectiveHeatGainW/1000);var rad=Nonnegative(e.RadiantHeatGainW/1000);Equal(conv+rad,e.RetainedThermalEnergyWh/1000,"Lighting retained heat receipt");var outside=Nonnegative(bought-conv-rad);outside=Math.Max(0,outside);
                var node="lighting/"+e.CircuitId;Require(!rows.Any(p=>p.From==node||p.To==node),"Duplicate lighting device");
                rows.Add(new(-1,Kind.Carrier,"carrier/Electricity",node,bought));rows.Add(new(-1,Kind.LightingConvective,node,"zone/"+group.Key,conv));rows.Add(new(-1,Kind.LightingRadiant,node,"zone/"+group.Key,rad));rows.Add(new(-1,Kind.LightingExternal,node,"boundary/lighting-unallocated-heat",outside));
                carriers["Electricity"]=carriers.GetValueOrDefault("Electricity")+bought;room[group.Key]=room.GetValueOrDefault(group.Key)+conv+rad;
                var residual=bought-conv-rad-outside;Equal(residual,0,"Lighting node closure");maxResidual=Math.Max(maxResidual,Math.Abs(residual));
            }
        }
        return hour with {Postings=rows.AsReadOnly(),CarrierKwh=Freeze(carriers),LightingZoneKwh=Freeze(room),LightingFingerprint=fingerprint,MaxNodeResidualKwh=maxResidual};
    }
    public static IReadOnlyDictionary<string,double> AggregateReportingCarriers(IReadOnlyList<Hour> hours)=>Aggregate(hours,true);
    public static IReadOnlyDictionary<string,double> AggregateCarriers(IReadOnlyList<Hour> hours)=>Aggregate(hours,false);
    private static IReadOnlyDictionary<string,double> Aggregate(IReadOnlyList<Hour> hours,bool reportingOnly)
    {
        Require(hours.Count>0,"No accepted hours");var first=hours[0];var totals=new Dictionary<string,double>(StringComparer.Ordinal);bool reportingStarted=false;
        for(int i=0;i<hours.Count;i++)
        {
            var h=i==0?first:hours[i];Require(h.Fingerprint==first.Fingerprint&&h.EnvelopeFingerprint==first.EnvelopeFingerprint&&h.LightingFingerprint==first.LightingFingerprint&&h.HourIndex==first.HourIndex+i,"Duplicate, missing or foreign hour");
            if(reportingOnly){Require(!reportingStarted||!h.Initialization,"Initialization must be a prefix");if(h.Initialization)continue;reportingStarted=true;}
            foreach(var x in h.CarrierKwh)totals[x.Key]=totals.GetValueOrDefault(x.Key)+x.Value;
        }
        return Freeze(totals);
    }
    private static IReadOnlyDictionary<string,double> Freeze(Dictionary<string,double> x)=>new ReadOnlyDictionary<string,double>(x);
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H6C-HOLD: "+message);}
    private static void Equal(double x,double y,string message)=>Require(double.IsFinite(x)&&double.IsFinite(y)&&Math.Abs(x-y)<=1e-8*Math.Max(1,Math.Max(Math.Abs(x),Math.Abs(y))),message+": "+x+" != "+y);
    private static void Unique(IEnumerable<string> ids,string scope){var a=ids.ToArray();Require(a.All(x=>!string.IsNullOrWhiteSpace(x))&&a.Distinct(StringComparer.Ordinal).Count()==a.Length,"Duplicate or empty identity: "+scope);}
    private static double Nonnegative(double x){Require(double.IsFinite(x)&&x>=-1e-10,"Negative or nonfinite magnitude");return x;}
    private static double Sign(GeneratorService s)=>s switch {GeneratorService.Heating or GeneratorService.Dhw=>1,GeneratorService.Cooling=>-1,_=>throw new InvalidOperationException("R7H6C-HOLD: unknown service")};
    private static string Carrier(PhysicalGenerator g)=>g.Technology switch {
        GeneratorTechnology.HeatPump or GeneratorTechnology.Chiller or GeneratorTechnology.DirectElectric=>"Electricity",
        GeneratorTechnology.Boiler=>"FuelLHV:"+(g.InstalledBoilerSource?.FuelClass??"Unspecified"),
        GeneratorTechnology.DistrictHeat=>"DistrictHeat",
        GeneratorTechnology.DistrictCool=>"DistrictCooling",
        _=>throw new InvalidOperationException("R7H6C-HOLD: unknown carrier")};
    public static Hour Build(EquipmentAdmission.Snapshot snapshot,H5.Trial trial)
    {
        Require(trial.Previous.Fingerprint==snapshot.Fingerprint&&trial.Next.Fingerprint==snapshot.Fingerprint&&trial.Next.NextHour==trial.Previous.NextHour+1,"Trial identity mismatch");
        Require(trial.Steps.Count>0&&trial.Steps.All(s=>double.IsFinite(s.Hours)&&s.Hours>0),"Invalid step schedule");Equal(trial.Steps.Sum(s=>s.Hours),1,"Hourly duration");
        var generators=snapshot.Plants.SelectMany(p=>p.Plant.Generators).ToArray();Unique(generators.Select(x=>x.Id),"generators");
        var tanks=snapshot.Storage?.Units??[];Unique(tanks.Select(x=>x.Id),"tanks");
        var terminals=snapshot.AuthoredProjection?.Instances??throw new InvalidOperationException("R7H6C-HOLD: missing terminal registry");Unique(terminals.Select(x=>x.Id),"terminals");
        Require(trial.Previous.Tanks.Count==tanks.Count&&trial.Next.Tanks.Count==tanks.Count,"Tank state coverage");
        var temps=tanks.ToDictionary(t=>t.Id,t=>trial.Previous.Tanks[t.Id].MeanCelsius,StringComparer.Ordinal);
        var rows=new List<Posting>();var keys=new HashSet<(int,Kind,string,string)>();var carriers=new Dictionary<string,double>(StringComparer.Ordinal);var room=new Dictionary<string,double>(StringComparer.Ordinal);var ambient=new Dictionary<string,double>(StringComparer.Ordinal);double external=0,maxResidual=0;
        static void Add(Dictionary<string,double> map,string id,double q)=>map[id]=map.GetValueOrDefault(id)+q;
        for(int i=0;i<trial.Steps.Count;i++)
        {
            var step=trial.Steps[i];Require((step.Sequential is null)!=(step.Simultaneous is null),"Exactly one execution receipt required");
            var seq=step.Sequential;var sim=step.Simultaneous;var gen=seq?.Generation??sim!.Generation;
            if(sim is not null)Equal(sim.Hours,step.Hours,"Simultaneous duration");
            var heat=seq?.HeatingCircuits??sim!.Heating;var cool=seq?.CoolingCircuits??sim!.Cooling;
            var circuits=heat.Select(c=>(c,service:GeneratorService.Heating)).Concat(cool.Select(c=>(c,service:GeneratorService.Cooling))).ToArray();
            Unique(circuits.Select(c=>c.c.Id),"circuits");Unique(circuits.SelectMany(c=>c.c.Terminals).Select(t=>t.Id),"terminal delivery");
            var nodes=new Dictionary<string,double>(StringComparer.Ordinal);var scale=new Dictionary<string,double>(StringComparer.Ordinal);
            string G(string id)=>"generator/"+id;string C(string id)=>"circuit/"+id;string T(string id)=>"tank/"+id;string P(string id)=>"pump/"+id;
            string Zone(string? z)=>z is null?"outside/ambient":"zone/"+z;
            void Node(string id){Require(nodes.TryAdd(id,0),"Duplicate balance node "+id);scale.Add(id,0);}
            void Post(Kind kind,string from,string to,double q)
            {
                Require(double.IsFinite(q)&&from!=to&&keys.Add((i,kind,from,to)),"Duplicate or invalid posting: "+kind+" "+from+" -> "+to);
                rows.Add(new(i,kind,from,to,q));
                if(nodes.ContainsKey(from)){nodes[from]-=q;scale[from]+=Math.Abs(q);}if(nodes.ContainsKey(to)){nodes[to]+=q;scale[to]+=Math.Abs(q);}
            }
            void Buy(string carrier,string to,double q){Post(Kind.Carrier,"carrier/"+carrier,to,Nonnegative(q));Add(carriers,carrier,q);}
            void Ambient(Kind kind,string from,string? zone,double q){Post(kind,from,Zone(zone),q);if(zone is null)external+=q;else Add(ambient,zone,q);}
            var units=gen.Plants.SelectMany(p=>p.Generation.Units).ToArray();Unique(units.Select(u=>u.Id),"generation receipts");Unique(gen.Plants.Select(p=>p.PlantId),"plant receipts");Unique(gen.Circuits.Select(d=>d.Id),"generator targets");
            foreach(var plant in gen.Plants)
            {
                var owner=snapshot.Plants.SingleOrDefault(p=>p.SetId==plant.PlantId);
                Require(owner is not null&&plant.Generation.Units.All(u=>owner.Plant.Generators.Any(g=>g.Id==u.Id)),"Generator receipt plant owner mismatch "+plant.PlantId);
            }
            Require(units.Length==generators.Length&&units.All(u=>generators.Any(g=>g.Id==u.Id&&g.Technology==u.Technology)),"Generator receipt coverage");
            foreach(var u in units)Node(G(u.Id));foreach(var t in tanks)Node(T(t.Id));foreach(var c in circuits)Node(C(c.c.Id));Unique(step.Coils.Select(c=>c.Id),"coil targets");foreach(var c in step.Coils)Node("coil/"+c.Id);
            var distributions=circuits.Where(c=>c.c.Distribution is not null).Select(c=>c.c.Distribution!).ToArray();
            Require(step.Distribution.Count==distributions.Length&&distributions.All(d=>step.Distribution.Count(x=>ReferenceEquals(x,d))==1),"Distribution receipt mismatch or duplication");
            Unique(distributions.SelectMany(d=>d.AmbientHeat).Select(a=>a.DeviceId),"distribution equipment");
            foreach(var d in distributions){Node(P(d.ResolveEquipmentOwnership().Pump.DeviceId));}
            foreach(var u in units)
            {
                var g=generators.Single(g=>g.Id==u.Id);var node=G(u.Id);
                foreach(var x in new[]{u.HeatingKwh,u.CoolingKwh,u.DhwKwh,u.CarrierInputKwh,u.EnvironmentalHeatKwh,u.HeatRejectionKwh,u.ConversionLossKwh,u.IntermediateImportKwh,u.IntermediateExportKwh})Nonnegative(x);
                Require(u.IntermediateImportKwh==0&&u.IntermediateExportKwh==0,"Unqualified intermediate generator transfer");
                Require(g.Technology!=GeneratorTechnology.DistrictCool||u.CoolingKwh==0,"District cooling rejection boundary is unresolved");
                u.ServiceCarrier?.Validate(u.CarrierInputKwh);
                Buy(Carrier(g),node,u.CarrierInputKwh);
                Post(Kind.EnvironmentalHeat,"outside/source",node,u.EnvironmentalHeatKwh);
                Post(Kind.Rejection,node,"outside/rejection",u.HeatRejectionKwh);
                Post(Kind.ConversionLoss,node,"boundary/conversion-unallocated",u.ConversionLossKwh);
                foreach(var svc in new[]{GeneratorService.Heating,GeneratorService.Cooling,GeneratorService.Dhw})
                    Equal(gen.Circuits.Where(d=>d.Service==svc).SelectMany(d=>d.Generators).Where(r=>r.GeneratorId==u.Id).Sum(r=>r.DeliveredKwh),svc==GeneratorService.Heating?u.HeatingKwh:svc==GeneratorService.Cooling?u.CoolingKwh:u.DhwKwh,"Unit/service delivery "+u.Id);
            }
            foreach(var d in gen.Circuits)
            {
                Unique(d.Generators.Select(g=>g.GeneratorId),"target suppliers");Equal(Nonnegative(d.DemandKwh)-Nonnegative(d.UnmetKwh),d.Generators.Sum(x=>Nonnegative(x.DeliveredKwh)),"Generation request closure");
                var tank=tanks.SingleOrDefault(t=>t.Id==d.Id);var circuit=circuits.SingleOrDefault(c=>c.c.Id==d.Id);
                var coil=step.Coils.SingleOrDefault(c=>c.Id==d.Id);
                if(coil is not null){Require(tank is null&&circuit.c is null&&coil.Service==d.Service,"Ambiguous coil target");Equal(coil.DemandKw*step.Hours,d.DemandKwh,"Coil request");foreach(var g in d.Generators){InstalledEquipmentContracts.RequireDelivery(snapshot,generators.Single(x=>x.Id==g.GeneratorId),d.Id,d.Service,null,g.DeliveredKwh);Post(Kind.GeneratorTransfer,G(g.GeneratorId),"coil/"+d.Id,Sign(d.Service)*g.DeliveredKwh);}Post(Kind.CoilAirTransfer,"coil/"+d.Id,"boundary/supply-air",Sign(d.Service)*d.Generators.Sum(g=>g.DeliveredKwh));continue;}
                Require((tank is not null)!=(circuit.c is not null),"Unknown or ambiguous generation target "+d.Id);
                if(tank is not null)Require(d.Service==(tank.Kind==StorageKind.CoolingBuffer?GeneratorService.Cooling:tank.Kind==StorageKind.DhwCylinder?GeneratorService.Dhw:GeneratorService.Heating),"Storage service mismatch");else Require(circuit.service==d.Service,"Circuit service mismatch");
                foreach(var g in d.Generators){Require(nodes.ContainsKey(G(g.GeneratorId)),"Unknown generator receipt");InstalledEquipmentContracts.RequireDelivery(snapshot,generators.Single(x=>x.Id==g.GeneratorId),d.Id,d.Service,tank,g.DeliveredKwh);Post(Kind.GeneratorTransfer,G(g.GeneratorId),tank is null?C(d.Id):T(d.Id),Sign(d.Service)*g.DeliveredKwh);}
            }
            Require((seq?.Storage.Count??sim!.Storage.Count)==tanks.Count&&step.Ambient.Count==tanks.Count,"Storage receipt coverage");Unique(step.Ambient.Select(a=>a.StorageId),"storage ambient");
            foreach(var t in tanks)
            {
                var r=seq?.Storage[t.Id];var b=sim?.Storage[t.Id];var sign=t.Kind==StorageKind.CoolingBuffer?-1d:1d;
                var charge=Nonnegative(r?.ChargedKwh??b!.ChargedKwh);var discharge=Nonnegative(r?.DeliveredKwh??b!.DeliveredKwh);var delta=r?.DeltaStoredKwh??b!.DeltaStoredKwh;var end=(r?.End??b!.End).MeanCelsius;
                var gain=r?.AmbientGainKwh??b!.AmbientGainKwh;var a=step.Ambient.Single(a=>a.StorageId==t.Id);
                Equal(delta,t.CapacityKwhPerK*(end-temps[t.Id]),"Storage temperature inventory "+t.Id);temps[t.Id]=end;
                Equal(gain,-a.HeatToAmbientKwh,"Storage ambient receipt "+t.Id);Equal(charge,gen.Circuits.Single(d=>d.Id==t.Id).Generators.Sum(g=>g.DeliveredKwh),"Tank charge receipt "+t.Id);
                Post(Kind.InventoryChange,T(t.Id),"inventory/"+t.Id,delta);Ambient(Kind.StorageAmbient,T(t.Id),a.ZoneId,a.HeatToAmbientKwh);
                var branches=r?.BranchDeliveryKwh??b!.Branches.ToDictionary(x=>x.Id,x=>x.DeliveredKwh,StringComparer.Ordinal);Equal(discharge,branches.Values.Sum(Nonnegative),"Storage branch total");
                foreach(var branch in branches)
                {
                    if(t.Kind==StorageKind.DhwCylinder){Require(branch.Key==t.Id,"DHW target mismatch");Post(Kind.DhwDelivery,T(t.Id),"dhw-use/"+t.Id,branch.Value);}
                    else{Require(t.DischargeCircuitIds.Contains(branch.Key,StringComparer.Ordinal)&&circuits.Any(c=>c.c.Id==branch.Key&&Sign(c.service)==sign),"Unowned storage discharge branch");Post(Kind.StorageDischarge,T(t.Id),C(branch.Key),sign*branch.Value);}
                }
            }
            foreach(var (c,service) in circuits)
            {
                var sign=Sign(service);var delivered=c.Terminals.Sum(t=>Nonnegative(t.DeliveredKwh));
                if(c.Distribution is { } d)
                {
                    Equal(d.TerminalKwh,delivered,"Distribution/terminal delivery");Equal(d.GeneratorKwh,gen.Circuits.Single(x=>x.Id==c.Id).Generators.Sum(x=>x.DeliveredKwh),"Distribution/generator receipt");
                    Require(d.CircuitId==c.Id&&d.OnHours>0&&d.OnHours<=step.Hours+1e-9,"Distribution circuit/runtime mismatch");var owners=d.ResolveEquipmentOwnership();var p=owners.Pump;Equal(d.PumpElectricKwh,d.PumpFluidKwh+p.SignedKwh,"Pump heat ownership");Buy("Electricity",P(p.DeviceId),d.PumpElectricKwh);Post(Kind.PumpFluid,P(p.DeviceId),C(c.Id),Nonnegative(d.PumpFluidKwh));Ambient(Kind.PumpAmbient,P(p.DeviceId),p.ZoneId,p.SignedKwh);
                    foreach(var a in new[]{owners.Supply,owners.Return}){var pipe="pipe/"+a.DeviceId;Node(pipe);Post(Kind.PipeTransfer,C(c.Id),pipe,a.SignedKwh);Ambient(Kind.PipeAmbient,pipe,a.ZoneId,a.SignedKwh);}
                }
                foreach(var t in c.Terminals)
                {
                    var authored=terminals.Single(x=>x.Id==t.Id);Require(authored.Definition.Service==(service==GeneratorService.Heating?"Heating":"Cooling"),"Terminal service mismatch");
                    // Terminal is its own audit node so multiple terminals in the same zone are never collapsed into duplicate edges.
                    var terminal="terminal/"+t.Id;Node(terminal);Post(Kind.CircuitToTerminal,C(c.Id),terminal,sign*t.DeliveredKwh);Post(Kind.TerminalDelivery,terminal,Zone(authored.ZoneId),sign*t.DeliveredKwh);Add(room,authored.ZoneId,sign*t.DeliveredKwh);
                }
            }
            foreach(var n in nodes){maxResidual=Math.Max(maxResidual,Math.Abs(n.Value));Require(Math.Abs(n.Value)<=1e-8*Math.Max(1,scale[n.Key]),"Node energy closure "+n.Key+" residual="+n.Value);}
        }
        foreach(var t in tanks)Equal(temps[t.Id],trial.Next.Tanks[t.Id].MeanCelsius,"Final storage state "+t.Id);
        foreach(var z in ambient.Keys.Union(trial.ZoneHeatKwh.Keys,StringComparer.Ordinal))Equal(ambient.GetValueOrDefault(z),trial.ZoneHeatKwh.GetValueOrDefault(z),"Zone ambient total "+z);
        Equal(external,trial.ExternalHeatKwh,"External ambient total");
        return new(trial.Previous.NextHour,snapshot.Fingerprint,rows.AsReadOnly(),Freeze(carriers),Freeze(room),Freeze(ambient),external,maxResidual);
    }
}
