using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Stage J source-driven isothermal, constant-density, steady-state duct/fan
/// network. ONE conservation graph for AHU supply, return, recirculation and
/// exterior air: each independent edge has one physical flow. Nodal continuity
/// is solved at every operating point; no copied/measured flows are treated as
/// a network calculation. Curve mode uses a verified quadratic fan curve;
/// ControlledDesign is an explicitly idealized variable pressure actuator,
/// NOT a claim of measured fan performance. Fan electrical input is computed
/// once at that same operating point. National H5057 SFP is a separate
/// conditional approximation for electricity, never a pressure network curve.
/// Limitations: no compressibility, stack/wind, transient duct storage,
/// acoustic effects, partial-speed efficiency map or actual ISO52016 feedback.
/// These require separate physically sourced inputs/coupling; no fabricated
/// H5057/H5050 posting is created by this class.
/// </summary>
public static class En16798Part51AirNetwork
{
    public enum NodeKind { OutsideReference, Duct, Zone }
    public enum PathKind { Duct, TerminalVav, OutsideIntake, Return, Exhaust, Recirculation, Relief }
    public enum FanMode { FanCurve, ControlledDesign }

    public sealed record Node(string Id, NodeKind Kind, string? ZoneId = null);
    /// <summary>Quadratic passive-path coefficient represents pressure drop [Pa] / (m3/s)^2; no invented friction factor.</summary>
    public sealed record Duct(string Id, string From, string To, PathKind Kind,
        double ResistancePaPerM3sSquared, double DesignOpening, string Evidence);
    public sealed record Fan(string Id, string From, string To, FanMode Mode,
        double PressureAtFullSpeedPa, double QuadraticFanCoefficientPaPerM3sSquared,
        double InternalResistancePaPerM3sSquared, double TotalEfficiency,
        double MinSpeedFraction, double MaxSpeedFraction, double MaxFlowM3H,
        string Evidence);
    public sealed record FrozenNetwork(string AhuId, string EquipmentSource,
        IReadOnlyList<Node> Nodes, IReadOnlyList<Duct> Ducts,
        IReadOnlyList<Fan> Fans, string OutsideIntakeDuctId,
        string RecirculationDuctId, string SupplyFanId, string ExtractFanId,
        string Evidence);
    public sealed record Demand(string Scenario, int Hour, double DurationHours,
        double RequiredTotalSupplyM3H, double RequiredOutdoorFraction,
        IReadOnlyDictionary<string, double> ZoneMinimumSupplyM3H,
        IReadOnlyDictionary<string,double>? OpeningOverrides,
        string Evidence)
    {
        // Internal numerical accuracy request from a consuming physical balance.
        // A null value retains the qualified legacy pressure convergence policy.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? MaximumContinuityResidualM3H {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool FixedCavCalendar {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyDictionary<string,AhuVavControl.ZoneCommand>? PhysicalVav {get;init;}
        // Explicit physical availability, not the normative fixed CAV calendar.
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyDictionary<string,bool>? VavAvailability {get;init;}
    }
    public sealed record PathReceipt(string Id,string From,string To,double VolumeM3H,
        double InletPressurePa,double OutletPressurePa,double PressureRisePa,
        double ElectricKwh,string Evidence);
    public sealed record Result(string AhuId,string Scenario,int Hour,double SupplyM3H,
        double ExtractM3H,double OutdoorIntakeM3H,double RecirculationM3H,
        double ExhaustM3H,double SupplyFanKwh,double ExtractFanKwh,
        double SupplyFanSpeedFraction,double ExtractFanSpeedFraction,
        IReadOnlyDictionary<string,double> NodePressuresPa,
        IReadOnlyList<PathReceipt> Paths,double MaximumContinuityResidualM3H,
        string Status)
    {
        public double TotalFanElectricKwh => SupplyFanKwh+ExtractFanKwh;
        public double OutdoorFraction => SupplyM3H>0?(CalendarIsolatedDuctIds is not null&&RecirculationM3H==0&&Math.Abs(OutdoorIntakeM3H-SupplyM3H)<=1e-6?1:OutdoorIntakeM3H/SupplyM3H):0;
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool CalendarOff {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool PhysicalNightPurge {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<string>? CalendarIsolatedDuctIds {get;init;}
        public double Flow(string edgeId) => CalendarIsolatedDuctIds?.Contains(edgeId)==true?0:Paths.Single(x=>x.Id==edgeId).VolumeM3H;
    }

    private static void Hold(bool pass,string detail)
    { if(!pass) throw new InvalidOperationException("EN16798-STAGE-J HOLD: "+detail); }
    private static void CheckPositive(double value,string detail)
    { Hold(double.IsFinite(value)&&value>0,detail); }
    private static void CheckNonnegative(double value,string detail)
    { Hold(double.IsFinite(value)&&value>=0,detail); }
    private static void Evidence(string source)
    { Hold(!string.IsNullOrWhiteSpace(source)&&
        (source.StartsWith("MODEL:",StringComparison.Ordinal)||
         source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
         source.StartsWith("MEASURED:",StringComparison.Ordinal)||
         source.StartsWith("NORMATIVE:",StringComparison.Ordinal)),"unverified parameter evidence"); }

    /// <summary>Derive a quadratic pressure-loss coefficient at an explicitly
    /// specified reference flow (not a constant-friction universal law).
    /// Darcy-Weisbach plus local losses; Swamee-Jain turbulent approximation
    /// at Re &gt;= 4000, laminar 64/Re at Re &lt;= 2300; transitional Re is HOLD.
    /// All fluid/geometric inputs must come from the existing physics state
    /// and the authored air-path catalogue, not national fan defaults.</summary>
    public static double DuctResistanceFromGeometry(double lengthM,double hydraulicDiameterM,
        double crossSectionAreaM2,double roughnessM,double localLossSum,double referenceFlowM3H,
        double airDensityKgM3,double dynamicViscosityPaS)
    {
        foreach(var (v,name) in new[]{(lengthM,"duct length"),(roughnessM,"roughness"),
             (localLossSum,"local loss sum")})CheckNonnegative(v,name);
        CheckPositive(hydraulicDiameterM,"hydraulic diameter");
        CheckPositive(crossSectionAreaM2,"duct cross-sectional area");
        CheckPositive(referenceFlowM3H,"reference volume flow");
        CheckPositive(airDensityKgM3,"air density");
        CheckPositive(dynamicViscosityPaS,"air dynamic viscosity");
        Hold(roughnessM<hydraulicDiameterM,"roughness exceeds hydraulic diameter");
        Hold(lengthM>0||localLossSum>0,"no real duct/terminal resistance");
        var area=crossSectionAreaM2;
        var velocity=referenceFlowM3H/3600/area;
        var reynolds=airDensityKgM3*velocity*hydraulicDiameterM/dynamicViscosityPaS;
        Hold(reynolds<=2300||reynolds>=4000,"transitional pipe Reynolds number: source-verified loss factor required");
        var friction=reynolds<=2300?64/reynolds:
            0.25/Math.Pow(Math.Log10(roughnessM/(3.7*hydraulicDiameterM)+5.74/Math.Pow(reynolds,.9)),2);
        var resistance=(friction*lengthM/hydraulicDiameterM+localLossSum)*airDensityKgM3/(2*area*area);
        CheckPositive(resistance,"nonphysical geometry-derived resistance");
        return resistance;
    }

    /// <summary>Measured/calculated design-point equivalent for one duct.
    /// Source validity and out-of-design applicability remain with authoring.</summary>
    public static double DuctResistanceFromDesignPoint(double pressureLossPa,double flowM3H)
    {
        CheckPositive(pressureLossPa,"design point pressure loss");
        CheckPositive(flowM3H,"design point flow");
        return pressureLossPa/Math.Pow(flowM3H/3600,2);
    }

    /// <summary>Zone Manager may serialize the physical graph as one immutable JSON value;
    /// duplicated volume, density and CO2 state are NOT defined by this contract.</summary>
    public static FrozenNetwork ParseZoneManager(string json)
    {
        Hold(!string.IsNullOrWhiteSpace(json),"empty frozen air network");
        FrozenNetwork? result;
        try
        {
            result=JsonSerializer.Deserialize<FrozenNetwork>(json,new JsonSerializerOptions
            { PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy)} });
        }
        catch(JsonException e) { throw new InvalidOperationException("EN16798-STAGE-J HOLD: invalid authored network JSON",e); }
        Hold(result is not null,"empty parsed network");
        Validate(result!);
        return result!;
    }

