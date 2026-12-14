using System;
using System.Collections.Generic;
using System.Linq;
using O = IVANCALC.Eaw.Orchestration;
using Tank = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static partial class UnifiedStorageLedgerRuntime
{
    /// <summary>Explicit engineering control policy for a homogeneous direct-draw tank.
    /// Not the H5056 bivalence class dispatch or source-to-withdrawal attribution.
    /// Temperature targets and offered energy limits are authored equipment controls.</summary>
    public sealed record ServiceControl(double HeatingTargetC,double DhwTargetC,string Evidence)
    {
        // Explicit thermal boundary declaration, not inferred from source type alone.
        public bool ExternalAirDriveOutsideBuildingAndTank {get;init;}
        // REF7X opt-in comparative temperature and room-gain policy. No statutory authority.
        public bool UseCommittedMeanWaterTemperature {get;init;}
        public bool UseSourceResolvedNationalBoundary {get;init;}
        public double ChargingPumpRoomRecoveryFraction {get;init;}
        public string? TemperatureAndRecoveryEvidence {get;init;}
    }
    public sealed record NationalAuxiliaryMonth(int Month,double RetainedDistributionAndEmissionKwh,double RetainedDhwEq38CreditKwh,
        double ReplacedLegacyStoragePumpKwh,double CommittedChargingPumpKwh,double ExcludedRoomGainKwh,
        double UnsettledLegacyGenerationAndSourceAuxiliaryKwh);
    public sealed record ControlledHour(Tank.Request Request,Tank.ServiceType? HeatPumpPurpose,bool BoilerHeating);
    public sealed record ControlledChargeMonth(int Month,string GeneratorId,Tank.ServiceType Purpose,string PumpDeviceId,
        double AcceptedHeatKwh,double EquivalentFullPowerHours,double ChargingPumpKwh,double ChargeWeightedInitialTankC,double ChargeWeightedSupplyC);
    public sealed record TemperatureChargeMonth(int Month,string GeneratorId,Tank.ServiceType Purpose,
        double AcceptedHeatKwh,double MeanChargingWaterC,double MeanSupplyC,double PumpRoomGainKwh);
    private sealed record ChargeCommandAudit(int HourIndex,string GeneratorId,Tank.ServiceType Purpose,string PumpDeviceId,
        double HeatKwh,double Hours,double PumpKwh,double InitialTankC,double SupplyC,double MeanChargingWaterC);

    public static ControlledHour ResolveServiceCharge(Tank.Definition tank,Tank.State state,Tank.Request r,
        string hpId,string boilerId,ServiceControl control)
    {
        tank.Validate();state.Validate(tank);ArgumentNullException.ThrowIfNull(control);
        Check(tank.Method==Tank.Model.HomogeneousB&&r.DhwFirst&&Near(r.DurationHours,1)&&
            r.Sources.Count==2&&r.Demands.Count==2&&r.Demands.Select(x=>x.Service).Distinct().Count()==2&&
            r.Demands.All(x=>Enum.IsDefined(x.Service)&&x.LayerIndex==0&&!x.ExchangerUaWK.HasValue&&double.IsFinite(x.RequiredKwh)&&x.RequiredKwh>=0)&&
            r.Sources.All(x=>x.LayerIndex==0&&!x.ExchangerUaWK.HasValue&&double.IsFinite(x.OfferedKwh)&&x.OfferedKwh>=0&&double.IsFinite(x.MaximumPowerKw)&&x.MaximumPowerKw>0&&double.IsFinite(x.PumpPowerKw)&&x.PumpPowerKw>=0&&double.IsFinite(x.SupplyC)&&x.PumpOperatingHours==0)&&
            r.AuxiliaryRecoveredToMediumFraction==0&&!string.IsNullOrWhiteSpace(control.Evidence)&&
            double.IsFinite(control.HeatingTargetC)&&double.IsFinite(control.DhwTargetC)&&control.HeatingTargetC<=control.DhwTargetC&&control.DhwTargetC<=tank.SetC&&
            hpId!=boilerId,"REF7W-CONTROL","restricted direct homogeneous DHW-first control; explicit targets, no competing pump runtime or auxiliary medium recovery");
        var hp=r.Sources.Single(x=>x.DeviceId==hpId);var boiler=r.Sources.Single(x=>x.DeviceId==boilerId);
        var pumps=r.Sources.Where(x=>x.PumpPowerKw>0).Select(x=>x.PumpDeviceId).ToArray();
        Check(pumps.All(x=>!string.IsNullOrWhiteSpace(x)&&x!=hpId&&x!=boilerId&&x!=tank.PhysicalStorageId)&&
            pumps.Distinct(StringComparer.Ordinal).Count()==pumps.Length,"REF7W-PUMP-OWNER","charging pumps must have distinct physical identities");
        Check(hp.Type==Tank.SourceType.Other&&boiler.Type==Tank.SourceType.Backup,"REF7W-CONTROL","independent primary and backup ports required");
        var h=r.Demands.Single(x=>x.Service==Tank.ServiceType.Heating);var w=r.Demands.Single(x=>x.Service==Tank.ServiceType.Dhw);
        Check(control.HeatingTargetC>=h.MinimumOutletC&&control.DhwTargetC>=w.MinimumOutletC,"REF7W-TARGET","control target below required service temperature");
        var loss=tank.StandbyUaWK*tank.StandbyFactor*tank.ConnectionLossFactor*(tank.SetC-tank.AmbientC)/1000;
        Check(loss>=0,"REF7W-LOSS","ambient heating of tank is outside this controller");
        var t=state.TemperaturesC[0]-loss/tank.Capacity;
        // Charge before draw. Maintain the authored service target after the scheduled draw,
        // capped by the tank setpoint. DHW demand precedes H; no backup DHW command.
        var wTarget=w.RequiredKwh>0?Math.Min(tank.SetC,control.DhwTargetC+w.RequiredKwh/tank.Capacity):t;
        var hTarget=h.RequiredKwh>0?Math.Min(tank.SetC,control.HeatingTargetC+(h.RequiredKwh+w.RequiredKwh)/tank.Capacity):t;
        Tank.ServiceType? purpose=wTarget>t+1e-10?Tank.ServiceType.Dhw:hTarget>t+1e-10?Tank.ServiceType.Heating:null;
        Tank.Source Charge(Tank.Source src,double target,double current){
            var q=src.Authorized?Math.Min(Math.Min(src.OfferedKwh,src.MaximumPowerKw),Math.Max(0,(Math.Min(target,Math.Min(tank.SetC,src.SupplyC))-current)*tank.Capacity)):0;
            return src with{OfferedKwh=q,PumpOperatingHours=q/src.MaximumPowerKw};
        }
        var a=Charge(hp,purpose==Tank.ServiceType.Dhw?wTarget:purpose==Tank.ServiceType.Heating?hTarget:t,t);
        if(a.OfferedKwh==0)purpose=null;
        var after=t+a.OfferedKwh/tank.Capacity;
        // The backup may only charge for H, and never make up a deficient DHW draw.
        var dhwMinimum=w.RequiredKwh>0?w.MinimumOutletC+w.RequiredKwh/tank.Capacity:double.NegativeInfinity;
        var b=Charge(boiler,h.RequiredKwh>0&&after+1e-10>=dhwMinimum?hTarget:after,after);
        return new(r with{Sources=r.Sources.Select(x=>x.DeviceId==hpId?a:b).ToArray()},purpose,b.OfferedKwh>0);
    }

    public static BuildingCoupledSettlement RunFromBuildingWithServiceControl(O.EawCalculationRequest request,Plan plan,
        IReadOnlyList<string> replacedStorageIds,ServiceControl control,
        Func<MaterializedBoundary,IReadOnlyList<ChargingDuty>,O.H5056NationalStorageConversionPlan> equipmentAuthority,
        double toleranceKwh=1e-6,int maximumIterations=40)
    {
        var def=request.HeatingDhwDefinitions.Single();
        var hp=def.NativeGeneratorIdentity??throw new InvalidOperationException("REF7W missing primary generator");
        var b=def.PhysicalHeatPumpServices?.SecondaryBoiler??throw new InvalidOperationException("REF7W missing secondary generator");
        Check(plan.Hours.All(x=>x.CollectorInput is null&&x.StorageRequest.Sources.Count==2&&x.StorageRequest.Sources.All(s=>
            s.DeviceId==hp.GeneratorId?s.MaximumPowerKw<=def.GeneratorClassification?.NominalPowerKilowatts:
            s.DeviceId==b.GeneratorId&&s.MaximumPowerKw<=b.NominalThermalKw)),"REF7W-RATING","control port rating exceeds installed rating or unsupported source topology");
        var services=def.PhysicalHeatPumpServices!;
        if(control.ExternalAirDriveOutsideBuildingAndTank)
            Check(services.SourceKind==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir&&
                services.SourceAuxiliary is not null&&services.SourceAuxiliary.SourceId==services.SourceId&&
                !new[]{hp.GeneratorId,b.GeneratorId,plan.Storage.PhysicalStorageId}.Concat(replacedStorageIds).Contains(services.SourceId,StringComparer.Ordinal),
                "REF7W-SOURCE-DRIVE","explicit independent outdoor air source drive outside thermal boundary required");
        var otherOwners=replacedStorageIds.Concat(new[]{hp.GeneratorId,b.GeneratorId,plan.Storage.PhysicalStorageId,def.PhysicalHeatPumpServices!.SourceId,def.PhysicalHeatPumpServices!.SourceAuxiliary?.SourceId??""}).ToHashSet(StringComparer.Ordinal);
        Check(plan.Hours.All(x=>x.StorageRequest.Sources.All(s=>s.PumpPowerKw==0||!otherOwners.Contains(s.PumpDeviceId))),
            "REF7W-PUMP-OWNER","charging pump aliases an installed source, generator or storage owner");
        Check(double.IsFinite(control.ChargingPumpRoomRecoveryFraction)&&control.ChargingPumpRoomRecoveryFraction>=0&&control.ChargingPumpRoomRecoveryFraction<=1&&
            (!(control.UseCommittedMeanWaterTemperature||control.ChargingPumpRoomRecoveryFraction>0)||!string.IsNullOrWhiteSpace(control.TemperatureAndRecoveryEvidence)),
            "REF7X-AUTHORITY","explicit comparative temperature/recovery authority and fraction in [0,1] required");
        Check(!control.UseSourceResolvedNationalBoundary || (!control.UseCommittedMeanWaterTemperature && control.ChargingPumpRoomRecoveryFraction==0),
            "REF7Y-AUX-BOUNDARY","Eq.19 neglects auxiliary room heat; comparative proxy/recovery cannot be combined with source-resolved boundary");
        var audit=new Dictionary<(int,string),ChargeCommandAudit>();
        IReadOnlyList<TemperatureChargeMonth> TemperatureRows(){
            var start=new DateTime(plan.Year,1,1);
            return Array.AsReadOnly(audit.Values.GroupBy(x=>(Month:start.AddHours(x.HourIndex).Month,x.GeneratorId,x.Purpose))
                .OrderBy(x=>x.Key.Month).ThenBy(x=>x.Key.GeneratorId,StringComparer.Ordinal).ThenBy(x=>x.Key.Purpose)
                .Select(g=>{var q=g.Sum(x=>x.HeatKwh);return new TemperatureChargeMonth(g.Key.Month,g.Key.GeneratorId,g.Key.Purpose,q,
                    g.Sum(x=>x.HeatKwh*x.MeanChargingWaterC)/q,g.Sum(x=>x.HeatKwh*x.SupplyC)/q,g.Sum(x=>x.PumpKwh)*control.ChargingPumpRoomRecoveryFraction);}).ToArray());
        }
        O.H5056NationalStorageConversionPlan ResolveTemperatures(MaterializedBoundary materialized,O.H5056NationalStorageConversionPlan e){
            if(control.UseSourceResolvedNationalBoundary){
                var s=materialized.NativeSinkBoundary!;
                return e with{HeatPump=e.HeatPump with{Months=e.HeatPump.Months.Select((x,i)=>x with{HeatingSinkC=s[i].CircuitFlowC,DhwSinkC=s[i].DhwSinkC,HeatingSinkByDailyClass=s[i].GeneratorFlowByDailyClass}).ToArray(),ChargeAllocationEvidence=e.HeatPump.ChargeAllocationEvidence+":REF7Y:SECTION5.3_INTERVAL_LINEAR_COMPARISON_TABLE16"},Boiler=e.Boiler with{Months=e.Boiler.Months.Select((x,i)=>x with{HeatingCircuitC=s[i].CircuitMeanC}).ToArray(),ChargeAllocationEvidence=e.Boiler.ChargeAllocationEvidence+":REF7Y:EXECUTED_MEAN_CIRCUIT"}};
            }
            var measured=TemperatureRows();
            double T(int m,string id,Tank.ServiceType service,double charge,double fallback){
                if(charge==0)return fallback;
                var t=measured.Single(x=>x.Month==m&&x.GeneratorId==id&&x.Purpose==service);
                Check(Near(t.AcceptedHeatKwh,charge)&&double.IsFinite(t.MeanChargingWaterC)&&t.MeanChargingWaterC<=t.MeanSupplyC+1e-9,
                    "REF7X-TEMPERATURE","mean charging water temperature requires matching committed duty and supply boundary");
                return t.MeanChargingWaterC;
            }
            // Mean water temperature is a comparative proxy, not a measured refrigerant condensing temperature.
            return e with{HeatPump=e.HeatPump with{Months=e.HeatPump.Months.Select((x,i)=>x with{
                    HeatingSinkC=T(i+1,hp.GeneratorId,Tank.ServiceType.Heating,x.HeatingChargeKwh,x.HeatingSinkC),
                    DhwSinkC=T(i+1,hp.GeneratorId,Tank.ServiceType.Dhw,x.DhwChargeKwh,x.DhwSinkC)}).ToArray(),
                    ChargeAllocationEvidence=e.HeatPump.ChargeAllocationEvidence+":REF7X:MEAN_CHARGING_WATER_PROXY"},
                Boiler=e.Boiler with{Months=e.Boiler.Months.Select((x,i)=>x with{
                    HeatingCircuitC=T(i+1,b.GeneratorId,Tank.ServiceType.Heating,x.HeatingChargeKwh,x.HeatingCircuitC)}).ToArray(),
                    ChargeAllocationEvidence=e.Boiler.ChargeAllocationEvidence+":REF7X:MEAN_CHARGING_WATER_PROXY"}};
        }
        var result=RunFromBuildingChargingCore(request,plan,replacedStorageIds,Array.Empty<HourlyChargingPurpose>(),equipmentAuthority,toleranceKwh,maximumIterations,
            commands=>(i,state,r)=>{
                commands.Remove((i,hp.GeneratorId));commands.Remove((i,b.GeneratorId));
                var c=ResolveServiceCharge(plan.Storage,state,r,hp.GeneratorId,b.GeneratorId,control);
                audit.Remove((i,hp.GeneratorId));audit.Remove((i,b.GeneratorId));
                var temperature=state.TemperaturesC[0]-plan.Storage.StandbyUaWK*plan.Storage.StandbyFactor*plan.Storage.ConnectionLossFactor*(plan.Storage.SetC-plan.Storage.AmbientC)/1000/plan.Storage.Capacity;
                void Record(string id,Tank.ServiceType purpose){
                    var src=c.Request.Sources.Single(x=>x.DeviceId==id);
                    commands[(i,id)]=new(i,id,purpose,control.Evidence);
                    audit[(i,id)]=new(i,id,purpose,src.PumpDeviceId,src.OfferedKwh,src.PumpOperatingHours,src.PumpPowerKw*src.PumpOperatingHours,state.TemperaturesC[0],src.SupplyC,temperature+src.OfferedKwh/(2*plan.Storage.Capacity));
                    temperature+=src.OfferedKwh/plan.Storage.Capacity;
                }
                if(c.HeatPumpPurpose is {} p)Record(hp.GeneratorId,p);
                if(c.BoilerHeating)Record(b.GeneratorId,Tank.ServiceType.Heating);
                return c.Request;
            },control.ExternalAirDriveOutsideBuildingAndTank,
            control.ChargingPumpRoomRecoveryFraction==0?null:(series,m)=>{
                double h=0,w=0;
                foreach(var hour in series.Hours.Where(x=>x.MonthIndex==m))foreach(var source in hour.Storage.Sources){
                    if(source.PumpElectricKwh==0)continue;
                    Check(audit.TryGetValue((hour.Index,source.DeviceId),out var a)&&Near(a!.PumpKwh,source.PumpElectricKwh),"REF7X-PUMP-GAIN","committed pump input lacks exclusive control owner");
                    if(a!.Purpose==Tank.ServiceType.Heating)h+=source.PumpElectricKwh;else w+=source.PumpElectricKwh;
                }
                return (h*control.ChargingPumpRoomRecoveryFraction,w*control.ChargingPumpRoomRecoveryFraction);
            },control.UseCommittedMeanWaterTemperature||control.UseSourceResolvedNationalBoundary?ResolveTemperatures:null,control.UseSourceResolvedNationalBoundary);
        var start=new DateTime(plan.Year,1,1);
        var rows=audit.Values.GroupBy(x=>(Month:start.AddHours(x.HourIndex).Month,x.GeneratorId,x.Purpose,x.PumpDeviceId))
            .OrderBy(x=>x.Key.Month).ThenBy(x=>x.Key.GeneratorId,StringComparer.Ordinal).ThenBy(x=>x.Key.Purpose)
            .Select(g=>{var q=g.Sum(x=>x.HeatKwh);return new ControlledChargeMonth(g.Key.Month,g.Key.GeneratorId,g.Key.Purpose,g.Key.PumpDeviceId,
                q,g.Sum(x=>x.Hours),g.Sum(x=>x.PumpKwh),g.Sum(x=>x.InitialTankC*x.HeatKwh)/q,g.Sum(x=>x.SupplyC*x.HeatKwh)/q);}).ToArray();
        foreach(var duty in result.ChargingDuties){
            var owned=rows.Where(x=>x.Month==duty.Month&&x.GeneratorId==duty.GeneratorId);
            Check(Near(owned.Where(x=>x.Purpose==Tank.ServiceType.Heating).Sum(x=>x.AcceptedHeatKwh),duty.HeatingChargeKwh)&&
                Near(owned.Where(x=>x.Purpose==Tank.ServiceType.Dhw).Sum(x=>x.AcceptedHeatKwh),duty.DhwChargeKwh),"REF7W-AUDIT","committed command audit and accepted charge mismatch");
        }
        foreach(var m in result.Coupled.Settlement.Evidence.Months)
            Check(Near(rows.Where(x=>x.Month==m.MonthIndex+1).Sum(x=>x.ChargingPumpKwh),m.PumpElectricKwh),"REF7W-AUDIT","charging pump owner ledger does not reproduce physical pump electricity");
        IReadOnlyList<NationalAuxiliaryMonth>? national=null;
        if(control.UseSourceResolvedNationalBoundary){
            national=Array.AsReadOnly(result.Materialization.NativeAuxiliaryBoundary!.Select((x,i)=>new NationalAuxiliaryMonth(x.Month,
                x.HeatingEmissionKwh+x.HeatingDistributionKwh+x.DhwDistributionKwh+x.DhwExchangerKwh,x.Eq38DhwCreditKwh,
                x.ReplacedHeatingStoragePumpKwh+x.ReplacedDhwStoragePumpKwh,rows.Where(r=>r.Month==x.Month).Sum(r=>r.ChargingPumpKwh),0,
                x.LegacyGenerationAuxiliaryKwh+x.LegacyHeatPumpAuxiliaryKwh)).ToArray());
            Check(result.Coupled.Balance.Months.All(x=>x.HeatingPumpRoomGainKwh==0&&x.DhwPumpRoomGainKwh==0),"REF7Y-AUX","no pump room gain in Eq.19");
        }
        return result with{ControlAudit=Array.AsReadOnly(rows),TemperatureAudit=control.UseCommittedMeanWaterTemperature||control.ChargingPumpRoomRecoveryFraction>0?TemperatureRows():null,NationalAuxiliaryAudit=national};
    }
}
