using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using Tank=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;
/// <summary>
/// Single-transaction Method 3 solar + EN 15316-5 multi-source storage interface.
/// All four passes evaluate the same initial tank state and generator settings.
/// Only pass four is returned as the committed new state. This interface intentionally
/// does NOT invent H5056 loss provenance or allocate energy among carriers.
/// </summary>
public static class SolarStorageTransactionRuntime
{
    public sealed record Plan(Tank.Definition Storage,Tank.State PreviousState,
        En15316Part43HourlySolar.Input SolarInput,Tank.Request StorageRequest,
        string CollectorSourceId,double CollectorSupplyC,string FreezeEvidence);
    public sealed record Hour(En15316Part43HourlySolar.Result Collector,
        Tank.StepResult Storage,Tank.State EndState,int CallCount,
        double CollectorAuxiliaryKwh,double StorageAuxiliaryKwh,
        string StorageOwnerId);
    public static Hour Execute(Plan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(plan.SolarInput);
        plan.Storage.Validate();plan.PreviousState.Validate(plan.Storage);
        if(string.IsNullOrWhiteSpace(plan.FreezeEvidence)||
           plan.SolarInput.Contract.Selection.StorageContractId!=plan.Storage.PhysicalStorageId||
           plan.SolarInput.Contract.Selection.DeviceId!=plan.CollectorSourceId)
            throw new InvalidOperationException("EN15316-5-6C6-OWNER: collector/storage physical owner and source identity must match");
        if(plan.StorageRequest.Sources.Count(x=>x.DeviceId==plan.CollectorSourceId&&x.Type==Tank.SourceType.Solar)!=1 ||
            plan.StorageRequest.Sources.Count(x=>x.Type==Tank.SourceType.Solar)!=1)
            throw new InvalidOperationException("EN15316-5-6C6-SOLAR: exactly one uniquely owned collector input required");
        // EN Method 3 already bills the collector-loop pump. A second pump charge
        // at the same solar source port would post the identical electricity twice.
        if(plan.StorageRequest.Sources.Any(x=>x.DeviceId==plan.CollectorSourceId && x.PumpPowerKw>0))
            throw new InvalidOperationException("EN15316-5-6C6-PUMP-OWNER: collector pump already owned by EN Method 3; use a distinct independently owned storage-pump source");
        if(!double.IsFinite(plan.CollectorSupplyC))
            throw new InvalidOperationException("EN15316-5-6C6-SUPPLY: frozen solar supply temperature required");
        var calls=0;Tank.StepResult? committed=null;
        En15316Part43HourlySolar.StorageResponse Callback(En15316Part43HourlySolar.StorageRequest sr)
        {
            if(sr.IterationNumber!=calls || sr.IsFinal!=(calls==3))
                throw new InvalidOperationException("EN15316-5-6C6-CALLS: invalid within-hour solar iteration order");
            calls++;
            var sources=plan.StorageRequest.Sources.Select(x=>x.DeviceId==plan.CollectorSourceId ?
                x with{OfferedKwh=sr.RequestedHeatKWh,SupplyC=plan.CollectorSupplyC} : x).ToArray();
            var preview=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.En15316ThermalStorageModel.Step(plan.Storage,plan.PreviousState,plan.StorageRequest with{Sources=sources});
            if(sr.IsFinal)committed=preview;
            var bottom=preview.EndState.TemperaturesC[0];
            var accepted=preview.Sources.Single(x=>x.DeviceId==plan.CollectorSourceId).AcceptedKwh;
            return new(bottom,bottom,accepted);
        }
        var solar=En15316Part43HourlySolar.Calculate(plan.SolarInput,Callback);
        if(calls!=4 || committed is null ||
            Math.Abs(committed.Sources.Single(x=>x.DeviceId==plan.CollectorSourceId).AcceptedKwh-solar.FinalStorageAcceptedKWh)>1e-8)
            throw new InvalidOperationException("EN15316-5-6C6-COMMIT: final receipt must match committed storage once");
        return new(solar,committed,committed.EndState,calls,solar.AuxiliaryElectricityKWh,
            committed.AuxiliaryElectricityKwh,plan.Storage.PhysicalStorageId);
    }
}