    /// <summary>One graph per AHU. Legacy single-object JSON remains readable.
    /// The empty inventory means no authored native pressure networks.</summary>
    public static IReadOnlyList<FrozenNetwork> ParseZoneManagerInventory(string? json)
    {
        if(string.IsNullOrWhiteSpace(json))return Array.Empty<FrozenNetwork>();
        try
        {
            using var document=JsonDocument.Parse(json);
            var root=document.RootElement;
            Hold(root.ValueKind is JsonValueKind.Object or JsonValueKind.Array,"network inventory must be an object or array");
            var networks=root.ValueKind==JsonValueKind.Object
                ?new[]{ParseZoneManager(root.GetRawText())}
                :root.EnumerateArray().Select(x=>ParseZoneManager(x.GetRawText())).ToArray();
            var ahuIds=new HashSet<string>(StringComparer.Ordinal);
            var zoneIds=new HashSet<string>(StringComparer.Ordinal);
            foreach(var network in networks)
            {
                Hold(ahuIds.Add(network.AhuId),"duplicate AHU network: "+network.AhuId);
                foreach(var node in network.Nodes.Where(x=>x.Kind==NodeKind.Zone))
                    Hold(zoneIds.Add(node.ZoneId!),"zone served by multiple networks: "+node.ZoneId);
            }
            return Array.AsReadOnly(networks);
        }
        catch(JsonException e){throw new InvalidOperationException("EN16798-STAGE-J HOLD: invalid network inventory JSON",e);}
    }

