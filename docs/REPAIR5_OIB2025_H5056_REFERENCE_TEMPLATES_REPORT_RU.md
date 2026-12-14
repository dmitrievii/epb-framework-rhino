# Phase 7.23.12 Repair5 — OIB RL6 2025/H5056 Reference Template Seed

## Scope and release status

**INCOMPLETE / REVIEW CANDIDATE.** The 16 current EPB Rhino heating-generator IDs now have an immutable, exhaustive reference-template descriptor. The **independently verified OIB RL6:2025 §8.1 inputs** are applied to StageG heating zone definitions before user-authored physical overrides: room emission, room control, supply/return temperatures, distribution location, insulation classes, insulated fittings and four-pipe reference assumption. This is a **NUMERIC BEHAVIOR CHANGE** from Repair4, not only a UI patch.

**DO NOT claim full OIB RL6 §8.2 + H5056 generation/storage closure.** A generator/storage comparison catalog is present but OIB §8.2 source verification and full physical DHW/storage bindings remain incomplete. Family scenarios in the catalog are intentionally marked `GeneratorSection82Verified=false`. The installed generator is never silently substituted by the OIB reference generator. `DIRECT_ELECTRIC` physical topology is deliberately excluded from using the OIB electrical EEB heat-pump comparison as an actual hydronic system.

## Primary sources

* OIB Richtlinie 6, September 2025, §8 and §8.1; official edition with 2023-to-2025 markings: https://www.oib.or.at/wp-content/uploads/aenderungen_oib-rl_6_september_2025.pdf
* ÖNORM H 5056-1:2025 (publisher metadata): https://www.austrian-standards.at/de/shop/onorm-h-5056-1-2025-10-15~p4488526
* Typed implementation, `H5056HeatingEmissionCatalog`, `H5056HeatingDistributionCatalog`, `H5056FullSystemCalculator` and `Phase46ComponentRuntime` as bundled source.

### Verified OIB 2025 §8.1 reference parameters

| Technology family | Heat emission | Control | Design temperatures |
|---|---|---|---|
| Heat pumps | Flächenheizung | Electronic individual room control with optimisation | 40/30 °C |
| Other heating generators, building category 1 | Small-area heat emitter | Time-controlled zone thermostat | 55/45 °C |
| Other heating generators, categories 2–12 | Small-area heat emitter | Time-controlled zone thermostat | 60/35 °C |

OIB 2025 pipe defaults: distribution lines in unconditioned space, risers in conditioned space, **insulation thickness equal to pipe diameter** for both, insulated fittings; plastic conditioned branch pipes, connection lines insulated to one-third diameter and insulated fittings. Two-pipe comparison uses four-pipe reference configuration.

Lengths, pipe heat-loss coefficients, storage age, pipe diameters, generator efficiency and month-by-month losses are still calculated by H5056 (not fabricated). Their numerical values depend on effective area BF, system unit count, real generator family and partition context.

## Current 16 project-generator selections mapped to OIB reference equipment

| Project generator ID | OIB reference generation/comparison | Reference family | Initial emission/control |
|---|---|---|---|
| DISTRICT_HEATING | District heat exchanger | district | radiator / zone thermostat |
| DIRECT_ELECTRIC | Reference air-to-water HP (OIB comparison only) | electric | independent direct electric physical system |
| AIR_WATER_HEAT_PUMP | Air-to-water HP | heat pump | floor heating / optimized electronic |
| GROUNDWATER_HEAT_PUMP | Air-to-water HP (OIB reference) | heat pump | floor heating / optimized electronic |
| GAS_HEAT_PUMP | Gas HP | heat pump | floor heating / optimized electronic |
| GAS_CONDENSING_BOILER | Gas condensing boiler | gas | radiator / zone thermostat |
| GAS_STANDARD_BOILER | Gas condensing boiler (OIB reference) | gas | radiator / zone thermostat |
| GAS_LOW_TEMPERATURE_BOILER | Gas condensing boiler (OIB reference) | gas | radiator / zone thermostat |
| GAS_COMBINATION_BOILER | Gas condensing boiler (OIB reference) | gas | radiator / zone thermostat |
| OIL_CONDENSING_BOILER | Oil condensing boiler | oil | radiator / zone thermostat |
| OIL_STANDARD_BOILER | Oil condensing boiler (OIB reference) | oil | radiator / zone thermostat |
| OIL_LOW_TEMPERATURE_BOILER | Oil condensing boiler (OIB reference) | oil | radiator / zone thermostat |
| LOG_WOOD_BOILER | Pellet reference; real log wood retained | biomass | radiator / zone thermostat |
| PELLET_BOILER | Pellet reference boiler | biomass | radiator / zone thermostat |
| PELLET_CONDENSING_BOILER | Pellet reference boiler; real condensing retained | biomass | radiator / zone thermostat |
| WOOD_CHIP_BOILER | Pellet reference boiler; real wood chips retained | biomass | radiator / zone thermostat |


## Implementation boundaries

- `StageGOib2025ReferenceTemplates` is immutable, explicitly maps all 16 installed Heating presets, and differentiates project generator from OIB reference generator.
- `StageGZoneAssignmentRuntime.ApplyOib2025ReferenceEmissionDistribution()` enriches zone H5056 definitions *before* explicit user overrides. Actual `GeneratorClassification`, fuel, capacity sizing, and generator efficiency inputs are preserved unchanged.
- The H5056 heating-distribution authored numeric contract can now carry design flow/return temperatures, validate sensible bounds and apply them to the core H5056-1 input.
- Zone Manager source rows and numerical readouts now use effective H5056 emission/control and distribution, show the OIB reference generator separately, and explain §8.2 source status.
- `Reset all overrides` from Repair3 returns to these referenced §8.1 inputs; it does not change the selected generator.
- Existing calculated H5056 distribution lengths remain owned by the original equation kernel, with no fabricated numerical values in the UI.

## Blocks for full completion (explicit)

1. Verify and transcribe **all** 2025 §8.2/§8.3 generator and DHW/space-heating storage variants, including gas heat pumps, district heat, fuels, CHP and heat-pump special families. The current `GeneratorSection82Verified=false` must only be lifted per-source, not globally.
2. Build typed OIB generator/storage reference models separate from actual generator/storage authoring, including DHW storage and circulation family, then integrate them through existing H5056 generation/storage equations; no implicit replacement of user-selected generators.
3. Implement source-verified editable temperature/distribution/storage overrides and numeric sensitivity tests for a full reference/actual comparison.
4. Run native Windows/Rhino Grasshopper build and the strict A–D/Hotfix/cold-load gates. No .NET SDK or Rhino available in this environment; only **28/28 structural/source audits** were run. This is **not a compiled or native-certified release**.

## Why this cannot yet be described as 'fully complete'

Verified OIB §8.1 parameters are in the numerical H5056 payload. A complete OIB §8.2 system must additionally include generation type/reference factors and shared DHW/heating storage assignments, which were not safe to infer from unrelated historical H5056-2 test fixtures. Labeling all rows as H5056-complete before the independent numerical tests would be technically false.
