# WP-23 R7H6 E2B — verification report

**5/5 annual configurations qualified.** Research only; production admission HOLD.

Qualified physical hours: 47,520; reporting hours: 43,800. Each qualified case has 744 initialization hours and 8760 reporting hours. E1/E2 previously qualified 17 synthetic configurations; cumulative count 22, physical hours 209,088, reporting hours 192,720. These are independent synthetic model cases, not one building-year.

## Final qualification matrix

| Case | Native status | Process exit | Independent audit | Accepted hours | Qualified |
|---|---|---:|---|---:|---|
| Adaptive envelope | PASS | 0 | PASS | 9504 | PASS |
| Buffer / AHU | PASS | 0 | PASS | 9504 | PASS |
| DHW / AHU | PASS | 0 | PASS | 9504 | PASS |
| Automatic dry/wet | PASS | 0 | PASS | 9504 | PASS |
| Dynamic zone RH | PASS | 0 | PASS | 9504 | PASS |

## Annual reporting energy (kWh)

| Case | Room H | Room C | Coil H | Coil C | DHW | Electricity | Init electricity |
|---|---:|---:|---:|---:|---:|---:|---:|
| Adaptive envelope | 0.000000 | 1204.882136 | 0.000000 | 0.000000 | 0.000000 | 1017.866534 | 58.716531 |
| Buffer / AHU | 2979.126497 | 0.000000 | 1752.000000 | 0.000000 | 0.000000 | 1521.046005 | 128.347140 |
| DHW / AHU | 0.000000 | 0.000000 | 12774.572842 | 0.000000 | 730.000000 | 3562.826323 | 304.101246 |
| Automatic dry/wet | 0.000000 | 0.000000 | 3492.018476 | 15777.536571 | 0.000000 | 6318.866589 | 319.252216 |
| Dynamic zone RH | 0.000000 | 0.000000 | 1413.395508 | 8983.104403 | 0.000000 | 3534.400124 | 325.354255 |

## Audited service and interaction metrics

### Adaptive envelope

Native runtime: 123.9455174 seconds; peak process working set: 1602646016 bytes.

```json
{
  "counts": {
    "building_any_installed_setpoint_unmet_hours": 0,
    "illuminance_unmet_hours": 0
  },
  "sums": {
    "lighting_kwh": 716.6459999999582
  },
  "maximum_shared_generator_kw": 0,
  "envelope_state_hours": {
    "ENV-1": 5088,
    "ENV-17": 3672
  },
  "comfort": {
    "Z1": {
      "records": 8760,
      "pmv_evaluated": 8760,
      "outside_pmv_0_5": 834
    },
    "Z2": {
      "records": 8760,
      "not_evaluated": 2477,
      "pmv_evaluated": 6283,
      "outside_pmv_0_5": 3798
    }
  },
  "request_shortfall_kwh": 6.544677993991499e-15,
  "ahu_rows": 0,
  "ahu_max_dry_air_residual_kg": 0,
  "ahu_max_water_residual_kg": 0,
  "ahu_max_enthalpy_residual_kwh": 0,
  "max_trial_thermal_residual_j": 3.7206336855888367e-07,
  "independently_reconstructed_node_residual_kwh": 1.1102230246251565e-16
}
```

Zone services (installed flags, request/delivery, unmet hours and degree-hours):
```json
{
  "Z1": {
    "HeatingInstalled": true,
    "CoolingInstalled": true,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 1204.882135646353,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 1204.882135646353,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 6.544677993991499e-15,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  },
  "Z2": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  }
}
```

### Buffer / AHU

Native runtime: 206.8995498 seconds; peak process working set: 1697304576 bytes.

