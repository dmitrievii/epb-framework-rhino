using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using IVANCALC.Epb.Iso52016;
using Graph=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
using Inputs=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs;
using Dist=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime;
using Store=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageResearchHour;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Static equipment passports and explicit time-varying sources. No inferred pump, pipe or tank defaults.</summary>
public static class HydronicMaterializer
{
    public sealed record Pipe(string Id,double LengthMetres,double LinearUaWPerMK,Dist.Ambient Ambient,string Evidence);
    public sealed record Distribution(Pipe Supply,Pipe Return,Dist.Pump Pump,double MinimumGeneratorCelsius,double MaximumGeneratorCelsius,bool ColdPipesProtected,string Evidence);
    public sealed record Circuit(string Id,double MinSupply,double MaxSupply,bool Mixer,bool ColdHeaderProtected,string Evidence,Distribution? Distribution=null,GeneratorSupplyMethod? Method=null,int Priority=0);
    public sealed record Terminal(string TemplateId,string Evidence,double? Exponent=null,double? DewMargin=null,double AvailableFraction=1,double Duty=1);
    public sealed record Tank(string Id,double ChargeOutletCelsius,H5.Ambient Ambient,double ConvectiveFraction,string Evidence,double? PrimaryKgPerHour=null,IReadOnlyList<SubhourCoupler.BranchLimit>? Branches=null,Store.FlowSchedule? SequentialFlow=null,int Priority=0);
    public sealed record DhwProfile(string TankId,IReadOnlyList<double> LitresByLocalHour,double ColdCelsius,double TapCelsius,string Evidence);
    public sealed record Hour(int LocalHour,IReadOnlyList<double> StepHours,IReadOnlyDictionary<string,double>? DewPoints=null,IReadOnlyDictionary<string,double>? ExternalChargeKw=null);
    public sealed record Passport(double WaterCapacityKwhM3K,string FluidEvidence,IReadOnlyList<Circuit> Circuits,IReadOnlyList<Terminal> Terminals,IReadOnlyList<Tank> Tanks,IReadOnlyList<DhwProfile> Dhw,H5.Execution Mode);
    public sealed record Source(string EquipmentId,string Parameter,string Evidence);
    public sealed record Prepared(Graph.Contracts Contracts,IReadOnlyDictionary<string,double> StorageFractions,IReadOnlyList<Source> Sources);
    private static void Need(bool ok,string msg){if(!ok)throw new InvalidOperationException("R7H6D3B-HOLD: "+msg);}
    private static bool Fin(double d)=>double.IsFinite(d);
    private static bool Evidence(string s)=>!string.IsNullOrWhiteSpace(s);
    private static void Exact(IEnumerable<string> given,IEnumerable<string> expected,string label){var g=given.OrderBy(x=>x,StringComparer.Ordinal).ToArray();var e=expected.OrderBy(x=>x,StringComparer.Ordinal).ToArray();Need(g.SequenceEqual(e)&&g.Distinct(StringComparer.Ordinal).Count()==g.Length,"Missing, duplicate or foreign "+label);}
    private static string Text(EquipmentAdmission.Setting s)=>JsonSerializer.Deserialize<string>(s.Value)??throw new InvalidOperationException("R7H6D3B-HOLD: missing setting value");
    internal static bool IsTerminalScalar(string key)=>key is "HeatingEmitterExponent" or "CoolingEmitterExponent" or "HeatingEmitterConvective" or "CoolingEmitterConvective";
    internal static bool TerminalScalarMatches(EquipmentAdmission.Setting s,MultiEmitterAuthoring.Graph graph)
    {
        if(!IsTerminalScalar(s.Key))return false;
        var service=s.Key.StartsWith("Heating",StringComparison.Ordinal)?"Heating":"Cooling";
        var terminals=graph.Terminals.Where(t=>t.SetId==s.SetId&&t.Service==service).ToArray();
        double? value;
        try {value=JsonSerializer.Deserialize<double?>(s.Value);}catch(JsonException){return false;}
        return value is double v&&double.IsFinite(v)&&terminals.Length>0&&terminals.All(t=>
        {
            var actual=s.Key.EndsWith("Exponent",StringComparison.Ordinal)?t.Exponent:t.ConvectiveFraction;
            return actual is double a&&double.IsFinite(a)&&Math.Abs(a-v)<1e-9;
        });
    }
    public static Prepared Materialize(EawZoneAssignmentPlan plan,string modelId,IReadOnlyList<Iso52016HourlySolverInput> zones,Passport passport,IReadOnlyList<Hour> hours,bool ratedPowerAllocation=false,IReadOnlyDictionary<string,double>? explicitWeights=null,IReadOnlySet<string>? exclusiveCoilCircuits=null)
    {
        var graph=Graph.Resolve(plan,modelId,ratedPowerAllocation,explicitWeights,exclusiveCoilCircuits);var snap=plan.EquipmentAdmissionSnapshot!;var authored=snap.AuthoredGraph!;var tanks=snap.Storage?.Units??[];
        Need(Fin(passport.WaterCapacityKwhM3K)&&passport.WaterCapacityKwhM3K>0&&Evidence(passport.FluidEvidence)&&Enum.IsDefined(passport.Mode),"Explicit fluid and execution source required");
        Exact(passport.Circuits.Select(c=>c.Id),authored.Circuits.Select(c=>c.Id),"circuit passports");Exact(passport.Terminals.Select(t=>t.TemplateId),graph.Terminals.Select(t=>t.TemplateId).Distinct(),"terminal passports");Exact(passport.Tanks.Select(t=>t.Id),tanks.Select(t=>t.Id),"tank passports");Exact(passport.Dhw.Select(t=>t.TankId),tanks.Where(t=>t.Kind==StorageKind.DhwCylinder).Select(t=>t.Id),"DHW profiles");
        var sources=new List<Source>{new("Fluid","Volumetric heat capacity",passport.FluidEvidence)};var consumed=new HashSet<EquipmentAdmission.Setting>();
        void S(string id,string param,string evidence){Need(Evidence(evidence),"Missing evidence: "+id+"/"+param);sources.Add(new(id,param,evidence));}
        foreach(var g in snap.Plants.SelectMany(p=>p.Plant.Generators)){if(g.HeatingPerformance is {} h)S(g.Id,"Heating/DHW performance",h.Evidence);if(g.CoolingPerformance is {} c)S(g.Id,"Cooling performance",c.Evidence);}
        var equipment=HydronicEquipmentContracts.Bind(graph.ResolvedModel,authored,snap.AuthoredProjection!.Instances,passport.Circuits);
        var policies=new List<Inputs.CircuitBoundary>();
        foreach(var boundCircuit in equipment)
        {
            var c=boundCircuit.Circuit;var p=boundCircuit.Passport;S(c.Id,"Safety envelope and hydraulic connection",p.Evidence);Need(Fin(p.MinSupply)&&Fin(p.MaxSupply)&&p.MinSupply<=p.MaxSupply,"Invalid supply envelope");
            var sets=authored.Terminals.Where(t=>t.CircuitId==c.Id).Select(t=>t.SetId).Distinct().ToArray();
            var settings=snap.UnexecutedSettings.Where(s=>sets.Contains(s.SetId)&&s.Key.StartsWith(c.Service,StringComparison.Ordinal)).ToArray();
            var controls=settings.Where(s=>s.Key==c.Service+"SupplyControl").ToArray();var choices=controls.Select(Text).Distinct().ToArray();Need(choices.Length<=1,"Conflicting supply controls on shared circuit "+c.Id);
            var method=choices.SingleOrDefault() switch {"FIXED" or "FIXED_DEWPOINT_LIMIT"=>GeneratorSupplyMethod.Fixed,"WEATHER_COMPENSATED" or "OUTDOOR_ADAPTIVE"=>GeneratorSupplyMethod.WeatherCompensated,null=>p.Method??(c.SupplyCurve is {Length:>0}?GeneratorSupplyMethod.WeatherCompensated:GeneratorSupplyMethod.Fixed),_=>throw new InvalidOperationException("R7H6D3B-HOLD: unsupported supply control")};
            Need(p.Method is null||p.Method==method,"Conflicting passport and authored supply method");Need(method!=GeneratorSupplyMethod.WeatherCompensated||c.SupplyCurve is {Length:>0},"Weather control requires circuit curve");
            foreach(var curve in snap.Curves.Where(x=>sets.Contains(x.SetId)&&x.Service==c.Service)){Need(method==GeneratorSupplyMethod.WeatherCompensated&&c.SupplyCurve is not null&&TemperatureCurveAuthoring.Validate(curve.Points,c.Service=="Heating").SequenceEqual(c.SupplyCurve),"Conflicting System Set and circuit curve");}
            foreach(var x in controls)consumed.Add(x);S(c.Id,"Supply method",controls.Length>0?"Assignment Plan:"+string.Join(",",controls.Select(x=>x.SetId+":"+x.Value)):"Authored circuit design/curve or explicit passport method");
            foreach(var x in settings.Where(x=>x.Key==c.Service+"FlowDesign"||x.Key==c.Service+"ReturnDesign")){Need(Math.Abs(JsonSerializer.Deserialize<double>(x.Value)-(x.Key.EndsWith("FlowDesign")?c.Supply:c.Return))<1e-9,"Conflicting design temperature "+c.Id);consumed.Add(x);S(c.Id,x.Key,"Assignment Plan:"+x.SetId);}
            Dist.Boundary? d=null;
            if(p.Distribution is {} v)
            {
                S(v.Pump.Id,"Pump operating point; circuit "+c.Id,v.Evidence);Dist.Pipe PipeOf(Pipe x){S(x.Id,"Length and linear UA",x.Evidence);Need(Fin(x.LengthMetres)&&x.LengthMetres>=0&&Fin(x.LinearUaWPerMK)&&x.LinearUaWPerMK>=0&&Fin(x.LengthMetres*x.LinearUaWPerMK),"Invalid pipe length/linear UA");return new(x.Id,x.LengthMetres*x.LinearUaWPerMK,x.Ambient);}
                d=new(PipeOf(v.Supply),PipeOf(v.Return),v.Pump,v.MinimumGeneratorCelsius,v.MaximumGeneratorCelsius,v.ColdPipesProtected);
                Dist.Validate(Dist.Resolve(d,zones.ToDictionary(z=>z.Zone.ZoneId,z=>z.InitialStateTemperatureCelsius)));
            }
            foreach(var x in settings.Where(x=>x.Key==c.Service+"PumpControl")){Need(d is not null&&Text(x)=="VARIABLE_FLOW","Constant-flow or unsupported pump control not admitted");consumed.Add(x);S(c.Id,x.Key,"Assignment Plan:"+x.SetId);}
            policies.Add(new(c.Id,method,p.MinSupply,p.MaxSupply,p.Mixer,p.ColdHeaderProtected,p.Priority){Distribution=d});
        }
        // Scalar UI declarations can be acknowledged only if already represented by
        // every physical terminal in that System Set/service. Never replace a template
        // silently, and never consume control settings that have no runtime operator.
        foreach(var setting in snap.UnexecutedSettings.Where(x=>IsTerminalScalar(x.Key)))
        {
            Need(TerminalScalarMatches(setting,authored),"Conflicting or unowned terminal scalar: "+setting.SetId+":"+setting.Key);
            consumed.Add(setting);S(setting.SetId,setting.Key,"Assignment Plan: reconciled against physical terminal definitions");
        }
        var pending=snap.UnexecutedSettings.Where(x=>!consumed.Contains(x)).Select(x=>x.SetId+":"+x.Key).ToArray();Need(pending.Length==0,"Active unmaterialized settings: "+string.Join(", ",pending));
        Need(snap.Curves.All(x=>authored.Circuits.Any(c=>c.Service==x.Service&&authored.Terminals.Any(t=>t.CircuitId==c.Id&&t.SetId==x.SetId))),"Unowned supply curve");
        var physics=passport.Terminals.Select(p=>{var t=authored.Terminals.Single(x=>x.Id==p.TemplateId);S(t.Id,"Emitter rating and reference temperatures","Assignment Plan:"+t.Id);S(t.Id,"Operating parameters",p.Evidence);Need(t.Algorithm=="ON_OFF"&&t.SetpointMode=="ZONE","Independent P/PI or absolute terminal controller not admitted");Need(t.Exponent.HasValue||p.Exponent is >0,"Missing emitter exponent");Need(t.Service!="Cooling"||p.DewMargin is >=0,"Explicit cooling safety margin required");return new Graph.TerminalPhysics(t.Id,p.AvailableFraction,p.Duty,p.Exponent,p.DewMargin);}).ToArray();
        foreach(var t in tanks){var p=passport.Tanks.Single(x=>x.Id==t.Id);S(t.Id,"Storage rating, inventory and hysteresis",t.Evidence);S(t.Id,"Charging outlet and hydraulics",p.Evidence);S(t.Id,"Ambient destination",p.Ambient.Evidence);Need(p.Ambient.StorageId==t.Id&&Fin(p.ChargeOutletCelsius)&&Fin(p.ConvectiveFraction)&&p.ConvectiveFraction>=0&&p.ConvectiveFraction<=1,"Invalid tank passport");Need(t.Kind is StorageKind.HeatingBuffer or StorageKind.CoolingBuffer or StorageKind.DhwCylinder,"Unsupported storage kind");Need(passport.Mode!=H5.Execution.SimultaneousFourPort||t.HydraulicTopology==StorageHydraulicTopology.FourPortBuffer,"Simultaneous path requires four-port buffers");Need(passport.Mode==H5.Execution.SimultaneousFourPort?p.PrimaryKgPerHour.HasValue&&p.Branches is not null&&p.SequentialFlow is null:p.PrimaryKgPerHour is null&&p.Branches is null,"Ambiguous or incomplete storage hydraulics");}
        foreach(var d in passport.Dhw){S(d.TankId,"DHW local-hour draw profile",d.Evidence);Need(d.LitresByLocalHour.Count==24&&d.LitresByLocalHour.All(v=>Fin(v)&&v>=0)&&Fin(d.ColdCelsius)&&Fin(d.TapCelsius)&&d.TapCelsius>d.ColdCelsius,"Invalid DHW profile");}
        Need(hours.Count>0,"Empty calendar");var cal=new List<IReadOnlyList<Graph.StepPolicy>>();
        foreach(var hour in hours){Need(hour.LocalHour is >=0 and <=23&&hour.StepHours.Count>0&&hour.StepHours.All(x=>Fin(x)&&x>0)&&Math.Abs(hour.StepHours.Sum()-1)<1e-10,"Invalid local hour or substeps");var external=tanks.Where(t=>t.ChargeControl==StorageChargeControl.ExternalRequest).Select(t=>t.Id);Exact(hour.ExternalChargeKw?.Keys??Enumerable.Empty<string>(),external,"external charge requests");Need(hour.ExternalChargeKw is null||hour.ExternalChargeKw.Values.All(x=>Fin(x)&&x>=0),"Invalid external charge power");
            var steps=new List<Graph.StepPolicy>();foreach(var dt in hour.StepHours){var cs=passport.Tanks.Select(t=>new H5.Control(t.Id,t.ChargeOutletCelsius,hour.ExternalChargeKw is not null&&hour.ExternalChargeKw.TryGetValue(t.Id,out var q)?q:null,t.Priority,t.PrimaryKgPerHour,t.Branches,t.SequentialFlow)).ToArray();var draws=passport.Dhw.Select(d=>new StorageCoupler.DhwDraw(d.TankId,d.LitresByLocalHour[hour.LocalHour]*dt,d.ColdCelsius,d.TapCelsius)).ToArray();steps.Add(new(dt,policies,cs,passport.Tanks.Select(t=>t.Ambient).ToArray(),passport.Mode,hour.DewPoints,draws));}cal.Add(steps.AsReadOnly());}
        var bound=graph with {PendingSettings=Array.Empty<string>(),Fingerprint=EawFingerprint.Of(new{graph.Fingerprint,passport,hours})};
        return new(Graph.MaterializeResolved(plan,bound,zones,cal,passport.WaterCapacityKwhM3K,physics,exclusiveCoilCircuits),passport.Tanks.ToDictionary(t=>t.Id,t=>t.ConvectiveFraction,StringComparer.Ordinal),sources.AsReadOnly());
    }
    public static CoupledHourlySolver.Result Calculate(EawZoneAssignmentPlan plan,string modelId,IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> walls,Passport passport,IReadOnlyList<Hour> hours,bool ratedPowerAllocation=false,IReadOnlyDictionary<string,double>? explicitWeights=null)
    {var p=Materialize(plan,modelId,zones,passport,hours,ratedPowerAllocation,explicitWeights);var c=p.Contracts;var s=Graph.Bind(plan.EquipmentAdmissionSnapshot!,c.Graph);return CoupledHourlySolver.Calculate(s,H5.Initialize(s),c.Zones,walls,c.Schedules,c.Weights,p.StorageFractions);}
}
