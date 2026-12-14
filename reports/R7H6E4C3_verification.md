# WP-23 R7H6 E4C3 — verification

Parent: E4C2 experimental. .NET SDK 8.0.423 Linux x64; ordinary Grasshopper stub build. Production admission HOLD.

## Architecture

Native candidate calls CalculateAdaptive. Dense through 192 nodes, then natural sparse for low cycle rank or condensed for cycle rank >= max(1, floor(zones/8)) in the unique physical shared-wall graph. This heuristic does not account for all airflow or thermal graph connections, fill, or future coefficient-change frequency. It is fixed per run; a specifically guarded unsafe construction pivot or symbolic fill limit falls back before RHS/commit to natural sparse. Other numerical/resource/cancellation errors propagate. The fallback itself has not been triggered in a physical integrated fixture. Existing sparse limits 4096 nodes, 512 zones and 2M entries remain. Existing legacy APIs unchanged.

Symbolic plan stores exact nonzero support and interior mask plus deterministic block ordering; changed values reuse symbolic work only, changed support/mask rebuild. Numeric factorization and thermostat response reuse remain exact-coefficient-only. Compensated incremental stored-energy reconciliation applies to all three adaptive strategies with unchanged 0.001 J gate. The net watt-input aggregation arithmetic is inherited.

## Matched thermal benchmarks

Same compiled candidate assembly, inherited E4C natural and E4C2 condensed vs adaptive paths. One warmup, three measured repetitions except annual fixture (one measured repetition). Timings are thermal/thermostat only, not full plant. Adaptive runs include phase-count callback; inherited modes do not. Compare forced stable modes for like-for-like instrumentation. Annual fixture has 9504 simulated hours (no native warmup/reporting split), 24 connected zones and changing ventilation; deterministic synthetic profile, not climatic annual certification.

| Case | Nodes | Hours | Strategy | Legacy natural s | Auto s | Ratio | Natural residual J | Auto residual J | Symbolic builds/reuses |
|---|---:|---:|---|---:|---:|---:|---:|---:|---|
| chain_4 | 47 | 168 | Dense | 0.020476 | 0.012439 | 1.646 | 3.92086804e-07 | 8.66166374e-08 | 0/0 |
| grid_24 | 382 | 168 | Condensed | 0.391644 | 0.174236 | 2.248 | 1.52438879e-05 | 7.45582867e-07 | 1/55 |
| grid_48 | 794 | 48 | Condensed | 0.670370 | 0.249337 | 2.689 | 3.68356705e-05 | 9.78152002e-07 | 1/15 |
| pairs_64 | 672 | 48 | NaturalSparse | 0.068022 | 0.078482 | 0.867 | 2.62260437e-05 | 1.41061264e-06 | 1/0 |
| chain_128 | 1659 | 24 | NaturalSparse | 0.103196 | 0.105912 | 0.974 | 8.21352005e-05 | 5.52931715e-06 | 1/0 |
| grid_200 | 3455 | 24 | Condensed | 0.428326 | 0.322433 | 1.328 | 0.000349089503 | 6.38490633e-06 | 1/0 |
| chain_256 | 3323 | 24 | NaturalSparse | 0.210445 | 0.281955 | 0.746 | 0.000548958778 | 1.16169437e-05 | 1/0 |
| annual24 | 382 | 9504 | Condensed | 21.333966 | 6.573394 | 3.246 | 2.06679106e-05 | 8.441516e-07 | 1/3167 |

Paired diagnostic thresholds: 1e-8 K temperature, 1e-6 W power, 1e-3 J stored/external energy; residual acceptance remains 1e-3 J. Other fields exact. Dense and natural adaptive routes match all physical quantities exactly (excluding residual), condensed routes match within thresholds and match inherited E4C2 condensed fingerprints in all seven short fixtures. Auto equals its explicit strategy fingerprint in all seven. Direct kernel probe passes 9 dense/sparse RHS comparisons and exact structural cache invalidation (4 builds, 1 reuse).

Auto vs inherited natural: 5303064 numeric checks across eight configurations. Including explicit strategies: 6682050 comparisons.

## Native annual candidate

