using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using Balance = IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance;
using N = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedStorageGeneratorConversion;
using O = IVANCALC.Eaw.Orchestration;
using Tank = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 6C.7: climate-specific, single-owner physical storage transaction ledger.
/// Source heat remains at the generator/storage boundary; DHW and heating delivery
/// remain at the storage/service boundary. NO fictitious source-to-load allocation.
/// This is a physical/ownership audit, not an automatically H5056-postable solar credit.
/// EN 15316-5 A/B numerical qualification remains as stated in Stage 6C.6.
/// </summary>
public static partial class UnifiedStorageLedgerRuntime
{
    public enum Carrier { Electricity, GaseousFuel, LiquidFuel, SolidFuel, DistrictHeat, Other }
    public sealed record CarrierReceipt(string DeviceId, Carrier CarrierType,
        double FinalInputKwh, double AcceptedGeneratorHeatKwh, string Evidence);
    public sealed record HourInput(Tank.Request StorageRequest,
        IReadOnlyList<CarrierReceipt> CarrierReceipts,
        En15316Part43HourlySolar.Input? CollectorInput = null);
    public sealed record Plan(int Year, string ZoneId, string ClimateBasis,
        Tank.Definition Storage, Tank.State InitialState,
        IReadOnlyList<HourInput> Hours, string SolarCollectorId,
        double CollectorSupplyC, string FrozenTopologyEvidence);
    public sealed record HourResult(int Index, int MonthIndex, double StartEnergyKwh,
        Tank.StepResult Storage, double SolarPumpElectricityKwh,
        IReadOnlyList<CarrierReceipt> CarrierReceipts, string StorageId);
    public sealed record Monthly(int MonthIndex, string PhysicalStorageId,
        double StartStoredKwh, double EndStoredKwh,
        double SolarAcceptedKwh, double OtherAcceptedKwh, double BackupAcceptedKwh,
        double HeatingDeliveredKwh, double DhwDeliveredKwh,
        double UnmetHeatingKwh, double UnmetDhwKwh,
        double StorageLossKwh, double RecoverableLossKwh,
        double GeneratorAndStoragePumpElectricityKwh,
        IReadOnlyDictionary<Carrier,double> CarrierInputsKwh,
        double ResidualKwh);
    public sealed record Series(int Year, string ZoneId, string ClimateBasis,
        string PhysicalStorageId, IReadOnlyList<HourResult> Hours,
        IReadOnlyList<Monthly> Months, double AnnualResidualKwh,
        string FrozenTopologyEvidence)
    {
        /// <summary>No source allocation is possible merely from mixed-tank heat withdrawals.</summary>
        public bool HasMixedHeatSources => Hours.SelectMany(h=>h.Storage.Sources)
            .Where(x=>x.AcceptedKwh>1e-9).Select(x=>x.DeviceId)
            .Distinct(StringComparer.Ordinal).Take(2).Count()>1;
    }
    private static void Check(bool x, string code, string message)
    {
        if(!x) throw new InvalidOperationException("EN15316-5-6C7-"+code+": "+message);
    }
    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static Series Run(Plan plan) => RunCore(plan,null);

    /// <summary>REF7R: settle non-solar carrier receipts only after the actual shared-tank
    /// transaction commits. The supplied generator adapter remains responsible for conversion
    /// energy; this method never infers a COP, fuel efficiency or source-to-service split.
    /// Do not supply competing precomputed carrier receipts.</summary>
    public static Series RunWithCommittedCarrierSettlement(Plan plan,
        Func<int,Tank.StepResult,IReadOnlyList<CarrierReceipt>> settleCommitted)
    {
        ArgumentNullException.ThrowIfNull(settleCommitted);
        return RunCore(plan,settleCommitted);
    }

