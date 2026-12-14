# Project preparation pipeline

## Normalization boundaries

`EawProjectNormalizer` performs only representation-equivalent operations:

- trim identifiers, names and source labels;
- uppercase country and Bundesland codes;
- lowercase SHA-256 text;
- normalize finite azimuths modulo 360°;
- copy and deterministically sort collections by stable identifier.

It does not:

- round values;
- clamp invalid values;
- infer missing areas or volumes;
- remove duplicates;
- substitute normative defaults;
- resolve climate data;
- execute B 8110 formulas.

## Canonical hashing

`EawJson.ComputeCanonicalProjectSha256` hashes the compact JSON of the normalized project. Equivalent
collection order, whitespace and azimuth representations therefore produce the same hash, while any
physical-value change changes the hash.

## Consumption by future adapters

```text
Grasshopper builders / JSON / CLI
             ↓
EawProjectPreparationService
             ↓
PreparedEawProject
       ├── Project
       └── Validation
             ↓ only when IsReadyForCalculation
future B8110_6_1CalculationPipeline
```

The same path must be used by Grasshopper, command-line validation and automated fixtures.
