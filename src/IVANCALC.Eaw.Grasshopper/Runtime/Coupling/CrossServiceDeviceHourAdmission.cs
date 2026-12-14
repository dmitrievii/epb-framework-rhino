using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Optional, source-qualified same-hour verification of uniquely frozen AHU fan
/// and controlled luminaire purchases. This is an audit SHA chain, NOT another
/// energy ledger. It can certify only the source-identified devices; unbound
/// devices retain explicit HOLDs and cannot be represented as zero purchases.
/// </summary>
internal sealed class CrossServiceDeviceHourAdmission
{
    private readonly VentilationHourlyCouplingAdapter? _stageJ;
    private readonly EawIso52016GlobalNativeControls? _lighting;
    private readonly EawIso52016HourlyMaterialization _mat;
    private readonly Dictionary<string,EawERealDevice> _fans;
    private readonly Dictionary<string,EawLuminaireBinding> _lamps;
    private readonly AcceptedDeviceEnergyTransaction? _transaction;
    private readonly Generation.MoistAirRuntime.SteamControl? _humidifier;
    private readonly string[] _defrostAhus;
    public IReadOnlyList<string> Holds { get; }
    public int AcceptedHours => _transaction?.AcceptedHours??0;
    public long AcceptedReceipts => _transaction?.AcceptedDeviceHourReceipts??0;
    public string AuditStamp => _transaction?.LastCommitStamp??string.Empty;
    public bool HasSourceQualifiedRoster => _transaction is not null;
    public bool IsFullySourceBound => Holds.Count==0 && _transaction is not null;
    private static InvalidOperationException Hold(string detail) =>
        new("WP23-R3.1-DEVICE-HOUR-HOLD:"+detail);

    internal CrossServiceDeviceHourAdmission(EawBuildingSystems systems,
        EawIso52016HourlyMaterialization materialization,
        VentilationHourlyCouplingAdapter? stageJ,
        EawIso52016GlobalNativeControls? lighting)
    {
        ArgumentNullException.ThrowIfNull(systems);
        _mat=materialization??throw new ArgumentNullException(nameof(materialization));
        _stageJ=stageJ;
        _lighting=lighting;
        var blocked=new List<string>();
        _fans=new(StringComparer.Ordinal);
        _lamps=new(StringComparer.Ordinal);
        var roster=new List<AcceptedDeviceEnergyTransaction.Device>();
        _humidifier=systems.HeatingCoil?.Humidifier;
        if(_humidifier is {} u && !u.Evaporative){if(stageJ?.ClosedLoop is null)throw Hold("HUMIDIFIER_NO_SOURCE");roster.Add(new(u.AhuId+":Humidifier",u.AhuId,"ElectricSteamHumidifier","Electricity","ZONE_MANAGER:AHU:HUMIDIFIER"));}

        if(_humidifier is {AtomizationPump:not null} hp){if(stageJ?.ClosedLoop is null)throw Hold("ATOMIZATION_PUMP_NO_SOURCE");roster.Add(new(hp.AhuId+":HumidifierPump",hp.AhuId,"HighPressureHumidifierPump","Electricity","ZONE_MANAGER:AHU:HUMIDIFIER_PUMP"));}
        _defrostAhus=systems.PassiveAhuCoupling?systems.NativeAhus.Where(a=>a.Plant.PredictiveFrost is not null).Select(a=>a.Plant.AhuId).ToArray():[];
        foreach(var id in _defrostAhus){if(stageJ?.ClosedLoop is null)throw Hold("DEFROST_NO_SOURCE");roster.Add(new(id+":RecoveryDefrost",id,"ElectricRecoveryDefrost","Electricity","ZONE_MANAGER:AHU:PREDICTIVE_FROST"));}

        // Only a genuine J2 confirmed network exposes a source-identical
        // per-fan electricity receipt. A fan with no unique Zone Manager ID is
        // NOT qualified, even when AHU aggregate fan kWh is available.
        var expectedFans=stageJ?.ClosedLoop is not null
            ?stageJ.FrozenFanPhysicalIds.ToHashSet(StringComparer.Ordinal)
            :new HashSet<string>(StringComparer.Ordinal);
        var frozenFans=systems.PhysicalDeviceNodes.Where(x=>x.Owner=="VENTILATION").ToArray();
        if(expectedFans.Count>0)
        {
            if(frozenFans.Length!=expectedFans.Count ||
               frozenFans.Select(x=>x.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()!=expectedFans.Count ||
               !frozenFans.Select(x=>x.EquipmentNodeId).ToHashSet(StringComparer.Ordinal).SetEquals(expectedFans) ||
               frozenFans.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()!=frozenFans.Length ||
               frozenFans.Any(x=>x.UnitCount!=1))
                blocked.Add("FANS:NO_EXACT_SINGLE_DEVICE_FROZEN_ROSTER");
            else
            {
                foreach(var f in frozenFans)
                {
                    f.Validate();
                    _fans.Add(f.EquipmentNodeId,f);
                    roster.Add(new(f.DeviceId,"VENTILATION:"+string.Join(",",f.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal)),
                        "MechanicalFan","Electricity",f.Source));
                }
            }
        }
        else if(frozenFans.Length>0)
            blocked.Add("FANS:NO_EXECUTED_J2_PHYSICAL_DEVICE_SOURCE");
        if(stageJ?.ClosedLoop is not null && expectedFans.Count==0)
            blocked.Add("FANS:J2_HAS_NO_PHYSICAL_FAN_ROSTER");
        if(stageJ is not null && stageJ.ClosedLoop is null)
            blocked.Add("FANS:AHU_J2_SOURCE_NOT_ACCEPTED");

        var expectedLighting=lighting?.ControlledLightingZoneIds.ToHashSet(StringComparer.Ordinal)
            ?? new HashSet<string>(StringComparer.Ordinal);
        var frozenLamps=systems.FrozenLuminaires.ToArray();
        if(expectedLighting.Count>0)
        {
            if(frozenLamps.Length!=expectedLighting.Count ||
               frozenLamps.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()!=expectedLighting.Count ||
               !frozenLamps.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(expectedLighting) ||
               frozenLamps.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()!=frozenLamps.Length)
                blocked.Add("LIGHTING:NO_EXACT_CONTROLLED_LUMINAIRE_ROSTER");
            else
            {
                foreach(var lamp in frozenLamps)
                {
                    lamp.Validate();
                    _lamps.Add(lamp.ZoneId,lamp);
                    roster.Add(new(lamp.DeviceId,lamp.ZoneId,"ControlledLuminaire","Electricity",
                        lamp.ExclusiveDeviceEvidence));
                }
            }
        }
        else if(frozenLamps.Length>0)
            blocked.Add("LIGHTING:FROZEN_DEVICE_WITHOUT_ACCEPTED_CONTROL");
        else blocked.Add("LIGHTING:NO_UNIQUE_AUTHORED_HOURLY_DEVICE_COVERAGE");

        // A device ID may never be a purchased fan and a purchased luminaire.
        // The generation/pump roster is compared separately during plant creation.
        if(roster.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()!=roster.Count)
            throw Hold("DUPLICATE_CROSS_SERVICE_PURCHASE_ID");
        Holds=blocked.AsReadOnly();
        if(roster.Count>0)
        {
            var first=materialization.InputsByZoneId.Values.First();
            _transaction=new AcceptedDeviceEnergyTransaction(roster,
                first.InitializationHours+first.AnnualHours);
        }
    }