    private static Series RunCore(Plan plan,Func<int,Tank.StepResult,IReadOnlyList<CarrierReceipt>>? settleCommitted,bool thermalOnly=false, Func<int,Tank.State,Tank.Request,Tank.Request>? control=null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Check(!string.IsNullOrWhiteSpace(plan.ZoneId)&&
            plan.ClimateBasis is "SITE" or "REFERENCE" &&
            !string.IsNullOrWhiteSpace(plan.FrozenTopologyEvidence),
            "FROZEN","Zone, climate and frozen topology evidence are required");
        plan.Storage.Validate();plan.InitialState.Validate(plan.Storage);
        ArgumentNullException.ThrowIfNull(plan.Hours);
        Check(plan.Hours.Count==(DateTime.IsLeapYear(plan.Year)?8784:8760),
            "CALENDAR","A complete hourly 8760/8784 climate-specific trajectory is required");
        var first=plan.Hours[0] ?? throw new InvalidOperationException("EN15316-5-6C7-NULL: first hour is null");
        ArgumentNullException.ThrowIfNull(first.StorageRequest);
        ArgumentNullException.ThrowIfNull(first.StorageRequest.Sources);
        ArgumentNullException.ThrowIfNull(first.StorageRequest.Demands);
        var sourceTopology=first.StorageRequest.Sources.Select(s =>
            (s.DeviceId,s.Type,s.LayerIndex,s.ExchangerUaWK,s.PumpDeviceId,s.MaximumPowerKw,s.PumpPowerKw)).ToArray();
        var demandTopology=first.StorageRequest.Demands.Select(x =>
            (x.Service,x.LayerIndex,x.ExchangerUaWK,x.MaximumPowerKw)).ToArray();
        Check(sourceTopology.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==sourceTopology.Length,
            "DUPLICATE","Generator topology contains repeated physical device IDs");
        Check(demandTopology.Select(x=>x.Service).Distinct().Count()==demandTopology.Length,
            "SERVICES","One service port per heating/DHW service is required for unambiguous monthly accounting");
        var hasSolar=sourceTopology.Any(x=>x.Type==Tank.SourceType.Solar);
        Check(!hasSolar || sourceTopology.Count(x=>x.Type==Tank.SourceType.Solar)==1,
            "SOLAR","Current EN Method 3 transaction supports one physical collector; no invented combining");
        Check(!hasSolar || sourceTopology.Any(x=>x.Type==Tank.SourceType.Solar&&x.DeviceId==plan.SolarCollectorId),
            "SOLAR-ID","The selected collector is not the authored solar port");
        var state=plan.InitialState;
        var hours=new List<HourResult>(plan.Hours.Count);
        double? lastCollectorInlet=null, lastCollectorAccepted=null;
        var committedCarrierOwners=new Dictionary<string,Carrier>(StringComparer.Ordinal);
        for(int i=0;i<plan.Hours.Count;i++)
        {
            var input=plan.Hours[i] ?? throw new InvalidOperationException("EN15316-5-6C7-NULL: null hourly input");
            var r=input.StorageRequest;
            ArgumentNullException.ThrowIfNull(r);
            ArgumentNullException.ThrowIfNull(r.Sources);
            ArgumentNullException.ThrowIfNull(r.Demands);
            Check(Near(r.DurationHours,1) && r.DhwFirst==first.StorageRequest.DhwFirst &&
                Near(r.RoomLossFraction,first.StorageRequest.RoomLossFraction) &&
                Near(r.AuxiliaryRecoveredToMediumFraction,first.StorageRequest.AuxiliaryRecoveredToMediumFraction) &&
                r.Sources.Select(s=>(s.DeviceId,s.Type,s.LayerIndex,s.ExchangerUaWK,s.PumpDeviceId,s.MaximumPowerKw,s.PumpPowerKw)).SequenceEqual(sourceTopology) &&
                r.Demands.Select(x=>(x.Service,x.LayerIndex,x.ExchangerUaWK,x.MaximumPowerKw)).SequenceEqual(demandTopology),
                "TOPOLOGY","Frozen storage source, port, HX, pump or priority was modified during the simulation");
            ArgumentNullException.ThrowIfNull(input.CarrierReceipts);
            Check((settleCommitted is null && !thermalOnly) || input.CarrierReceipts.Count==0,
                "CARRIER-COMPETING","Cannot combine precomputed and post-commit carrier receipts");
            if(control is not null) r=control(i,state,r);
            Tank.StepResult step;
            double collectorAux=0;
            if(hasSolar)
            {
                Check(input.CollectorInput is not null,"COLLECTOR","Solar energy cannot be offered without the EN Method 3 collector input");
                var col=input.CollectorInput!;
                if(lastCollectorInlet.HasValue)
                    col=col with {PreviousLoopInletC=lastCollectorInlet.Value,
                        PreviousHourAcceptedHeatKWh=lastCollectorAccepted!.Value};
                var coupled=SolarStorageTransactionRuntime.Execute(new(
                    plan.Storage,state,col,r,plan.SolarCollectorId,plan.CollectorSupplyC,
                    plan.FrozenTopologyEvidence));
                step=coupled.Storage;collectorAux=coupled.CollectorAuxiliaryKwh;
                lastCollectorInlet=coupled.Collector.FinalLoopInletTemperatureC;
                lastCollectorAccepted=coupled.Collector.FinalStorageAcceptedKWh;
                Check(coupled.CallCount==4,"ITERATION","Solar/storage must commit exactly one of four iterations");
            }
            else
            {
                Check(input.CollectorInput is null,"COLLECTOR","Unowned solar calculation not allowed");
                step=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.Step(plan.Storage,state,r);
            }
            if(control is not null) Check(step.Sources.All(s=>Near(s.AcceptedKwh,s.OfferedKwh)),
                "REF7W-COMMIT","controlled charge and actual accepted heat differ; no inferred runtime");
            var receipts=(settleCommitted is null ? input.CarrierReceipts :
                settleCommitted(i,step) ?? throw new InvalidOperationException("EN15316-5-6C7-CARRIER-COMMIT: missing committed receipts")).ToArray();
            Check(receipts.All(x=>x is not null) && receipts.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==receipts.Length,
                "CARRIER-OWNER","The same physical generator was billed more than once in one hour");
            foreach(var receipt in receipts)
            {
                ArgumentNullException.ThrowIfNull(receipt);
                Check(!string.IsNullOrWhiteSpace(receipt.Evidence)&&
                    !string.IsNullOrWhiteSpace(receipt.DeviceId)&&
                    double.IsFinite(receipt.FinalInputKwh)&&receipt.FinalInputKwh>=0&&
                    double.IsFinite(receipt.AcceptedGeneratorHeatKwh)&&receipt.AcceptedGeneratorHeatKwh>=0,
                    "CARRIER-EVIDENCE","Nonnegative measured source energy and provenance required");
                var source=step.Sources.SingleOrDefault(x=>x.DeviceId==receipt.DeviceId);
                Check(source is not null && source.Type!=Tank.SourceType.Solar,
                    "CARRIER-SOURCE","Carrier receipt does not belong to a single non-solar generator");
                Check(Near(receipt.AcceptedGeneratorHeatKwh,source!.AcceptedKwh),
                    "CARRIER-HEAT","Source/carrier receipt is inconsistent with accepted generator heat");
                if(settleCommitted is not null)
                {
                    Check(Enum.IsDefined(receipt.CarrierType) &&
                        (!committedCarrierOwners.TryGetValue(receipt.DeviceId,out var carrier) || carrier==receipt.CarrierType),
                        "CARRIER-DRIFT","A committed physical generator cannot change carrier during the year");
                    committedCarrierOwners[receipt.DeviceId]=receipt.CarrierType;
                }
            }
            foreach(var s in step.Sources.Where(s=>!thermalOnly && s.Type!=Tank.SourceType.Solar && s.AcceptedKwh>1e-10))
                Check(receipts.Any(x=>x.DeviceId==s.DeviceId),
                    "CARRIER-MISSING","Non-solar accepted heat requires a carrier and source evidence; no inferred efficiency");
            var start=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.StoredEnergy(plan.Storage,state);
            Check(step.PhysicalStorageId==plan.Storage.PhysicalStorageId&&
                Near(Balance.BeforeFinalInventory(start,new[]{step.Sources.Sum(x=>x.AcceptedKwh)},
                    new[]{step.Demands.Sum(x=>x.DeliveredKwh)},step.StandbyLossKwh),
                    global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.StoredEnergy(plan.Storage,step.EndState)),
                "CLOSURE","Hourly thermal first law violated");
            Check(Near(step.EnergyResidualKwh,0),"FIRST-LAW","Storage residual is not zero");
            hours.Add(new(i,new DateTime(plan.Year,1,1).AddHours(i).Month-1,start,step,
                collectorAux,Array.AsReadOnly(receipts),plan.Storage.PhysicalStorageId));
            state=step.EndState;
        }
        var months=new List<Monthly>(12);
        var cursor=0;
        for(int m=1;m<=12;m++)
        {
            var range=hours.Skip(cursor).Take(DateTime.DaysInMonth(plan.Year,m)*24).ToArray();
            cursor+=range.Length;
            var inputs=Enum.GetValues<Carrier>().ToDictionary(x=>x,x=>
                range.SelectMany(h=>h.CarrierReceipts).Where(r=>r.CarrierType==x).Sum(r=>r.FinalInputKwh));
            var sources=range.SelectMany(x=>x.Storage.Sources).ToArray();
            var demands=range.SelectMany(x=>x.Storage.Demands).ToArray();
            var start=range[0].StartEnergyKwh;
            var end=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.StoredEnergy(plan.Storage,range[^1].Storage.EndState);
            var accepted=sources.Sum(x=>x.AcceptedKwh);
            var delivered=demands.Sum(x=>x.DeliveredKwh);
            var losses=range.Sum(x=>x.Storage.StandbyLossKwh);
            var residual=Balance.StorageResidual(start,new[]{accepted},new[]{delivered},losses,end);
            Check(Near(residual,0),"MONTH-CLOSURE","Monthly physical tank energy fails first-law balance");
            months.Add(new(m-1,plan.Storage.PhysicalStorageId,start,end,
                sources.Where(x=>x.Type==Tank.SourceType.Solar).Sum(x=>x.AcceptedKwh),
                sources.Where(x=>x.Type==Tank.SourceType.Other).Sum(x=>x.AcceptedKwh),
                sources.Where(x=>x.Type==Tank.SourceType.Backup).Sum(x=>x.AcceptedKwh),
                demands.Where(x=>x.Service==Tank.ServiceType.Heating).Sum(x=>x.DeliveredKwh),
                demands.Where(x=>x.Service==Tank.ServiceType.Dhw).Sum(x=>x.DeliveredKwh),
                demands.Where(x=>x.Service==Tank.ServiceType.Heating).Sum(x=>x.UnmetKwh),
                demands.Where(x=>x.Service==Tank.ServiceType.Dhw).Sum(x=>x.UnmetKwh),
                losses,range.Sum(x=>x.Storage.RecoverableStorageLossKwh),
                range.Sum(x=>x.Storage.AuxiliaryElectricityKwh+x.SolarPumpElectricityKwh),
                inputs,residual));
        }
        var annual=months.Sum(m=>m.ResidualKwh);
        Check(Near(annual,0),"YEAR-CLOSURE","Annual energy does not close");
        return new(plan.Year,plan.ZoneId,plan.ClimateBasis,plan.Storage.PhysicalStorageId,
            hours.AsReadOnly(),months.AsReadOnly(),annual,plan.FrozenTopologyEvidence);
    }

