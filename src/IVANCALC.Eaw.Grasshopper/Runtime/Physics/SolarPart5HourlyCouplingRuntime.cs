using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using U = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43UnifiedRenewables;
using P = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43NativePosting;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 6C.5: transactionally couples actual EN 15316-4-3 Method 3 four-pass
/// callbacks to a single-volume heat-conserving tank. No fictitious storage
/// response: each of four passes evaluates THE SAME pre-hour tank state, and
/// only the final pass commits the physical state once.
///
/// Storage loss uses EN 15316-5:2017 (30), with authored setpoint, UA,
/// pipe and control factors; one-volume temperature follows an explicit first
/// law. This implementation is an EN 15316-5 Method B-compatible physical
/// adapter, NOT a complete conformity implementation of (19)-(29). Mixed
/// sources, indirect exchangers, stratification and implicit backup are rejected.
/// </summary>
public static class SolarPart5HourlyCouplingRuntime
{
    public sealed record StorageDefinition(
        string StorageOwnerId, string ZoneId, string CollectorDeviceId,
        double VolumeL, double DensityKgL, double SpecificHeatKWhKgK,
        double StandbyLossCoefficientWK, double StandbyControlFactor,
        double ConnectingPipeLossFactor, double SetTemperatureC,
        double AmbientTemperatureC, double MinimumTemperatureC,
        double MaximumChargePowerKW, double MaximumDischargePowerKW,
        double CollectorSupplyTemperatureC, double InitialTemperatureC,
        string InitialEnergyOriginEvidence, string StorageEvidence,
        string ServiceAllocationEvidence, string AuxiliaryService,
        bool SolarExclusivePhysicalStorage, bool DirectHydraulicConnection,
        bool BackupGeneratorOutsideStorage)
    {
        /// <summary>Signed physical fraction of storage losses entering the heated zone.
        /// Unknown is NOT silently interpreted as zero when standby UA is nonzero.</summary>
        public double? StorageLossRecoverableFraction { get; init; }
        public string StorageLossRecoveryEvidence { get; init; } = string.Empty;
        public double HeatCapacityKWhK => VolumeL*DensityKgL*SpecificHeatKWhKgK;
        public void Validate()
        {
            var v=new[]{VolumeL,DensityKgL,SpecificHeatKWhKgK,StandbyLossCoefficientWK,
                StandbyControlFactor,ConnectingPipeLossFactor,SetTemperatureC,
                AmbientTemperatureC,MinimumTemperatureC,MaximumChargePowerKW,
                MaximumDischargePowerKW,CollectorSupplyTemperatureC,InitialTemperatureC};
            Check(v.All(double.IsFinite)&&VolumeL>0&&DensityKgL>0&&SpecificHeatKWhKgK>0,
                "PARAM", "Finite positive storage volume, density and heat capacity required");
            Check(StandbyLossCoefficientWK>=0&&StandbyControlFactor>=0&&StandbyControlFactor<=1&&
                ConnectingPipeLossFactor>=1&&ConnectingPipeLossFactor<=5&&MaximumChargePowerKW>=0&&MaximumDischargePowerKW>=0,
                "LOSSES", "Explicit EN 15316-5 standby and power coefficients required");
            Check(SetTemperatureC>MinimumTemperatureC&&InitialTemperatureC>=MinimumTemperatureC&&
                InitialTemperatureC<=SetTemperatureC&&AmbientTemperatureC<=SetTemperatureC&&
                CollectorSupplyTemperatureC>=MinimumTemperatureC,
                "TEMP", "Storage state, ambient and set temperature inconsistent with nonnegative standby losses");
            Check(!string.IsNullOrWhiteSpace(StorageOwnerId)&&!string.IsNullOrWhiteSpace(ZoneId)&&
                !string.IsNullOrWhiteSpace(CollectorDeviceId)&&!string.IsNullOrWhiteSpace(StorageEvidence)&&
                !string.IsNullOrWhiteSpace(ServiceAllocationEvidence),
                "OWNER", "Authoritative physical identities and service evidence required");
            Check(InitialEnergyOriginEvidence?.StartsWith("SOLAR_CARRYOVER:",StringComparison.Ordinal)==true ||
                (InitialEnergyOriginEvidence=="EMPTY_AT_MIN" && Math.Abs(InitialTemperatureC-MinimumTemperatureC)<1e-9),
                "INITIAL-OWNER", "Any initial energy above minimum must be explicitly attributed to verified prior solar production");
            Check(AuxiliaryService is "HEATING" or "DHW", "AUX", "One auxiliary service owner required");
            Check(StandbyLossCoefficientWK==0 ||
                (StorageLossRecoverableFraction.HasValue && double.IsFinite(StorageLossRecoverableFraction.Value) &&
                 StorageLossRecoverableFraction.Value is >=0 and <=1 &&
                 !string.IsNullOrWhiteSpace(StorageLossRecoveryEvidence)),
                "RECOVERABLE-OWNER","Standby recovery fraction and evidence must be explicitly authored");
            Check(SolarExclusivePhysicalStorage&&DirectHydraulicConnection&&BackupGeneratorOutsideStorage,
                "TOPOLOGY", "Only isolated solar homogeneous tank with direct loop and external backup is supported; mixed/stratified/indirect ownership unresolved");
        }
    }
    public sealed record Demand(double DurationHours,double HeatingKWh,double DhwKWh,
        double MinimumHeatingDeliveryC,double MinimumDhwDeliveryC,
        bool DhwFirst, string DemandEvidence)
    {
        public void Validate(StorageDefinition d)
        {
            Check(double.IsFinite(DurationHours)&&DurationHours>0&&DurationHours<=1&&
                double.IsFinite(HeatingKWh)&&HeatingKWh>=0&&double.IsFinite(DhwKWh)&&DhwKWh>=0&&
                double.IsFinite(MinimumHeatingDeliveryC)&&double.IsFinite(MinimumDhwDeliveryC)&&
                !string.IsNullOrWhiteSpace(DemandEvidence), "DEMAND", "Hourly authored energy, temperature and priority required");
            Check(MinimumHeatingDeliveryC>=d.MinimumTemperatureC&&MinimumDhwDeliveryC>=d.MinimumTemperatureC,
                "SERVICE-TEMP", "Service temperature below physical storage minimum");
        }
    }
    public sealed record StorageStep(
        double InitialTemperatureC,double FinalTemperatureC,double InitialEnergyKWh,
        double FinalEnergyKWh,double AcceptedSolarKWh,double RejectedSolarKWh,
        double HeatingDeliveredKWh,double DhwDeliveredKWh,double UnmetHeatingKWh,
        double UnmetDhwKWh,double StandbyLossKWh,double ResidualKWh,
        double CollectorLoopInletTemperatureC,double RecoverableStorageHeatKWh);
    public sealed record Hour(En15316Part43HourlySolar.Result Solar,StorageStep Storage,
        double CollectorInputAcceptedKWh,double AuxiliaryElectricityKWh,
        string StorageOwnerId,string ZoneId,int MonthIndex,int HourIndex,
        double PreviousLoopInletC,double PreviousHourAcceptedHeatKWh);
    public sealed record Series(int Year,string ZoneId,string StorageOwnerId,string DeviceId,
        IReadOnlyList<Hour> Hours,IReadOnlyList<P.Settlement> Settlements,P.Posting Posting,
        string Boundary);
    private static void Check(bool b,string code,string msg)
    {if(!b)throw new InvalidOperationException($"EN43-6C5-{code}: {msg}");}

