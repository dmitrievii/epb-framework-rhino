# WP-23 R7H6 E4E3D3 — Predictive lumped exhaust frost and defrost

**Targeted physical candidate; production HOLD.** E4E3D2 source-locked parent. Focused .NET 8 build, zero warnings/errors. 457 inherited, 8 E4E3C, 13 E4E3D2, 14 new direct checks. All six integrated 168-hour executions pass.

## Physical contracts

Opt-in sensible-recovery-only model, exact passive moist-air chain, verified liquid drainage, explicit source provenance. Existing source-owned verified bypass remains supported. Initial ice empty. Uses bulk exhaust enthalpy/vapor equilibrium with ice saturation (Buck-style ice expression normalized to liquid saturation at zero, domain -20..0 C), existing liquid saturation (0..50 C), and mixed ice/liquid at 0 C. Rejects dry extrapolated exhaust temperatures outside -20..50 C, inadmissible bypass exhaust, nonphysical state, over-capacity ice or missing coefficients. Ice enthalpy (2.10*T-333.55)/3600 kWh/kg relative to liquid at 0 C. No local exchanger surface temperature or frost geometry is solved. Ice inventory is thermally isolated between hours; deposited ice enthalpy is accumulated, old ice does not equilibrate with the air during normal operation. Degradation eta=eta_clean/(1+k*accepted_ice_mass), explicit equipment-specific empirical coefficient, not normative/default. Source-controlled recovery or bypass only, no moisture recovery, no heating/cooling-limited controls for this opt-in model.

At start of an hour defrost initiated if inventory >= declared threshold, previous partial defrost pending, or outdoor >=0 C while ice remains. Recovery bypassed. Ideal isolated electric heater melts a proportional mass of the ice inventory to 0 C liquid, capped by rated kW*hours and remaining ice enthalpy deficit. Partial defrost persists until all ice melts. Meltwater enthalpy zero at selected reference. No parasitic defrost heat, sensible core storage or air heating, sublimation, airflow restriction, pressure drop, fan compensation, hydraulic defrost or heat-pump defrost. The model does not estimate equipment-specific coefficients, is not a verified exchanger frost-performance correlation, and uses one full-hour mode even if thaw completes earlier.

J2 PrepareHour calculates proposed recovery using prior accepted inventory; G independently re-evaluates the exchanger at ConfirmHour from same committed inventory; checks electricity and mixed supply compatibility; ice update occurs after zone vapor and AHU balances pass. No ice updates during preview or failed coupled iterations. No persistent rollback/restart for a downstream commit or archive failure; run fails closed. AHU receipt stores before/after mass and signed enthalpy, deposit and meltwater, effectiveness and defrost state. Ledger separates purchased recovery-defrost electricity from ordinary AHU auxiliary and steam preheater. Physical AHU receipt carries ice storage enthalpy; ledger uses existing ventilation electric dissipation/boundary category, not a new standalone ice storage energy node. No new physical carrier for recovered heat or phase change. Unchanged first-law, humidity and ledger tolerances.

## Integrated fixture

48 zones, 794 nodes, 82 walls, 24 AHUs, 96 terminals, 168 hours, synthetic -5/30 C seasonal return to winter. Ice model on all AHUs: clean eta=.98, k=.4/kg, trigger=.4 kg, max 5 kg, rated .01 kW defrost. Explicit synthetic values chosen for coverage, not calibrated physical device parameters. Cold preheat available in new fixtures but never required. Existing bypass cold/preheat case consumes 167.08587961587892 kWh and exactly matches E4E3D. Combined surface fixture also uses E4E3D2 4 m2 window and 20 m2 exterior wall model with poorer glazing, 10 g initial film and authored first-six-hour moisture forcing.