    public sealed record MonthlyAcceptedHeat(int Month,IReadOnlyDictionary<string,double> ByDeviceKwh,
        double HeatingDeliveredKwh,double DhwDeliveredKwh,double SolarAcceptedKwh);
    public sealed record NationalMonthlySettlement(O.EawUnifiedStoragePhysicalEvidence Evidence,
        O.H5056NationalStorageConversionPlan ConversionPlan,int ThermalHours,double ThermalResidualKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<ExternalSourceDriveMonth>? ExternalSourceDrive {get;init;}
    }
    public sealed record ExternalSourceDriveMonth(int Month,string GeneratorId,string SourceId,double HeatingCompressorKwh,double DhwCompressorKwh,
        double HeatingSourceDriveKwh,double DhwSourceDriveKwh);

    /// <summary>REF7T: run one thermal trajectory without provisional COP/fuel receipts. Then
    /// convert independently established charging duties using the national monthly operators.
    /// No hourly carrier series is fabricated from monthly conversion. The pending thermal-only
    /// Series never leaves this method. Allocator is an explicit external service-duty authority,
    /// not an inference from storage withdrawals. This remains a comparative settlement.</summary>
    public static NationalMonthlySettlement RunWithNationalMonthlySettlement(Plan plan,
        Func<IReadOnlyList<MonthlyAcceptedHeat>,O.H5056NationalStorageConversionPlan> independentlyAllocated)
    {
        ArgumentNullException.ThrowIfNull(independentlyAllocated);
        var series=RunCore(plan,null,true);
        return SettleNationalMonthly(plan,series,independentlyAllocated,true);
    }

