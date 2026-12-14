using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

// Read-only validation export. Never consumed by a physical solver or by statutory admission.
internal static class Ref8f12VendorTraceProbe
{
    internal static void Emit(string id, string variant, double bgf, H5056ZoneHeatingDhwSystemResult z)
    {
        if (Environment.GetEnvironmentVariable("REF8F12_TRACE") != "1") return;
        if (!(id.StartsWith("T31-") && variant == "ExplicitSliding") &&
            !(id.StartsWith("T6-") && (variant == "TableDefaults" || variant == "NoBothMains"))) return;
        var b = z.FinalBalance!.ServiceBalanceMonths!;
        var c = z.HeatingDistribution!.Months;
        var g = z.HeatingGeneration!.Months;
        var a = z.AuxiliaryEnergy!.Months;
        var ledger = z.Ledger;
        for (int m=0;m<12;m++)
        {
            var v = new Dictionary<string,double>
            {
                ["normal_outdoor_temperature"] = c[m].NormalOutdoorTemperatureCelsius,
                ["monthly_outdoor_temperature"] = c[m].MonthlyOutdoorTemperatureCelsius,
                ["heat_transfer_signed"] = b[m].SignedHeatTransfer,
                ["base_building_gains"] = b[m].BaseGains,
                ["useful_dhw"] = b[m].UsefulDhw,
                ["dhw_emission_loss"] = ledger.DhwEmissionLosses[m],
                ["dhw_distribution_loss"] = ledger.DhwDistributionLosses[m],
                ["dhw_storage_loss"] = ledger.DhwStorageLosses[m],
                ["dhw_recovery_prebalance"] = b[m].PreBalanceDhwRecovery,
                ["heating_days"] = b[m].HeatingDays,
                ["heating_fraction"] = b[m].HeatingFraction,
                ["mean_heating_circuit_temperature"] = c[m].MeanHeatingCircuitTemperatureCelsius,
                ["heating_emission_loss"] = ledger.HeatingEmissionLosses[m],
                ["heating_distribution_loss"] = ledger.HeatingDistributionLosses[m],
                ["heating_storage_loss"] = ledger.HeatingStorageLosses[m],
                ["recoverable_heating_loss"] = z.FinalBalance.RecoverableHeatingLossesKilowattHours[m],
                ["numerical_parameter"] = b[m].NumericalParameter,
                ["gain_utilization"] = b[m].Utilization,
                ["required_heating"] = b[m].RequiredHeating,
                ["required_dhw"] = b[m].RequiredDhw,
                ["combined_nominal_power"] = g[m].NominalPowerPerSystemKilowatts,
                ["heating_service_power"] = a[m].HeatingRuntimePowerTotalKilowatts,
                ["dhw_service_power"] = a[m].DhwRuntimePowerTotalKilowatts,
                ["dhw_storage_volume"] = g[m].DhwCyclingStorageVolumePerSystemLitres,
                ["dhw_storage_bridge"] = g[m].DhwStorageBridgeMinutes,
                ["dhw_temperature_basis"] = g[m].DhwTemperatureBasisCelsius,
                ["combined_boiler_temperature"] = g[m].CombinedBoilerMeanTemperatureCelsius,
                ["dhw_cycling_factor"] = g[m].DhwCyclingFactor,
                ["combined_equivalent_runtime"] = a[m].CombinedGeneratorRuntimeHours,
                ["heating_equivalent_runtime"] = a[m].HeatingRuntimeHours,
                ["dhw_equivalent_runtime"] = a[m].DhwRuntimeHours,
                ["boiler_principal_loss"] = g[m].BoilerOrHeatExchangerLossKilowattHours,
                ["combined_cycling_loss"] = g[m].CombinedCyclingLossKilowattHours,
                ["heating_generation_loss"] = ledger.HeatingGenerationLosses[m],
                ["dhw_generation_loss"] = ledger.DhwGenerationLosses[m],
                ["dhw_circulation_aux"] = a[m].DhwDistributionAuxiliaryKilowattHours,
                ["dhw_charge_aux"] = a[m].DhwStorageAuxiliaryKilowattHours,
                ["heating_distribution_aux"] = a[m].HeatingHydronicDistributionAuxiliaryKilowattHours,
                ["heating_burner_aux"] = a[m].HeatingBoilerAuxiliaryKilowattHours,
                ["dhw_burner_aux"] = a[m].DhwBoilerAuxiliaryKilowattHours,
                ["heating_aux_total"] = ledger.AuxiliaryEnergyHeating[m],
                ["dhw_aux_total"] = ledger.AuxiliaryEnergyDhw[m],
                ["heating_gas_final"] = ledger.GenerationFinalEnergyGaseousHeating[m],
                ["dhw_gas_final"] = ledger.GenerationFinalEnergyGaseousDhw[m],
                ["heb"] = z.HeatingEnergyDemandKilowattHours[m]
            };
            if (v.Values.Any(x => !double.IsFinite(x))) throw new InvalidOperationException("REF8F12 nonfinite trace");
            Console.WriteLine("REF8F12_MONTH,"+JsonSerializer.Serialize(new {id,variant,bgf,month=m+1,sourceClosed=z.Readiness.NormativelyClosed,values=v}));
        }
    }
}
