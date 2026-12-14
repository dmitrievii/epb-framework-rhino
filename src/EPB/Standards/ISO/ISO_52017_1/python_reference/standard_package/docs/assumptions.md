# Assumptions

Package version: `v1.0_final_audit_validated`

- Every implemented function uses explicit unit-bearing argument names.
- Backward-Euler schemes used for air-capacity and moisture-storage time-series handling are package numerical choices, not unique methods imposed by ISO 52017-1.
- The latent-moisture driver uses moisture content in kg/kg(dry air), airflow in m3/s, moisture loads in kg/s and latent heat flow in W.
- Positive humidification/dehumidification moisture load supplies moisture to the zone; negative load removes moisture.
- Moisture absorption is positive when moisture is removed from zone air; desorption is represented by a negative value.
- Absorption/desorption is explicit input. The package does not infer hygroscopic buffering from material data.
- Initialization/warm-up steps are excluded from reported totals unless the input explicitly requests inclusion.
- The internal long-wave builder uses a tangent-linear radiosity operator around explicitly supplied reference surface temperatures.
- The package does not silently apply national choices, default schedules, equipment efficiencies or hidden validation tolerances.

## v1.0 adapter assumptions

- External BESTEST reference data are supplied by the user or another authorized source.
- Null reference values or null tolerances intentionally keep targets classified as `external_reference_required`.
- The adapter does not silently create tolerances or national choices.

## v1.0 external model-output adapter assumptions

- External calculated result files are supplied by the user or by a separate authorized workflow.
- `result_key` is the primary join key; when absent, `target_id` is used as fallback.
- Unit labels in external calculated-output files are metadata checks only; no automatic conversion is applied.
