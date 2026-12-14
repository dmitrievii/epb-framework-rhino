using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Steady on-flow direct hydronic branch. No pipe thermal inventory or pressure-network solution.
/// Pump hydraulic work dissipates in fluid; motor losses split explicitly between fluid and ambient.</summary>
public static class PhysicalDistributionRuntime
{
    public sealed record Ambient(string? ZoneId,double? ExternalCelsius,double ConvectiveFraction=1);
    public sealed record Pipe(string Id,double UaWPerK,Ambient Location);
    public sealed record Pump(string Id,double DesignFlowM3h,double DesignPressurePa,double Efficiency,double MotorLossFractionToFluid,Ambient Location);
    public sealed record Boundary(Pipe Supply,Pipe Return,Pump Circulator,double MinimumGeneratorCelsius,double MaximumGeneratorCelsius,bool ColdPipesProtected);
    public sealed record Heat(string DeviceId,string? ZoneId,double ConvectiveFraction,double SignedKwh);
    public sealed record EquipmentOwners(string SupplyPipeId,string ReturnPipeId,string PumpId);
    public sealed record Receipt(string CircuitId,double OnHours,double FlowM3h,double PressurePa,double GeneratorSupplyCelsius,double GeneratorReturnCelsius,double TerminalKwh,double GeneratorKwh,double PumpElectricKwh,double PumpFluidKwh,IReadOnlyList<Heat> AmbientHeat)
    {
        public EquipmentOwners? Owners { get; init; }
        public (Heat Supply,Heat Return,Heat Pump) ResolveEquipmentOwnership()
        {
            var o=Owners??throw new InvalidOperationException("R7H6B-HOLD: Missing distribution equipment ownership");
            var ids=new[]{o.SupplyPipeId,o.ReturnPipeId,o.PumpId};
            Require(ids.All(x=>!string.IsNullOrWhiteSpace(x))&&ids.Distinct(StringComparer.Ordinal).Count()==3&&AmbientHeat.Count==3&&ids.All(id=>AmbientHeat.Count(h=>h.DeviceId==id)==1),"Invalid distribution equipment ownership");
            return (AmbientHeat.Single(h=>h.DeviceId==o.SupplyPipeId),AmbientHeat.Single(h=>h.DeviceId==o.ReturnPipeId),AmbientHeat.Single(h=>h.DeviceId==o.PumpId));
        }
        public double ResidualKwh(bool cooling)=>(cooling?-1:1)*(GeneratorKwh-TerminalKwh)+PumpElectricKwh-AmbientHeat.Sum(x=>x.SignedKwh);
        internal Receipt Scale(double f)=>this with {OnHours=OnHours*f,TerminalKwh=TerminalKwh*f,GeneratorKwh=GeneratorKwh*f,PumpElectricKwh=PumpElectricKwh*f,PumpFluidKwh=PumpFluidKwh*f,AmbientHeat=AmbientHeat.Select(x=>x with {SignedKwh=x.SignedKwh*f}).ToArray()};
    }
    internal static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H6B-HOLD: "+message);}
    public static Boundary Resolve(Boundary b,IReadOnlyDictionary<string,double> zones)
    {
        Ambient A(Ambient a){Require(a.ZoneId is null? a.ExternalCelsius.HasValue:a.ExternalCelsius is null&&zones.ContainsKey(a.ZoneId),"Explicit unambiguous ambient destination required");return a with {ExternalCelsius=a.ZoneId is null?a.ExternalCelsius:zones[a.ZoneId]};}
        return b with {Supply=b.Supply with {Location=A(b.Supply.Location)},Return=b.Return with {Location=A(b.Return.Location)},Circulator=b.Circulator with {Location=A(b.Circulator.Location)}};
    }
    public static void Validate(Boundary b) => ValidateBoundary(b,false);
    internal static void ValidateBoundary(Boundary b,bool allowUnresolvedZone)
    {
        var p=b.Circulator;
        Require(new[]{b.Supply.Id,b.Return.Id,p.Id}.All(x=>!string.IsNullOrWhiteSpace(x))&&new[]{b.Supply.Id,b.Return.Id,p.Id}.Distinct(StringComparer.Ordinal).Count()==3,"Unique physical device IDs required");
        Require(new[]{b.Supply.UaWPerK,b.Return.UaWPerK,p.DesignFlowM3h,p.DesignPressurePa,p.Efficiency,p.MotorLossFractionToFluid,b.MinimumGeneratorCelsius,b.MaximumGeneratorCelsius}.All(double.IsFinite)&&b.Supply.UaWPerK>=0&&b.Return.UaWPerK>=0&&p.DesignFlowM3h>0&&p.DesignPressurePa>=0&&p.Efficiency>0&&p.Efficiency<=1&&p.MotorLossFractionToFluid>=0&&p.MotorLossFractionToFluid<=1&&b.MinimumGeneratorCelsius<=b.MaximumGeneratorCelsius,"Invalid pipe, pump or generator limits");
        foreach(var a in new[]{b.Supply.Location,b.Return.Location,p.Location})Require((a.ExternalCelsius is double t&&double.IsFinite(t)||allowUnresolvedZone&&a.ExternalCelsius is null&&!string.IsNullOrWhiteSpace(a.ZoneId))&&double.IsFinite(a.ConvectiveFraction)&&a.ConvectiveFraction>=0&&a.ConvectiveFraction<=1,"Unresolved ambient or heat partition");
    }
    public static Receipt Evaluate(string id,Boundary b,bool cooling,double inlet,double outlet,double flow,double waterCapacity,double hours)
    {
        Validate(b);var p=b.Circulator;var sign=cooling?-1d:1d;
        Require(new[]{inlet,outlet,flow,waterCapacity,hours}.All(double.IsFinite)&&flow>0&&flow<=p.DesignFlowM3h+1e-10&&waterCapacity>0&&hours>0&&sign*(inlet-outlet)>0,"Invalid terminal flow or operating point");
        var c=flow*waterCapacity;var sa=b.Supply.Location.ExternalCelsius!.Value;var ra=b.Return.Location.ExternalCelsius!.Value;
        var source=sa+(inlet-sa)*Math.Exp(b.Supply.UaWPerK/1000/c);
        var ret=ra+(outlet-ra)*Math.Exp(-b.Return.UaWPerK/1000/c);
        var pressure=p.DesignPressurePa*Math.Pow(flow/p.DesignFlowM3h,2);
        var hyd=EffectiveEpbDistributionPumpEquations.HydraulicPowerKwFromPaM3s(pressure,flow/3600);
        var electric=EffectiveEpbDistributionPumpEquations.PumpElectricityKwh(hyd*hours,1/p.Efficiency);
        var fluid=hyd*hours+(electric-hyd*hours)*p.MotorLossFractionToFluid;
        var genReturn=ret+fluid/(c*hours);
        var terminal=sign*c*(inlet-outlet)*hours;var gen=sign*c*(source-genReturn)*hours;
        Require(new[]{source,genReturn,terminal,gen,electric,fluid}.All(double.IsFinite)&&gen>0&&source>=b.MinimumGeneratorCelsius-1e-9&&source<=b.MaximumGeneratorCelsius+1e-9,"Infeasible generator-side temperature or net load");
        Require(!cooling||b.ColdPipesProtected,"Explicit cold-pipe condensation protection required");
        Heat H(string device,Ambient a,double q)=>new(device,a.ZoneId,a.ConvectiveFraction,q);
        var r=new Receipt(id,hours,flow,pressure,source,genReturn,terminal,gen,electric,fluid,new[]{H(b.Supply.Id,b.Supply.Location,c*(source-inlet)*hours),H(b.Return.Id,b.Return.Location,c*(outlet-ret)*hours),H(p.Id,p.Location,electric-fluid)}) {Owners=new(b.Supply.Id,b.Return.Id,p.Id)};
        Require(Math.Abs(r.ResidualKwh(cooling))<=1e-8*Math.Max(1,gen),"Distribution first law");return r;
    }
}
