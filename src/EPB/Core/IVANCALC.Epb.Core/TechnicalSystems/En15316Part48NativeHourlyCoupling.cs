using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>Operating quantities sourced per ISO 52016 hour / controller; no implicit Annex B parameters.
/// All one-step input values must be resolved outside Calculate, while static quantities must agree
/// with the exact Zone Manager frozen contract. Exactly one matching input is required per hour.</summary>
public sealed record En48HourlyOperatingStep(
    En48OnOffInput? OnOff, En48ModulatingInput? Modulating, En48WaterStoveInput? WaterStove,
    string ControllerReceipt, string OperatingDataEvidence);

/// <summary>Dynamic hourly receipt for an identified physically frozen appliance.</summary>
public sealed record En48HourlyDeviceSchedule(
    En15316Part48FrozenHeaterContract Frozen,
    string ClimateScenarioId, int CalendarYear,
    IReadOnlyList<En48HourlyOperatingStep> Hours,
    string FrozenZoneManagerSnapshotId);

public sealed record En48HourlyGeneratorStep(
    int HourOfYear, int Month, string HeaterId, string RoomId,
    double Iso52016IdealHeatingKwh, double AllocatedRoomHeatingKwh,
    double ActualDirectRoomHeatKwh, double UnmetDirectRoomHeatKwh,
    double AvailableWaterHeatKwh, double FuelEnergyKwh,
    double OwnedGeneratorAuxiliaryElectricityKwh,
    double RecoverableGenerationLossKwh,
    bool CapacityLimited, string Iso52016SourceReceipt, string ControllerReceipt);

public sealed record En48NativeHourlyGenerationLedger(
    string ClimateScenarioId, int Year, string SystemSetId, string RoomId,
    IReadOnlyList<En48HourlyGeneratorStep> Hours,
    IReadOnlyList<double> MonthlyIsoHeatingKwh,
    IReadOnlyList<double> MonthlyDirectRoomHeatKwh,
    IReadOnlyList<double> MonthlyWaterHeatAvailableKwh,
    IReadOnlyList<double> MonthlyFuelInputKwh,
    IReadOnlyList<double> MonthlyGeneratorAuxElectricityKwh,
    IReadOnlyList<double> MonthlyUnmetRoomHeatKwh,
    string SourceBoundary)
{
    public double AnnualFuelKwh => MonthlyFuelInputKwh.Sum();
    public double AnnualRoomHeatKwh => MonthlyDirectRoomHeatKwh.Sum();
    public double AnnualUnmetRoomHeatKwh => MonthlyUnmetRoomHeatKwh.Sum();
    public double AnnualWaterHeatAvailableKwh => MonthlyWaterHeatAvailableKwh.Sum();
}