    /// <summary>EN 15316-5 §6.4.5, (30). Standby is explicitly at SET temperature,
    /// not a fabricated stratified/inlet temperature. Physical energy can flow only
    /// through a named solar receipt and two named services.</summary>
    public static StorageStep Evaluate(StorageDefinition d,double startC,Demand demand,
        double requestedSolarKWh,double collectorSupplyC)
    {
        ArgumentNullException.ThrowIfNull(d);
        ArgumentNullException.ThrowIfNull(demand);
        d.Validate();demand.Validate(d);
        Check(double.IsFinite(startC)&&startC>=d.MinimumTemperatureC-1e-9&&startC<=d.SetTemperatureC+1e-9&&
            double.IsFinite(requestedSolarKWh)&&requestedSolarKWh>=0&&
            double.IsFinite(collectorSupplyC),"STEP", "Invalid starting temperature, input or collector temperature");
        var cap=d.HeatCapacityKWhK;
        var standby=d.StandbyLossCoefficientWK*d.StandbyControlFactor*d.ConnectingPipeLossFactor*
            (d.SetTemperatureC-d.AmbientTemperatureC)*demand.DurationHours/1000;
        // No ambient heat is smuggled in as a negative storage loss.
        Check(standby>=0,"AMBIENT","Negative standby requires a signed environmental exchange contract");
        var afterStandby=startC-standby/cap;
        Check(afterStandby>=d.MinimumTemperatureC-1e-9,"STANDBY-DEPLETION",
            "EN Method B constant-setpoint loss depleted store below its authored minimum; no invented backup");
        var maxCharge=collectorSupplyC>afterStandby ?
            Math.Max(0,cap*(Math.Min(d.SetTemperatureC,collectorSupplyC)-afterStandby)):0;
        var accepted=Math.Min(requestedSolarKWh,Math.Min(maxCharge,d.MaximumChargePowerKW*demand.DurationHours));
        var hot=afterStandby+accepted/cap;
        var powerBudget=d.MaximumDischargePowerKW*demand.DurationHours;
        double Take(double request,double minimumC)
        {
            var energy=Math.Max(0,cap*(hot-Math.Max(minimumC,d.MinimumTemperatureC)));
            var taken=Math.Min(request,Math.Min(powerBudget,energy));
            powerBudget-=taken;hot-=taken/cap;return taken;
        }
        // Only one explicitly selected priority, never an inferred national default.
        double h,dhw;
        if(demand.DhwFirst){dhw=Take(demand.DhwKWh,demand.MinimumDhwDeliveryC);
            h=Take(demand.HeatingKWh,demand.MinimumHeatingDeliveryC);}
        else{h=Take(demand.HeatingKWh,demand.MinimumHeatingDeliveryC);
            dhw=Take(demand.DhwKWh,demand.MinimumDhwDeliveryC);}
        var initial=cap*startC;var final=cap*hot;
        var residual=initial+accepted-standby-h-dhw-final;
        Check(double.IsFinite(residual)&&Math.Abs(residual)<1e-8*Math.Max(1,initial+accepted),
            "CLOSURE","Storage first-law residual exceeds tolerance");
        return new StorageStep(startC,hot,initial,final,accepted,requestedSolarKWh-accepted,
            h,dhw,demand.HeatingKWh-h,demand.DhwKWh-dhw,standby,residual,afterStandby,
            standby*(d.StorageLossRecoverableFraction??0));
    }

