# EAW prepared-project model contract — schema 1.5.0

## Purpose

`EawProject` is the immutable calculation boundary between project-authoring tools and the later
ÖNORM B 8110-6-1 numerical solver. The caller supplies already prepared building-physics values:
U, g or gtot, psi, chi, n50, areas, volumes, orientations and B 8110 ventilation characteristics.
The contract does not derive these values from layers, products, Rhino geometry or BIM objects.

## Aggregate structure

```text
EawProject
├── ProjectMetadata
├── RegulatoryContext
├── ClimateLocation
├── BuildingDefinition
├── EawUseZone[]
├── OpaqueEnvelopeElement[]
├── TransparentEnvelopeElement[]
├── LinearThermalBridge[]
├── PointThermalBridge[]
├── AirTightnessDefinition[]
├── VentilationDefinition[]
└── ExternalBalanceTransfers
    └── ZoneExternalBalanceTransfer[]
```

## Invariants

1. Identifiers are unique in their scope; envelope and thermal-bridge identifiers share one global
   element-ID namespace.
2. Every physical object references an existing `EawUseZone`.
3. Zone floor areas and volumes close against the building aggregate.
4. External opaque and transparent areas close against the declared thermal-envelope area according
   to the selected validation policy.
5. Each zone belongs to exactly one B 8110 airtightness definition and one B 8110 ventilation
   definition. Detailed future H 5057 system coverage is a separate model and is not embedded here.
6. Every quantity uses explicit SI-derived property names. No implicit project units are permitted.
7. Monthly external transfers contain exactly twelve unrounded values and are assigned by zone.
8. Input provenance may reference a registered project document. Measured and accredited inputs
   require provenance by default.
9. The model contains no RhinoCommon, Grasshopper, PDF or Excel runtime type.

## Geometry conventions

- area: m²;
- volume: m³;
- azimuth: clockwise from geographic north, north 0°, east 90°, south 180°, west 270°;
- tilt: from horizontal, horizontal 0°, vertical 90°;
- normalizer maps any finite equivalent azimuth to `[0°, 360°)` without rounding;
- opaque areas are net thermally active areas; transparent areas are gross element areas.

## Thermal-bridge sign convention

Prepared psi and chi values are preserved as signed finite quantities. Negative values are not
rejected because their sign can depend on the reference dimensions used by the upstream thermal-
bridge calculation. Length and count remain non-negative. Extreme absolute values generate warnings.

## Zone semantics

`EawUseZone` is a B 8110 usage/demand zone. It is not a technical-system supply area. The future
H 5056/H 5057/H 5058/H 5059 modules will connect technical systems through explicit coverage
records without changing the meaning of `EawUseZone`.

## External transfer boundary

`ZoneExternalBalanceTransfer` is the only current cross-module input. It carries monthly recoverable
DHW losses and lighting heat gains per zone. In B 8110-6-2 fixtures these values may be supplied
directly; production values will later come from H 5056 and H 5059.

## Serialization

Schema `1.5.0` writes typed identifiers as scalar JSON strings and adds the dwelling-unit and movable-solar-control fields required by B 8110-6-1 section 9.3/9.4. The identifier reader also accepts the
older `{ "value": "..." }` representation for individual identifiers, but the complete schema-1.0
project shape is not declared compatible because external transfers changed from project-wide to
zone-specific records.


## Solar-control additions in schema 1.5.0

- optional `building.numberOfDwellingUnits` supports the simplified permanent-shading branch;
- `normativePrecautionaryManual` and `normativeReactiveManual` represent Table 18 controls;
- `shading.lowTotalSolarEnergyTransmittanceJustification` records the mandatory justification when `g_tot < 0.10`;
- values below 0.10 are not silently clipped, while unjustified values block calculation.
