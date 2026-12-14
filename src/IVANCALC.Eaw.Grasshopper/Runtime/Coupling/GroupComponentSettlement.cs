using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Source-exact component view of accepted grouped WP21 hours. No new purchases,
/// no second dispatch, and no assertion that ISO/EN physics is the Austrian assessment method.
/// Component thermal vectors and compressor allocations are not additional H5050 carrier rows.</summary>
public static class GroupComponentSettlement
{
    public sealed record Component(string ComponentId,string OwnerId,string PhysicalGeneratorId,
        string Role,IReadOnlyList<double> ThermalKwh,IReadOnlyList<double>? AttributedCompressorKwh);
    public sealed record GeneratorUse(string GeneratorId,H5050EnergyUse Use,string PhysicalCarrier,IReadOnlyList<double> CarrierKwh);
    public sealed record Proof(IReadOnlyList<Component> Components,IReadOnlyList<GeneratorUse> HeatingCarrierUses,
        IReadOnlyList<string> ReplayedPurchaseIds,int ComparedDeviceMonths,double MaximumDeviceMonthResidualKwh,
        bool PhysicalComponentConserved,bool NationalPostingAdmitted,IReadOnlyList<string> Holds);
    private static void Need(bool b,string why)
    { if(!b)throw new InvalidOperationException("REF15B4-COMPONENT-SETTLEMENT-HOLD: "+why); }
    private static bool Valid(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static IReadOnlyList<double> Freeze(double[] x)=>Array.AsReadOnly(x);

    public static Proof Verify(EawBuildingSystems systems,EawIso52016HourlyMaterialization mat,
        IReadOnlyList<SameHourPlantSource.HourReceipt> heat,
        IReadOnlyList<SharedCooling.Hour> cold,
        IReadOnlyList<PhysicalDeviceEnergyMonthlyProjector.GroupDeviceMonth> devices)
    {
        var first=mat.InputsByZoneId.Values.First(); int init=first.InitializationHours,n=first.AnnualHours,total=init+n;
        var months=first.Boundary.MonthIndexOneBased;
        Need(months is not null&&months.Count==total&&months.All(x=>x is >=1 and <=12)&&heat.Count==total&&cold.Count==total,"calendar or incomplete source receipts");
        var zones=mat.InputsByZoneId.Keys.ToArray();
        var roster=AhuSourceRegistry.ValidateResolved(systems,zones)??throw new InvalidOperationException("missing group roster");
        var fans=systems.PhysicalFanCoils?.Terminals??[];
        Need(devices.Select(d=>d.Device.DeviceId).Distinct(StringComparer.Ordinal).Count()==devices.Count,"duplicate purchase IDs");
        var byId=devices.ToDictionary(d=>d.Device.DeviceId,StringComparer.Ordinal);
        var replay=new Dictionary<string,double[]>(StringComparer.Ordinal);
        double[] Purchase(string id,string role,string carrier)
        {
            Need(byId.TryGetValue(id,out var d)&&d.Device.Service==role&&d.Device.Carrier==carrier,"purchase owner/role/carrier: "+id);
            Need(replay.TryAdd(id,new double[12]),"duplicate component purchase: "+id);
            return replay[id];
        }
        var heatId=roster.HeatingGeneratorId;var coldId=roster.Cooling.GeneratorId;
        var heating=byId[heatId].Device;
        var withDhw=systems.PhysicalAhuDhwConnections is not null;
        Need(heating.Carrier=="NaturalGas"&&!withDhw||heating.Carrier=="DistrictHeat","unsupported heat carrier/service combination");
        var purchasedHeat=Purchase(heatId,withDhw?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator",heating.Carrier);
        var purchasedCold=Purchase(coldId,"HydronicCoolingCompressor","Electricity");
        var heatingUse=new double[12];var dhwUse=new double[12];
        var components=new List<Component>();
        var thermal=new Dictionary<string,double[]>(StringComparer.Ordinal);
        var electric=new Dictionary<string,double[]>(StringComparer.Ordinal);
        void ComponentRow(string id,string owner,string gen,string role,bool compressor=false)
        {
            Need(thermal.TryAdd(id,new double[12]),"duplicate component: "+id);
            if(compressor)electric.Add(id,new double[12]);
            components.Add(new(id,owner,gen,role,Freeze(thermal[id]),compressor?Freeze(electric[id]):null));
        }
        foreach(var z in zones.OrderBy(z=>z,StringComparer.Ordinal))ComponentRow("ROOM_HEAT:"+z,z,heatId,"RoomHeat");
        ComponentRow("HEATING_DISTRIBUTION:"+heatId,heatId,heatId,"HeatingDistributionLoss");
        if(withDhw)ComponentRow("DIRECT_DHW:"+heatId,heatId,heatId,"DirectDhw");
        foreach(var b in roster.Branches)
        {
            ComponentRow(b.Heating.CoilId,b.AhuId,heatId,"AhuHeating");
            ComponentRow(b.Cooling.CoilId,b.AhuId,coldId,"AhuCoolingGeneratorLoad",true);
            if(b.Cooling.Hydronic is {} hydro)Purchase(hydro.Distribution.Circulator.Id,"AhuCoolingCirculationPump","Electricity");
        }
        foreach(var t in fans)
        {
            ComponentRow(t.TerminalId,t.ZoneId,coldId,"FanCoilGeneratorLoad",true);
            Purchase(t.FanId,"FanCoilFan","Electricity");
            if(t.Hydronic is {} hydro)Purchase(hydro.Circuit.Distribution.Circulator.Id,"FanCoilCirculationPump","Electricity");
        }
        // Mechanical fans are replayed independently from accepted network hours in ProjectGroup.
        Need(byId.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(replay.Keys.Concat(devices.Where(d=>d.H5057Owner is not null).Select(d=>d.Device.DeviceId))),"unclaimed or overlapping device purchase");
        for(int h=0;h<total;h++)
        {
            var a=heat[h];var c=cold[h];int m=months![h]-1;bool publish=h>=init;
            Need(a.PreparedHour==h&&c.PreparedHour==h&&a.Generators.Count==1&&a.Generators[0].GeneratorId==heatId&&a.Generators[0].Carrier.ToString()==heating.Carrier&&c.GeneratorId==coldId&&c.NominalKw==roster.Cooling.NominalKw&&c.DurationHours==1,"source hour or generator identity");
            Need(a.RoomHeatKwhByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones)&&a.Tank is null&&a.HeatingBranches is null&&a.AhuHeatingCoil is null&&c.AhuCoolingCoil is null,"unsupported mixed component boundary");
            var hs=a.AhuHeatingCoils??[];var cs=c.AhuCoolingCoils??[];var fs=c.FanCoils?.Terminals??[];
            Need(hs.Count==roster.Branches.Count&&cs.Count==roster.Branches.Count&&hs.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).Count()==hs.Count&&cs.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).Count()==cs.Count&&fs.Count==fans.Count&&fs.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()==fs.Count,"component roster missing or duplicated");
            double heatSum=0,coldSum=0;
            void Thermal(string id,double q)
            { Need(Valid(q),"invalid component thermal energy: "+id);if(publish)thermal[id][m]+=q; }
            void Cooling(string id,double q)
            { Thermal(id,q);coldSum+=q;if(publish)electric[id][m]+=q/roster.Cooling.Eer; }
            void Bought(string id,double q)
            { Need(Valid(q),"invalid replay purchase: "+id);if(publish)replay[id][m]+=q; }
            foreach(var z in zones){var q=a.RoomHeatKwhByZone[z];Thermal("ROOM_HEAT:"+z,q);heatSum+=q;}
            Thermal("HEATING_DISTRIBUTION:"+heatId,a.NonRecoverableDistributionKwh);heatSum+=a.NonRecoverableDistributionKwh;
            foreach(var b in roster.Branches)
            {
                var hr=hs.SingleOrDefault(x=>x.AhuId==b.AhuId);var cr=cs.SingleOrDefault(x=>x.AhuId==b.AhuId);
                Need(hr is not null&&cr is not null&&hr.CoilId==b.Heating.CoilId&&hr.GeneratorId==heatId&&cr.CoilId==b.Cooling.CoilId&&cr.GeneratorId==coldId,"AHU component owner mismatch: "+b.AhuId);
                Thermal(hr!.CoilId,hr.GeneratorKwh);heatSum+=hr.GeneratorKwh;Cooling(cr!.CoilId,cr.GeneratorKwh);
                if(b.Cooling.Hydronic is {} hyd)Bought(hyd.Distribution.Circulator.Id,cr.Distribution?.PumpElectricKwh??0);
                else Need(cr.Distribution is null,"undeclared AHU distribution");
            }
            foreach(var t in fans)
            {
                var f=fs.SingleOrDefault(x=>x.ZoneId==t.ZoneId);
                Need(f is not null&&f.TerminalId==t.TerminalId&&f.FanId==t.FanId&&f.GeneratorId==coldId,"FC component owner mismatch: "+t.ZoneId);
                Cooling(t.TerminalId,f!.GeneratorKwh);Bought(t.FanId,f.FanElectricKwh);
                if(t.Hydronic is {} hyd)Bought(hyd.Circuit.Distribution.Circulator.Id,f.Distribution?.PumpElectricKwh??0);
                else Need(f.Distribution is null,"undeclared FC distribution");
            }
            var g=a.Generators[0];double dw=0;
            if(withDhw){Need(a.DirectDhw is not null&&a.DirectDhw.Pipe is null&&a.DirectDhw.Circulation is null&&a.DirectDhw.IndependentGeneratorId is null,"unsupported direct DHW boundary");dw=a.DirectDhw!.DeliveredDhwKwh;Thermal("DIRECT_DHW:"+heatId,dw);}
            else Need(a.DirectDhw is null,"undeclared DHW");
            Need(Near(heatSum,g.HeatingHeatKilowattHours)&&Near(dw,g.DhwHeatKilowattHours)&&Near(heatSum+dw,a.GeneratedHeatKwh)&&Near(g.CarrierInputKilowattHours,a.CarrierInputKwh),"heating service balance: "+h);
            Need(Near(coldSum,c.GeneratorCoolingKwh)&&Near(coldSum/roster.Cooling.Eer,c.CompressorElectricityKwh)&&Near(coldSum+c.CompressorElectricityKwh,c.RejectionKwh),"cooling service balance: "+h);
            // Direct district import has a 1:1 conversion boundary, so its H/W split is exact.
            // Gas is admitted only without DHW: all carrier input is heating, not an estimated split.
            if(heating.Carrier=="DistrictHeat")Need(Near(a.CarrierInputKwh,heatSum+dw),"district import boundary not unity");
            Bought(heatId,a.CarrierInputKwh);Bought(coldId,c.CompressorElectricityKwh);
            if(publish){heatingUse[m]+=a.CarrierInputKwh-dw;dhwUse[m]+=dw;}
        }
        double max=0;
        foreach(var (id,values) in replay)
            for(int m=0;m<12;m++)
            {var actual=byId[id].MonthsKwh[m];Need(Near(values[m],actual),"accepted device month disagreement: "+id+"/"+(m+1));max=Math.Max(max,Math.Abs(values[m]-actual));}
        for(int m=0;m<12;m++)Need(Near(electric.Values.Sum(x=>x[m]),purchasedCold[m])&&Near(heatingUse[m]+dhwUse[m],purchasedHeat[m]),"allocated carrier month imbalance");
        var uses=new List<GeneratorUse>{new(heatId,H5050EnergyUse.SpaceHeating,heating.Carrier,Freeze(heatingUse))};
        if(withDhw)uses.Add(new(heatId,H5050EnergyUse.DomesticHotWater,heating.Carrier,Freeze(dhwUse)));
        return new(components.AsReadOnly(),uses.AsReadOnly(),Array.AsReadOnly(replay.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray()),replay.Count*12,max,true,false,
            Array.AsReadOnly(new[]{"H5057:NATIVE_COMPONENT_AUTHORITY_REQUIRED","H5058:ORIGINAL_NATIONAL_COMPONENT_RECONCILIATION_REQUIRED","H5050:ORIGINAL_NATIONAL_MATERIALIZER_NOT_ADMITTED_FOR_GROUP","H5059:LIGHTING_NOT_QUALIFIED"}));
    }
}