    /// <summary>Four storage callbacks are provisional until SOL_FINAL, when
    /// the one physical hourly state is committed exactly once.</summary>
    public static Hour ExecuteHour(StorageDefinition store,double initialC,Demand demand,
        En15316Part43HourlySolar.Input solarInput,int monthIndex,int hourIndex)
    {
        ArgumentNullException.ThrowIfNull(solarInput);store.Validate();demand.Validate(store);
        Check(solarInput.Contract.Selection.DeviceId==store.CollectorDeviceId&&
              solarInput.Contract.Selection.StorageContractId==store.StorageOwnerId,
              "FROZEN-OWNER","Collector and storage physical identities disagree");
        Check(monthIndex is >=0 and <12&&hourIndex>=0,"TIME","Invalid hour/month index");
        var callbacks=0;StorageStep? committed=null;
        En15316Part43HourlySolar.StorageResponse Callback(En15316Part43HourlySolar.StorageRequest request)
        {
            Check(request.IterationNumber==callbacks&&request.IsFinal==(callbacks==3),
                "CALLBACK","Unexpected collector iteration order or final flag");
            callbacks++;
            var preview=Evaluate(store,initialC,demand,request.RequestedHeatKWh,
                store.CollectorSupplyTemperatureC); // explicit, frozen source temperature
            if(request.IsFinal)committed=preview;
            return new(preview.CollectorLoopInletTemperatureC,preview.CollectorLoopInletTemperatureC,
                preview.AcceptedSolarKWh);
        }
        var result=En15316Part43HourlySolar.Calculate(solarInput,Callback);
        Check(callbacks==4&&committed is not null,"COMMIT","Exactly four callbacks and one final commit required");
        Check(Math.Abs(committed!.AcceptedSolarKWh-result.FinalStorageAcceptedKWh)<=1e-9,
            "COMMIT","Storage committed input differs from final collector receipt");
        // With the explicitly approved within-hour interpretation, a zero solar
        // receipt in the prior CALENDAR hour must never suppress the new hour.
        // The four previews still evaluate the same pre-hour tank state.
        return new Hour(result,committed,result.FinalStorageAcceptedKWh,result.AuxiliaryElectricityKWh,
            store.StorageOwnerId,store.ZoneId,monthIndex,hourIndex,
            solarInput.PreviousLoopInletC,solarInput.PreviousHourAcceptedHeatKWh);
    }