    private static NationalMonthlySettlement SettleNationalMonthly(Plan plan,Series series,
        Func<IReadOnlyList<MonthlyAcceptedHeat>,O.H5056NationalStorageConversionPlan> independentlyAllocated,
        bool requireUncoupledPostingBoundary,bool allowExternalAirDrive=false)
    {
        var monthly=series.Months.Select(m=>new MonthlyAcceptedHeat(m.MonthIndex+1,
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(series.Hours.Where(h=>h.MonthIndex==m.MonthIndex)
                .SelectMany(h=>h.Storage.Sources).GroupBy(x=>x.DeviceId,StringComparer.Ordinal)
                .ToDictionary(g=>g.Key,g=>g.Sum(x=>x.AcceptedKwh),StringComparer.Ordinal)),
            m.HeatingDeliveredKwh,m.DhwDeliveredKwh,m.SolarAcceptedKwh)).ToArray();
        var request=independentlyAllocated(Array.AsReadOnly(monthly))??throw new InvalidOperationException("EN15316-5-REF7T-ALLOCATION: independent service allocation missing");
        var hp=request.HeatPump;var boiler=request.Boiler;
        Check(hp is not null&&boiler is not null&&hp.GeneratorId!=boiler.GeneratorId&&hp.Year==plan.Year&&boiler.Year==plan.Year&&
            hp.StorageId==series.PhysicalStorageId&&boiler.StorageId==series.PhysicalStorageId&&
            hp.StorageLitres==plan.Storage.VolumeL&&boiler.StorageLitres==plan.Storage.VolumeL&&request.DeclaredExternalBoilerAuxiliaryKw==0,
            "REF7T-IDENTITY","Independent generators, calendar, tank volume and zero external boiler drive required");
        var h=N.ConvertHeatPump(hp!);var b=N.ConvertCombinedBoiler(boiler!);
        Check(h.All(x=>x.SourceAuxiliaryKwh<=1e-10)||allowExternalAirDrive&&!requireUncoupledPostingBoundary&&
            hp!.Services.SourceKind==IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,
            "REF7T-AUX-OWNER","external HP source drive requires separately qualified device reconciliation");
        var drive=allowExternalAirDrive?hp!.Services.SourceAuxiliary!.ResolvePower(hp.Services.SourceKind):0;
        var sourceDrive=allowExternalAirDrive?Array.AsReadOnly(h.Select(x=>new ExternalSourceDriveMonth(x.Month,hp!.GeneratorId,hp.Services.SourceAuxiliary!.SourceId,
            x.HeatingDriveKwh,x.DhwDriveKwh,drive*x.Intervals.Sum(y=>y.HeatingHours),drive*x.Intervals.Sum(y=>y.DhwHours))).ToArray()):null;
        Check(sourceDrive is null||sourceDrive.All(x=>Near(x.HeatingSourceDriveKwh+x.DhwSourceDriveKwh,h[x.Month-1].SourceAuxiliaryKwh)),
            "REF7W-SOURCE-DRIVE","separate H/DHW source drive must close to the H5056 interval runtime");
        string fuel=boiler!.Selector.FuelClass switch{
            IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18FuelClass.Gaseous=>"GaseousFuel",
            IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18FuelClass.Liquid=>"LiquidFuel",
            IVANCALC.Eaw.Normative.At2025.H5056_1.H5056Section18FuelClass.Solid=>"SolidFuel",
            _=>throw new InvalidOperationException("EN15316-5-REF7T-FUEL")};
        var receipts=Enumerable.Range(0,12).Select(i=>{
            var m=monthly[i];var accepted=m.ByDeviceKwh;
            var sources=series.Hours.Where(x=>x.MonthIndex==i).SelectMany(x=>x.Storage.Sources).Where(x=>x.Type!=Tank.SourceType.Solar)
                .Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
            Check(sources.SetEquals(new[]{hp!.GeneratorId,boiler.GeneratorId})&&
                Near(accepted[hp!.GeneratorId],h[i].HeatingChargeKwh+h[i].DhwChargeKwh)&&
                Near(accepted[boiler.GeneratorId],b[i].HeatingChargeKwh+b[i].DhwChargeKwh),
                "REF7T-ACCEPTED","allocated duties do not match physically accepted heat per generator");
            return (IReadOnlyList<O.EawUnifiedStorageDeviceCarrierReceipt>)Array.AsReadOnly(new[]{
                new O.EawUnifiedStorageDeviceCarrierReceipt(hp.GeneratorId,"Electricity",h[i].HeatingDriveKwh+h[i].DhwDriveKwh+(allowExternalAirDrive?h[i].SourceAuxiliaryKwh:0),"H5056:REF7T:COMPARATIVE_HP:"+hp.ChargeAllocationEvidence+(allowExternalAirDrive?":REF7W:EXTERNAL_AIR_DRIVE_INCLUDED_ONCE":"")),
                new O.EawUnifiedStorageDeviceCarrierReceipt(boiler.GeneratorId,fuel,b[i].FuelKwh,"H5056:REF7T:COMBINED_BOILER:"+boiler.ChargeAllocationEvidence)});
        }).ToArray();
        var evidence=ToH5050EvidenceCore(series,receipts);
        if(requireUncoupledPostingBoundary) evidence.RequireNationalPostingBoundary(evidence.ClimateBasis);
        else evidence=evidence with{RequiresCoupledNationalAuthority=true};
        return new(evidence,request,series.Hours.Count,series.AnnualResidualKwh){ExternalSourceDrive=sourceDrive};
    }

