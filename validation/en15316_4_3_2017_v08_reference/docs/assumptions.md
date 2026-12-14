# Assumptions — v0.8_companion_TR_validation_and_external_reference_resolution

Equation functions implement only source-closed relations and explicit branch/bound rules in the cited clause or annex. Inputs originating in other EPB modules, product declarations, national annexes, regulations, application documents, or the external storage module remain explicit caller inputs.

For Method 3, `previous_loop_inlet_temperature_c` and `previous_storage_accepted_heat_kwh` retain the source h-1 meaning. They are not silently reinterpreted as previous-iteration values. The source-default calculation interval is enforced at 1 h.

The storage callback is assumed to represent the M3-7/M8-7 storage calculation and to return bottom temperature, collector-loop inlet temperature, and accepted storage heat for each request. No storage thermodynamics are invented in this module.

Normative Annex A and informative Annex B/C/F remain separate provenance layers. Informative data are never injected automatically into normative or national choices.

For Formulas (A.8) and (B.8), the package evaluates the printed numeric relation `c1 * Asol` while retaining the documented dimensional conflict. Basic guards raise `ValueError` rather than creating unsupported numerical results.

Clause 8 evidence flags and data-basis selections are assumed to describe the caller's actual test/product/default-data availability; the package does not authenticate labels or reports. For Method 6, annual irradiation series must already be on a common yearly kWh/m2 basis.

The Clause 8.2.3 phrase “same range or order” is treated as qualitative because the standard supplies no numerical tolerance/band. The package performs the comparison and exposes diagnostics but does not infer a pass/fail threshold.
