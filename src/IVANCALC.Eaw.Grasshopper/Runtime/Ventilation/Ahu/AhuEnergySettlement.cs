using IVANCALC.Eaw.Grasshopper.Goo;
using Group=IVANCALC.Eaw.Grasshopper.Runtime.AhuGroup;
using Rlt=IVANCALC.Eaw.Grasshopper.Runtime.AhuOnlyCoolingBinding;
using Device=IVANCALC.Eaw.Grasshopper.Runtime.AcceptedDeviceEnergyTransaction.Device;
using Purchase=IVANCALC.Eaw.Grasshopper.Runtime.AcceptedDeviceEnergyTransaction.Purchase;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Pre-commit adapter for the existing AcceptedDeviceEnergyTransaction. Consumes
/// physical AHU receipts and the existing generator's accepted dispatch, not separate energy
/// predictions. Fan purchases remain with the pressure-network owner. Whole-hour group subset.
/// No dispatcher, commit clock, normative projection or ordinary Calculate admission.</summary>
public static class AhuEnergySettlement
{
    const double Tol=1e-8;
    static bool NN(double v)=>double.IsFinite(v)&&v>=0;
    static bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=Tol;
    static void Need(bool b,string why){if(!b)throw new InvalidOperationException("HF7HF4HF1-SETTLEMENT-HOLD: "+why);}
    public static IReadOnlyList<Device> Devices(string owner,EawUniversalGenerator heat,Rlt.Source cold,IReadOnlyList<Group.Branch> branches)
    {
        Need(!string.IsNullOrWhiteSpace(owner)&&branches.Count>=2&&heat.Id!=cold.GeneratorId&&heat.ServesHeating&&HeatingCoil.SupportsSource(heat)&&branches.All(b=>b.Heating.GeneratorId==heat.Id&&b.Cooling.GeneratorId==cold.GeneratorId),"exact shared generator roster required");
        var devices=new List<Device>{new(heat.Id,owner,heat.ServesDhw?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator",heat.Carrier.ToString(),heat.Provenance),new(cold.GeneratorId,owner,"HydronicCoolingCompressor","Electricity","MODEL:HF7HF4HF1:RLT_ONLY_CHILLER")};
        foreach(var b in branches.Where(b=>b.Cooling.Hydronic is not null))
        {
            var d=b.Cooling.Hydronic!;
            devices.Add(new(d.Distribution.Circulator.Id,owner,"AhuCoolingCirculationPump","Electricity",d.HeaderEvidence));
        }
        Need(devices.Select(d=>d.DeviceId).Distinct(StringComparer.Ordinal).Count()==devices.Count,"duplicate plant or pump device ID");
        return devices.AsReadOnly();
    }
    public static IReadOnlyList<Purchase> Purchases(int step,string owner,EawUniversalGenerator heat,Rlt.Source cold,IReadOnlyList<Group.Branch> branches,Group.Hour hour,EawHourlyGeneratorEnergy acceptedHeat,double roomHeatKwh,double roomDistributionKwh,double acceptedDhwKwh)
    {
        var devices=Devices(owner,heat,cold,branches);
        Need(step==hour.Step&&hour.HeatingId==heat.Id&&hour.CoolingId==cold.GeneratorId&&acceptedHeat.GeneratorId==heat.Id&&acceptedHeat.Carrier==heat.Carrier&&hour.Branches.Count==branches.Count&&hour.Branches.Select(b=>b.AhuId).Distinct(StringComparer.Ordinal).Count()==branches.Count&&hour.Branches.Select(b=>b.AhuId).ToHashSet(StringComparer.Ordinal).SetEquals(branches.Select(b=>b.AhuId)),"same-hour generator and AHU identities required");
        Need(new[]{roomHeatKwh,roomDistributionKwh,acceptedDhwKwh,hour.HeatingAvailableKwh,hour.HeatingKwh,hour.CoolingKwh,hour.CompressorKwh,hour.RejectionKwh,acceptedHeat.CarrierInputKilowattHours,acceptedHeat.EnvironmentalHeatKilowattHours,acceptedHeat.InputOrConversionLossKilowattHours}.All(NN)&&cold.NominalKw>0&&double.IsFinite(cold.NominalKw)&&cold.Eer>0&&double.IsFinite(cold.Eer)&&Equal(hour.CoolingNominalKw,cold.NominalKw),"invalid accepted budget or energy");
        var values=new Dictionary<string,double>(StringComparer.Ordinal){{heat.Id,acceptedHeat.CarrierInputKilowattHours},{cold.GeneratorId,hour.CompressorKwh}};
        foreach(var b in branches)
        {
            var t=hour.Branches.Single(x=>x.AhuId==b.AhuId);var h=t.Heating;var c=t.Cooling;
            Need(h.AhuId==b.AhuId&&c.AhuId==b.AhuId&&h.CoilId==b.Heating.CoilId&&c.CoilId==b.Cooling.CoilId&&h.GeneratorId==heat.Id&&c.GeneratorId==cold.GeneratorId&&new[]{h.GeneratorKwh,c.GeneratorKwh,h.DeliveredKwh,c.DeliveredKwh,t.HeatingReservationKwh,t.CoolingReservationKw}.All(NN)&&h.GeneratorKwh<=t.HeatingReservationKwh+Tol&&c.GeneratorKwh<=t.CoolingReservationKw+Tol&&Equal(c.NominalGeneratorKw,t.CoolingReservationKw)&&Equal(c.RemainingGeneratorKw,Math.Max(0,t.CoolingReservationKw-c.GeneratorKwh))&&Equal(h.DeliveredKwh,t.State.HeatingCoilKwh)&&Equal(c.DeliveredKwh,t.State.CoolingCoilKwh),"accepted section delivery or identity mismatch: "+b.AhuId);
            Need(!(t.State.CalendarOff||t.State.PhysicalNightPurge)||(h.GeneratorKwh==0&&c.GeneratorKwh==0),"active coil during OFF or night purge");
            if(b.Cooling.Hydronic is {} d)
            {
                var r=c.Distribution;
                if(r is not null){var o=r.ResolveEquipmentOwnership();Need(o.Supply.DeviceId==d.Distribution.Supply.Id&&o.Return.DeviceId==d.Distribution.Return.Id&&o.Pump.DeviceId==d.Distribution.Circulator.Id&&Equal(r.TerminalKwh,c.DeliveredKwh)&&Equal(r.ResidualKwh(true),0)&&NN(r.PumpElectricKwh),"cooling circuit receipt mismatch");}
                else Need(c.DeliveredKwh==0,"missing active cooling distribution receipt");
                values.Add(d.Distribution.Circulator.Id,r?.PumpElectricKwh??0);
            }
            else Need(c.Distribution is null,"unowned cooling distribution");
        }
        Need(Equal(hour.HeatingKwh,hour.Branches.Sum(b=>b.Heating.GeneratorKwh))&&Equal(hour.CoolingKwh,hour.Branches.Sum(b=>b.Cooling.GeneratorKwh))&&hour.Branches.Sum(b=>b.HeatingReservationKwh)<=hour.HeatingAvailableKwh+Tol&&hour.Branches.Sum(b=>b.CoolingReservationKw)<=cold.NominalKw+Tol&&hour.HeatingKwh<=hour.HeatingAvailableKwh+Tol&&hour.CoolingKwh<=cold.NominalKw+Tol&&Equal(hour.CompressorKwh,hour.CoolingKwh/cold.Eer)&&Equal(hour.RejectionKwh,hour.CoolingKwh+hour.CompressorKwh),"group total or reserved capacity mismatch");
        var totalHeat=roomHeatKwh+roomDistributionKwh+hour.HeatingKwh;
        Need(Equal(acceptedHeat.HeatingHeatKilowattHours,totalHeat)&&Equal(acceptedHeat.DhwHeatKilowattHours,acceptedDhwKwh)&&(heat.ServesDhw||acceptedDhwKwh==0)&&Equal(acceptedHeat.CarrierInputKilowattHours+acceptedHeat.EnvironmentalHeatKilowattHours,totalHeat+acceptedDhwKwh+acceptedHeat.InputOrConversionLossKilowattHours),"accepted room/AHU/DHW and carrier balance mismatch");
        Need(heat.RatedThermalPowerKilowatts is double kw&&NN(kw)&&totalHeat+acceptedDhwKwh<=kw+Tol,"shared rated heating capacity exceeded or unresolved");
        return devices.Select(d=>new Purchase(d.DeviceId,d.Owner,d.Service,d.Carrier,values[d.DeviceId])).ToArray();
    }
}