/// <summary>
/// Stage 6F.3 source-level ISO52016 -> EN15316-4-8 hourly direct-room heating.
/// The signed ISO power is positive for heating, in W. Initialization samples are excluded.
/// No additional heat is injected into the already-completed ISO zone-temperature solve;
/// no EN15316-5 water-store acceptance is claimed. Monthly result is non-additive evidence
/// until H5056 has proven generator identity, inlet heat and source component ownership.
/// </summary>
public static class En15316Part48NativeHourlyCoupling
{
    public const string EvidenceBoundary = "ISO52016_SIGNED_ZONE_LOAD__EN15316-4-8_CLAUSE6_7_8_GENERATOR__NO_IMPLICIT_H5056_POSTING";
    private static void Check(bool valid,string code)
    { if(!valid) throw new InvalidOperationException("EN48-6F3-"+code); }
    private static bool Close(double a,double b) => double.IsFinite(a)&&double.IsFinite(b) &&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static En48NativeHourlyGenerationLedger Calculate(
        EpbThermalBalanceResult iso52016,
        string roomId, string systemSetId, string scenarioId, int year,
        IReadOnlyList<En48HourlyDeviceSchedule> schedules)
    {
        ArgumentNullException.ThrowIfNull(iso52016);
        ArgumentNullException.ThrowIfNull(schedules);
        Check(iso52016.Method==EpbThermalBalanceMethod.Hourly,"ISO_METHOD");
        Check(iso52016.MethodOwner.Contains("ISO 52016",StringComparison.OrdinalIgnoreCase),"ISO_OWNER");
        Check(!string.IsNullOrWhiteSpace(roomId) && !string.IsNullOrWhiteSpace(systemSetId) &&
              scenarioId is "SITE" or "REFERENCE", "IDENTITY");
        Check(year is >=1900 and <=2200,"YEAR");
        int expected=DateTime.IsLeapYear(year)?8784:8760;
        Check(schedules.Count>0,"EMPTY_SYSTEM");
        Check(schedules.All(x=>x is not null && x.Frozen is not null),"NULL_SCHEDULE");
        var devices=schedules.Select(x=>x.Frozen).ToArray();
        foreach(var s in schedules)
        {
            En15316Part48FrozenValidator.Validate(s.Frozen);
            Check(s.Frozen.Authoring.SystemSetId==systemSetId &&
                  s.Frozen.Authoring.InstallationRoomId==roomId,"ZONE_MANAGER_OWNER");
            Check(s.Frozen.Authoring.DedicatedRoomTransfers.Count==0,"TRANSFER_HOLD");
            Check(s.CalendarYear==year && s.ClimateScenarioId==scenarioId &&
                  s.Hours is { Count:>0 } && s.Hours.Count==expected,"CLIMATE_CALENDAR");
            Check(s.FrozenZoneManagerSnapshotId.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
                s.Frozen.Authoring.ZoneManagerSourceReference==s.FrozenZoneManagerSnapshotId,"STATIC_SNAPSHOT");
        }
        Check(devices.Select(x=>x.Authoring.HeaterId).Distinct(StringComparer.Ordinal).Count()==devices.Length,"DUPLICATE_DEVICE");
        Check(devices.SelectMany(x=>x.Authoring.AuxiliaryDevices).Select(x=>x.DeviceId)
            .Distinct(StringComparer.Ordinal).Count()==devices.Sum(x=>x.Authoring.AuxiliaryDevices.Count),
            "DUPLICATE_AUX_DEVICE");
        var zones=iso52016.Zones.Where(x=>x.ZoneId==roomId).ToArray();
        Check(zones.Length==1 && zones[0].Hourly is not null,"ISO_ROOM_MISSING");
        iso52016.Validate();
        var hourly=zones[0].Hourly!;
        Check(hourly.AnnualHours==expected && hourly.SignedLoadWatts.Count==hourly.InitializationHours+expected,
            "ISO_HOURS");
        var all = new List<En48HourlyGeneratorStep>(expected*devices.Length);
        var monthIso=new double[12]; var monthDirect=new double[12]; var monthWater=new double[12];
        var monthFuel=new double[12]; var monthAux=new double[12]; var monthUnmet=new double[12];
        var jan1=new DateTime(year,1,1);
        for(int h=0;h<expected;h++)
        {
            var q=Math.Max(0,hourly.SignedLoadWatts[hourly.InitializationHours+h])/1000d;
            Check(double.IsFinite(q),"NONFINITE_ISO_LOAD");
            var month=jan1.AddHours(h).Month;
            monthIso[month-1]+=q;
            var allocations=En15316Part48NumericalHeatingPhysics.AllocateRoomDemand(devices,roomId,q);
            double sumDirect=0,sumUnmet=0;
            for(int d=0;d<devices.Length;d++)
            {
                var frozen=devices[d]; var numerical=schedules[d].Hours[h] ?? throw new InvalidOperationException("EN48-6F3-NULL_HOUR");
                Check(!string.IsNullOrWhiteSpace(numerical.ControllerReceipt) &&
                    !string.IsNullOrWhiteSpace(numerical.OperatingDataEvidence),"OPERATING_EVIDENCE");
                Check((numerical.OnOff is null?0:1)+(numerical.Modulating is null?0:1)+
                    (numerical.WaterStove is null?0:1)==1,"DUPLICATE_METHOD_INPUT");
                var roomDemand=new En15316Part48RoomDemandReceipt(frozen.Authoring.HeaterId,
                    roomId,scenarioId,En15316Part48Interval.Hourly,1,allocations[d].AllocatedHeatKwh,
                    "ISO52016:"+roomId+":"+year+":"+h,numerical.ControllerReceipt);
                double direct,water,fuel,aux,rec,capacity;
                bool capped;
                if(numerical.OnOff is {} on)
                {
                    var result=En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,roomDemand,on);
                    direct=result.ActualHeatOutputKwh;water=0;fuel=result.GenerationInputKwh;
                    aux=result.AuxiliaryEnergyKwh;rec=result.RecoverableGenerationLossesKwh;
                    capacity=result.MaximumHeatOutputKwh;capped=result.CapacityLimited;
                }
                else if(numerical.Modulating is {} mod)
                {
                    var result=En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,roomDemand,mod);
                    direct=result.ActualHeatOutputKwh;water=0;fuel=result.GenerationInputKwh;
                    aux=result.AuxiliaryEnergyKwh;rec=result.RecoverableGenerationLossesKwh;
                    capacity=result.MaximumHeatOutputKwh;capped=result.CapacityLimited;
                }
                else
                {
                    var result=En15316Part48NumericalHeatingPhysics.CalculateForFrozen(frozen,roomDemand,numerical.WaterStove!);
                    direct=result.ActualAirHeatOutputKwh;water=result.ActualWaterHeatOutputKwh;
                    fuel=result.GenerationInputKwh;aux=result.AuxiliaryEnergyKwh;
                    rec=result.RecoverableGenerationLossesKwh;capacity=result.MaximumAirHeatOutputKwh;
                    capped=result.CapacityLimited;
                }
                Check(direct>=0 && Close(Math.Min(direct,capacity),direct) &&
                    direct<=allocations[d].AllocatedHeatKwh+1e-7 &&
                    new[]{direct,water,fuel,aux,rec}.All(x=>double.IsFinite(x)&&x>=0),
                    "ENERGY_CONSERVATION");
                var unmet=Math.Max(0,allocations[d].AllocatedHeatKwh-direct);
                all.Add(new En48HourlyGeneratorStep(h,month,frozen.Authoring.HeaterId,roomId,q,
                    allocations[d].AllocatedHeatKwh,direct,unmet,water,fuel,aux,rec,capped,
                    roomDemand.UpstreamDemandEvidence,roomDemand.ControllerReceipt));
                sumDirect+=direct;sumUnmet+=unmet;
                monthDirect[month-1]+=direct;monthWater[month-1]+=water;
                monthFuel[month-1]+=fuel;monthAux[month-1]+=aux;
            }
            Check(Close(q,sumDirect+sumUnmet),"ROOM_HEAT_CLOSURE");
            monthUnmet[month-1]+=sumUnmet;
        }
        return new(scenarioId,year,systemSetId,roomId,all.AsReadOnly(),
            Array.AsReadOnly(monthIso),Array.AsReadOnly(monthDirect),Array.AsReadOnly(monthWater),
            Array.AsReadOnly(monthFuel),Array.AsReadOnly(monthAux),Array.AsReadOnly(monthUnmet),EvidenceBoundary);
    }
}