```json
{
  "counts": {
    "building_any_installed_setpoint_unmet_hours": 7192,
    "capacity_saturated_substeps": 0,
    "competing_substeps": 35040,
    "three_way_substeps": 30648,
    "competing_saturated_substeps": 0,
    "ahu_hours": 8760
  },
  "sums": {
    "buffer_discharge_kwh": 2979.1264968805335,
    "storage_charge_kwh": 3585.451568520563
  },
  "maximum_shared_generator_kw": 0.7557524548884123,
  "envelope_state_hours": {},
  "comfort": {},
  "request_shortfall_kwh": 14568.196201374618,
  "ahu_rows": 9504,
  "ahu_max_dry_air_residual_kg": 7.742681873423862e-08,
  "ahu_max_water_residual_kg": 5.015543536046607e-10,
  "ahu_max_enthalpy_residual_kwh": 8.039204857368532e-10,
  "max_trial_thermal_residual_j": 2.4493783712387085e-07,
  "independently_reconstructed_node_residual_kwh": 6.0923488476305465e-15
}
```

Zone services (installed flags, request/delivery, unmet hours and degree-hours):
```json
{
  "Z1": {
    "HeatingInstalled": true,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 17547.322698255073,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 2979.126496880517,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 14568.196201374618,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 7192,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 20033.1473183259,
    "CoolingDegreeHours": 0
  },
  "Z2": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  }
}
```

### DHW / AHU

Native runtime: 61.9951127 seconds; peak process working set: 1108860928 bytes.

```json
{
  "counts": {
    "building_any_installed_setpoint_unmet_hours": 0,
    "capacity_saturated_substeps": 0,
    "competing_substeps": 730,
    "ahu_hours": 8760
  },
  "sums": {
    "storage_charge_kwh": 730.0
  },
  "maximum_shared_generator_kw": 3.6813891629057487,
  "envelope_state_hours": {},
  "comfort": {},
  "request_shortfall_kwh": 0,
  "ahu_rows": 9504,
  "ahu_max_dry_air_residual_kg": 7.742681873423862e-08,
  "ahu_max_water_residual_kg": 5.015543536046607e-10,
  "ahu_max_enthalpy_residual_kwh": 8.704557075134289e-10,
  "max_trial_thermal_residual_j": 3.012828528881073e-07,
  "independently_reconstructed_node_residual_kwh": 1.7763568394002505e-15
}
```

Zone services (installed flags, request/delivery, unmet hours and degree-hours):
```json
{
  "Z1": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  },
  "Z2": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  }
}
```

### Automatic dry/wet

Native runtime: 43.3202494 seconds; peak process working set: 1177317376 bytes.

```json
{
  "counts": {
    "building_any_installed_setpoint_unmet_hours": 0,
    "ahu_hours": 8760,
    "wet_hours": 3672,
    "dry_hours": 5088,
    "changeovers": 2,
    "reheat_temperature_unmet_hours": 0,
    "wet_reheat_hours": 3672
  },
  "sums": {
    "condensate_kg": 5198.759164485618
  },
  "maximum_shared_generator_kw": 0,
  "envelope_state_hours": {},
  "comfort": {},
  "request_shortfall_kwh": 0,
  "ahu_rows": 9504,
  "ahu_max_dry_air_residual_kg": 7.742681873423862e-08,
  "ahu_max_water_residual_kg": 8.893468184112407e-10,
  "ahu_max_enthalpy_residual_kwh": 1.2648732131137486e-09,
  "max_trial_thermal_residual_j": 4.163011908531189e-07,
  "independently_reconstructed_node_residual_kwh": 2.220446049250313e-16
}
```

Zone services (installed flags, request/delivery, unmet hours and degree-hours):
```json
{
  "Z1": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  },
  "Z2": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  }
}
```

### Dynamic zone RH

Native runtime: 51.0272456 seconds; peak process working set: 1069047808 bytes.

```json
{
  "counts": {
    "building_any_installed_setpoint_unmet_hours": 0,
    "ahu_hours": 8760,
    "humidity_only_cooling_hours": 7230,
    "reheat_temperature_unmet_hours": 3651,
    "zone_rh_evaluated_hours": 2871,
    "zone_rh_above_40_1_percent_hours": 2132
  },
  "sums": {
    "condensate_kg": 5058.783829233476,
    "zone_rh_excess_percent_hours": 10465.037166751454,
    "zone_rh_percent_sum": 122994.20133769356
  },
  "maximum_shared_generator_kw": 0,
  "envelope_state_hours": {},
  "comfort": {
    "Z1": {
      "records": 8760,
      "not_evaluated": 7981,
      "pmv_evaluated": 779,
      "outside_pmv_0_5": 779
    },
    "Z2": {
      "records": 8760,
      "not_evaluated": 8087,
      "pmv_evaluated": 673,
      "outside_pmv_0_5": 673
    }
  },
  "request_shortfall_kwh": 0,
  "ahu_rows": 9504,
  "ahu_max_dry_air_residual_kg": 7.742681873423862e-08,
  "ahu_max_water_residual_kg": 1.084679013274581e-09,
  "ahu_max_enthalpy_residual_kwh": 1.63466395974865e-09,
  "max_trial_thermal_residual_j": 5.976762622594833e-07,
  "independently_reconstructed_node_residual_kwh": 2.220446049250313e-16
}
```

