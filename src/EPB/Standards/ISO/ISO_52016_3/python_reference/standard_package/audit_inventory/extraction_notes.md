# Extraction notes - ISO 52016-3 v0.3_tables_and_control_modes

Source: ÖNORM EN ISO 52016-3:2024-05-15, identical adoption of EN ISO 52016-3:2023 / ISO 52016-3:2023.

v0.1 created the audit inventory for equations, tables, procedures and clauses without reproducing copyrighted standard text.

v0.2 implemented the selected core equations:

- Formula (1), Clause 6.7: environmentally activated chromogenic glazing linear property relation with hysteresis.
- Formula (2), Table 27: conversion between total solar irradiance and external illuminance.
- Formula (3), Table 29: daylight glare probability proxy from external illuminance.
- Formula (4), Table 30: internal desk illuminance proxy.

Formula (3) note: the printed equation includes a leading factor 0.25. The note in Table 33 states that the glare limit 0.45 corresponds to external illuminance 4 500 lx. Those two statements are not numerically consistent. v0.2 preserves the printed formula and records the discrepancy for later validation against ISO/TR 52016-4.

No worked validation examples were invented.


## v0.3 table extraction update

Implemented ISO 52016-3 Table 21, Table 22, Table 23 and Table 33 as CSV lookup data. The data are short identifiers, values and traceability metadata only, not reproduction of large source text. Table 21 motorized-control identifier is normalized as `CNTRL_MOT` because the parsed source shows a spacing artifact. Table 33 keeps `a_dayl` and `b_dayl` as `to_be_determined` instead of inventing defaults; radiation thresholds are deferred to Annex C.


## v0.4 Annex C extraction notes

Annex C Tables C.1 to C.5 were implemented as lookup data only. Table C.1 values are stored in klux. Tables C.2 to C.5 are flattened so that manual and automated control columns become separate rows. Negative or non-physical-looking values in Table C.5 are preserved as printed and not corrected. No full hourly control-state transition logic is claimed in v0.4.

## v0.5 reference-control state logic update

Implemented the first reference-control state-selection layer for active solar shading and chromogenic glazing. The implementation uses Table 32 as qualitative daytime/occupied-awake logic and Annex C Tables C.2 to C.5 as the numerical source for state number, state identifier, extension fraction, correction fraction and state-extension number.

No full hourly ISO 52016-1 zone coupling or complete dynamic state-transition engine is claimed. Mode derivation is partial: TINT-MODE, RAD-MODE and simplified HFLW-MODE helpers are implemented; HC-MODE and OCC-MODE derivation remain unresolved rows.

## v0.6 HC/OCC mode derivation update

Implemented ISO 52016-3 Table 25 HC-MODE derivation helpers and Table 28 OCC-MODE mapping. The Table 25 default AM1/MM1 helper consumes previous-day heating/cooling needs and operative temperature already produced by an ISO 52016-1 style hourly calculation or explicit external interface. The Table 25 AM2 outdoor-temperature alternative is implemented but documented as non-default. The Table 28 helper maps an explicit hourly schedule entry to OCC-AW, OCC-SLP or UNOCC; the underlying ISO 52016-1 occupation pattern and fixed absence schedule are not generated in this package version.

The runner can now use derived HC-MODE and OCC-MODE values in the Annex C state-selection call. No full dynamic hourly state-transition engine is claimed in v0.6.


## v0.13_time_aggregation_and_model_classification

Implemented Clause 6.2 time aggregation support and Clause 6.4.2 simplified-versus-detailed model classification. The aggregation implementation keeps unit conversion explicit and only groups/summarizes already prepared hourly values. The model-classification implementation uses explicit user/model-declaration flags and returns the reason codes used for the classification.

## v1.0_final_audit_validated

Implemented the remaining Clause 6.5.2 convergence-check helper as `standard_core/solver.py::check_property_convergence`. The helper checks successive detailed-model property iterations against the printed convergence criterion of `<= 0.03`, interpreted as an absolute same-unit property change. It does not implement the external detailed component-property solver from ISO 15099 or ISO 52022-3.