    /// <summary>Static authoring ownership inspection. Incomplete drafts are reported,
    /// not silently completed with invented networks or air masses. The frozen D9
    /// materializer still owns final hourly admission.</summary>
    public static IReadOnlyList<string> InspectZoneManagerInventory(
        IReadOnlyList<En16798Part51NativeAhuAuthoring.FrozenAhu> ahus,
        IReadOnlyList<FrozenNetwork> networks,
        IReadOnlyList<En16798Part51Co2Transport.ZonePassport> co2,
        IReadOnlyCollection<string> knownZones)
    {
        var issues=new List<string>();
        var known=knownZones.ToHashSet(StringComparer.Ordinal);
        var served=ahus.SelectMany(a=>a.Plant.ZoneIds).ToHashSet(StringComparer.Ordinal);
        foreach(var a in ahus)
        {
            var p=a.Plant;
            foreach(var z in p.ZoneIds)
                if(!known.Contains(z))issues.Add("Unknown AHU zone: "+p.AhuId+" / "+z);
            var matches=networks.Where(n=>n.AhuId==p.AhuId).ToArray();
            if(matches.Length!=1)issues.Add("Expected one pressure network for AHU "+p.AhuId);
            else if(matches[0].EquipmentSource!=p.EquipmentSource||
                !p.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(matches[0].Nodes.Where(n=>n.Kind==NodeKind.Zone).Select(n=>n.ZoneId!)))
                issues.Add("Network and AHU identity/zone roster differ: "+p.AhuId);
        }
        foreach(var network in networks)
            if(!ahus.Any(a=>a.Plant.AhuId==network.AhuId))issues.Add("Network has no AHU owner: "+network.AhuId);
        foreach(var z in co2)
            if(!known.Contains(z.ZoneId)||!served.Contains(z.ZoneId))issues.Add("CO2 air mass has no known AHU zone: "+z.ZoneId);
        var co2Zones=co2.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        foreach(var z in served.OrderBy(x=>x,StringComparer.Ordinal))
            if(!co2Zones.Contains(z))issues.Add("Missing CO2 air mass: "+z);
        if(ahus.Count>0)
            foreach(var z in known.OrderBy(x=>x,StringComparer.Ordinal))
                if(!served.Contains(z))issues.Add("R7H6 native AHU roster does not cover zone: "+z);
        return issues.AsReadOnly();
    }

