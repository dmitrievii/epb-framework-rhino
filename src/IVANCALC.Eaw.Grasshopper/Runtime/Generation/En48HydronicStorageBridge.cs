using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One *already executed* EN48 water-connected stove charging one exclusive
/// physical tank. Calls the existing Repair9 homogeneous physical storage solver;
/// does not generate heat again or create carrier energy. Heating-only, ideal
/// direct charge/discharge. This is NOT a replacement for EN15316-5 Method A/B
/// or the H5056 heating+DHW shared plant service allocation.</summary>
public static class En48HydronicStorageBridge
{
    public sealed record AuthoredBinding(
        string HeaterId,string HydronicCircuitId,string PhysicalTankId,string SystemSetId,
        string ZoneId,string ClimateScenarioId,int CalendarYear,
        PhysicalStorageRuntime.Definition Tank,
        double InitialTankTemperatureCelsius,
        IReadOnlyList<double> ActualGeneratorSupplyTemperatureCelsius,
        IReadOnlyList<double> HeatingCircuitDemandKwh,
        IReadOnlyList<double> MinimumCircuitTemperatureCelsius,
        string FrozenSourceReference);

    public sealed record Hour(int HourOfYear,double ProducedWaterHeatKwh,
        PhysicalStorageRuntime.StepResult Tank);

    public sealed record Receipt(
        string HeaterId,string PhysicalTankId,string ScenarioId,
        IReadOnlyList<Hour> Hours,string Boundary)
    {
        public double GeneratorOutputKwh=>Hours.Sum(x=>x.ProducedWaterHeatKwh);
        public double AcceptedChargeKwh=>Hours.Sum(x=>x.Tank.AcceptedChargeKilowattHours);
        public double DeliveredKwh=>Hours.Sum(x=>x.Tank.DeliveredUsefulKilowattHours);
        public double LossKwh=>Hours.Sum(x=>x.Tank.AmbientExchangeKilowattHours);
        public double StoredEnergyChangeKwh=>Hours.Sum(x=>x.Tank.DeltaStoredEnergyKilowattHours);
        public double UnservedKwh=>Hours.Sum(x=>x.Tank.UnmetUsefulKilowattHours);
    }

    private static void Need(bool ok,string code)
    {if(!ok)throw new InvalidOperationException("EN48-6F4-HYDRONIC-"+code);}

    public static Receipt Accept(En48NativeHourlyGenerationLedger generator,
        En15316Part48FrozenHeaterContract frozen,AuthoredBinding binding)
    {
        ArgumentNullException.ThrowIfNull(generator);ArgumentNullException.ThrowIfNull(frozen);
        ArgumentNullException.ThrowIfNull(binding);
        En15316Part48FrozenValidator.Validate(frozen);
        var a=frozen.Authoring;var water=a.WaterConnection;
        Need(water is not null && frozen.Procedure==En15316Part48Procedure.Clause8WaterConnectedStoveOnOff,
            "WATER_ONLY");
        Need(binding.HeaterId==a.HeaterId && binding.SystemSetId==a.SystemSetId &&
            binding.ZoneId==a.InstallationRoomId && binding.ClimateScenarioId==generator.ClimateScenarioId &&
            binding.CalendarYear==generator.Year && binding.SystemSetId==generator.SystemSetId &&
            binding.ZoneId==generator.RoomId && binding.HydronicCircuitId==water!.HydronicCircuitId &&
            binding.FrozenSourceReference==a.ZoneManagerSourceReference &&
            binding.FrozenSourceReference.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(binding.PhysicalTankId),"FROZEN_OWNER");
        var n=DateTime.IsLeapYear(binding.CalendarYear)?8784:8760;
        Need(generator.Hours.Count==n && generator.Hours.All(x=>x.HeaterId==a.HeaterId) &&
            binding.ActualGeneratorSupplyTemperatureCelsius.Count==n &&
            binding.HeatingCircuitDemandKwh.Count==n && binding.MinimumCircuitTemperatureCelsius.Count==n,
            "EXCLUSIVE_HOURS");
        binding.Tank.Validate();
        Need(double.IsFinite(binding.InitialTankTemperatureCelsius) &&
            binding.InitialTankTemperatureCelsius>=binding.Tank.MinimumTemperatureCelsius &&
            binding.InitialTankTemperatureCelsius<=binding.Tank.MaximumTemperatureCelsius,
            "INITIAL_STATE");
        var state=new PhysicalStorageRuntime.State(binding.InitialTankTemperatureCelsius);
        var result=new List<Hour>(n);
        for(var h=0;h<n;h++)
        {
            var g=generator.Hours[h];
            Need(g.HourOfYear==h && g.HeaterId==a.HeaterId &&
                double.IsFinite(g.AvailableWaterHeatKwh) && g.AvailableWaterHeatKwh>=0 &&
                g.AvailableWaterHeatKwh<=water!.RatedWaterOutputKilowatts+1e-7,
                "GENERATOR_SOURCE");
            var step=global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel.Step(binding.Tank,state,
                new PhysicalStorageRuntime.Request(1,g.AvailableWaterHeatKwh,
                    binding.HeatingCircuitDemandKwh[h],binding.ActualGeneratorSupplyTemperatureCelsius[h],
                    binding.MinimumCircuitTemperatureCelsius[h]));
            // Without an explicitly modelled heat dump or return to generator, rejected
            // water-side production violates the single executed source energy balance.
            Need(Math.Abs(step.UnacceptedChargeKilowattHours)<=1e-8*Math.Max(1,g.AvailableWaterHeatKwh),
                "UNACCEPTED_GENERATOR_HEAT");
            Need(Math.Abs(g.AvailableWaterHeatKwh-step.DeliveredUsefulKilowattHours-
                step.AmbientExchangeKilowattHours-step.DeltaStoredEnergyKilowattHours)<=
                1e-7*Math.Max(1,g.AvailableWaterHeatKwh+step.DeliveredUsefulKilowattHours),
                "STORAGE_ENERGY_BALANCE");
            result.Add(new Hour(h,g.AvailableWaterHeatKwh,step));
            state=step.EndState;
        }
        return new Receipt(a.HeaterId,binding.PhysicalTankId,generator.ClimateScenarioId,result.AsReadOnly(),
            "EN48:WATER_SOURCE_EXCLUSIVE->REPAIR9_PHYSICAL_TANK; HEATING_ONLY; NON_ADDITIVE; NOT H5056 POSTED");
    }
}
