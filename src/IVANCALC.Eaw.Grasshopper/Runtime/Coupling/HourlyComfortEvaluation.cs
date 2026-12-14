using IVANCALC.Epb.Core;
using System.Collections.ObjectModel;
using Ivancalc.Epb.Iso7730;
using IVANCALC.Epb.Iso52016;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Whole-body comfort observation and optional causal operative thermostat.
/// Existing internal-gain and moisture owners remain authoritative.</summary>
public static class HourlyComfortEvaluation
{
    public sealed record Occupant(bool Occupied,double Met,double Clo,double RelativeVelocityMS,double WorkMet,string SourceId,double? VapourPressurePa=null,string? HumiditySourceId=null);
    public sealed record Policy(double PmvDeadband=0.5,double GainKPerPmv=1,double MaxCorrectionK=2,double MinimumBandK=0.5);
    public sealed record Configuration(IReadOnlyDictionary<string,IReadOnlyList<Occupant>> Occupants,Policy? Control=null);
    public enum Status { InitializationExcluded, Unoccupied, WholeBodyCalculated, OutsideApplicability }
    public sealed record Receipt(int Hour,string ZoneId,Status Status,double AirCelsius,double MrtCelsius,double OperativeCelsius,double? VapourPressurePa,double? RelativeHumidityPercent,Occupant Occupant,string HumiditySourceId,Iso52016OperativeBand Authored,Iso52016OperativeBand Applied,double? PreviousPmv,PmvResult? WholeBody,string MrtProvenance,string? Diagnostic);
    internal sealed class Run : IIso52016OperativeControl
    {
        private readonly Dictionary<string,Occupant[]> profiles;
        private readonly Policy? policy;
        private readonly Dictionary<string,int> initialization;
        private readonly CoupledVentilationState? ventilation;
        private readonly Dictionary<string,Receipt> last=new(StringComparer.Ordinal);
        private Dictionary<string,Iso52016OperativeBand>? authored,applied;
        private int next;
        public AcceptedReceiptBuffer<Receipt> Accepted {get;}
        internal Run(Configuration c,IReadOnlyList<Iso52016HourlySolverInput> zones,CoupledVentilationState? v,AcceptedEvidenceArchive? archive=null)
        {
            Accepted=new(archive);
            ventilation=v;policy=c.Control;initialization=zones.ToDictionary(z=>z.Zone.ZoneId,z=>z.InitializationHours,StringComparer.Ordinal);
            Require(c.Occupants.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones.Select(z=>z.Zone.ZoneId)),"Complete zone occupant schedules required");
            profiles=c.Occupants.ToDictionary(p=>p.Key,p=>p.Value.ToArray(),StringComparer.Ordinal);
            if(policy is { } p)Require(new[]{p.PmvDeadband,p.GainKPerPmv,p.MaxCorrectionK,p.MinimumBandK}.All(double.IsFinite)&&p.PmvDeadband>=0&&p.PmvDeadband<=2&&p.GainKPerPmv>=0&&p.MaxCorrectionK>=0&&p.MinimumBandK>=0,"Invalid comfort controller policy");
            foreach(var z in zones)
            {
                var a=profiles[z.Zone.ZoneId];Require(a.Length==z.Boundary.Count,"Incomplete occupant calendar");
                foreach(var o in a)
                {
                    Require(o is not null,"Missing occupant record");
                    if(!o!.Occupied)continue;
                    Require(!string.IsNullOrWhiteSpace(o.SourceId)&&new[]{o.Met,o.Clo,o.RelativeVelocityMS,o.WorkMet}.All(double.IsFinite)&&o.Met>=.8&&o.Met<=4&&o.Clo>=0&&o.Clo<=2&&o.RelativeVelocityMS>=0&&o.RelativeVelocityMS<=1&&o.WorkMet>=0&&o.WorkMet<=o.Met,"Invalid occupied conditions");
                    Require(v is null?(o.VapourPressurePa is { } pa&&double.IsFinite(pa)&&pa>=0&&!string.IsNullOrWhiteSpace(o.HumiditySourceId)):(o.VapourPressurePa is null&&o.HumiditySourceId is null),"Exactly one humidity owner required");
                }
            }
        }
        public IReadOnlyDictionary<string,Iso52016OperativeBand> Resolve(int hour,IReadOnlyDictionary<string,Iso52016OperativeBand> bands)
        {
        using var phase=CoupledHourlyPerformance.Measure("comfort_control");
            Require(hour==next&&applied is null,"Duplicate or stale comfort preview");
            authored=new(bands,StringComparer.Ordinal);applied=new(StringComparer.Ordinal);
            foreach(var (id,b) in bands)
            {
                Require(double.IsFinite(b.HeatingCelsius)&&double.IsFinite(b.CoolingCelsius)&&b.HeatingCelsius<=b.CoolingCelsius,"Invalid authored thermostat band");
                var h=b.HeatingCelsius;var c=b.CoolingCelsius;
                if(policy is { } p&&hour>=initialization[id]&&profiles[id][hour].Occupied&&last.TryGetValue(id,out var old)&&old.WholeBody is { } pmv&&old.Status==Status.WholeBodyCalculated)
                {
                    var available=Math.Max(0,c-h-p.MinimumBandK);
                    var correction=Math.Min(available,Math.Min(p.MaxCorrectionK,p.GainKPerPmv*Math.Max(0,Math.Abs(pmv.Pmv)-p.PmvDeadband)));
                    if(pmv.Pmv< -p.PmvDeadband)h+=correction;else if(pmv.Pmv>p.PmvDeadband)c-=correction;
                }
                applied.Add(id,new(h,c));
            }
            return new ReadOnlyDictionary<string,Iso52016OperativeBand>(applied);
        }
        public void Accept(int hour,Iso52016UnifiedMultizoneMatrix.HourResult accepted)
        {
        using var phase=CoupledHourlyPerformance.Measure("comfort_assessment");
            Require(hour==next&&authored is not null&&applied is not null,"Missing comfort preview");
            foreach(var (id,schedule) in profiles)
            {
                var o=schedule[hour];var air=accepted.AirTemperatureCelsius[id];var mrt=accepted.MeanRadiantTemperatureCelsius[id];var op=accepted.OperativeTemperatureCelsius[id];
                double? pa=null,rh=null;PmvResult? pmv=null;string? diagnostic=null;var status=Status.Unoccupied;
                var source=ventilation is null?o.HumiditySourceId??"UNAVAILABLE":"MODEL:R7H6:ACCEPTED-STAGE-J2";
                if(hour<initialization[id])status=Status.InitializationExcluded;
                else if(o.Occupied)
                {
                    pa=ventilation is null?o.VapourPressurePa:ventilation.AcceptedVapourPressure(hour,id);
                    var sat=611.21*Math.Exp((18.678-air/234.5)*(air/(257.14+air)));rh=100*pa/sat;
                    try
                    {
                        if(!double.IsFinite(rh!.Value)||rh>100.000001)throw new ArgumentException("Supersaturated air or invalid humidity");
                        pmv=Iso7730Calculator.Calculate(new(air,mrt,o.RelativeVelocityMS,null,pa,o.Met,o.Clo,o.WorkMet));
                        if(Math.Abs(pmv.Pmv)>2)throw new ArgumentException("PMV outside -2 to +2 assessment range");
                        status=Status.WholeBodyCalculated;
                    }
                    catch(ArgumentException e){pmv=null;status=Status.OutsideApplicability;diagnostic=e.Message;}
                    catch(InvalidOperationException e) when(e.Message.Contains("did not converge",StringComparison.OrdinalIgnoreCase)){pmv=null;status=Status.OutsideApplicability;diagnostic=e.Message;}
                }
                var r=new Receipt(hour,id,status,air,mrt,op,pa,rh,o,source,authored![id],applied![id],last.GetValueOrDefault(id)?.WholeBody?.Pmv,pmv,ExistingMrtComfort.MrtGap,diagnostic);
                Accepted.Add(r);last[id]=r;
            }
            next++;authored=null;applied=null;
        }
    }
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H6D2A-HOLD: "+message);}
}
