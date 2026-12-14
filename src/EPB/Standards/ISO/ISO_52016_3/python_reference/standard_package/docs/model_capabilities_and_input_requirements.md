# Model capabilities and input requirements — ISO 52016-3 v1.0

## 1. What models are available?

- **Core formula helpers** for Formulae (1) to (4).
- **Reference control metadata and lookups** for control types, conditions/events, sensors, parameter values, Annex C radiation thresholds and state positions.
- **Mode-derivation helpers** for DAY-MODE, HC-MODE, TINT-MODE, RAD-MODE, OCC-MODE, GLARE-MODE, DAYL-MODE and simplified heat-flow direction.
- **Reference-control state logic** linking derived modes to Annex C state tables.
- **Short hourly time-history control engine** for state persistence and unoccupied/sleeping handling.
- **Actively ventilated cavity rule support** for Table 34 AVF mode candidates and ventilation-state registry setup.
- **Post-processing indicators** for Clause 6.10 performance characteristics.
- **Input metadata and schema support** for Tables 7 to 17 and Table 18.
- **Model classification and convergence-check helpers** for Clause 6.4.2 and Clause 6.5.2.

## 2. What results can each model deliver?

- Formula outputs: adaptive property value, external illuminance, glare probability, estimated internal desk illuminance.
- Control outputs: control type/condition/sensor metadata, derived mode identifiers, reference state table row, corrected extended fraction, state-extension interpretation.
- Time-history outputs: selected state per hour and state-use summary.
- Ventilated cavity outputs: valid ventilation-state records, combined state identifiers, candidate/selected AVF modes from Table 34.
- Performance outputs: absolute/relative annual energy-need differences, occupied low/high temperature exceedance differences, weighted mean U/g/τV indicators.
- Audit outputs: final audit report, validation report, docstring status, implementation-map checks, schema status.

## 3. What input data are required?

At minimum, a JSON case must provide:

- `case_id`, `standard`, `standard_version`, `calculation_mode`, and `time_step_h`.
- Mode-specific input block matching the selected runner mode.
- Explicit units in field names, for example `solar_irradiance_w_m2`, `temperature_c`, `energy_kwh`, `time_h`.

For integrated use with a full building model, this package expects externally supplied ISO 52016-1 style hourly zone results and external detailed-envelope data where required.

## 4. What is not yet implemented?

- Full ISO 52016-1 hourly thermal-zone balance.
- ISO 15099 / ISO 52022-3 detailed component property solving.
- Natural airflow, pressure-difference, buoyancy, wind and cavity-temperature models.
- ISO/TR 52016-4 worked-example reproduction.

## 5. What validation examples are available?

No worked examples are included because ISO/TR 52016-4 validation data were not supplied. The package therefore does not invent validation input values or tolerances. Unit tests cover arithmetic, lookup consistency, schema validation, docstring structure, final audit integrity, state logic, time-history handling, ventilated-cavity rules, performance indicators, input metadata, aggregation/classification, and convergence checking.