    /// <summary>Execute a complete authored hourly year without calling a second
    /// generator or storage route. Only the prior *dynamic* inlet and accepted
    /// receipt are propagated; all static authoring remains frozen.
    /// The previous calendar-hour accepted quantity is retained for provenance,
    /// not used as a numerical limiter; final cap uses the preceding within-hour pass.
    /// </summary>
    public static Series ExecuteYear(int year, StorageDefinition definition,
        IReadOnlyList<Demand> demands,
        IReadOnlyList<En15316Part43HourlySolar.Input> collectorInputs)
    {
        ArgumentNullException.ThrowIfNull(demands);
        ArgumentNullException.ThrowIfNull(collectorInputs);
        definition.Validate();
        var expected=DateTime.IsLeapYear(year)?8784:8760;
        Check(demands.Count==expected&&collectorInputs.Count==expected,
            "YEAR-INPUT","Full 8760/8784 hourly demand and collector weather series required");
        var hours=new Hour[expected];
        var temp=definition.InitialTemperatureC;
        var calendar=new DateTime(year,1,1);
        for(int h=0;h<expected;h++)
        {
            var ci=collectorInputs[h] ?? throw new InvalidOperationException("EN43-6C5-YEAR-INPUT: null collector hour");
            if(h>0)ci=ci with
            {
                PreviousLoopInletC=hours[h-1].Solar.FinalLoopInletTemperatureC,
                PreviousHourAcceptedHeatKWh=hours[h-1].Solar.FinalStorageAcceptedKWh
            };
            hours[h]=ExecuteHour(definition,temp,
                demands[h] ?? throw new InvalidOperationException("EN43-6C5-YEAR-INPUT: null service hour"),
                ci,calendar.AddHours(h).Month-1,h);
            temp=hours[h].Storage.FinalTemperatureC;
        }
        return AggregateAndPostYear(year,definition,hours);
    }