    /// <summary>Climate-scoped frozen physical ledger handoff. Export does not create
    /// generator input energy or infer a solar contribution to delivered services.</summary>
    public static IVANCALC.Eaw.Orchestration.EawUnifiedStoragePhysicalEvidence ToH5050Evidence(Series series)
        => ToH5050EvidenceCore(series,null);

    private static O.EawUnifiedStoragePhysicalEvidence ToH5050EvidenceCore(Series series,
        IReadOnlyList<O.EawUnifiedStorageDeviceCarrierReceipt>[]? nationalReceipts)
    {
        ArgumentNullException.ThrowIfNull(series);
        var zone=new IVANCALC.Eaw.Core.Primitives.ZoneId(series.ZoneId);
        var basis=series.ClimateBasis=="SITE" ? IVANCALC.Eaw.Core.Model.ClimateBasis.Site :
            series.ClimateBasis=="REFERENCE" ? IVANCALC.Eaw.Core.Model.ClimateBasis.Reference :
            throw new InvalidOperationException("EN15316-5-6C7-CLIMATE: unsupported physical climate");
        var months=series.Months.Select(m=>
        {
            var src=series.Hours.Where(h=>h.MonthIndex==m.MonthIndex)
                .SelectMany(h=>h.Storage.Sources).ToArray();
            return new IVANCALC.Eaw.Orchestration.EawUnifiedStorageMonthEvidence(
                m.MonthIndex,m.StartStoredKwh,m.EndStoredKwh,m.SolarAcceptedKwh,
                m.BackupAcceptedKwh+m.OtherAcceptedKwh,m.HeatingDeliveredKwh,
                m.DhwDeliveredKwh,m.StorageLossKwh,m.GeneratorAndStoragePumpElectricityKwh,
                nationalReceipts is null?m.CarrierInputsKwh.ToDictionary(x=>x.Key.ToString(),x=>x.Value,StringComparer.Ordinal):
                    nationalReceipts[m.MonthIndex].GroupBy(x=>x.Carrier,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.FinalInputKwh),StringComparer.Ordinal))
            {
                UnmetHeatingKwh=m.UnmetHeatingKwh,
                UnmetDhwKwh=m.UnmetDhwKwh,
                RecoverableStorageLossKwh=m.RecoverableLossKwh,
                ServiceBoundaryMeasured=true,
                DeviceCarrierReceipts=nationalReceipts?[m.MonthIndex]??series.Hours.Where(h=>h.MonthIndex==m.MonthIndex)
                    .SelectMany(h=>h.CarrierReceipts)
                    .GroupBy(x=>(x.DeviceId,x.CarrierType))
                    .Select(g=>new IVANCALC.Eaw.Orchestration.EawUnifiedStorageDeviceCarrierReceipt(
                        g.Key.DeviceId,g.Key.CarrierType.ToString(),g.Sum(x=>x.FinalInputKwh),
                        string.Join(";",g.Select(x=>x.Evidence).Distinct(StringComparer.Ordinal))))
                    .OrderBy(x=>x.DeviceId,StringComparer.Ordinal).ThenBy(x=>x.Carrier,StringComparer.Ordinal).ToArray(),
                SourceAcceptedHeatByDeviceKwh=src.GroupBy(x=>x.DeviceId,StringComparer.Ordinal)
                    .ToDictionary(x=>x.Key,x=>x.Sum(y=>y.AcceptedKwh),StringComparer.Ordinal),
                SolarAcceptedHeatByDeviceKwh=src.Where(x=>x.Type==Tank.SourceType.Solar)
                    .GroupBy(x=>x.DeviceId,StringComparer.Ordinal)
                    .ToDictionary(x=>x.Key,x=>x.Sum(y=>y.AcceptedKwh),StringComparer.Ordinal)
            };
        }).ToArray();
        var result=new IVANCALC.Eaw.Orchestration.EawUnifiedStoragePhysicalEvidence(
            zone,series.PhysicalStorageId,series.Year,basis,series.HasMixedHeatSources,
            Array.AsReadOnly(months),series.FrozenTopologyEvidence);
        result.Validate();
        return result;
    }

    /// <summary>
    /// Protects H5056/H5050 from interpreting mixed-tank total delivery as solar
    /// delivery. Once national generator ownership is replaced by physical carrier
    /// receipts, both ledgers can be reconciled without inventing a source split.
    /// </summary>
    public static void RequireNoUnprovenSolarPosting(Series series,
        string physicalStorageIdOfExistingSolarPosting)
    {
        ArgumentNullException.ThrowIfNull(series);
        if(series.HasMixedHeatSources &&
            string.Equals(series.PhysicalStorageId,physicalStorageIdOfExistingSolarPosting,StringComparison.Ordinal))
            throw new InvalidOperationException("EN15316-5-6C7-DOUBLE-POST: mixed storage total delivery cannot be separately posted as solar heat; existing H5056 solar posting for this physical tank must be replaced by a unified source-neutral and carrier-owned ledger");
    }
}
