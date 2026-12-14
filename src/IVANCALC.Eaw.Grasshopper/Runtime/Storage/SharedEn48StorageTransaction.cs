using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Orchestration;
using Tank = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;
using Physical = IVANCALC.Eaw.Grasshopper.Runtime.UnifiedStorageLedgerRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 6F.4R1: insert ALREADY EXECUTED EN15316-4-8 water-side production into
/// the SINGLE existing Stage6C7 multi-source/multi-service EN15316-5 store.
/// The other generator ports and both service demands are kept verbatim. No
/// invented generator-to-service shares or second generator calculation.
/// Physical receipt only; NOT an independent H5056/H5050 carrier posting.
/// </summary>
public static class SharedEn48StorageTransaction
{
    public sealed record Stove(
        En15316Part48FrozenHeaterContract Frozen,
        string ClimateScenarioId, int CalendarYear,
        Physical.Carrier FuelCarrier,
        string FuelId, string CarrierEvidence,
        string SourcePortEvidence);

    public sealed record Binding(string SystemSetId, Physical.Plan AuthoredPlan,
        IReadOnlyList<Stove> Stoves);

    public sealed record StoveReceipt(string HeaterId, Physical.Carrier FuelCarrier,
        double FuelKwh, double GeneratorAuxiliaryElectricityKwh,
        double OfferedWaterHeatKwh, double AcceptedWaterHeatKwh);

    public sealed record Result(Physical.Series Storage,
        EawUnifiedStoragePhysicalEvidence H5050PhysicalEvidence,
        IReadOnlyList<StoveReceipt> Stoves, string Boundary)
    {
        public bool H5056ServiceCarrierAllocationClosed => false;
    }