Zone services (installed flags, request/delivery, unmet hours and degree-hours):
```json
{
  "Z1": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  },
  "Z2": {
    "HeatingInstalled": false,
    "CoolingInstalled": false,
    "RequestedHeatingKwh": 0,
    "RequestedCoolingKwh": 0,
    "DeliveredHeatingKwh": 0,
    "DeliveredCoolingKwh": 0,
    "UnservedHeatingKwh": 0,
    "UnservedCoolingKwh": 0,
    "HeatingUnmetHours": 0,
    "CoolingUnmetHours": 0,
    "HeatingDegreeHours": 0,
    "CoolingDegreeHours": 0
  }
}
```

## Scientific interpretation and limits

- Conservation is independent of service satisfaction. Installed-only thermal setpoint indicators exclude uninstalled services. PMV-band counts are not ISO 7730 category compliance. Temperature shortfalls use 0.01 K; RH observations use the actual accepted native RH when available in occupied comfort records. The RH controller uses the previous accepted zone state. The 40 °C cooling temperature target isolates humidity-only demand; the audit additionally requires incoming humidity at or below the static baseline and passive supply temperature at or below the temperature target. The count of wet hours with absolute supply-temperature deviation from 24 °C is not necessarily unmet heating capacity.
- Adaptive envelope uses a native 4 m² opening, prescribed seasonal HC signals, synthetic nonnegative incident-plane irradiance (500 W/m² at 08:00–16:59), and shared selected U/g/tau state. The previous synthetic horizontal radiation produced negative incident irradiance and was rejected. No guard was relaxed. The typed external solar input is not actual raytracing; no automatic HC classification or open-state annual comparison.
- Four-port buffer and DHW competition are separate topologies: no single run qualifies simultaneous buffer + DHW + AHU. The first buffer run closed energy balances and exercised charging and coil operation but delivered no room heating. It failed the exercise requirement. The retry lowers shared capacity to 0.8 kW and AHU target to 18 °C and raises room heating target to 22 °C. Three-way overlap is independently counted from actual substep postings, not inferred from annual totals.
- Initial dynamic RH attempt matched the earlier sensible-cooling-driven wet fixture and was inadequate as a discriminating controller test. The revised 40 °C target and baseline humidity 0.014 isolate dynamic humidity demand.
- DHW service remains limited: 36,500 L requested, about 17,934 L equivalent delivered at 45 °C. This is not 100% demand satisfaction.
- Heterogeneous bivalence, actual whole-building all-system combination, remaining authoring mappings, inherited hydraulic/latent restrictions and HF1 issues, Austrian national reporting, native Windows/Rhino, monolithic build and independent broader regression reruns remain outstanding. Building Creator excluded from headless scope.

## Compilation and reproducibility

.NET SDK 8.0.423; ordinary Grasshopper stub build and each refined test build succeeded without warnings/errors. The native test runs include the inherited 421/421 assertions. All 706 production C# files are byte-identical to E2; only the campaign/test infrastructure and documentation changed. Final cases used separately compiled harness refinements; earlier unchanged branches were not rerun after later fixture-only edits. Final independent audit reruns on the selected archives use the current script. Original failed and nondiscriminating attempts are preserved in evidence.

Run `python scripts/RUN_WP23_R7H6_E2B.py --output E2B_new` from the extracted source root. The case-isolated runner was exercised with `--no-build` after explicit builds. A complete second sequential campaign using the final harness was not performed. Source gate, ZIP and patch reconstruction are checked by the packager.
