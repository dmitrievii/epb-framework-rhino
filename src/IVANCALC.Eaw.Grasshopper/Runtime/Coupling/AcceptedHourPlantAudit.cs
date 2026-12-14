using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Independent verifier of actual Stage-C same-hour generator receipts.
/// It reads the accepted ISO52016 zone heat vectors, not proposed setpoints,
/// and hashes every hour, plant and physical-carrier vector. This proof is
/// strictly separate from the national H5050/AC ownership decision.</summary>
public static class AcceptedHourPlantAudit
{
    public sealed record Proof(int PreparedHours,int AnnualHours,int PlantCount,
        int PhysicalHourReceipts,double AnnualRoomHeatKwh,double AnnualGeneratorHeatKwh,
        double AnnualDistributionLossKwh,double AnnualElectricityKwh,double AnnualOtherCarrierKwh,
        string AcceptedHourVectorSha256,bool WholeAcCertified,string Status)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? AnnualDhwCirculationPumpElectricityKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? AnnualDhwRecoveredZoneHeatKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? AnnualStorageRecoveredZoneHeatKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? AnnualHeatingBranchPumpElectricityKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? AnnualHeatingBranchRecoveredZoneHeatKwh {get;init;}
    }
    internal static double TankBalance(SameHourPlantSource.HourReceipt r)
    {
        if(r.DirectDhw is {} d)
        {
            if(r.Tank is not null||new[]{d.DrawLitres,d.RequiredDhwKwh,d.DeliveredDhwKwh,d.UnmetDhwKwh}.Any(x=>!double.IsFinite(x)||x< -1e-8)||
               Math.Abs(d.DeliveredDhwKwh+d.UnmetDhwKwh-d.RequiredDhwKwh)>1e-7*Math.Max(1,d.RequiredDhwKwh)||
               Math.Abs(r.Generators.Sum(g=>g.DhwHeatKilowattHours)-((d.Pipe?.GeneratorDeliveredKwh??d.DeliveredDhwKwh)+(d.Circulation?.GeneratorDeliveredKwh??0)))>1e-7*Math.Max(1,d.DeliveredDhwKwh))
                throw new InvalidOperationException("REF15B3-HF1-AUDIT-HOLD: inconsistent direct DHW receipt");
            if(d.IndependentGeneratorId is {} independent && (d.Pipe is not null||d.Circulation is not null||d.Recovery is not null||r.Generators.Count(g=>g.GeneratorId==independent)!=1||r.Generators.Any(g=>g.GeneratorId==independent?(g.Carrier.ToString()!="Electricity"||g.HeatingHeatKilowattHours!=0||Math.Abs(g.DhwHeatKilowattHours-d.DeliveredDhwKwh)>1e-8):g.DhwHeatKilowattHours!=0)))
                throw new InvalidOperationException("REF15B3-HF5-AUDIT-HOLD: independent DHW carrier or service ownership");
            if(d.Recovery is {} rec)
            {
                if(d.Pipe is null||!r.RoomHeatKwhByZone.ContainsKey(rec.ZoneId)||new[]{rec.AmbientCelsius,rec.TotalKwh,rec.ConvectiveKwh,rec.RadiantKwh}.Any(x=>!double.IsFinite(x))||rec.ConvectiveKwh<0||rec.RadiantKwh<0||Math.Abs(rec.TotalKwh-rec.ConvectiveKwh-rec.RadiantKwh)>1e-8||Math.Abs(rec.BranchKwh-d.Pipe.PipeLossKwh)>1e-8||Math.Abs(rec.LoopKwh-(d.Circulation?.LoopLossKwh??0))>1e-8||Math.Abs(rec.MotorKwh-(d.Circulation?.PumpAmbientKwh??0))>1e-8)
                    throw new InvalidOperationException("REF15B3-HF4-AUDIT-HOLD: recovered heat ownership or first law");
            }
            if(d.Pipe is {} p)
            {
                if(new[]{p.GeneratorDeliveredKwh,p.ServedLitres,p.TapDeliveredKwh,p.PipeLossKwh,p.Requested.DrawLitres,p.Requested.OnHours,p.Requested.InletCelsius,p.Requested.TapNeedKwh,p.Requested.PipeNeedKwh}.Any(x=>!double.IsFinite(x))||p.PipeLossKwh<0||p.ServedLitres<0||p.ServedLitres>d.DrawLitres+1e-7||p.Requested.PipeNeedKwh<0||Math.Abs(p.Requested.DrawLitres-d.DrawLitres)>1e-7||Math.Abs(p.Requested.TapNeedKwh-d.RequiredDhwKwh)>1e-7||Math.Abs(p.TapDeliveredKwh-d.DeliveredDhwKwh)>1e-7||Math.Abs(p.GeneratorDeliveredKwh-p.TapDeliveredKwh-p.PipeLossKwh)>1e-7*Math.Max(1,p.GeneratorDeliveredKwh))
                    throw new InvalidOperationException("REF15B3-HF3-AUDIT-HOLD: potable pipe first law");
                if(d.Circulation is {} c)
                {
                    var req=c.Requested;
                    if(string.IsNullOrWhiteSpace(req.PumpId)||new[]{c.GeneratorDeliveredKwh,c.ActualHours,c.LoopLossKwh,c.PumpElectricKwh,c.PumpToWaterKwh,c.PumpAmbientKwh,req.RequestedHours,req.SupplyCelsius,req.ReturnCelsius,req.GeneratorNeedKwh,req.LoopLossKwh,req.PumpElectricKwh,req.PumpToWaterKwh}.Any(x=>!double.IsFinite(x))||new[]{c.GeneratorDeliveredKwh,c.ActualHours,c.LoopLossKwh,c.PumpElectricKwh,c.PumpToWaterKwh,c.PumpAmbientKwh}.Any(x=>x<0)||c.ActualHours>req.RequestedHours+1e-8||Math.Abs(c.GeneratorDeliveredKwh+c.PumpToWaterKwh-c.LoopLossKwh)>1e-7||Math.Abs(c.PumpElectricKwh-c.PumpToWaterKwh-c.PumpAmbientKwh)>1e-7)
                        throw new InvalidOperationException("REF15B3-HF3-AUDIT-HOLD: circulation first law");
                    return p.GeneratorDeliveredKwh+c.GeneratorDeliveredKwh;
                }
                return p.GeneratorDeliveredKwh;
            }
            return d.DeliveredDhwKwh;
        }
        if(r.Tank is not {} t)
        {
            if(r.Generators.Any(g=>g.DhwHeatKilowattHours!=0))throw new InvalidOperationException("REF15B3-HF1-AUDIT-HOLD: orphan DHW generation");
            return 0;
        }
        var v=t.Result;
        var values=new[]{t.DrawLitres,t.RequiredDhwKwh,v.AcceptedGeneratorChargeKwh,v.DeliveredHeatingKwh,v.DhwDrawEnergyKwh,v.DhwUsefulAtRequiredTemperatureKwh,v.DhwUnmetRequiredEnergyKwh,v.OuterAmbientExchangeKwh,v.DeltaStoredKwh,v.EnergyResidualKwh,t.StartState.OuterCelsius,t.StartState.PotableCelsius,v.EndState.OuterCelsius,v.EndState.PotableCelsius};
        if(values.Any(x=>!double.IsFinite(x))||t.DrawLitres<0||t.RequiredDhwKwh<0||v.DhwUsefulAtRequiredTemperatureKwh<0||v.DhwUnmetRequiredEnergyKwh< -1e-8||
            Math.Abs(v.AcceptedGeneratorChargeKwh-r.GeneratedHeatKwh)>1e-7*Math.Max(1,r.GeneratedHeatKwh)||
            Math.Abs(v.DeliveredHeatingKwh-r.RoomHeatKwhByZone.Values.Sum()-r.NonRecoverableDistributionKwh)>1e-7*Math.Max(1,v.DeliveredHeatingKwh)||
            Math.Abs(v.EnergyResidualKwh)>1e-7*Math.Max(1,r.GeneratedHeatKwh)||
            Math.Abs(v.DhwUsefulAtRequiredTemperatureKwh+v.DhwUnmetRequiredEnergyKwh-t.RequiredDhwKwh)>1e-7*Math.Max(1,t.RequiredDhwKwh)||
            r.Generators.Any(g=>g.DhwHeatKilowattHours!=0))
            throw new InvalidOperationException("REF15B3-HF1-AUDIT-HOLD: inconsistent tank receipt");
        return v.DhwDrawEnergyKwh+v.OuterAmbientExchangeKwh+v.DeltaStoredKwh;
    }
    public static Proof Verify(
        IReadOnlyList<SameHourPlantSource.HourReceipt> receipts,
        EpbThermalBalanceResult thermal,EawIso52016HourlyMaterialization materialization,
        string sourceModelFingerprint, SharedDhw.Group? districtDhw = null)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        ArgumentNullException.ThrowIfNull(thermal);
        ArgumentNullException.ThrowIfNull(materialization);
        var zones=materialization.InputsByZoneId;
        var first=zones.Values.First();
        var steps=first.Boundary.Count;
        var init=first.InitializationHours;
        var annual=first.AnnualHours;
        if(string.IsNullOrWhiteSpace(sourceModelFingerprint)||annual is not (8760 or 8784)||
           init+annual!=steps||first.Boundary.MonthIndexOneBased is null)
            throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: missing annual provenance or unsupported time basis");
        var thermalByZone=thermal.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        if(!thermalByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(zones.Keys)||
           thermalByZone.Values.Any(z=>z.Hourly is null||z.Hourly.SignedLoadWatts.Count!=steps))
            throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: accepted ISO vectors do not cover frozen zones");
        if(receipts.Count==0 ||receipts.Any(r=>r is null))
            throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: absent physical generator receipt");
        var owners=receipts.Select(r=>r.SystemId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(receipts.Count!=steps*owners.Length ||owners.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: missing plant-hour receipt");
        var rowOwners=new Dictionary<string,string>(StringComparer.Ordinal);
        var priorTanks=new Dictionary<string,DhwTankSource.TankHour>(StringComparer.Ordinal);
        var normalized=new StringBuilder().Append("WP21-R2B-VECTOR-v1\n").Append(sourceModelFingerprint).Append('\n');
        double roomAnnual=0,genAnnual=0,lossAnnual=0,electricity=0,other=0;
        for(var h=0;h<steps;h++)
        {
            var hourRows=receipts.Where(r=>r.PreparedHour==h).OrderBy(r=>r.SystemId,StringComparer.Ordinal).ToArray();
            if(hourRows.Length!=owners.Length ||
               !hourRows.Select(x=>x.SystemId).SequenceEqual(owners))
                throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: duplicate, lost or shifted physical device hour");
            var claimed=new HashSet<string>(StringComparer.Ordinal);
            foreach(var r in hourRows)
            {
                if(string.IsNullOrWhiteSpace(r.Source)||!r.Source.StartsWith("MODEL:WP21-R2B:",StringComparison.Ordinal)||
                   r.RoomHeatKwhByZone.Count==0||r.Generators.Count==0||
                   !double.IsFinite(r.GeneratedHeatKwh)||!double.IsFinite(r.NonRecoverableDistributionKwh)||
                   !double.IsFinite(r.CarrierInputKwh)||r.GeneratedHeatKwh<0||
                   r.NonRecoverableDistributionKwh<0||r.CarrierInputKwh<0)
                    throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: incomplete or nonfinite physical source receipt");
                normalized.Append(h).Append('|').Append(r.SystemId).Append('|').Append(r.Source).Append('|');
                var roomKwh=0d;
                foreach(var (zone,value) in r.RoomHeatKwhByZone.OrderBy(x=>x.Key,StringComparer.Ordinal))
                {
                    if(!claimed.Add(zone)||!zones.ContainsKey(zone)||!double.IsFinite(value)||value<0)
                        throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: shared zone heat or missing source owner");
                    var native=thermalByZone[zone].Hourly!.SignedLoadWatts[h];
                    var expected=Math.Max(0,native)*zones[zone].Boundary.DurationSeconds[h]/3_600_000d;
                    if(Math.Abs(expected-value)>1e-7*Math.Max(1,expected))
                        throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: accepted ISO heat != physical generator room heat: "+zone+"/"+h);
                    var oldOwner=rowOwners.GetValueOrDefault(zone);
                    if(oldOwner is not null && oldOwner!=r.SystemId)
                        throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: plant zone owner changed during year");
                    rowOwners[zone]=r.SystemId;
                    normalized.Append(zone).Append('=').Append(value.ToString("R",CultureInfo.InvariantCulture)).Append(';');
                    roomKwh+=value;
                }
                var generatedFromComponents=r.Generators.Sum(g=>g.HeatingHeatKilowattHours+g.DhwHeatKilowattHours);
                var inputFromComponents=r.Generators.Sum(g=>g.CarrierInputKilowattHours);
                if(Math.Abs(generatedFromComponents-r.GeneratedHeatKwh)>1e-7*Math.Max(1,r.GeneratedHeatKwh)||
                   Math.Abs(inputFromComponents-r.CarrierInputKwh)>1e-7*Math.Max(1,r.CarrierInputKwh)||
                   Math.Abs(roomKwh+r.NonRecoverableDistributionKwh+TankBalance(r)+(r.AhuHeatingCoils?.Sum(c=>c.GeneratorKwh)??r.AhuHeatingCoil?.GeneratorKwh??0)+(r.HeatingBranches?.Sum(b=>b.PipeHeatKwh)??0)-r.GeneratedHeatKwh)>1e-7*Math.Max(1,r.GeneratedHeatKwh))
                    throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: generator, emitter and distribution first-law mismatch");
                if(r.Tank is {} t)
                {
                    if(priorTanks.TryGetValue(r.SystemId,out var previous) && (previous.StorageId!=t.StorageId||previous.Result.EndState!=t.StartState)||h>0&&!priorTanks.ContainsKey(r.SystemId)||priorTanks.Any(x=>x.Key!=r.SystemId&&x.Value.StorageId==t.StorageId))
                        throw new InvalidOperationException("REF15B3-HF1-AUDIT-HOLD: storage identity or state discontinuity");
                    if(t.Recovery is {} rec && (!r.RoomHeatKwhByZone.ContainsKey(rec.ZoneId)||new[]{rec.AmbientCelsius,rec.TotalKwh,rec.ConvectiveKwh,rec.RadiantKwh}.Any(x=>!double.IsFinite(x))||rec.MatrixAppliedKwh is not {} applied||!double.IsFinite(applied)||Math.Abs(rec.TotalKwh-applied)>2.1e-8||Math.Abs(rec.TotalKwh-t.Result.OuterAmbientExchangeKwh)>1e-8||Math.Abs(rec.TotalKwh-rec.ConvectiveKwh-rec.RadiantKwh)>1e-8))
                        throw new InvalidOperationException("HF5 storage zone exchange audit mismatch");
                    if(priorTanks.TryGetValue(r.SystemId,out var prior)&&((prior.Recovery is null)!=(t.Recovery is null)||prior.Recovery?.ZoneId!=t.Recovery?.ZoneId))
                        throw new InvalidOperationException("HF5 storage recovery recipient changed");
                    priorTanks[r.SystemId]=t;
                    normalized.Append("|TANK|").Append(System.Text.Json.JsonSerializer.Serialize(t));
                }
                else if(priorTanks.ContainsKey(r.SystemId))throw new InvalidOperationException("REF15B3-HF1-AUDIT-HOLD: missing storage hour");
                if(r.DirectDhw is {} d)normalized.Append("|DIRECT_DHW|").Append(System.Text.Json.JsonSerializer.Serialize(d));
                if(r.AhuHeatingCoils is {} group)
                {
                    if(r.AhuHeatingCoil is not null||group.Count<2||r.Generators.Count!=1||r.Tank is not null||group.Select(c=>c.AhuId).Distinct(StringComparer.Ordinal).Count()!=group.Count||group.Select(c=>c.CoilId).Distinct(StringComparer.Ordinal).Count()!=group.Count||group.Any(c=>c.GeneratorId!=r.Generators[0].GeneratorId||!double.IsFinite(c.GeneratorKwh)||c.GeneratorKwh<0||c.GeneratorKwh>c.AvailableGeneratorKwh+1e-8||!double.IsFinite(c.DeliveredKwh)||c.DeliveredKwh<0||c.DeliveredKwh>c.RequestedKwh+1e-8||Math.Abs((c.ActualSupplyCelsius-c.PassiveSupplyCelsius)*c.AirCapacityKwhPerK-c.DeliveredKwh)>1e-8))
                        throw HeatingCoil.Hold("group coil identity or first law");
                    normalized.Append("|AHU_GROUP|").Append(System.Text.Json.JsonSerializer.Serialize(group));
                }
                if(r.AhuHeatingCoil is {} coil)
                {
                    if(r.Tank is not null||r.Generators.Count!=1||r.Generators[0].GeneratorId!=coil.GeneratorId||
                        (r.DirectDhw is not null && (districtDhw is null||districtDhw.GeneratorId!=coil.GeneratorId||r.Generators[0].Carrier.ToString()!="DistrictHeat"||!districtDhw.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(r.RoomHeatKwhByZone.Keys)||r.DirectDhw.Pipe is not null||r.DirectDhw.Circulation is not null||r.DirectDhw.Recovery is not null||r.DirectDhw.IndependentGeneratorId is not null||Math.Abs(r.CarrierInputKwh-r.GeneratedHeatKwh)>1e-8||Math.Abs(r.DirectDhw.RequiredDhwKwh-districtDhw.Direct.NeedKwh(r.DirectDhw.DrawLitres))>1e-8))||
                        (districtDhw is not null&&r.DirectDhw is null)||
                        new[]{coil.DeliveredKwh,coil.RequestedKwh,coil.AvailableGeneratorKwh,coil.ReservedRoomDistributionKwh,coil.WaterSupplyCelsius,coil.PassiveSupplyCelsius,coil.ActualSupplyCelsius,coil.AirCapacityKwhPerK}.Any(x=>!double.IsFinite(x))||
                        coil.DeliveredKwh<0||coil.DeliveredKwh>coil.RequestedKwh+1e-8||r.Generators[0].HeatingHeatKilowattHours>coil.AvailableGeneratorKwh+1e-8||(coil.CalendarOff?(coil.AirCapacityKwhPerK!=0||coil.RequestedKwh!=0||coil.DeliveredKwh!=0||coil.PassiveSupplyCelsius!=coil.ActualSupplyCelsius||coil.IsReheat||coil.WaterSide is not null||coil.Distribution is not null):coil.AirCapacityKwhPerK<=0)||
                        Math.Abs((coil.ActualSupplyCelsius-coil.PassiveSupplyCelsius)*coil.AirCapacityKwhPerK-coil.DeliveredKwh)>1e-8)
                        throw HeatingCoil.Hold("coil and generator first law");
                    normalized.Append("|AHU_COIL|").Append(System.Text.Json.JsonSerializer.Serialize(coil));
                }
                if(r.HeatingBranches is {} branches)
                {
                    if(!branches.Select(b=>b.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(r.RoomHeatKwhByZone.Keys)||branches.Count!=r.RoomHeatKwhByZone.Count||branches.SelectMany(b=>new[]{b.CircuitId,b.PumpId}).Distinct(StringComparer.Ordinal).Count()!=2*branches.Count||branches.Any(b=>new[]{b.OnHours,b.PipeHeatKwh,b.PumpElectricKwh,b.PumpZoneHeatKwh,b.PumpExternalHeatKwh}.Any(v=>!double.IsFinite(v)||v<0)||b.OnHours>1||Math.Abs(b.PumpElectricKwh-b.PumpZoneHeatKwh-b.PumpExternalHeatKwh)>1e-9))
                        throw new InvalidOperationException("HF2C-HF5-AUDIT-HOLD: branch identity or first law");
                    normalized.Append("|HEATING_BRANCHES|").Append(System.Text.Json.JsonSerializer.Serialize(branches));
                }
                normalized.Append('L').Append(r.NonRecoverableDistributionKwh.ToString("R",CultureInfo.InvariantCulture))
                    .Append('G').Append(r.GeneratedHeatKwh.ToString("R",CultureInfo.InvariantCulture))
                    .Append('E').Append(r.CarrierInputKwh.ToString("R",CultureInfo.InvariantCulture));
                foreach(var gen in r.Generators.OrderBy(g=>g.GeneratorId,StringComparer.Ordinal))
                {
                    if(string.IsNullOrWhiteSpace(gen.GeneratorId)||
                       !double.IsFinite(gen.HeatingHeatKilowattHours)||!double.IsFinite(gen.CarrierInputKilowattHours))
                        throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: invalid generator identity or energy");
                    normalized.Append('|').Append(gen.GeneratorId).Append(':').Append(gen.Carrier)
                        .Append(':').Append(gen.HeatingHeatKilowattHours.ToString("R",CultureInfo.InvariantCulture))
                        .Append(':').Append(gen.CarrierInputKilowattHours.ToString("R",CultureInfo.InvariantCulture));
                    if(r.DirectDhw is not null)normalized.Append(':').Append(gen.DhwHeatKilowattHours.ToString("R",CultureInfo.InvariantCulture));
                    if(h>=init)
                    {
                        if(gen.Carrier==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056EnergyCarrier.Electricity)
                            electricity+=gen.CarrierInputKilowattHours;
                        else other+=gen.CarrierInputKilowattHours;
                    }
                }
                normalized.Append('\n');
                if(h>=init){roomAnnual+=roomKwh;genAnnual+=r.GeneratedHeatKwh;lossAnnual+=r.NonRecoverableDistributionKwh;}
            }
            if(!claimed.SetEquals(zones.Keys))
                throw new InvalidOperationException("WP21-R2B-AUDIT-HOLD: missing zone ownership at hour "+h);
        }
        var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized.ToString()))).ToLowerInvariant();
        return new Proof(steps,annual,owners.Length,receipts.Count,roomAnnual,genAnnual,lossAnnual,
            electricity,other,hash,false,"SAME_HOUR_NATIVE_PHYSICAL_SOURCE_PASS; NATIONAL_H5050_AC_HOLD"){
            AnnualHeatingBranchPumpElectricityKwh=receipts.Any(r=>r.HeatingBranches is not null)?receipts.Where(r=>r.PreparedHour>=init).Sum(r=>r.HeatingBranches?.Sum(b=>b.PumpElectricKwh)??0):null,
            AnnualHeatingBranchRecoveredZoneHeatKwh=receipts.Any(r=>r.HeatingBranches is not null)?receipts.Where(r=>r.PreparedHour>=init).Sum(r=>r.HeatingBranches?.Sum(b=>b.ZoneHeatKwh)??0):null,
            AnnualStorageRecoveredZoneHeatKwh=receipts.Any(r=>r.Tank?.Recovery is not null)?receipts.Where(r=>r.PreparedHour>=init).Sum(r=>r.Tank?.Recovery?.TotalKwh??0):null,
            AnnualDhwRecoveredZoneHeatKwh=receipts.Any(r=>r.DirectDhw?.Recovery is not null)?receipts.Where(r=>r.PreparedHour>=init).Sum(r=>r.DirectDhw?.Recovery?.TotalKwh??0):null,
            AnnualDhwCirculationPumpElectricityKwh=receipts.Any(r=>r.DirectDhw?.Circulation is not null)?receipts.Where(r=>r.PreparedHour>=init).Sum(r=>r.DirectDhw?.Circulation?.PumpElectricKwh??0):null};
    }
}
