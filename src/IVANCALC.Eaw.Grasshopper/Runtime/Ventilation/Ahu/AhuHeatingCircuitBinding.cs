using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit steady hot independent branch boundary, not a pressure network.
/// The same installed length, pump rating and fixed design temperatures own both methods.
/// Hourly: full rated pump electricity while heating is enabled, lumped dissipation to
/// declared zone/exterior, no water thermal inventory. Pipe heat is causal from the
/// previous accepted zone air temperature and reserved once at the common boiler.
/// Monthly H5056 retains its own existing period and loss operators.</summary>
public static class AhuHeatingCircuitBinding
{
    public sealed record Physics(double LinearUaWPerMK,double PumpDissipationToZoneFraction,string Evidence)
    {
        // Explicit boundary: this is an equivalent steady dissipation model, not a pump curve.
        public string Operation {get;init;}="HEATING_ENABLED_FIXED_STEADY";
    }
    public sealed record Branch(string ZoneId,string CircuitId,string PumpId,double LengthMetres,double PumpRatedWatts,
        double SupplyC,double ReturnC,Physics Physical);
    public sealed record Hour(string ZoneId,string CircuitId,string PumpId,double OnHours,double AmbientC,double SupplyC,double ReturnC,
        double PipeHeatKwh,double PumpElectricKwh,double PumpZoneHeatKwh,double PumpExternalHeatKwh)
    {
        public double ZoneHeatKwh=>PipeHeatKwh+PumpZoneHeatKwh;
    }
    static void Need(bool ok,string detail){if(!ok)throw new InvalidOperationException("HF2C-HF5-HOLD: "+detail);}
    public static IReadOnlyList<Branch> Resolve(EawBuildingSystems systems,AhuHeatingSources.Installation input,H5056SharedHeatingUpstream.DeferredSource source)
    {
        if(input.Branches.All(b=>b.HourlyPhysics is null))return Array.Empty<Branch>(); // HF4 legacy
        Need(input.Branches.All(b=>b.HourlyPhysics is not null),"partial hourly branch declaration");
        var owner=systems.Heating.Single().Data!;
        var circuit=owner.ResolvedHourlyHeatingCircuit??throw new InvalidOperationException("HF2C-HF5-HOLD: missing existing source circuit");
        circuit.Validate();
        // HF4.Bind has already proved branch-only physical topology and rejected explicitly
        // conflicting main/riser lengths/locations. Its exact inherited OIB template is
        // not an installed external pipe; the same authoritative absence applies hourly.
        Need(input.SupplyControlSource=="FIXED"&&input.IndependentConditionedBranchesOnly,"fixed conditioned branches require confirmed absence of common external pipes");
        Need(systems.HourlySourceCouplingLinks.Count==1&&systems.HourlySourceCouplingLinks[0].HeatingSystemIndex==0&&systems.HourlySourceCouplingLinks[0].AllocationWeights.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(input.Branches.Select(b=>b.ZoneId)),"one exact physical source link required");
        var rows=new List<Branch>();
        foreach(var b in input.Branches.OrderBy(b=>b.ZoneId,StringComparer.Ordinal))
        {
            var p=b.HourlyPhysics!;var d=source.Circuits.Single(c=>c.Owner.ZoneId.Value==b.ZoneId).Distribution;
            Need(p.Operation=="HEATING_ENABLED_FIXED_STEADY"&&double.IsFinite(p.LinearUaWPerMK)&&p.LinearUaWPerMK>=0&&double.IsFinite(p.LinearUaWPerMK*b.BranchLengthMetres)&&double.IsFinite(p.PumpDissipationToZoneFraction)&&p.PumpDissipationToZoneFraction>=0&&p.PumpDissipationToZoneFraction<=1&&!string.IsNullOrWhiteSpace(p.Evidence),"explicit pipe UA, pump dissipation and operating source required: "+b.ZoneId);
            Need(d.DesignFlowTemperatureCelsius==circuit.DesignSupplyTemperatureCelsius&&d.DesignReturnTemperatureCelsius==circuit.DesignReturnTemperatureCelsius,"conflicting monthly/hourly design temperatures: "+b.ZoneId);
            rows.Add(new(b.ZoneId,b.CircuitId,b.PumpId,b.BranchLengthMetres,b.PumpRatedWatts,circuit.DesignSupplyTemperatureCelsius,circuit.DesignReturnTemperatureCelsius,p));
        }
        // Reject collisions at authoring as well as at the accepted device transaction.
        var existing=systems.PhysicalDeviceNodes.Select(d=>d.DeviceId).Concat(owner.ResolvedGenerationPlant!.Generators.Select(g=>g.Id))
            .Concat(HydronicCoil.Ids(systems.HeatingCoil?.Hydronic)).Concat(HydronicCoil.Ids(systems.CoolingCoil?.Hydronic))
            .Concat(DirectCooling.Resolve(systems).Values.SelectMany(c=>c.Hydronic is null?new[]{c.ReceiptId,c.FanReceiptId}:new[]{c.ReceiptId,c.Hydronic.Physical.CircuitId,c.Hydronic.Physical.TerminalId,c.Hydronic.Physical.Distribution.Supply.Id,c.Hydronic.Physical.Distribution.Return.Id,c.Hydronic.Physical.Distribution.Circulator.Id})).ToHashSet(StringComparer.Ordinal);
        if(systems.HeatingCoil is {} hc){existing.Add(hc.CoilId);if(hc.Humidifier is {} u)existing.Add(u.AhuId+":Humidifier");}
        foreach(var a in systems.NativeAhus.Where(a=>a.Plant.PredictiveFrost is not null))existing.Add(a.Plant.AhuId+":RecoveryDefrost");
        if(systems.CoolingCoil is {} cc)existing.Add(cc.CoilId);
        Need(rows.SelectMany(b=>new[]{b.CircuitId,b.PumpId}).All(id=>!existing.Contains(id)),"physical device identity collision");
        return rows.AsReadOnly();
    }
    public static IReadOnlyList<Branch> Resolve(EawBuildingSystems s)
    {
        var input=s.AhuMonthlyHeatingSources?.Installation;
        if(input is null||input.Branches.All(b=>b.HourlyPhysics is null))return Array.Empty<Branch>();
        var source=AhuHeatingSources.Bind(s,input);
        return Resolve(s,input,source);
    }
    public static Hour Evaluate(Branch b,double outdoorC,double heatingLimitC,double previousAirC,double hours)
    {
        Need(double.IsFinite(outdoorC)&&double.IsFinite(heatingLimitC)&&double.IsFinite(previousAirC)&&double.IsFinite(hours)&&hours>0,"invalid prepared hourly boundary");
        var on=outdoorC<heatingLimitC?hours:0;
        var delta=.5*(b.SupplyC+b.ReturnC)-previousAirC;
        Need(on==0||delta>=0,"reverse heat transfer outside hot branch subset");
        var pipe=b.LengthMetres*b.Physical.LinearUaWPerMK*delta*on/1000;
        var pump=b.PumpRatedWatts*on/1000;var zone=pump*b.Physical.PumpDissipationToZoneFraction;
        Need(double.IsFinite(pipe)&&pipe>=0&&double.IsFinite(pump)&&pump>=0,"nonfinite branch heat or purchase");
        return new(b.ZoneId,b.CircuitId,b.PumpId,on,previousAirC,b.SupplyC,b.ReturnC,pipe,pump,zone,pump-zone);
    }
}