    public static void Validate(FrozenNetwork n)
    {
        ArgumentNullException.ThrowIfNull(n);
        Hold(!string.IsNullOrWhiteSpace(n.AhuId),"missing plant identity");
        Evidence(n.EquipmentSource);Evidence(n.Evidence);
        Hold(n.Nodes is {Count:>=3} && n.Ducts is {Count:>=2} && n.Fans is {Count:2},
            "graph requires nodes, passive air paths, exactly two fan devices");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var nodeIds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var node in n.Nodes)
        {
            Hold(!string.IsNullOrWhiteSpace(node.Id)&&nodeIds.Add(node.Id),"duplicate node ID");
            Hold(Enum.IsDefined(node.Kind),"invalid node type");
            Hold(node.Kind!=NodeKind.Zone || !string.IsNullOrWhiteSpace(node.ZoneId),"zone node has no ZoneId");
        }
        Hold(n.Nodes.Count(x=>x.Kind==NodeKind.OutsideReference)==1,"one fixed ambient pressure is required");
        var zoneNames=n.Nodes.Where(x=>x.Kind==NodeKind.Zone).Select(x=>x.ZoneId!).ToArray();
        Hold(zoneNames.Length>=1&&zoneNames.Distinct(StringComparer.Ordinal).Count()==zoneNames.Length,
            "zone node registry must be unique");
        void CheckEnds(string from,string to)
        { Hold(from!=to&&nodeIds.Contains(from)&&nodeIds.Contains(to),"unconnected or self-loop path"); }
        foreach(var d in n.Ducts)
        {
            Hold(!string.IsNullOrWhiteSpace(d.Id)&&ids.Add(d.Id),"duplicate duct/fan ID");
            CheckEnds(d.From,d.To);Evidence(d.Evidence);
            Hold(Enum.IsDefined(d.Kind),"invalid path type");
            CheckPositive(d.ResistancePaPerM3sSquared,"duct resistance must be > 0");
            Hold(double.IsFinite(d.DesignOpening)&&d.DesignOpening>=0&&d.DesignOpening<=1,
                "duct opening outside [0,1]");
        }
        foreach(var fan in n.Fans)
        {
            Hold(!string.IsNullOrWhiteSpace(fan.Id)&&ids.Add(fan.Id),"duplicate fan ID");
            CheckEnds(fan.From,fan.To);Evidence(fan.Evidence);
            Hold(Enum.IsDefined(fan.Mode),"invalid fan control mode");
            CheckPositive(fan.PressureAtFullSpeedPa,"fan pressure required");
            CheckNonnegative(fan.QuadraticFanCoefficientPaPerM3sSquared,"fan quadratic coefficient");
            if(fan.Mode==FanMode.FanCurve)
                CheckPositive(fan.QuadraticFanCoefficientPaPerM3sSquared,"physical fan curve slope required");
            CheckPositive(fan.InternalResistancePaPerM3sSquared,"fan duct resistance required");
            CheckPositive(fan.TotalEfficiency,"fan efficiency required");
            Hold(fan.TotalEfficiency<=1&&fan.MinSpeedFraction>0&&fan.MinSpeedFraction<=fan.MaxSpeedFraction&&
                fan.MaxSpeedFraction<=1,"invalid efficiency or variable-speed limits");
            CheckPositive(fan.MaxFlowM3H,"fan maximum flow required");
        }
        Hold(n.Ducts.Count(x=>x.Id==n.OutsideIntakeDuctId&&x.Kind==PathKind.OutsideIntake)==1,
            "explicit outside intake is mandatory");
        Hold(n.Ducts.Count(x=>x.Id==n.RecirculationDuctId&&x.Kind==PathKind.Recirculation)==1,
            "explicit recirculation path is mandatory (may be closed)");
        Hold(n.Fans.Count(x=>x.Id==n.SupplyFanId)==1&&n.Fans.Count(x=>x.Id==n.ExtractFanId)==1&&
            n.SupplyFanId!=n.ExtractFanId,"separate supply/extract fan identities are required");
        Hold(n.Ducts.Any(x=>x.Kind==PathKind.Exhaust),"explicit exhaust is mandatory");
        Hold(n.Ducts.Any(x=>x.Kind==PathKind.TerminalVav),"explicit zone terminal is mandatory");
        foreach(var zone in n.Nodes.Where(x=>x.Kind==NodeKind.Zone))
            Hold(n.Ducts.Any(x=>x.To==zone.Id&&x.Kind==PathKind.TerminalVav)&&
                 n.Ducts.Any(x=>x.From==zone.Id&&x.Kind==PathKind.Return),
                 "each served zone needs a supply terminal and return path: "+zone.ZoneId);
        // Structural connectivity (including closed branches; actual solvability tested per hour).
        var adjacency=n.Nodes.ToDictionary(x=>x.Id,_=>new List<string>(),StringComparer.Ordinal);
        foreach(var (from,to) in n.Ducts.Select(x=>(x.From,x.To)).Concat(n.Fans.Select(x=>(x.From,x.To))))
        { adjacency[from].Add(to);adjacency[to].Add(from); }
        var visited=new HashSet<string>(StringComparer.Ordinal);
        var queue=new Queue<string>();queue.Enqueue(n.Nodes.Single(x=>x.Kind==NodeKind.OutsideReference).Id);
        while(queue.Count>0)
        {
            var id=queue.Dequeue();if(!visited.Add(id))continue;
            foreach(var other in adjacency[id])if(!visited.Contains(other))queue.Enqueue(other);
        }
        Hold(visited.Count==n.Nodes.Count,"graph has nodes disconnected from reference");
    }

    /// <summary>Returns one consistent hydraulic/electrical solution for the
    /// frozen actuator settings, never inferred from H5057 nominal SFP.</summary>
    public static Result Solve(FrozenNetwork n,Demand demand,double supplySpeed,double extractSpeed,
        IReadOnlyDictionary<string,double>? commandedOpenings=null)
    {
        Validate(n);ArgumentNullException.ThrowIfNull(demand);
        Hold(demand.Scenario is "SITE" or "REFERENCE"&&demand.Hour>=0&&demand.Hour<8784,
            "invalid climate hour");
        CheckPositive(demand.DurationHours,"invalid duration");Evidence(demand.Evidence);
        foreach(var v in new[]{demand.RequiredTotalSupplyM3H,demand.RequiredOutdoorFraction})
            CheckNonnegative(v,"negative airflow/control target");
        Hold(demand.RequiredOutdoorFraction<=1,"required outdoor fraction > 1");
        Hold(demand.ZoneMinimumSupplyM3H is not null,"zone targets missing");
        var expectedZones=n.Nodes.Where(x=>x.Kind==NodeKind.Zone).Select(x=>x.ZoneId!).ToHashSet(StringComparer.Ordinal);
        Hold(expectedZones.SetEquals(demand.ZoneMinimumSupplyM3H!.Keys),"unknown/incomplete zone requirements");
        foreach(var q in demand.ZoneMinimumSupplyM3H.Values)CheckNonnegative(q,"zone airflow target");
        var zoneMin=demand.ZoneMinimumSupplyM3H.Values.Sum();
        Hold(demand.RequiredTotalSupplyM3H+1e-7>=zoneMin,"AHU target smaller than sum of zone requirements");
        var supplyFan=n.Fans.Single(x=>x.Id==n.SupplyFanId);
        var extractFan=n.Fans.Single(x=>x.Id==n.ExtractFanId);
        Hold(supplySpeed>=supplyFan.MinSpeedFraction&&supplySpeed<=supplyFan.MaxSpeedFraction&&
            extractSpeed>=extractFan.MinSpeedFraction&&extractSpeed<=extractFan.MaxSpeedFraction,
            "fan speed outside authored envelope");
        var commanded=commandedOpenings ?? demand.OpeningOverrides ?? new Dictionary<string,double>();
        Hold(commanded.Keys.All(id=>n.Ducts.Any(x=>x.Id==id)),"override references unknown duct");
        var openings=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var edge in n.Ducts)
        {
            var value=commanded.TryGetValue(edge.Id,out var v)?v:edge.DesignOpening;
            Hold(double.IsFinite(value)&&value>=0&&value<=1,"invalid controlled damper setting");
            openings.Add(edge.Id,value);
        }
        // A closed VAV/recirculation path must not leave an unreferenced
        // pressure island. Structural topology alone is insufficient.
        var active=n.Nodes.ToDictionary(x=>x.Id,_=>new List<string>(),StringComparer.Ordinal);
        foreach(var (from,to) in n.Ducts.Where(x=>openings[x.Id]>0).Select(x=>(x.From,x.To))
             .Concat(n.Fans.Select(x=>(x.From,x.To))))
        { active[from].Add(to);active[to].Add(from); }
        var pressureReach=new HashSet<string>(StringComparer.Ordinal);
        var pressureQueue=new Queue<string>();
        pressureQueue.Enqueue(n.Nodes.Single(x=>x.Kind==NodeKind.OutsideReference).Id);
        while(pressureQueue.Count>0)
        {
            var next=pressureQueue.Dequeue();
            if(!pressureReach.Add(next))continue;
            foreach(var a in active[next])if(!pressureReach.Contains(a))pressureQueue.Enqueue(a);
        }
        Hold(pressureReach.Count==n.Nodes.Count,"closed damper creates undetermined pressure island");
        var free=n.Nodes.Where(x=>x.Kind!=NodeKind.OutsideReference).Select(x=>x.Id).ToArray();
        var ix=free.Select((id,i)=>(id,i)).ToDictionary(x=>x.id,x=>x.i,StringComparer.Ordinal);
        var absolute=new double[free.Length];
        // Resistances in Pa/(m3/s)^2, fluxes in m3/s. Signed passive
        // flow opposes pressure difference; active fan flow has a check valve.
        (double q,double derivative,double rise) Edge(string from,string to,double r,double p0,double k,bool oneWay)
        {
            var dp=(ix.TryGetValue(from,out var a)?absolute[a]:0)-
                   (ix.TryGetValue(to,out var b)?absolute[b]:0);
            var drive=p0+dp;
            if(oneWay && drive<=0)return (0,0,0);
            var coeff=r+k;
            var q=Math.Sign(drive)*Math.Sqrt(Math.Abs(drive)/coeff);
            var derivative=0.5/Math.Sqrt(coeff*Math.Max(Math.Abs(drive),1e-10));
            var rise=oneWay?p0-k*q*q:0;
            return (q,derivative,rise);
        }
        (double[] residual,double[,] jacobian,IReadOnlyList<PathReceipt> receipts) Evaluate()
        {
            var residual=new double[free.Length];var jacobian=new double[free.Length,free.Length];
            var results=new List<PathReceipt>(n.Ducts.Count+n.Fans.Count);
            void Accumulate(string id,string from,string to,double q,double dq,double rise,double electric,string evidence)
            {
                var pa=ix.TryGetValue(from,out var a)?absolute[a]:0;
                var pb=ix.TryGetValue(to,out var b)?absolute[b]:0;
                results.Add(new PathReceipt(id,from,to,q*3600,pa,pb,rise,electric,evidence));
                if(ix.TryGetValue(from,out a))
                {
                    residual[a]-=q;jacobian[a,a]-=dq;
                    if(ix.TryGetValue(to,out b))jacobian[a,b]+=dq;
                }
                if(ix.TryGetValue(to,out b))
                {
                    residual[b]+=q;jacobian[b,b]-=dq;
                    if(ix.TryGetValue(from,out a))jacobian[b,a]+=dq;
                }
            }
            foreach(var e in n.Ducts)
            {
                var opening=openings[e.Id];
                if(opening==0)
                {
                    Accumulate(e.Id,e.From,e.To,0,0,0,0,e.Evidence);
                    continue;
                }
                var (q,dq,_)=Edge(e.From,e.To,e.ResistancePaPerM3sSquared/(opening*opening),0,0,false);
                Accumulate(e.Id,e.From,e.To,q,dq,0,0,e.Evidence);
            }
            foreach(var fan in n.Fans)
            {
                var speed=fan.Id==n.SupplyFanId?supplySpeed:extractSpeed;
                var p0=fan.PressureAtFullSpeedPa*speed*speed;
                var k=fan.QuadraticFanCoefficientPaPerM3sSquared;
                var (q,dq,rise)=Edge(fan.From,fan.To,fan.InternalResistancePaPerM3sSquared,p0,k,true);
                var electric=rise*q*demand.DurationHours/(1000*fan.TotalEfficiency);
                Accumulate(fan.Id,fan.From,fan.To,q,dq,rise,electric,fan.Evidence);
            }
            return (residual,jacobian,new ReadOnlyCollection<PathReceipt>(results));
        }
        static double Norm(double[] v) => v.Length==0?0:v.Max(x=>Math.Abs(x));
        var tolerance=demand.MaximumContinuityResidualM3H is double requested
            ? requested/3600 : 1e-8;
        Hold(double.IsFinite(tolerance)&&tolerance>0&&tolerance<=1e-8,"invalid requested pressure-root continuity precision");
        var accepted=false;
        for(var iteration=0;iteration<200;iteration++)
        {
            var (r,j,_)=Evaluate();var size=Norm(r);
            if(size<=tolerance){accepted=true;break;} // default <=0.000036 m3/h
            // Add a small diagonal regularizer to handle temporarily closed
            // check-valve/isolated branches; it is not an extra physical flow.
            for(var d=0;d<free.Length;d++)j[d,d]-=1e-12;
            var change=LinearSolve(j,r.Select(x=>-x).ToArray());
            var backup=(double[])absolute.Clone();var found=false;
            for(var scale=1d;scale>=1d/65536;scale*=.5)
            {
                for(var a=0;a<absolute.Length;a++)absolute[a]=backup[a]+scale*change[a];
                if(absolute.All(double.IsFinite)&&Norm(Evaluate().residual)<size)
                {found=true;break;}
            }
            if(!found)
            {
                Array.Copy(backup,absolute,absolute.Length);
                break;
            }
        }
        Hold(accepted,"pressure network cannot converge to a unique mass-balanced solution");
        var (residuals,_,paths)=Evaluate();
        var byId=paths.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        foreach(var fan in n.Fans)
        {
            var q=byId[fan.Id];
            var speed=fan.Id==n.SupplyFanId?supplySpeed:extractSpeed;
            Hold(q.VolumeM3H>=0&&q.VolumeM3H<=fan.MaxFlowM3H*speed+1e-5,
                "fan actual flow outside speed-scaled design/curve envelope: "+fan.Id);
            Hold(q.PressureRisePa>=0&&double.IsFinite(q.ElectricKwh),"nonphysical fan working point");
        }
        foreach(var node in n.Nodes.Where(x=>x.Kind==NodeKind.Zone))
        {
            var actual=paths.Where(x=>x.To==node.Id).Sum(x=>x.VolumeM3H)-
                       paths.Where(x=>x.From==node.Id).Sum(x=>x.VolumeM3H);
            Hold(Math.Abs(actual)<0.0001,"zone dry-air continuity failed: "+node.Id);
        }
        var supply=byId[n.SupplyFanId].VolumeM3H;
        var extract=n.Nodes.Where(x=>x.Kind==NodeKind.Zone).Sum(node=>
            paths.Where(path=>path.From==node.Id && n.Ducts.Any(d=>d.Id==path.Id && d.Kind==PathKind.Return))
                 .Sum(path=>Math.Max(0,path.VolumeM3H)));
        var outdoor=byId[n.OutsideIntakeDuctId].VolumeM3H;
        var recirc=byId[n.RecirculationDuctId].VolumeM3H;
        var exhaust=paths.Where(x=>n.Ducts.Any(d=>d.Id==x.Id&&d.Kind==PathKind.Exhaust)).Sum(x=>x.VolumeM3H);
        Hold(supply>0&&extract>0&&outdoor>=-1e-4&&recirc>=-1e-4&&exhaust>=-1e-4,
            "AHU intake/recirculation/exhaust direction or flow is nonphysical");
        Hold(Math.Abs((outdoor+recirc)-supply)<=.0001&&
             Math.Abs((exhaust+recirc)-extract)<=.0001,
            "shared AHU mixing/mass balance not closed");
        var maximum=residuals.Length==0?0:residuals.Max(x=>Math.Abs(x))*3600;
        return new Result(n.AhuId,demand.Scenario,demand.Hour,supply,extract,outdoor,recirc,exhaust,
            byId[n.SupplyFanId].ElectricKwh,byId[n.ExtractFanId].ElectricKwh,
            supplySpeed,extractSpeed,new ReadOnlyDictionary<string,double>(
                free.Select((id,i)=>(id,p: absolute[i])).ToDictionary(x=>x.id,x=>x.p,StringComparer.Ordinal)),
            paths,maximum,
            "PHYSICAL_PRESSURE_GRAPH_SOLVED; FAN_DEVICE_ENERGY_ONCE; H5057_H5050_POSTING_HOLD");
    }

    /// <summary>Automatic speed/outdoor fraction dispatch. Quadratic passive
    /// resistance and speed-squared fan pressure obey the fan affinity laws:
    /// Q(speed)=Q(max)*(speed/max) at the same damper settings. We exploit
    /// this physical homogeneity to avoid expensive nested hourly pressure
    /// solves. Source-backed individual zone minimum flows are validated,
    /// never invented as actual terminal flows. No independent temperature
    /// or ISO52016 state is synthesized here.</summary>
    public static Result Dispatch(FrozenNetwork n,Demand demand)
    {
        Validate(n);ArgumentNullException.ThrowIfNull(demand);
        var s=n.Fans.Single(x=>x.Id==n.SupplyFanId);
        var e=n.Fans.Single(x=>x.Id==n.ExtractFanId);
        var min=Math.Max(s.MinSpeedFraction,e.MinSpeedFraction);
        var max=Math.Min(s.MaxSpeedFraction,e.MaxSpeedFraction);
        Hold(min<=max,"joint speed operating envelope empty");
        var original=demand.OpeningOverrides ?? new Dictionary<string,double>();
        var opening=n.Ducts.Single(x=>x.Id==n.RecirculationDuctId).DesignOpening;
        if(original.TryGetValue(n.RecirculationDuctId,out var specified))opening=specified;
        Result Run(double speed,double value)
        {
            var setting=original.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            setting[n.RecirculationDuctId]=value;
            return Solve(n,demand,speed,speed,setting);
        }
        var atMax=Run(max,opening);
        if(atMax.OutdoorFraction+1e-7<demand.RequiredOutdoorFraction)
        {
            var zero=Run(max,0);
            Hold(zero.OutdoorFraction+1e-7>=demand.RequiredOutdoorFraction,
                "outside-air command infeasible even with recirculation closed");
            double low=0,high=opening;
            opening=low;
            atMax=zero;
            for(var i=0;i<30;i++)
            {
                var mid=(low+high)/2;
                var test=Run(max,mid);
                if(test.OutdoorFraction>=demand.RequiredOutdoorFraction)
                {low=mid;opening=mid;atMax=test;}
                else high=mid;
            }
        }
        double TerminalFlow(Result result, Node zone) => result.Paths.Where(x=>x.To==zone.Id&&n.Ducts.Any(d=>
            d.Id==x.Id&&d.Kind==PathKind.TerminalVav)).Sum(x=>Math.Max(0,x.VolumeM3H));
        var zones=n.Nodes.Where(x=>x.Kind==NodeKind.Zone).ToArray();
        // Reuse the full-speed root to choose a feasible common fan speed. A
        // recirculation correction must recompute the speed at that opening.
        Result AtOpening(Result maximum,double value,bool checkCapacity)
        {
            var ratio=demand.RequiredTotalSupplyM3H/maximum.SupplyM3H;
            foreach(var zone in zones)
            {
                var physical=TerminalFlow(maximum,zone);
                var required=demand.ZoneMinimumSupplyM3H[zone.ZoneId!];
                Hold(physical>0||required==0,"missing flow to required zone: "+zone.ZoneId);
                if(required>0)ratio=Math.Max(ratio,required/physical);
            }
            if(checkCapacity)Hold(ratio<=1+1e-8,"design capacity or zone minimum supply infeasible");
            return Run(Math.Clamp(max*ratio,min,max),value);
        }
        double AcceptedOutdoorFraction(Result actual)
        {
            // Stage G/I closes outdoor fraction on the executed terminal mass
            // sum, not the fan path alone. Both representations must agree at
            // the existing controller acceptance tolerance (1e-9).
            var terminal=zones.Sum(zone=>TerminalFlow(actual,zone));
            Hold(terminal>0,"missing terminal supply for outdoor fraction");
            return Math.Min(actual.OutdoorFraction,actual.OutdoorIntakeM3H/terminal);
        }
        var dispatched=AtOpening(atMax,opening,true);
        if(AcceptedOutdoorFraction(dispatched)+1e-9<demand.RequiredOutdoorFraction)
        {
            // Affinity scaling preserves the analytic fraction, but a finite
            // pressure-root residual can move a near-boundary fraction below
            // the stricter downstream controller limit at reduced speed.
            // Re-bracket using actual terminal flow at the operating speed.
            double low=0,high=opening;
            var zero=AtOpening(Run(max,0),0,false);
            Hold(AcceptedOutdoorFraction(zero)+1e-9>=demand.RequiredOutdoorFraction,
                "outside-air command infeasible at executed terminal flow");
            dispatched=zero;
            for(var i=0;i<30;i++)
            {
                var mid=(low+high)/2;
                var test=AtOpening(Run(max,mid),mid,false);
                if(AcceptedOutdoorFraction(test)>=demand.RequiredOutdoorFraction)
                {low=mid;dispatched=test;}
                else high=mid;
            }
        }
        // Closure checks use the actual operating point rather than predicted
        // targets; fail closed for capacity, pressure or CO2 requirements.
        Hold(dispatched.SupplyM3H+1e-3>=demand.RequiredTotalSupplyM3H&&
             dispatched.OutdoorFraction+1e-6>=demand.RequiredOutdoorFraction&&
             AcceptedOutdoorFraction(dispatched)+1e-9>=demand.RequiredOutdoorFraction,
             "regulated AHU did not execute the supply/outdoor command");
        foreach(var zone in n.Nodes.Where(x=>x.Kind==NodeKind.Zone))
        {
            var physical=dispatched.Paths.Where(x=>x.To==zone.Id&&n.Ducts.Any(d=>
                d.Id==x.Id&&d.Kind==PathKind.TerminalVav)).Sum(x=>Math.Max(0,x.VolumeM3H));
            Hold(physical+1e-3>=demand.ZoneMinimumSupplyM3H[zone.ZoneId!],
                "zone terminal supply requirement unmet: "+zone.ZoneId);
        }
        return dispatched;
    }

    /// <summary>H5057-1 §7.1.1, Table 2, eq. (36)-(37): constant-volume
    /// design-flow simplified electricity with an APPLICABLE fixed SFP.
    /// For variable-volume VAV operation use §7.2.3 instead; this method
    /// is NOT a generic replacement for the physical hourly fan curve.
    /// An external owner must ensure this calculation replaces, never adds to,
    /// physical fan electricity for the same device.</summary>
    public static double NormativeSfpElectricKwh(double designSupplyM3H,double designExtractM3H,
        double supplySfpWsPerM3,double extractSfpWsPerM3,double durationHours)
    {
        foreach(var (v,name) in new[]{(designSupplyM3H,"supply"),(designExtractM3H,"extract"),
                     (supplySfpWsPerM3,"supply SFP"),(extractSfpWsPerM3,"extract SFP")})
            CheckNonnegative(v,name);
        CheckPositive(durationHours,"duration");
        return (designSupplyM3H*supplySfpWsPerM3+designExtractM3H*extractSfpWsPerM3)*durationHours/3_600_000d;
    }

    private static double[] LinearSolve(double[,] matrix,double[] rhs)
    {
        var n=rhs.Length;
        var a=(double[,])matrix.Clone();var b=(double[])rhs.Clone();
        for(var k=0;k<n;k++)
        {
            var pivot=k;
            for(var i=k+1;i<n;i++)if(Math.Abs(a[i,k])>Math.Abs(a[pivot,k]))pivot=i;
            Hold(Math.Abs(a[pivot,k])>1e-16,"singular pressure graph Jacobian");
            if(pivot!=k)
            {
                for(int j=k;j<n;j++)(a[k,j],a[pivot,j])=(a[pivot,j],a[k,j]);
                (b[k],b[pivot])=(b[pivot],b[k]);
            }
            for(var i=k+1;i<n;i++)
            {
                var factor=a[i,k]/a[k,k];
                for(var j=k+1;j<n;j++)a[i,j]-=factor*a[k,j];
                b[i]-=factor*b[k];
            }
        }
        var x=new double[n];
        for(var i=n-1;i>=0;i--)
        {
            var v=b[i];for(var j=i+1;j<n;j++)v-=a[i,j]*x[j];
            x[i]=v/a[i,i];
        }
        return x;
    }
}
