# Input-validation contract

## Pipeline

```text
raw EawProject
   ↓ representation-only normalization
normalized EawProject
   ↓ structural and semantic validation
ValidationResult
   ├── Errors      → calculation prohibited
   ├── Warnings    → calculation allowed, evidence review required
   └── Information → trace only
```

`EawProjectPreparationService.Prepare` is the public entry point. Validation never mutates the input
and never executes a B 8110 equation.

## Rule groups

| Group | Scope |
|---|---|
| Schema/root | schema version, project identity, metadata, jurisdiction and normative profile |
| Location | municipality, elevation, KGNR and coordinate consistency |
| Building/zones | positive aggregates, conditioning state, usage profile and heat capacity |
| Referential integrity | global element IDs, zone references and document references |
| Envelope | U/g values, areas, correction factors, orientation, shading and area closure |
| Thermal bridges | length/count and finite signed psi/chi values |
| Airtightness | n50, reference volume, evidence and exact non-overlapping zone coverage |
| Ventilation | natural/mechanical consistency and exact non-overlapping zone coverage |
| External transfers | zone uniqueness, source identity and non-negative monthly gains |
| Provenance | source identity, evidence-type agreement and document linkage |

## Default and strict modes

Default mode treats the thermal-envelope area mismatch as a warning because source workflows may
use different documented area ledgers during early authoring. Airtightness volume closure remains an
error. Strict mode additionally:

- promotes envelope-area mismatch to an error;
- requires provenance on all prepared physical inputs.

Both modes use the same physical ranges and referential-integrity checks.

## Aggregate tolerances

Default comparison tolerance is the larger of:

- 0.5 % of the declared aggregate;
- 0.05 m² for areas;
- 0.05 m³ for volumes.

The values are authoring-validation tolerances, not normative rounding rules. Numerical solver inputs
remain unrounded.

## Diagnostic stability

Diagnostic codes are public API. Grasshopper, CLI and validation reports may classify results by code;
therefore an existing code may not be silently reassigned to a different condition. The authoritative
registry is `diagnostic_code_register.csv`.


## Solar-control validation

For non-residential active movable shading, `g_tot` is required. A value below 0.10 is accepted only when `lowTotalSolarEnergyTransmittanceJustification` is non-empty; absence is an error, while an explicitly justified value is retained with a warning. User-defined activation schedules must contain twelve fractions in the interval 0..1.