    internal AcceptedDeviceEnergyTransaction.PreparedHour? Prepare(int hour,
        IReadOnlyDictionary<string,double> previousAir,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(_transaction is null)return null;
        var purchased=new List<AcceptedDeviceEnergyTransaction.Purchase>();
        if(_fans.Count>0)
        {
            var fanEnergy=_stageJ!.PendingFanDeviceElectricityKwh(hour);
            if(!fanEnergy.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_fans.Keys))
                throw Hold("FAN_SOURCE_ROSTER_CHANGED");
            foreach(var (physicalId,kwh) in fanEnergy)
            {
                var f=_fans[physicalId];
                purchased.Add(new(f.DeviceId,
                    "VENTILATION:"+string.Join(",",f.ZoneIds.OrderBy(x=>x,StringComparer.Ordinal)),
                    "MechanicalFan","Electricity",kwh));
            }
        }
        if(_lamps.Count>0)
        {
            var lum=_lighting!.PrepareAcceptedLighting(hour,previousAir,accepted);
            if(!lum.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_lamps.Keys))
                throw Hold("LIGHTING_ACCEPTED_ZONE_ROSTER_CHANGED");
            var first=_mat.InputsByZoneId.Values.First();
            var duration=first.Boundary.DurationSeconds[hour];
            if(!double.IsFinite(duration)||duration<=0)throw Hold("INVALID_LIGHTING_HOUR_DURATION");
            foreach(var (zone,record) in lum)
            {
                var f=_lamps[zone];
                if(!double.IsFinite(record.EffectiveRatedInputWatts)||
                   Math.Abs(record.EffectiveRatedInputWatts-f.RatedInputWatts)>1e-7*Math.Max(1,f.RatedInputWatts) ||
                   !double.IsFinite(record.ElectricPowerFraction)||record.ElectricPowerFraction is <0 or >1)
                    throw Hold("LIGHTING_FROZEN_RATING_OR_CONTROL_MISMATCH:"+zone);
                purchased.Add(new(f.DeviceId,zone,"ControlledLuminaire","Electricity",
                    record.EffectiveRatedInputWatts*record.ElectricPowerFraction*duration/3_600_000d));
            }
        }
        if(_humidifier is {} u&&!u.Evaporative)purchased.Add(new(u.AhuId+":Humidifier",u.AhuId,"ElectricSteamHumidifier","Electricity",_stageJ!.PendingSequentialHumidifierElectricityKwh(hour,u.AhuId)));
        if(_humidifier is {AtomizationPump:not null} hp)purchased.Add(new(hp.AhuId+":HumidifierPump",hp.AhuId,"HighPressureHumidifierPump","Electricity",_stageJ!.PendingAtomizationPumpElectricityKwh(hour,hp.AhuId)));
        foreach(var id in _defrostAhus)purchased.Add(new(id+":RecoveryDefrost",id,"ElectricRecoveryDefrost","Electricity",_stageJ!.PendingRecoveryDefrostElectricityKwh(hour,id)));
        return _transaction.Prepare(hour,purchased);
    }

    internal void Commit(AcceptedDeviceEnergyTransaction.PreparedHour? prepared)
    {
        if(prepared is not null)_transaction!.Commit(prepared);
    }
    internal void FailNestedCommit(AcceptedDeviceEnergyTransaction.PreparedHour? prepared)
    {
        if(prepared is not null)_transaction!.FailNestedCommit(prepared);
    }
    internal void RequireComplete() => _transaction?.RequireComplete();
    internal void EnableCalendarProjection(int initializationHours,IReadOnlyList<int> months)=>
        (_transaction??throw Hold("NO_GROUP_CROSS_SERVICE_TRANSACTION")).EnableCalendarProjection(initializationHours,months);
    internal AcceptedDeviceEnergyTransaction.CalendarProjection AcceptedCalendarProjection()=>
        (_transaction??throw Hold("NO_GROUP_CROSS_SERVICE_TRANSACTION")).AcceptedCalendarProjection();
}
