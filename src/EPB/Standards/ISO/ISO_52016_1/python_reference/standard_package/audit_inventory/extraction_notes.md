# Extraction notes — ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1

Package version: `v0.1_audit_inventory`  
Source: `OENORM_EN_ISO_52016-1_2018_02_01_en.pdf (not redistributed in package)`  
Generated: 2026-06-13T18:03:48.884684+00:00

## Scope of this v0.1 extraction

This package version creates the initial audit inventory and runnable package skeleton for ISO 52016-1 calculation procedures.
It does **not** implement calculation equations yet.

## Extraction method

- Clause register: generated from the PDF table of contents/bookmarks.
- Equation inventory: generated from explicit formula markers such as `(1)`, `(47a)`, `(50f)`.
- Table inventory: generated from explicit table headings such as `Table 20 — Constants and physical data`.
- Tables and equations are referenced only by identifier, page, clause, topic, and short description.
- Large copyrighted text, table bodies, and full equations are not reproduced.

## Current classification rule

All extracted equations and tables are currently classified as `not_yet_implemented`, because this is an audit-inventory version only.
Later package versions shall change rows one by one to one of the allowed audit statuses only after clause-level review and implementation.

## Counts

- Equation/formula marker rows: 167
- Table rows: 130
- Clause-register rows: 103

## Known extraction limitations

- PDF text extraction can distort mathematical notation; symbol-level equations must be verified visually during implementation.
- Some table titles wrap across lines; the stored title is a short metadata label, not the table content.
- Page numbers are PDF page indices unless otherwise stated.
- National choices and external references are not applied automatically.
- Validation cases in Clause 7.2 are inventoried as references only in v0.1.

## Copyright handling

The standard PDF is not redistributed in the package. The package contains only short metadata, traceability references, and generated audit scaffolding.


## v0.2_core_constants_and_input_tables

- Implemented Clause 6.3.6 Table 20 constants and physical data as `data/table20_constants_and_physical_data.json` and `standard_core/tables.py`.
- Added audit row `ISO52016_EQ_T20_AIR_DENSITY_ALTITUDE` for the unnumbered air-density altitude-adjustment formula in Table 20 footnote b.
- No large copyrighted text was reproduced; only short identifiers, traceability metadata, and selected numerical data required for execution were stored.


## v0.3 zoning and geometrical input tables update

Implemented selected pre-thermal-balance data and helper procedures:

- Table 3 geometrical output metadata per thermal zone.
- Table 11 assessed-object/application metadata identifiers.
- Table 12 elementary-space geometry input metadata.
- Clause 6.4.2.2, 6.4.2.4, 6.4.2.6, and 6.4.2.8 numerical zoning threshold helpers.

The implementation stores only short identifiers, threshold values, and metadata. It does not reproduce standard text and does not implement full automatic zoning, thermal coupling, adjacent unconditioned-zone temperature equations, or thermal-balance calculations.

## v0.4_adjacent_unconditioned_zones_clause_6_4_5

Clause 6.4.5 was manually reviewed from the source PDF pages corresponding to ISO text pages 46–49. Equations (1)–(6) were normalized into small public functions in `standard_core/unconditioned_zones.py`.

Implemented scope:

- monthly mean temperature in an adjacent thermally unconditioned zone;
- adjustment factor;
- total heat transfer coefficient for the thermally unconditioned zone;
- distribution factors for one or multiple adjacent thermally conditioned zones;
- optional external heat transfer coefficient using an explicitly selected ventilation contribution factor.

Tables A.4, A.5, B.4, and B.5 were stored as short metadata/default-choice data in `data/annex_a_b_unconditioned_zone_choices.json`. Annex B defaults are informative and are not applied silently.

No worked numerical validation case for Clause 6.4.5 alone was found in the standard text used for this step. Validation status is therefore kept as `not_reproducible_from_standard_alone` for implemented equations and covered by deterministic unit tests.


## v0.6 note

Clause 6.4.6 Equations (7) and (8) were manually normalized from the rendered PDF page before implementation. Table A.6 and B.6 are stored as normalized choice/default metadata only. Annex B defaults are not applied silently; they require explicit caller selection.


## v0.6 update

Implemented Clause 6.4.7 choice metadata for thermally coupled/uncoupled zones and Annex A.7/A.8/B.7/B.8 data access. No large standard text is reproduced. Annex D remains unresolved for numerical coupled-zone calculation.

## v0.7 update

Implemented Annex D.3 monthly inter-zone transmission and ventilation helper terms, Annex D.4 directional ventilation heat-transfer coefficient helpers, and explicit iteration-start/convergence helpers. The complete Annex D coupled-zone solver remains unresolved because it depends on the Clause 6.6 monthly actual mean temperature and energy-need procedure, which is not implemented yet.