    private static void Check(bool ok,string code)
    { if(!ok) throw new InvalidOperationException("EN48-6F4R1-SHARED-"+code); }
    private static bool Near(double a,double b) => double.IsFinite(a) && double.IsFinite(b)
        && Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result Execute(Binding binding,
        IReadOnlyList<En48NativeHourlyGenerationLedger> executedGenerators)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(executedGenerators);
        var plan=binding.AuthoredPlan;
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(binding.Stoves);
        Check(binding.Stoves.Count>0 && !string.IsNullOrWhiteSpace(binding.SystemSetId),"BINDING");
        Check(plan.ClimateBasis is "SITE" or "REFERENCE" &&
            plan.FrozenTopologyEvidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),"FROZEN_TOPOLOGY");
        var n=DateTime.IsLeapYear(plan.Year)?8784:8760;
        Check(plan.Hours.Count==n,"COMPLETE_CALENDAR");
        Check(binding.Stoves.All(s=>s is not null && s.Frozen is not null),"NULL_STOVE");
        var ids=binding.Stoves.Select(s=>s.Frozen.Authoring.HeaterId).ToArray();
        Check(ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"DUPLICATE_HEATER");
        Check(binding.Stoves.Select(s=>s.Frozen.Authoring.WaterConnection?.HydronicCircuitId)
            .Distinct(StringComparer.Ordinal).Count()==ids.Length,"DUPLICATE_WATER_CIRCUIT");
        var seriesById=new Dictionary<string,En48HourlyGeneratorStep[]>(StringComparer.Ordinal);
        foreach(var stove in binding.Stoves)
        {
            En15316Part48FrozenValidator.Validate(stove.Frozen);
            var a=stove.Frozen.Authoring;
            Check(stove.Frozen.Procedure==En15316Part48Procedure.Clause8WaterConnectedStoveOnOff &&
                a.WaterConnection is not null && a.SystemSetId==binding.SystemSetId &&
                a.InstallationRoomId==plan.ZoneId &&
                stove.CalendarYear==plan.Year && stove.ClimateScenarioId==plan.ClimateBasis &&
                a.ZoneManagerSourceReference.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
                stove.SourcePortEvidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal),"FROZEN_DEVICE_IDENTITY");
            Check(stove.FuelId==a.FuelCarrierId &&
                stove.CarrierEvidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
                stove.FuelCarrier is Physical.Carrier.GaseousFuel or Physical.Carrier.LiquidFuel or
                    Physical.Carrier.SolidFuel or Physical.Carrier.Electricity,"FUEL_CARRIER");
            var candidates=executedGenerators.Where(l=>l.ClimateScenarioId==plan.ClimateBasis &&
                l.Year==plan.Year && l.RoomId==plan.ZoneId && l.SystemSetId==binding.SystemSetId &&
                l.Hours.Any(h=>h.HeaterId==a.HeaterId)).ToArray();
            Check(candidates.Length==1,"EXECUTED_LEDGER_IDENTITY");
            // An auxiliary device cannot be simultaneously billed as a generator
            // auxiliary and as a source/charging-pump auxiliary of the same tank.
            var generatorAux=a.AuxiliaryDevices.Select(x=>x.DeviceId).ToHashSet(StringComparer.Ordinal);
            var physicalPumpIds=plan.Hours[0].StorageRequest.Sources
                .Where(x=>x.PumpPowerKw>0).Select(x=>x.PumpDeviceId);
            Check(!physicalPumpIds.Any(generatorAux.Contains),"PUMP_DOUBLE_OWNER");
            var ledger=candidates[0];
            var hours=ledger.Hours.Where(h=>h.HeaterId==a.HeaterId).ToArray();
            Check(hours.Length==n && hours.Select(h=>h.HourOfYear).SequenceEqual(Enumerable.Range(0,n)),
                "GENERATOR_HOURLY_SEQUENCE");
            Check(hours.All(h=>h.RoomId==plan.ZoneId &&
                double.IsFinite(h.FuelEnergyKwh) && h.FuelEnergyKwh>=0 &&
                double.IsFinite(h.OwnedGeneratorAuxiliaryElectricityKwh) && h.OwnedGeneratorAuxiliaryElectricityKwh>=0 &&
                double.IsFinite(h.AvailableWaterHeatKwh) && h.AvailableWaterHeatKwh>=0 &&
                h.AvailableWaterHeatKwh <= a.WaterConnection!.RatedWaterOutputKilowatts+1e-8 &&
                !string.IsNullOrWhiteSpace(h.ControllerReceipt)),"EXECUTED_GENERATOR_QUANTITIES");
            var all=ledger.Hours;
            Check(all.Select(h=>h.HeaterId).Distinct(StringComparer.Ordinal).Count()>0 &&
                Enumerable.Range(1,12).All(m=>
                    Near(all.Where(h=>h.Month==m).Sum(h=>h.FuelEnergyKwh),ledger.MonthlyFuelInputKwh[m-1]) &&
                    Near(all.Where(h=>h.Month==m).Sum(h=>h.AvailableWaterHeatKwh),ledger.MonthlyWaterHeatAvailableKwh[m-1]) &&
                    Near(all.Where(h=>h.Month==m).Sum(h=>h.OwnedGeneratorAuxiliaryElectricityKwh),ledger.MonthlyGeneratorAuxElectricityKwh[m-1])),
                "MONTHLY_GENERATOR_LEDGER");
            seriesById.Add(a.HeaterId,hours);
        }
        var updated=new List<Physical.HourInput>(n);
        for(int i=0;i<n;i++)
        {
            var hour=plan.Hours[i];
            Check(hour is not null && hour.StorageRequest is not null &&
                hour.CarrierReceipts is not null,"PLAN_HOUR");
            var sources=hour!.StorageRequest!.Sources.ToArray();
            var receipts=hour!.CarrierReceipts!.ToList();
            foreach(var stove in binding.Stoves)
            {
                var a=stove.Frozen.Authoring;
                var positions=sources.Select((v,j)=>(v,j)).Where(x=>x.v.DeviceId==a.HeaterId).ToArray();
                Check(positions.Length==1,"EXCLUSIVE_PORT");
                var (port,pos)=positions[0];
                Check(port.Type!=Tank.SourceType.Solar && port.Authorized &&
                    Near(port.OfferedKwh,0) &&
                    port.MaximumPowerKw+1e-8>=a.WaterConnection!.RatedWaterOutputKilowatts &&
                    port.Evidence==stove.SourcePortEvidence &&
                    !receipts.Any(r=>r.DeviceId==a.HeaterId),"NO_DOUBLE_DISPATCH");
                var gen=seriesById[a.HeaterId][i];
                sources[pos]=port with {OfferedKwh=gen.AvailableWaterHeatKwh};
                receipts.Add(new Physical.CarrierReceipt(a.HeaterId,stove.FuelCarrier,
                    gen.FuelEnergyKwh,gen.AvailableWaterHeatKwh,
                    "EN15316-4-8:EXECUTED:"+gen.ControllerReceipt));
            }
            updated.Add(hour with {StorageRequest=hour.StorageRequest with{Sources=sources},
                CarrierReceipts=receipts.AsReadOnly()});
        }
        var storage=Physical.Run(plan with {Hours=updated.AsReadOnly()});
        var stoveReceipts=new List<StoveReceipt>();
        foreach(var stove in binding.Stoves)
        {
            var id=stove.Frozen.Authoring.HeaterId;
            var steps=seriesById[id];
            var offered=steps.Sum(h=>h.AvailableWaterHeatKwh);
            var accepted=storage.Hours.SelectMany(h=>h.Storage.Sources)
                .Where(s=>s.DeviceId==id).Sum(s=>s.AcceptedKwh);
            // There is no thermally modelled EN48 water-output modulation, bypass or
            // heat-dump return. Unaccepted generator heat cannot silently disappear.
            Check(Near(accepted,offered),"UNACCEPTED_STOVE_WATER_HEAT");
            stoveReceipts.Add(new StoveReceipt(id,stove.FuelCarrier,
                steps.Sum(h=>h.FuelEnergyKwh),
                steps.Sum(h=>h.OwnedGeneratorAuxiliaryElectricityKwh),offered,accepted));
        }
        // Heating and DHW receive source-neutral heat from ONE inventory. Never
        // attribute an arbitrary share of mixed-stove fuel to either service.
        return new Result(storage,Physical.ToH5050Evidence(storage),stoveReceipts.AsReadOnly(),
            "EN48_SOURCE_EXACT_SHARED_EN15316_5_MULTI_SOURCE_MULTI_SERVICE; NON_ADDITIVE; " +
            "H5056_SERVICE_SPECIFIC_REPLAY_NOT_PROVEN");
    }
}
