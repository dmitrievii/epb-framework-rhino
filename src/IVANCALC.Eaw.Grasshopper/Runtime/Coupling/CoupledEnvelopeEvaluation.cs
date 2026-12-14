using IVANCALC.Epb.Core;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using Ivancalc.Epb.En15193;
using Matrix=IVANCALC.Epb.Iso52016.Iso52016UnifiedMultizoneMatrix;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;
public static class CoupledEnvelopeEvaluation
{
    public sealed record ZonePlan(string ZoneId,Iso52016Part3AdaptiveControlPlan Plan);
    public sealed record Configuration(IReadOnlyList<ZonePlan> Zones,IReadOnlyList<string> CoupledLightingCircuitIds,string SourceId);
    public sealed record Receipt(int Hour,string ZoneId,Iso52016Part3HourlyControlTrace Control,IReadOnlyDictionary<string,Iso52016HourlyTransparentState> States,double SolarWatts);
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("D2C-HOLD: "+message);}
    internal sealed class Run : Matrix.IEnvelopeControl
    {
        private readonly Dictionary<string,Iso52016HourlySolverInput> zones;
        private readonly Dictionary<string,Iso52016Part3InteractiveController> controllers=new(StringComparer.Ordinal);
        private readonly Dictionary<string,Iso52016Part3AdaptiveControlPlan> plans;
        private readonly Dictionary<string,BuildingLightingRuntime.Circuit> coupled=new(StringComparer.Ordinal);
        private readonly Dictionary<string,bool> previousOn=new(StringComparer.Ordinal);
        private readonly BuildingLightingRuntime.Prepared? prepared;
        private readonly BuildingLightingRuntime.Configuration? lighting;
        private Matrix.EnvelopeHour? pending;
        private IReadOnlyList<BuildingLightingRuntime.Receipt>? pendingLights;
        public string Fingerprint {get;}
        public string? LightingFingerprint=>prepared is null?null:Fingerprint+":"+prepared.Fingerprint;
        public AcceptedReceiptBuffer<Receipt> Accepted {get;}
        public AcceptedReceiptBuffer<IReadOnlyList<BuildingLightingRuntime.Receipt>> AcceptedLighting {get;}
        private int next;
        public Run(Configuration cfg,IReadOnlyList<Iso52016HourlySolverInput> input,BuildingLightingRuntime.Configuration? lighting,AcceptedEvidenceArchive? archive=null)
        {
            Accepted=new(archive);AcceptedLighting=new(archive);
            this.lighting=lighting;zones=input.ToDictionary(z=>z.Zone.ZoneId,StringComparer.Ordinal);
            Require(cfg.Zones.Count>0&&cfg.SourceId.StartsWith("MODEL:",StringComparison.Ordinal)&&cfg.SourceId.Length>6,"Explicit envelope source required");
            foreach(var p in cfg.Zones.OrderBy(p=>p.ZoneId,StringComparer.Ordinal))
            {
                Require(zones.ContainsKey(p.ZoneId)&&!controllers.ContainsKey(p.ZoneId),"Duplicate or unknown envelope zone");
                var z=zones[p.ZoneId];
                Require(p.Plan.Settings.ElementModel==Iso52016Part3AdaptiveElementModel.Simplified,"Only simplified envelope states qualified");
                Require(p.Plan.StateCatalog.ElementIds.All(id=>z.DynamicTransparentStatesByElementId?.ContainsKey(id)!=true),"Competing prepared optical states");
                p.Plan.ValidateFor(z);
                var c=new Iso52016Part3InteractiveController(p.Plan);c.BeginSimulation(z);controllers.Add(p.ZoneId,c);
                foreach(var signal in p.Plan.ControlSignals)Require(signal.DaylightMode!="AUTO","Shading DAYL feedback must be explicitly materialized; final lighting lux is not a pre-control sensor");
            }
            plans=cfg.Zones.ToDictionary(p=>p.ZoneId,p=>p.Plan,StringComparer.Ordinal);
            Require(cfg.CoupledLightingCircuitIds.Distinct(StringComparer.Ordinal).Count()==cfg.CoupledLightingCircuitIds.Count,"Duplicate lighting coupling");
            var bound=cfg.CoupledLightingCircuitIds.ToHashSet(StringComparer.Ordinal);
            if(lighting is not null)
            {
                var modified=lighting.Circuits.Select(c=>{
                    Require(c.Hours.Count>0,"Empty lighting circuit");var id=c.Hours[0].Input.CircuitId;
                    if(!bound.Contains(id))return c;
                    var zone=c.Hours[0].Input.ZoneId;var cal=c.Control?.DeskIlluminanceModel;
                    Require(cal is not null&&plans.TryGetValue(zone,out var p)&&p.StateCatalog.ElementIds.Contains(cal.TransparentElementId),"Coupled lighting must own a modeled adaptive window");
                    Require(c.Hours.All(e=>e.DeskDaylightLux is null&&e.DaylightSourceId is null),"Competing desk illuminance source");
                    Require(coupled.TryAdd(id,c),"Duplicate coupled circuit");previousOn.Add(id,c.InitialOn);
                    return c with {Hours=c.Hours.Select(e=>e with {DeskDaylightLux=0,DaylightSourceId="MODEL:D2C-VALIDATION"}).ToArray()};
                }).ToArray();
                prepared=BuildingLightingRuntime.Prepare(lighting with {Circuits=modified},input);
            }
            Require(bound.SetEquals(coupled.Keys),"Missing bound lighting circuit");
            Fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {cfg.SourceId,plans=cfg.Zones.OrderBy(p=>p.ZoneId,StringComparer.Ordinal).Select(p=>new {p.ZoneId,p.Plan.Settings,p.Plan.ControlSignals,p.Plan.InitialPreviousStateNumber,p.Plan.InitialPreviousRadiationMode,bindings=p.Plan.StateCatalog.Bindings}),bound=bound.OrderBy(x=>x,StringComparer.Ordinal),windows=input.Select(z=>new {z.Zone.ZoneId,Elements=z.Elements.Where(e=>e.Kind==Iso52016ElementKind.TransparentExterior),z.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre})})));
        }
        public Matrix.EnvelopeHour Resolve(int hour,IReadOnlyDictionary<string,Iso52016HourlyControlObservation> provisional)
        {
        using var phase=CoupledHourlyPerformance.Measure("envelope_and_daylight_control");
            Require(hour==next&&pending is null,"Duplicate envelope trial");
            var rows=new Dictionary<string,IReadOnlyDictionary<string,Iso52016HourlyTransparentState>>(StringComparer.Ordinal);
            foreach(var (id,c) in controllers)
            {
                var states=c.ResolveStates(provisional[id]);var trace=c.Trace[^1];var plan=plans[id];
                var number=trace.ReferenceDecision?.StateNumber??plan.Settings.PassiveStateNumber;var ext=trace.ReferenceDecision?.StateExtensionNumber??plan.Settings.PassiveStateExtensionNumber;
                Require(states.Keys.All(e=>plan.StateCatalog.Bindings.Any(b=>b.ElementId==e&&b.StateNumber==number&&b.StateExtensionNumber==ext)),"Missing exact physical state extension");
                rows.Add(id,new ReadOnlyDictionary<string,Iso52016HourlyTransparentState>(new Dictionary<string,Iso52016HourlyTransparentState>(states,StringComparer.Ordinal)));
            }
            IReadOnlyDictionary<string,Matrix.LightingGain>? gains=null;
            if(prepared is not null)
            {
                var lights=prepared.Hours[hour].Select(r=>{
                    if(!coupled.TryGetValue(r.Energy.CircuitId,out var c))return r;
                    var e=c.Hours[hour];var ctl=c.Control!;var cal=ctl.DeskIlluminanceModel!;var zone=zones[e.Input.ZoneId];var window=zone.Elements.Single(w=>w.ElementId==cal.TransparentElementId);var state=rows[e.Input.ZoneId][window.ElementId];
                    var irr=zone.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[window.SolarOrientationId][hour];
                    var external=Iso52016Part3Equations.Formula2ExternalIlluminance(irr,cal.LuminousEfficacyLumensPerWatt);
                    var lux=Iso52016Part3Equations.Formula4InternalDeskIlluminance(external,state.DaylightTransmittance,cal.HeightAboveOneMetre,cal.DaylightCoefficientPerMetre,cal.DaylightOffsetLux);
                    var res=EawLuxClosedLoopLightingController.ResolvePower(ctl,c.DimmingAvailable,e.Occupied!.Value,previousOn[r.Energy.CircuitId],lux);
                    var energy=EpbLightingBridge.CalculateHours(new[]{e.Input with {DaylightHours=1,NightHours=0,DaylightFactor=res.PowerFraction}}).Single() with {MethodId="R7H6-ACTUAL-TASK-LUX",FactorQualification="ENGINEERING_CONTROL_NOT_EN15193_ANNEX_F9"};
                    return r with {Energy=energy,DaylightLux=lux,ArtificialLux=res.ArtificialLux,On=res.PowerFraction>1e-12,PowerFraction=res.PowerFraction,DaylightSourceId="MODEL:D2C:"+window.ElementId+":"+state.StateId};
                }).ToArray();pendingLights=Array.AsReadOnly(lights);
                gains=new ReadOnlyDictionary<string,Matrix.LightingGain>(lights.GroupBy(r=>r.Energy.ZoneId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>new Matrix.LightingGain(lighting!.ReplacedProfileWattsByZone[g.Key][hour],g.Sum(r=>r.Energy.ConvectiveHeatGainW),g.Sum(r=>r.Energy.RadiantHeatGainW)),StringComparer.Ordinal));
            }
            return pending=new(new ReadOnlyDictionary<string,IReadOnlyDictionary<string,Iso52016HourlyTransparentState>>(rows),gains);
        }
        public void Accept(int hour,Matrix.HourResult result)
        {
        using var phase=CoupledHourlyPerformance.Measure("envelope_commit");
            Require(hour==next&&pending is not null&&ReferenceEquals(result.PhysicalEnvelopeStates,pending.States),"Foreign or duplicate accepted envelope hour");
            foreach(var (id,c) in controllers)
            {
                var z=zones[id];var states=pending!.States[id];var solar=states.Sum(x=>{var e=z.Elements.Single(w=>w.ElementId==x.Key);return e.AreaSquareMetres*x.Value.TotalSolarEnergyTransmittance*z.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[e.SolarOrientationId][hour];});
                c.CommitStep(new(hour,z.Boundary.OutdoorAirTemperatureCelsius[hour],result.OperativeTemperatureCelsius[id],result.AirTemperatureCelsius[id],result.MeanRadiantTemperatureCelsius[id],result.SolarGainsWatts[id]),result.DeliveredHvacWatts[id]);
                Accepted.Add(new(hour,id,c.Trace[^1],states,solar));
            }
            if(pendingLights is not null){foreach(var r in pendingLights)if(coupled.ContainsKey(r.Energy.CircuitId))previousOn[r.Energy.CircuitId]=r.On!.Value;AcceptedLighting.Add(pendingLights);}
            pending=null;pendingLights=null;next++;
        }
    }
}