| Case | Hours | Heating kWh | Cooling kWh | Thermal residual J | Ledger residual kWh | Runtime s |
|---|---:|---:|---:|---:|---:|---:|
| frost_ram | 168 | 2967.251354183 | 132.451390575 | 1.16400601e-06 | 2.23709939e-14 | 9.791210 |
| frost_disk | 168 | 2967.251354183 | 132.451390575 | 1.16400601e-06 | 2.23709939e-14 | 11.814771 |
| frost_surface_ram | 168 | 2989.101879742 | 138.323907785 | 1.09873457e-06 | 2.49800181e-14 | 11.005803 |
| frost_surface_disk | 168 | 2989.101879742 | 138.323907785 | 1.09873457e-06 | 2.49800181e-14 | 11.963984 |
| predictive_ram | 168 | 2720.236707032 | 504.557523837 | 1.15603537e-06 | 3.55271368e-14 | 9.724904 |
| cold_ram | 168 | 5622.361816056 | 383.626759558 | 1.08000125e-06 | 5.85087534e-14 | 9.831158 |

## Complete receipt audit

- frost_ram: {"DefrostCarrierKwh": 0.35082000692655835, "DefrostElectricKwh": 0.3508200069265584, "DefrostEvents": 36, "DegradedEvents": 954, "DepositedKg": 7.619041112299027, "FinalIceKg": 3.855056650610948, "FrostEvents": 30, "MaxAhuEnergyResidualKwh": 1.2664325456379633e-09, "MaxAhuVaporResidualKg": 1.2449810071757383e-09, "MaxIceEnergyResidualKwh": 0, "MaxIceMassResidualKg": 0, "MaxIceSaturationError": 0, "MeltwaterKg": 3.76398446168808, "MinimumDegradedEfficiency": 0.878307932912191, "PartialEvents": 24}
- frost_surface_ram: {"DefrostCarrierKwh": 0.3947788961557163, "DefrostElectricKwh": 0.39477889615571643, "DefrostEvents": 41, "DegradedEvents": 954, "DepositedKg": 8.090780257540716, "FinalIceKg": 3.8550566271798883, "FrostEvents": 31, "MaxAhuEnergyResidualKwh": 1.266433870966699e-09, "MaxAhuVaporResidualKg": 1.2449805630865285e-09, "MaxIceEnergyResidualKwh": 0, "MaxIceMassResidualKg": 0, "MaxIceSaturationError": 0, "MeltwaterKg": 4.235723630360828, "MinimumDegradedEfficiency": 0.8783079245376293, "PartialEvents": 28}

Combined surface audit: {"CondensationKg": 0.08559277021976815, "EvaporationKg": 0.09559277021976814, "FinalFilmKg": {"Z1/EXT-Z1": 0, "Z1/WIN-0": 0}, "MaxFilmErrorKg": 0, "MaxHeatErrorW": 1.7763568394002505e-15, "MaxHumidityResidualKg": 6.661338147750939e-16, "MaxLawErrorKg": 9.437522166533263e-09}

Both frost and combined RAM/disk pairs have five exact fingerprints each. Backward compatibility: five fingerprints each against archived E4E3D2 predictive surface and E4E3D cold preheat. All disk scratch directories empty after disposal. Single run times are observations.

## Qualification limitations and decisions

Initial compilation exposed four harness name conflicts, corrected. Initial frost integrated fixture executed the physics but the inherited preheat coverage assertion failed (preheat not required); preserved log, coverage requirement kept for separate cold regression. Second integrated setting (.025 kg threshold) produced frost and defrost but no degraded-recovery events; threshold raised to .4 kg for coverage and failed audit retained. Direct checks include deposition, repeated uncommitted proposal, ice saturation, degradation, partial/latched defrost, full water/enthalpy closure, liquid condensation, dry freezing, mixed ice/liquid, capacity and provenance rejection and unchanged prior state. No frost-specific integrated downstream failure rollback test, native UI/export of nonzero frost, annual operation, native Rhino/Windows, monolithic build or 22-case campaign. No physical validation against actual exchanger measurements, no frost layer thickness or pressure-loss model, no ice-phase model on building surfaces. Production admission HOLD.
