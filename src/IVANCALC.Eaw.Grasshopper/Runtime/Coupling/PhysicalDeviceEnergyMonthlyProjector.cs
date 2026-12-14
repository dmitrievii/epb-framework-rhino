using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// WP-21 R2 E-R1. A READ-ONLY calendar view of the SINGLE accepted-hour physical
/// device energy source. Not a second carrier ledger and NEVER a monthly dispatch.
/// EN physical energy is authoritative for the engineering month; Austrian
/// regulatory assessments use their own explicitly identified calculation basis.
/// A national H505x estimate is not required to equal differently defined
/// measured / physically executed device electricity.
/// </summary>
public static class PhysicalDeviceEnergyMonthlyProjector
{
    public sealed record DeviceMonth(string DeviceId,string ZoneId,string Service,string Carrier,
        IReadOnlyList<double> MonthsKwh,string Source)
    {
        public double AnnualKwh=>MonthsKwh.Sum();
    }
    public sealed record AssessmentComparison(string ZoneId,string NormativeMethod,
        double PhysicalAnnualKwh,double NormativeAnnualKwh,double DifferenceKwh,
        bool SameCalculationBasis,bool PhysicalAccountingValid,string Interpretation);
    public sealed record Proof(int AnnualHours,int InitializationHours,
        IReadOnlyList<DeviceMonth> Devices,string PhysicalReceiptSha256,
        string ProjectionSha256,IReadOnlyList<string> Holds,
        bool PhysicalMonthConserved,bool FullBuildingPhysicalAcCertified,
        bool AustrianRegulatoryAcCertified)
    {
        public double AnnualElectricityKwh=>Devices.Where(d=>d.Carrier=="Electricity").Sum(d=>d.AnnualKwh);
        public double AnnualGaseousFossilKwh=>Devices.Where(d=>d.Carrier=="NaturalGas").Sum(d=>d.AnnualKwh);
    }
    private static InvalidOperationException Fail(string detail)=>
        new("WP21-R2E1-PHYSICAL-MONTH-HOLD:"+detail);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static string Carrier(H5056EnergyCarrier value)=>value switch
    {
        H5056EnergyCarrier.Electricity=>"Electricity",
        H5056EnergyCarrier.NaturalGas=>"NaturalGas",
        H5056EnergyCarrier.HeatingOil=>"HeatingOil",
        H5056EnergyCarrier.Biomass=>"Biomass",
        _=>throw Fail("UNSUPPORTED_CARRIER:"+value)
    };
    private static IReadOnlyList<double> Frozen(double[] x)=>Array.AsReadOnly((double[])x.Clone());