## v0.8 Clause 6.6.4 monthly core start

Manual review was performed for Clause 6.6.4 formula markers (95)–(105). These rows are implemented as the first monthly energy-need core block in `standard_core/monthly_energy.py`.

The implementation intentionally accepts upstream monthly terms explicitly. The package does not yet calculate transmission heat transfer, ventilation heat transfer, internal heat gains, solar heat gains, utilization factors, or intermittency/long-unoccupied-period adjustments. These dependencies remain unresolved rows in the audit inventory.


## v0.11_monthly_internal_heat_gains_clause_6_6_7

Implemented Clause 6.6.7 Equations (117)–(119) and the aggregated monthly input-data scaling helper. Specific internal gains are treated as explicit cumulative monthly kWh/m2 values. External EPB module routes remain classified as explicit upstream inputs.


## v0.13_monthly_internal_effective_heat_capacity_clause_6_6_9

Implemented Clause 6.6.9 Equation (126) and Table 21 as traceable code/data. Added Annex A/B Tables A.32, A.33, B.32, and B.33 as metadata. ISO 13786 areal heat-capacity determination and Table B.14 construction classification remain external/unimplemented dependencies.


## v0.14_monthly_utilization_factors_clause_6_6_10

Implemented Clause 6.6.10 monthly utilization-factor helper equations (127)-(139), including Annex A/B Tables A.34, A.35, B.34 and B.35 as metadata/default data. Defaults are not applied silently.


## v0.15_monthly_calculation_temperature_and_intermittency_clause_6_6_11

Clause 6.6.11 Equations (140)-(156) were manually normalized from rendered PDF pages before implementation. Large copyrighted text was not reproduced; function docstrings contain short symbolic summaries and traceability metadata only.


## v0.21 Annex E windows and special elements start

Implemented selected Annex E helper equations E.1-E.11 and the E.3.4 conservative approximation as isolated functions. Annex F shading, Annex G dynamic transparent-element operation, ISO 15099 optical calculations, ISO 52022-3 solar-protection-device calculation, and special-element procedures from E.3.5 remain external or not implemented. No large copyrighted text was reproduced; only short descriptions and traceability metadata were stored.


## v0.26 hourly zone energy balance clause 6.5.6

- Implemented Equation (37) as matrix-system structural validation and a deterministic dense linear solver for explicit assembled systems.
- Implemented Equation (38) as thermal-zone air-node matrix-row assembly and residual evaluation.
- Exposed Table A.11/B.11 convective-fraction metadata/default values as data; defaults are not applied silently.
- Building-element node balances from Clause 6.5.6.3 remain unresolved and are required before claiming a complete hourly solver.


## v0.27 hourly building-element balance Clause 6.5.6.3

Implemented local row-assembly helpers for Equations (39) to (42). The implementation does not yet assemble the full hourly matrix automatically and does not derive node properties from Clause 6.5.7. Tables A.12/B.12 are exposed as metadata only; no default or national choice is applied silently.


## v0.28 materials and boundary-condition input metadata

- Added normalized metadata for Tables 13-19 from Clauses 6.3.4 and 6.3.5.
- Stored only short identifiers, symbols, units, method applicability, origin labels, and concise descriptions.
- External EPB modules and national/default choices remain explicit dependencies and are not applied silently.

## v0.31 Clause 6.5.9 extraction note

Equations (58)–(60) were normalized manually from the uploaded ISO 52016-1 text for adjacent thermally unconditioned-zone hourly temperature. Table A.16/B.16 were represented as short metadata/default-value data only. Annex B.16 default c_ztu,h,max = 1.0 is not applied silently; the runner uses it only when explicitly requested by the example input.


## v0.32 Clause 6.5.10 hourly ventilation heat-transfer and supply-temperature helpers
- Implemented Eq. (61) and Eq. (62) as isolated helper functions.
- Implemented supply-temperature branch selection from Clause 6.5.10.2.
- Classified supply-air moisture content as explicit dependency on Clause 6.5.14 and EPB M5-M7 routes; no moisture balance was invented.


## v0.34_hourly_internal_heat_gains_clause_6_5_12

Implemented Clause 6.5.12 Equations (64)-(66) as hourly internal heat-gain helper functions. Source terms from external EPB modules remain explicit inputs; no schedules, national choices, or source profiles are inferred. Negative heat-gain source terms are allowed to represent cold sources as stated in the clause notes.

## v0.35 Clause 6.5.13 hourly solar gains

Implemented Equations (67)-(70) as isolated helper functions. The implementation does not reproduce long source text. Inputs for g-values, irradiance on the element plane, obstacle-shading factors, frame fractions, and sky-radiation parameters remain explicit; Annex B defaults are exposed only through explicit lookup functions.