    /// <summary>Only actual accepted collector energy is a source receipt. Rejected
    /// potential is NOT part of the tank's energy balance. No back-up carrier is
    /// attributed to solar generation.</summary>
    public static Series AggregateAndPostYear(int year,StorageDefinition definition,IReadOnlyList<Hour> hours)
    {
        ArgumentNullException.ThrowIfNull(hours);definition.Validate();
        var expected=DateTime.IsLeapYear(year)?8784:8760;
        Check(hours.Count==expected,"HOURS","Complete ordered 8760/8784 hourly physical series required");
        var settlements=new List<P.Settlement>(12);
        var pos=0;
        for(int month=1;month<=12;month++)
        {
            var count=DateTime.DaysInMonth(year,month)*24;
            var group=new Hour[count];
            for(int j=0;j<count;j++)
            {
                var hour=hours[pos] ?? throw new InvalidOperationException("EN43-6C5-HOUR-NULL: null hourly result");
                Check(hour.HourIndex==pos&&hour.MonthIndex==month-1&&
                    hour.ZoneId==definition.ZoneId&&hour.StorageOwnerId==definition.StorageOwnerId&&
                    hour.Solar.DeviceId==definition.CollectorDeviceId,"IDENTITY",
                    "Hour order, physical source, store or climate calendar mismatch");
                if(pos>0)
                {
                    var prior=hours[pos-1] ?? throw new InvalidOperationException("EN43-6C5-HOUR-NULL: prior hour missing");
                    Check(Math.Abs(hour.Storage.InitialEnergyKWh-prior.Storage.FinalEnergyKWh)<
                        1e-8*Math.Max(1,hour.Storage.InitialEnergyKWh),"CONTINUITY","Hourly storage state is discontinuous");
                    Check(Math.Abs(hour.PreviousHourAcceptedHeatKWh-prior.Solar.FinalStorageAcceptedKWh)<
                        1e-8*Math.Max(1,hour.PreviousHourAcceptedHeatKWh),"SOLAR-CHAIN",
                        "Collector previous-hour accepted quantity does not follow the physical storage ledger");
                    Check(Math.Abs(hour.PreviousLoopInletC-prior.Solar.FinalLoopInletTemperatureC)<
                        1e-8*Math.Max(1,Math.Abs(hour.PreviousLoopInletC)),"LOOP-CHAIN",
                        "Collector inlet temperature history not chained to last computed hour");
                }
                group[j]=hour;pos++;
            }
            var source=new U.RenewableMonth(definition.CollectorDeviceId,month-1,
                U.RenewableMethod.En15316Part43Method3,U.EnergyBoundary.CollectorToStorageInlet,
                group.Sum(x=>x.Storage.AcceptedSolarKWh),group.Sum(x=>x.AuxiliaryElectricityKWh),0,false,
                "STANDARD:EN15316-4-3:2017/METHOD3;"+definition.StorageEvidence,
                "EN15316-5_METHOD_B_ONE_VOLUME_PHYSICAL_RECEIPT","HEATING_AND_DHW_UNALLOCATED");
            settlements.Add(new P.Settlement(source,definition.ZoneId,definition.StorageOwnerId,
                definition.StorageEvidence,group.Sum(x=>x.Storage.HeatingDeliveredKWh),
                group.Sum(x=>x.Storage.DhwDeliveredKWh),group.Sum(x=>x.Storage.StandbyLossKWh),
                group[0].Storage.InitialEnergyKWh,group[^1].Storage.FinalEnergyKWh,0,
                group.Sum(x=>x.Solar.RecoverableLossKWh),definition.AuxiliaryService,
                definition.ServiceAllocationEvidence+";"+definition.InitialEnergyOriginEvidence,
                group.Sum(x=>x.Storage.RecoverableStorageHeatKWh)));
        }
        var posting=P.Prepare(definition.ZoneId,settlements);
        return new Series(year,definition.ZoneId,definition.StorageOwnerId,definition.CollectorDeviceId,
            hours,settlements.AsReadOnly(),posting,
            "EN15316-4-3/EN15316-5 ONE_VOLUME PHYSICAL LINK; PHYSICALLY ADJUDICATED WITHIN-HOUR FINAL CAP; H5056 POSTING REQUIRES EXCLUSIVE IDENTIFIED STORAGE LOSS OWNER; NO MIXED BACKUP OR STRATIFICATION");
    }
}