    /// <summary>Replays actual source hours on the SOURCE ISO calendar, excluding
    /// the preparation/warm-up period. Only represented, uniquely identified
    /// services may enter the physical monthly projection. Missing families are
    /// explicit Holds, never zero-energy substitutes.</summary>
    public static Proof Project(EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<FixedSpeedSingleBranchHydronicHourSource.HourReceipt> accepted,
        HydronicAcceptedHourAudit.Proof audit,
        PhysicalNationalCandidates.LightingPreparation? lighting=null,
        IReadOnlyDictionary<string,IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh>>? acceptedFanMonths=null)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(accepted);
        ArgumentNullException.ThrowIfNull(audit);
        if(materialization.InputsByZoneId.Count==0)throw Fail("EMPTY_SOURCE_ZONES");
        var inputs=materialization.InputsByZoneId;
        var first=inputs.Values.First();
        int initial=first.InitializationHours,annual=first.AnnualHours,total=initial+annual;
        var month=first.Boundary.MonthIndexOneBased;
        if(annual is not (8760 or 8784)||initial<0||total!=first.Boundary.Count||
           month is null||month.Count!=total||month.Any(m=>m is <1 or >12)||
           inputs.Values.Any(x=>x.InitializationHours!=initial||x.AnnualHours!=annual||
               x.Boundary.Count!=total||x.Boundary.MonthIndexOneBased is null||
               !x.Boundary.MonthIndexOneBased.SequenceEqual(month)))
            throw Fail("ISO_MONTH_AXIS_OR_ZONE_CALENDAR_MISMATCH");
        if(audit.PreparedHours!=total||audit.AnnualHours!=annual||
           audit.Receipts!=accepted.Count||accepted.Count!=total*inputs.Count||
           audit.PhysicalReceiptSha256.Length!=64)
            throw Fail("INDEPENDENT_PHYSICAL_AUDIT_OR_HOUR_COUNT_MISSING");
        var byZone=accepted.GroupBy(x=>x.ZoneId,StringComparer.Ordinal)
            .ToDictionary(g=>g.Key,g=>g.OrderBy(x=>x.PreparedHour).ToArray(),StringComparer.Ordinal);
        if(!byZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(inputs.Keys))
            throw Fail("PHYSICAL_ZONE_ROSTER_INCOMPLETE");
        var devices=new List<DeviceMonth>();
        var deviceIds=new HashSet<string>(StringComparer.Ordinal);
        var holds=new List<string>();
        void Add(string id,string zone,string service,string carrier,double[] monthly,string source)
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(zone)||
               string.IsNullOrWhiteSpace(source)||!deviceIds.Add(id))
                throw Fail("MISSING_OR_DUPLICATE_CROSS_SERVICE_DEVICE_ID:"+id);
            if(monthly.Length!=12||monthly.Any(v=>!double.IsFinite(v)||v<0))
                throw Fail("INVALID_DEVICE_MONTH:"+id);
            devices.Add(new(id,zone,service,carrier,Frozen(monthly),source));
        }
        foreach(var (zone,rows) in byZone.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            if(rows.Length!=total||rows.Where((r,i)=>r.PreparedHour!=i||r.ZoneId!=zone).Any()||
               rows.Select(x=>x.GeneratorId).Distinct(StringComparer.Ordinal).Count()!=1||
               rows.Select(x=>x.PumpId).Distinct(StringComparer.Ordinal).Count()!=1||
               rows.Select(x=>x.Carrier).Distinct().Count()!=1)
                throw Fail("MISSING_DUPLICATED_OR_REASSIGNED_HOUR:"+zone);
            var gen=new double[12]; var pump=new double[12];
            double genYear=0,pumpYear=0;
            foreach(var r in rows)
            {
                if(!double.IsFinite(r.GeneratorCarrierKwh)||r.GeneratorCarrierKwh<0||
                   !double.IsFinite(r.PumpElectricityKwh)||r.PumpElectricityKwh<0||
                   r.GeneratorId!=rows[0].GeneratorId||r.PumpId!=rows[0].PumpId||
                   r.SystemId!=rows[0].SystemId||r.Carrier!=rows[0].Carrier)
                    throw Fail("DEVICE_OR_CARRIER_REASSIGNED:"+zone);
                if(r.PreparedHour<initial)continue; // validate but exclude warm-up energy
                int m=month[r.PreparedHour]-1;
                gen[m]+=r.GeneratorCarrierKwh; pump[m]+=r.PumpElectricityKwh;
                genYear+=r.GeneratorCarrierKwh; pumpYear+=r.PumpElectricityKwh;
            }
            if(!Near(gen.Sum(),genYear)||!Near(pump.Sum(),pumpYear))
                throw Fail("MONTHLY_RECONCILIATION_FAILED:"+zone);
            Add(rows[0].GeneratorId,zone,"SpaceHeatingGenerator",Carrier(rows[0].Carrier),gen,
                "EN15316/SAME_ACCEPTED_HOURS:"+audit.PhysicalReceiptSha256);
            Add(rows[0].PumpId,zone,"HeatingCirculationPump","Electricity",pump,
                "EN15316-3/SAME_ACCEPTED_HOURS:"+audit.PhysicalReceiptSha256);
        }
        if(lighting is not null)
        {
            holds.AddRange(lighting.Holds.Where(h=>h!="LIGHTING:H5059_PER_LUMINAIRE_DEVICE_SOURCE_NOT_CLOSED"));
            foreach(var lamp in lighting.Candidates)
            {
                if(lamp.AcceptedSourceSha256!=lighting.PhysicalLightingSha256||
                   lamp.AcceptedSourceSha256.Length!=64||!inputs.ContainsKey(lamp.ZoneId))
                    throw Fail("LUMINAIRE_SOURCE_OR_ZONE_UNPROVEN:"+lamp.DeviceId);
                Add(lamp.DeviceId,lamp.ZoneId,"Lighting","Electricity",
                    lamp.AcceptedElectricityKwh.ToArray(),
                    "EN15193/ACCEPTED_LUX_HOURS:"+lamp.AcceptedSourceSha256);
            }
            if(lighting.Candidates.Count==0)holds.Add("LIGHTING:NO_EXCLUSIVELY_IDENTIFIED_DEVICES");
        }
        else holds.Add("LIGHTING:NO_ACCEPTED_DEVICE_RESOLVED_HOURS");
        if(acceptedFanMonths is null)
            holds.Add("VENTILATION:NO_UNIQUE_ACCEPTED_FAN_MONTHS");
        else
        {
            foreach(var (id,monthly) in acceptedFanMonths.OrderBy(x=>x.Key,StringComparer.Ordinal))
                Add(id,"AHU","VentilationFan","Electricity",monthly.ToArray(),
                    "EN16798-5-1/ACCEPTED_HOURS_AND_FROZEN_FAN_ID");
            if(acceptedFanMonths.Count==0)holds.Add("VENTILATION:EMPTY_FAN_ROSTER");
        }
        holds.Add("AC:OTHER_SERVICES_AND_EXPORTS_NOT_YET_CLOSED");
        var serial=new StringBuilder("WP21-R2E1-V1\n").Append(audit.PhysicalReceiptSha256).Append('\n')
            .Append(initial).Append('|').Append(annual).Append('\n');
        foreach(var d in devices.OrderBy(x=>x.DeviceId,StringComparer.Ordinal))
        {
            serial.Append(d.DeviceId).Append('|').Append(d.ZoneId).Append('|')
                .Append(d.Service).Append('|').Append(d.Carrier).Append('|').Append(d.Source);
            foreach(var val in d.MonthsKwh)serial.Append('|').Append(val.ToString("R",CultureInfo.InvariantCulture));
            serial.Append('\n');
        }
        var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serial.ToString())))
            .ToLowerInvariant();
        return new(annual,initial,devices.AsReadOnly(),audit.PhysicalReceiptSha256,
            hash,holds.Distinct(StringComparer.Ordinal).ToArray(),true,false,false);
    }

    // Same accepted shared-generator hours, not an additional dispatch or national ledger.
    public sealed record SharedGeneratorMonth(string SystemId,string GeneratorId,
        H5056EnergyCarrier PhysicalCarrier,H5050EnergyCarrier? H5050CarrierClassification,
        IReadOnlyList<double> CarrierInputKwh,IReadOnlyList<double> GeneratedHeatKwh);
    public sealed record SharedPlantMonth(string SystemId,IReadOnlyList<double> RoomHeatKwh,
        IReadOnlyList<double> DistributionLossKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? TankNetEnergyKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? DirectDhwHeatKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? DhwTapHeatKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? DhwBranchLossKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? DhwCirculationPumpElectricityKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? DhwCirculationLoopLossKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? DhwRecoveredZoneHeatKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<double>? StorageRecoveredZoneHeatKwh {get;init;}
    }
    public sealed record SharedGeneratorProof(int AnnualHours,int InitializationHours,
        IReadOnlyList<SharedGeneratorMonth> Devices,IReadOnlyList<SharedPlantMonth> Plants,
        string AcceptedHourSha256,string ProjectionSha256,bool PhysicalMonthConserved,
        bool NationalPostingAdmitted,IReadOnlyList<string> Holds);

    public static SharedGeneratorProof ProjectSharedGenerators(EawIso52016HourlyMaterialization mat,
        IReadOnlyList<SameHourPlantSource.HourReceipt> accepted,
        AcceptedHourPlantAudit.Proof audit,EawBuildingSystems systems)
    {
        var first=mat.InputsByZoneId.Values.First();
        int init=first.InitializationHours,annual=first.AnnualHours,total=init+annual;
        var months=first.Boundary.MonthIndexOneBased;
        if(months is null||months.Count!=total||months.Any(m=>m is <1 or >12)||
           annual is not (8760 or 8784)||audit.PreparedHours!=total||audit.AnnualHours!=annual||
           audit.PhysicalHourReceipts!=accepted.Count||audit.AcceptedHourVectorSha256.Length!=64||
           mat.InputsByZoneId.Values.Any(x=>x.InitializationHours!=init||x.AnnualHours!=annual||
               x.Boundary.MonthIndexOneBased is null||!x.Boundary.MonthIndexOneBased.SequenceEqual(months)))
            throw Fail("SHARED_GENERATOR_CALENDAR_OR_AUDIT");
        var roster=systems.HourlySourceCouplingLinks.ToDictionary(l=>"HeatingSystem-"+(l.HeatingSystemIndex+1),
            l=>systems.Heating[l.HeatingSystemIndex].Data??throw Fail("MISSING_HEATING_OWNER"),StringComparer.Ordinal);
        var grouped=accepted.GroupBy(r=>r.SystemId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.OrderBy(r=>r.PreparedHour).ToArray(),StringComparer.Ordinal);
        if(roster.Count!=audit.PlantCount||!grouped.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(roster.Keys))
            throw Fail("SHARED_PLANT_ROSTER_MISMATCH");
        var devices=new List<SharedGeneratorMonth>();var plants=new List<SharedPlantMonth>();
        var holds=new List<string>{"H5056:PHYSICAL_DELIVERY_IS_NOT_NORMATIVE_IDEAL_NEED", "H5057:NO_ACCEPTED_NATIONAL_VENTILATION_DEVICE_ROWS",
            "H5058:NO_ACCEPTED_NATIONAL_COOLING_DEVICE_ROWS","H5050:INDEPENDENT_REFERENCE_ALLOWABLE_AND_FULL_SERVICE_SETTLEMENT_OPEN"};
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var (system,rows) in grouped.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            var owner=roster[system];
            var gens=owner.ResolvedGenerationPlant?.Generators.ToDictionary(g=>g.Id,StringComparer.Ordinal)??throw Fail("MISSING_GENERATOR_ROSTER");
            var independent=systems.Dhw.Any(d=>d.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator is not null)?DhwTankSource.ResolveDirect(systems,owner)?.IndependentGenerator:null;
            if(independent is not null&&!gens.TryAdd(independent.Id,independent))throw Fail("INDEPENDENT_DHW_DUPLICATE_ID");
            if(rows.Length!=total||rows.Where((r,h)=>r.PreparedHour!=h).Any()||gens.Keys.Any(id=>!ids.Add(id)))throw Fail("DUPLICATE_OR_MISSING_SHARED_DEVICE_HOUR");
            var carrier=gens.Keys.ToDictionary(k=>k,_=>new double[12],StringComparer.Ordinal);
            var heat=gens.Keys.ToDictionary(k=>k,_=>new double[12],StringComparer.Ordinal);
            var room=new double[12];var loss=new double[12];var tank=new double[12];var direct=new double[12];var tap=new double[12];var branch=new double[12];var circPump=new double[12];var circLoss=new double[12];
            foreach(var r in rows)
            {
                if(r.Generators.Count!=gens.Count||!r.Generators.Select(g=>g.GeneratorId).ToHashSet(StringComparer.Ordinal).SetEquals(gens.Keys)||
                   r.RoomHeatKwhByZone.Count!=owner.ZoneIds.Count||!r.RoomHeatKwhByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(owner.ZoneIds.Select(z=>z.Value))||
                   !Near(r.Generators.Sum(g=>g.CarrierInputKilowattHours),r.CarrierInputKwh)||
                   !Near(r.Generators.Sum(g=>g.HeatingHeatKilowattHours+g.DhwHeatKilowattHours),r.GeneratedHeatKwh)||
                   !Near(r.RoomHeatKwhByZone.Values.Sum()+r.NonRecoverableDistributionKwh+AcceptedHourPlantAudit.TankBalance(r),r.GeneratedHeatKwh)||
                   r.RoomHeatKwhByZone.Values.Any(v=>!double.IsFinite(v)||v<0)||
                   !double.IsFinite(r.NonRecoverableDistributionKwh)||r.NonRecoverableDistributionKwh<0)
                    throw Fail("SHARED_RECEIPT_OWNERSHIP_OR_BALANCE:"+system);
                int m=months[r.PreparedHour]-1;
                foreach(var g in r.Generators)
                {
                    if(g.Carrier!=gens[g.GeneratorId].Carrier||!double.IsFinite(g.CarrierInputKilowattHours)||g.CarrierInputKilowattHours<0||
                       !double.IsFinite(g.HeatingHeatKilowattHours)||g.HeatingHeatKilowattHours<0||!double.IsFinite(g.DhwHeatKilowattHours)||g.DhwHeatKilowattHours<0||r.DirectDhw is null&&g.DhwHeatKilowattHours!=0)
                        throw Fail("GENERATOR_CARRIER_OR_SERVICE_MISMATCH:"+g.GeneratorId);
                    if(r.PreparedHour<init)continue;
                    carrier[g.GeneratorId][m]+=g.CarrierInputKilowattHours;heat[g.GeneratorId][m]+=g.HeatingHeatKilowattHours+g.DhwHeatKilowattHours;
                }
                if(r.PreparedHour<init)continue;
                room[m]+=r.RoomHeatKwhByZone.Values.Sum();loss[m]+=r.NonRecoverableDistributionKwh;if(r.Tank is not null)tank[m]+=AcceptedHourPlantAudit.TankBalance(r);
                if(r.DirectDhw is {} d){direct[m]+=AcceptedHourPlantAudit.TankBalance(r);tap[m]+=d.DeliveredDhwKwh;branch[m]+=d.Pipe?.PipeLossKwh??0;circPump[m]+=d.Circulation?.PumpElectricKwh??0;circLoss[m]+=d.Circulation?.LoopLossKwh??0;}
            }
            for(int m=0;m<12;m++)if(!Near(heat.Values.Sum(v=>v[m]),room[m]+loss[m]+tank[m]+direct[m]))throw Fail("SHARED_MONTH_BALANCE:"+system);
            plants.Add(new SharedPlantMonth(system,Frozen(room),Frozen(loss)){TankNetEnergyKwh=rows.Any(x=>x.Tank is not null)?Frozen(tank):null,DirectDhwHeatKwh=rows.Any(x=>x.DirectDhw is not null)?Frozen(direct):null,DhwTapHeatKwh=rows.Any(x=>x.DirectDhw?.Pipe is not null)?Frozen(tap):null,DhwBranchLossKwh=rows.Any(x=>x.DirectDhw?.Pipe is not null)?Frozen(branch):null,DhwCirculationPumpElectricityKwh=rows.Any(x=>x.DirectDhw?.Circulation is not null)?Frozen(circPump):null,DhwCirculationLoopLossKwh=rows.Any(x=>x.DirectDhw?.Circulation is not null)?Frozen(circLoss):null,StorageRecoveredZoneHeatKwh=rows.Any(x=>x.Tank?.Recovery is not null)?Frozen(Enumerable.Range(1,12).Select(m=>rows.Where(r=>r.PreparedHour>=init&&months[r.PreparedHour]==m).Sum(r=>r.Tank?.Recovery?.TotalKwh??0)).ToArray()):null,DhwRecoveredZoneHeatKwh=rows.Any(x=>x.DirectDhw?.Recovery is not null)?Frozen(Enumerable.Range(1,12).Select(m=>rows.Where(r=>r.PreparedHour>=init&&months[r.PreparedHour]==m).Sum(r=>r.DirectDhw?.Recovery?.TotalKwh??0)).ToArray()):null});
            foreach(var g in gens.Values.OrderBy(x=>x.Id,StringComparer.Ordinal))
            {
                // No default electricity or preset-based supplier assumptions.
                H5050EnergyCarrier? classified=g.Carrier is H5056EnergyCarrier.Electricity or H5056EnergyCarrier.NaturalGas or
                    H5056EnergyCarrier.HeatingOil or H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or
                    H5056EnergyCarrier.WoodChips or H5056EnergyCarrier.Hydrogen
                    ? H5050EnergyFlowFactory.MapCarrier(g.Carrier,owner.ResolvedPreset) : null;
                if(classified is null)holds.Add("H5050:UNRESOLVED_SUPPLIER_OR_MIXED_CARRIER:"+g.Id);
                devices.Add(new(system,g.Id,g.Carrier,classified,Frozen(carrier[g.Id]),Frozen(heat[g.Id])));
            }
        }
        if(!Near(devices.Sum(d=>d.CarrierInputKwh.Sum()),audit.AnnualElectricityKwh+audit.AnnualOtherCarrierKwh)||
           !Near(devices.Where(d=>d.PhysicalCarrier==H5056EnergyCarrier.Electricity).Sum(d=>d.CarrierInputKwh.Sum()),audit.AnnualElectricityKwh)||
           !Near(plants.Sum(p=>p.DhwCirculationPumpElectricityKwh?.Sum()??0),audit.AnnualDhwCirculationPumpElectricityKwh??0)||
           !Near(plants.Sum(p=>p.DhwRecoveredZoneHeatKwh?.Sum()??0),audit.AnnualDhwRecoveredZoneHeatKwh??0)||
           !Near(plants.Sum(p=>p.StorageRecoveredZoneHeatKwh?.Sum()??0),audit.AnnualStorageRecoveredZoneHeatKwh??0)||
           !Near(devices.Sum(d=>d.GeneratedHeatKwh.Sum()),audit.AnnualGeneratorHeatKwh)||
           !Near(plants.Sum(p=>p.RoomHeatKwh.Sum()),audit.AnnualRoomHeatKwh)||
           !Near(plants.Sum(p=>p.DistributionLossKwh.Sum()),audit.AnnualDistributionLossKwh))throw Fail("SHARED_ANNUAL_AUDIT_MISMATCH");
        var hash=EawFingerprint.Of(new{annual,init,audit.AcceptedHourVectorSha256,Devices=devices,Plants=plants});
        return new(annual,init,devices.AsReadOnly(),plants.AsReadOnly(),audit.AcceptedHourVectorSha256,hash,true,false,holds.AsReadOnly());
    }

    // Scoped ordinary Multi-AHU result: exactly the two already committed purchase
    // transactions, with the physical H5057 owner partition (not national component identity).
    public sealed record GroupFanOwner(string DeviceId,string EquipmentNodeId,string AhuId,
        IReadOnlyList<string> ZoneIds,string RltPresetId,string RltSystemKind,bool NativeComponentBound);
    public sealed record GroupDeviceMonth(AcceptedDeviceEnergyTransaction.Device Device,
        IReadOnlyList<double> MonthsKwh,H5050EnergyCarrier? H5050CarrierClassification,
        H5050EnergyUse? H5050CandidateUse,GroupFanOwner? H5057Owner)
    { public double AnnualKwh=>MonthsKwh.Sum(); }
    public sealed record GroupProof(int AnnualHours,int InitializationHours,long AcceptedDeviceHourReceipts,
        string PlantChainSha256,string CrossServiceChainSha256,string ProjectionSha256,
        IReadOnlyList<GroupDeviceMonth> Devices,bool PhysicalMonthConserved,bool NationalPostingAdmitted,
        IReadOnlyList<string> Holds)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public GroupComponentSettlement.Proof? ComponentSettlement {get;init;}
    }
    internal static GroupProof ProjectGroup(EawBuildingSystems systems,EawIso52016HourlyMaterialization mat,
        AcceptedDeviceEnergyTransaction.CalendarProjection plant,
        AcceptedDeviceEnergyTransaction.CalendarProjection cross,
        AcceptedHourPlantAudit.Proof audit,En16798Part51ClosedLoop loop)
    {
        var first=mat.InputsByZoneId.Values.First();var initial=first.InitializationHours;var annual=first.AnnualHours;
        var months=first.Boundary.MonthIndexOneBased??throw Fail("GROUP_SOURCE_MONTH_CALENDAR");
        var all=plant.Devices.Concat(cross.Devices).ToArray();
        if(plant.AnnualHours!=annual||cross.AnnualHours!=annual||plant.InitializationHours!=initial||cross.InitializationHours!=initial||
           audit.AnnualHours!=annual||audit.PreparedHours!=initial+annual||audit.PlantCount!=1||
           plant.DeviceHourReceipts!=(long)(initial+annual)*plant.Devices.Count||cross.DeviceHourReceipts!=(long)(initial+annual)*cross.Devices.Count||
           all.Select(d=>d.Device.DeviceId).Distinct(StringComparer.Ordinal).Count()!=all.Length||
           all.Any(d=>d.MonthsKwh.Count!=12||d.MonthsKwh.Any(v=>!double.IsFinite(v)||v<0)))throw Fail("GROUP_ACCEPTED_DEVICE_MONTH_ROSTER");
        var owners=AhuNormativeProjection.BindOrdinaryOwners(systems);
        var fans=systems.PhysicalDeviceNodes.Where(d=>d.Owner=="VENTILATION").ToDictionary(d=>d.DeviceId,StringComparer.Ordinal);
        var networkOwners=systems.NativeAirNetworks.SelectMany(n=>n.Fans.Select(f=>(Key:n.AhuId+"|"+f.Id,Ahu:n.AhuId))).ToDictionary(x=>x.Key,x=>x.Ahu,StringComparer.Ordinal);
        if(!fans.Values.Select(f=>f.EquipmentNodeId).ToHashSet(StringComparer.Ordinal).SetEquals(networkOwners.Keys)||
           !cross.Devices.Where(d=>d.Device.Service=="MechanicalFan").Select(d=>d.Device.DeviceId).ToHashSet(StringComparer.Ordinal).SetEquals(fans.Keys)||
           cross.Devices.Any(d=>d.Device.Service!="MechanicalFan"))throw Fail("GROUP_H5057_EXACT_FAN_ROSTER");
        var independentlyReplayed=loop.FanMonthsByCanonicalDevice(fans.Values.ToDictionary(d=>d.EquipmentNodeId,d=>d.DeviceId,StringComparer.Ordinal),months);
        var rows=new List<GroupDeviceMonth>();
        foreach(var d in all.OrderBy(d=>d.Device.DeviceId,StringComparer.Ordinal))
        {
            var dev=d.Device;GroupFanOwner? fan=null;
            if(fans.TryGetValue(dev.DeviceId,out var f))
            {
                var ahu=networkOwners[f.EquipmentNodeId];var owner=owners[ahu];
                if(f.UnitCount!=1||!f.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(owner.ZoneIds.Select(z=>z.Value))||dev.Service!="MechanicalFan"||dev.Carrier!="Electricity"||
                   !Enumerable.Range(0,12).All(m=>Near(d.MonthsKwh[m],independentlyReplayed[f.DeviceId][m])))throw Fail("GROUP_FAN_OWNER_OR_MONTH:"+f.DeviceId);
                fan=new(f.DeviceId,f.EquipmentNodeId,ahu,Array.AsReadOnly(f.ZoneIds.OrderBy(z=>z,StringComparer.Ordinal).ToArray()),owner.PresetId,owner.SystemKind.ToString(),f.HasNativeBinding);
            }
            H5050EnergyCarrier? carrier=dev.Carrier switch{"Electricity"=>H5050EnergyCarrier.Electricity,"NaturalGas"=>H5050EnergyCarrier.GaseousFossil,_=>null};
            H5050EnergyUse? candidate=dev.Service switch{
                "MechanicalFan"=>H5050EnergyUse.Ventilation,
                "HydronicCoolingCompressor" or "AhuCoolingCirculationPump" or "FanCoilFan" or "FanCoilCirculationPump"=>H5050EnergyUse.Cooling,
                "SharedHeatingDhwGenerator"=>H5050EnergyUse.SharedHeatingDhwPlant,
                "SpaceHeatingGenerator"=>H5050EnergyUse.SpaceHeating,_=>null};
            if(candidate is null)throw Fail("GROUP_UNSUPPORTED_DEVICE_SERVICE:"+dev.Service);
            rows.Add(new(dev,d.MonthsKwh,carrier,candidate,fan));
        }
        var heating=rows.Where(d=>d.Device.Service is "SharedHeatingDhwGenerator" or "SpaceHeatingGenerator").ToArray();
        if(heating.Length!=1||!Near(heating.Sum(d=>d.AnnualKwh),audit.AnnualElectricityKwh+audit.AnnualOtherCarrierKwh)||
           !Near(rows.Where(d=>d.H5057Owner is not null).Sum(d=>d.AnnualKwh),loop.AnnualFanKwh))throw Fail("GROUP_MONTH_ANNUAL_BALANCE");
        var holds=new List<string>{"H5057:NATIVE_COMPONENT_IDENTITY_AND_METHOD_RECONCILIATION_OPEN","H5050:NATIONAL_SCENARIO_AND_FULL_SERVICE_SETTLEMENT_OPEN","H5059:LIGHTING_NOT_QUALIFIED","H5050:INDEPENDENT_REFERENCE_ALLOWABLE_OPEN"};
        holds.AddRange(rows.Where(d=>d.H5050CarrierClassification is null).Select(d=>"H5050:UNRESOLVED_SUPPLIER_OR_MIXED_CARRIER:"+d.Device.DeviceId));
        var hash=EawFingerprint.Of(new{annual,initial,plant.AcceptedChainSha256,CrossService=cross.AcceptedChainSha256,Devices=rows});
        return new(annual,initial,plant.DeviceHourReceipts+cross.DeviceHourReceipts,plant.AcceptedChainSha256,cross.AcceptedChainSha256,hash,rows.AsReadOnly(),true,false,holds.AsReadOnly());
    }

    /// <summary>Compare *without* equating two different methods. Never modifies
    /// accepted physical months or H5059's own computed regulatory estimate.</summary>
    public static AssessmentComparison CompareLighting(Proof physical,string zoneId,
        IReadOnlyList<double> originalNormativeMonths,string nationalMethod,
        bool identicalSystemBoundaryAndMethod=false)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(originalNormativeMonths);
        if(originalNormativeMonths.Count!=12||originalNormativeMonths.Any(v=>!double.IsFinite(v)||v<0)||
           string.IsNullOrWhiteSpace(zoneId)||string.IsNullOrWhiteSpace(nationalMethod))
            throw Fail("NATIONAL_COMPARISON_SOURCE_INVALID");
        var matching=physical.Devices.Where(d=>d.ZoneId==zoneId&&d.Service=="Lighting").ToArray();
        if(matching.Length==0)throw Fail("NO_IDENTIFIED_PHYSICAL_LUMINAIRE:"+zoneId);
        var measured=matching.Sum(d=>d.AnnualKwh);
        var normative=originalNormativeMonths.Sum();
        var same=identicalSystemBoundaryAndMethod && matching.Length==1 &&
            Enumerable.Range(0,12).All(m=>Near(matching[0].MonthsKwh[m],originalNormativeMonths[m]));
        // A genuine same-basis discrepancy is a failed *national matching* gate;
        // a FastTrack-versus-physical difference is informative, not loss of energy.
        return new(zoneId,nationalMethod,measured,normative,measured-normative,
            identicalSystemBoundaryAndMethod,physical.PhysicalMonthConserved,
            !identicalSystemBoundaryAndMethod ? "DIFFERENT_ASSESSMENT_BASIS_NOT_PHYSICAL_FAILURE" :
            same ? "SAME_BASIS_MONTHS_MATCH" : "SAME_BASIS_MONTHS_MISMATCH_NATIONAL_HOLD");
    }

    /// <summary>Adversarial verification: recompute from actual hours, and reject
    /// a forged/edited month, owner, carrier, missing device or moved month.</summary>
    public static void VerifyUnmodifiedProjection(Proof claimed,Proof replayed)
    {
        ArgumentNullException.ThrowIfNull(claimed);
        ArgumentNullException.ThrowIfNull(replayed);
        if(!claimed.PhysicalMonthConserved||!replayed.PhysicalMonthConserved||
           claimed.AnnualHours!=replayed.AnnualHours||claimed.InitializationHours!=replayed.InitializationHours||
           claimed.PhysicalReceiptSha256!=replayed.PhysicalReceiptSha256||
           claimed.ProjectionSha256!=replayed.ProjectionSha256||
           claimed.Devices.Count!=replayed.Devices.Count)throw Fail("PHYSICAL_MONTH_PROJECTION_TAMPERED");
        for(int i=0;i<claimed.Devices.Count;i++)
        {
            var a=claimed.Devices[i];var b=replayed.Devices[i];
            if(a.DeviceId!=b.DeviceId||a.ZoneId!=b.ZoneId||a.Service!=b.Service||
               a.Carrier!=b.Carrier||a.Source!=b.Source||
               !a.MonthsKwh.SequenceEqual(b.MonthsKwh))
                throw Fail("PHYSICAL_DEVICE_MONTH_TAMPERED");
        }
    }
}