All three ordinary native fixtures use dense auto selection; actual plant, AHU, storage, thermal, accepted export and national reference reporting are exercised. Each includes 744 initialization and 8760 reporting hours. The E4C baseline evidence is frozen from the prior campaign; no fresh independently compiled reference timing comparison. Each archive has ten byte-identical datasets and five differing only by residual or accepted-evidence fingerprint. All other values in those changed datasets are exactly identical.

| Case | Accepted hours | Purchased electricity kWh | Old max residual J | New max residual J | Byte-identical datasets |
|---|---:|---:|---:|---:|---:|
| heating | 9504 | 288.290881633 | 3.58559191e-07 | 9.48275556e-08 | 10/15 |
| e2b-envelope | 9504 | 1017.86653391 | 3.72063369e-07 | 8.79326763e-08 | 10/15 |
| e2b-buffer-coil | 9504 | 1521.04600499 | 2.44937837e-07 | 4.70363375e-08 | 10/15 |

Qualification-only forced condensed annual envelope test (separately compiled one-line selector change; diff in evidence; not in distributed source):

```json
{
  "status": "PASS",
  "case": "e2b-envelope",
  "acceptedHours": 9504,
  "baseCarrierKwh": 1017.8665339115759,
  "condensedCarrierKwh": 1017.8665339115755,
  "baseMaxResidualJ": 8.793267625151202e-08,
  "condensedMaxResidualJ": 9.055509053723654e-08,
  "numericValuesCompared": 1382176,
  "identicalDatasets": [
    "preflight.json",
    "hourly/lighting.jsonl",
    "hourly/coil_water_side.jsonl",
    "hourly/calendar.csv"
  ],
  "changedDatasets": [
    "manifest.json",
    "reporting/at_reference_projection.json",
    "reporting/at_national_contract.json",
    "summary.json",
    "hourly/ledger.jsonl",
    "hourly/thermal.jsonl",
    "hourly/comfort.jsonl",
    "hourly/envelope.jsonl",
    "hourly/postings.csv",
    "reporting/monthly_carriers.csv",
    "reporting/device_carriers.csv"
  ],
  "comparedRows": {
    "hourly/ledger.jsonl": 9504,
    "hourly/thermal.jsonl": 9504,
    "hourly/comfort.jsonl": 19008,
    "hourly/envelope.jsonl": 9504,
    "hourly/postings.csv": 156468,
    "reporting/monthly_carriers.csv": 12,
    "reporting/device_carriers.csv": 3
  },
  "fingerprintDifferences": {
    "manifest.json/acceptedEvidenceFingerprint": 1,
    "reporting/at_reference_projection.json/acceptedEvidenceFingerprint": 1,
    "reporting/at_national_contract.json/acceptedEvidenceFingerprint": 1
  },
  "maxDifferenceTemperatureK": 1.7053025658242404e-13,
  "maxDifferencePowerW": 1.240607616637135e-11,
  "maxDifferenceKwh": 6.536993168992922e-13,
  "symbolicBuilds": 1,
  "symbolicReuses": 7344,
  "fullFieldMaxima": {
    "reporting/at_reference_projection.json/physicalMonths/purchasedKwh": 1.8474111129762605e-13,
    "reporting/at_reference_projection.json/physicalMonths/roomCoolingKwh": 6.536993168992922e-13,
    "reporting/at_reference_projection.json/monthlyTransfers/positiveKwh": 6.110667527536862e-13,
    "reporting/at_reference_projection.json/monthlyTransfers/negativeMagnitudeKwh": 6.536993168992922e-13,
    "reporting/at_reference_projection.json/conversionRows/purchasedKwh": 1.6342482922482304e-13,
    "reporting/at_reference_projection.json/conversionRows/primaryKwh": 2.3447910280083306e-13,
    "reporting/at_reference_projection.json/conversionRows/nonRenewablePrimaryKwh": 6.927791673660977e-14,
    "reporting/at_reference_projection.json/conversionRows/renewablePrimaryKwh": 1.6342482922482304e-13,
    "reporting/at_reference_projection.json/conversionRows/co2EquivalentKg": 1.1546319456101628e-14,
    "reporting/at_reference_projection.json/monthlyProjection/totals/purchasedKwh": 1.5631940186722204e-13,
    "reporting/at_reference_projection.json/monthlyProjection/totals/primaryKwh": 2.2737367544323206e-13,
    "reporting/at_reference_projection.json/monthlyProjection/totals/nonRenewablePrimaryKwh": 7.105427357601002e-14,
    "reporting/at_reference_projection.json/monthlyProjection/totals/renewablePrimaryKwh": 1.5631940186722204e-13,
    "reporting/at_reference_projection.json/monthlyProjection/totals/co2EquivalentKg": 1.1546319456101628e-14,
    "reporting/at_reference_projection.json/reportingProjection/primaryKwh": 2.2737367544323206e-13,
    "reporting/at_reference_projection.json/reportingProjection/nonRenewablePrimaryKwh": 5.684341886080802e-14,
    "reporting/at_national_contract.json/months/values/physicalPurchasedKwh": 1.8474111129762605e-13,
    "reporting/at_national_contract.json/months/values/eebScopeSubtotalKwh": 1.8474111129762605e-13,
    "reporting/at_national_contract.json/months/values/grossPrimaryKwh": 2.2737367544323206e-13,
    "reporting/at_national_contract.json/months/values/grossNonRenewableKwh": 7.105427357601002e-14,
    "reporting/at_national_contract.json/months/values/grossRenewableKwh": 1.5631940186722204e-13,
    "reporting/at_national_contract.json/months/values/grossCo2Kg": 1.1546319456101628e-14,
    "reporting/at_national_contract.json/physicalTotals/grossPrimaryKwh": 2.2737367544323206e-13,
    "reporting/at_national_contract.json/physicalTotals/grossNonRenewableKwh": 5.684341886080802e-14,
    "summary.json/reporting/kwh": 3.410605131648481e-13,
    "summary.json/initialization/kwh": 4.263256414560601e-14,
    "summary.json/all/kwh": 4.547473508864641e-13,
    "summary.json/monthly/kwh": 1.7053025658242404e-13,
    "summary.json/devices/kwh": 5.684341886080802e-14,
    "summary.json/maximumThermalResidualJoules": 2.622414285724517e-09,
    "hourly/ledger.jsonl/postings/signedKwh": 1.5515366769136563e-14,
    "hourly/ledger.jsonl/carrierKwh/Electricity": 3.101685575046531e-15,
    "hourly/ledger.jsonl/zoneTerminalKwh/Z1": 1.2406742300186124e-14,
    "hourly/ledger.jsonl/maxNodeResidualKwh": 1.1102230246251565e-16,
    "hourly/ledger.jsonl/finalCarrierKwh": 3.101685575046531e-15,
    "hourly/thermal.jsonl/state/airTemperatureCelsius/Z1": 3.552713678800501e-14,
    "hourly/thermal.jsonl/state/airTemperatureCelsius/Z2": 5.3290705182007514e-14,
    "hourly/thermal.jsonl/state/meanRadiantTemperatureCelsius/Z1": 2.842170943040401e-14,
    "hourly/thermal.jsonl/state/meanRadiantTemperatureCelsius/Z2": 4.973799150320701e-14,
    "hourly/thermal.jsonl/state/operativeTemperatureCelsius/Z1": 2.842170943040401e-14,
    "hourly/thermal.jsonl/state/operativeTemperatureCelsius/Z2": 4.973799150320701e-14,
    "hourly/thermal.jsonl/state/freeFloatingOperativeTemperatureCelsius/Z1": 2.842170943040401e-14,
    "hourly/thermal.jsonl/state/freeFloatingOperativeTemperatureCelsius/Z2": 5.3290705182007514e-14,
    "hourly/thermal.jsonl/state/deliveredHvacWatts/Z1": 1.240607616637135e-11,
    "hourly/thermal.jsonl/state/insideSurfaceTemperatureCelsius/Z1/OP:SE-EXT-A": 2.842170943040401e-14,
    "hourly/thermal.jsonl/state/insideSurfaceTemperatureCelsius/Z1/WIN:O1": 3.197442310920451e-14,
    "hourly/thermal.jsonl/state/insideSurfaceTemperatureCelsius/PAIR_AB/A": 3.907985046680551e-14,
    "hourly/thermal.jsonl/state/insideSurfaceTemperatureCelsius/Z2/OP:SE-EXT-B": 4.973799150320701e-14,
    "hourly/thermal.jsonl/state/insideSurfaceTemperatureCelsius/PAIR_AB/B": 5.684341886080802e-14,
    "hourly/thermal.jsonl/state/sharedWallNodeTemperatures/PAIR_AB": 6.394884621840902e-14,
    "hourly/thermal.jsonl/state/physicalStoredEnergyJoules": 4.76837158203125e-07,
    "hourly/thermal.jsonl/state/externalAndGeneratedEnergyJoules": 4.7497451305389404e-08,
    "hourly/thermal.jsonl/state/hourEnergyBalanceResidualJoules": 5.9455430800881004e-08,
    "hourly/thermal.jsonl/state/requestedPhysicalHvacWatts/Z1": 1.240607616637135e-11,
    "hourly/thermal.jsonl/state/unmetHeatingSetpointKelvin/Z1": 3.552713678800501e-15,
    "hourly/thermal.jsonl/state/unmetHeatingSetpointKelvin/Z2": 4.618527782440651e-14,
    "hourly/thermal.jsonl/state/unmetCoolingSetpointKelvin/Z1": 7.105427357601002e-15,
    "hourly/thermal.jsonl/state/unmetCoolingSetpointKelvin/Z2": 3.552713678800501e-14,
    "hourly/comfort.jsonl/airCelsius": 5.3290705182007514e-14,
    "hourly/comfort.jsonl/mrtCelsius": 4.973799150320701e-14,
    "hourly/comfort.jsonl/operativeCelsius": 4.973799150320701e-14,
    "hourly/comfort.jsonl/relativeHumidityPercent": 1.3500311979441904e-13,
    "hourly/comfort.jsonl/wholeBody/pmv": 7.105427357601002e-14,
    "hourly/comfort.jsonl/wholeBody/ppdPercent": 3.353761712787673e-12,
    "hourly/comfort.jsonl/wholeBody/clothingSurfaceTemperatureC": 1.7053025658242404e-13,
    "hourly/comfort.jsonl/wholeBody/convectiveHeatTransferCoefficientWM2K": 1.6431300764452317e-14,
    "hourly/comfort.jsonl/previousPmv": 7.105427357601002e-14,
    "hourly/envelope.jsonl/control/provisionalOperativeTemperatureCelsius": 2.842170943040401e-14,
    "hourly/envelope.jsonl/control/finalOperativeTemperatureCelsius": 2.842170943040401e-14,
    "hourly/envelope.jsonl/control/signedLoadWatts": 1.240607616637135e-11,
    "hourly/envelope.jsonl/control/tintInputOperativeTemperatureCelsius": 2.842170943040401e-14,
    "hourly/postings.csv/signed_kwh": 1.5515366769136563e-14,
    "reporting/monthly_carriers.csv/kwh": 1.7053025658242404e-13,
    "reporting/device_carriers.csv/kwh": 5.684341886080802e-14
  }
}
```

## Remaining limits and decisions

- Production admission HOLD; native Windows/Rhino and monolithic build not qualified. No full 22-case annual campaign.
- Full-year 24-zone experiment is thermal-only, native annual plant fixtures have two zones; no annual integrated plant qualification above 192 nodes.
- Heuristic not universally fastest; simple-network overhead and measurement variation observed. No fill estimator or hardware-aware policy calibration.
- Symbolic reuse checks actual support every numeric refactor. Thermostat sensitivity storage remains quadratic within fully connected components.
- No additional large-size admission or high-fill stress qualification; fallback trigger not observed in integrated physical fixtures.
- Stable residuals intentionally change evidence fingerprints. No tolerance, capacity or iteration criterion has been relaxed.
- Annual performance observations single measured run after warmup for thermal fixture, native annual timing not matched.
- Prior physical/national reporting remains separated; no national compliance promotion.
