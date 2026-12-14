> **HISTORICAL PHASE 4.0 SNAPSHOT — SUPERSEDED FOR CURRENT RUNTIME.**  
> This document records the original Phase 4.0 freeze only. It is **not** the current Grasshopper contract and it is not a backward-compatibility commitment. The current runtime contract is defined by the machine-readable `grasshopper_*_contract_v1.json` / registry files together with the Phase 4.6 and Phase 5.1 specifications. Obsolete Phase-4.0 preset components and slot layouts are not preserved; this development branch has no legacy `.gh` compatibility layer.

# Grasshopper Component Contract Freeze v1

Release: `0.6.0-alpha.71-phase4.0-grasshopper-component-contract-freeze`

**Status: FROZEN**

This document freezes the canonical Grasshopper API above the certified AT2025 calculation core. The Grasshopper project remains a thin adapter: no normative equation, default table, reconciliation profile, carrier allocation or six-state orchestration may be reimplemented in UI code.

## Frozen totals

- canonical components: **52**;
- public workflow components: **33**;
- advanced system components: **14**;
- audit-only components: **5**;
- typed Goo contracts: **43**;
- legacy component GUID reservations: **0**; obsolete pre-Phase-4 components are not supported.

## Palette

| Panel | Components |
|---|---|
| 01 | EAW Project, EAW Location, EAW Use Profile, EAW Model |
| 02 | EAW Zone, EAW Opaque Construction, EAW Window Construction, EAW Fixed Shading, EAW Solar Protection, EAW Opaque Surface, EAW Window, EAW Thermal Bridge, EAW Building |
| 03 | EAW Zone Use, EAW Ventilation, EAW Lighting |
| 04 | EAW Heating System Preset, EAW RLT System Preset, EAW Cooling System Preset, EAW Building Systems |
| 05 | EAW Solar Thermal, EAW Photovoltaic, EAW Battery, EAW CHP / Fuel Cell |
| 06 | EAW Validate Model, EAW Complete Calculation |
| 07 | EAW Scenario Selector, EAW Result Summary, EAW Monthly Results, EAW Carrier Ledger, EAW Compliance, EAW Result Comparison, EAW Export |
| 08 | EAW Interpretation Profile, EAW Source Closure, EAW Validation Case Replay, EAW Identity Check, EAW Evidence Export |

Advanced system components are placed in **04 Systems Advanced** and use `Secondary` exposure. Audit components are also `Secondary` and must show an `AUDIT / VALIDATION ONLY` warning.

## Component contracts

### `eaw.project.metadata` — EAW Project

- GUID: `527da24b-48bb-5084-8fad-fcd82efb02c5`
- Palette: `01 Project`; exposure `Primary`.
- Creates project metadata. The AT2025 normative edition is read-only and internal; Assessment Type is not a public input.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Name | Text | Item | yes | default `EAW Project` |
| 1 | Building Category | Enum `BuildingCategory` | Item | no | default `Automatic` |
| 2 | Description | Text | Item | no | default `` |
| 3 | Project Number | Text | Item | no | default `` |
| 4 | Author | Text | Item | no | default `` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Project | Goo `eaw.gh.project-metadata` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.project.location` — EAW Location

- GUID: `8c74158e-5813-5bd7-bc3e-1333cf7ba874`
- Palette: `01 Project`; exposure `Primary`.
- Resolves Austrian location data. KGNR and municipality are used together to prevent ambiguous cadastral-community selection.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | KGNR | Integer | Item | no | default `0` |
| 1 | Municipality | Text | Item | no | default `` |
| 2 | Place Name | Text | Item | no | default `` |
| 3 | Elevation Override | Number | Item | no | m |
| 4 | Climate Basis | Enum `ClimateBasis` | Item | yes | default `Site` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Location | Goo `eaw.gh.location` | Item |  |
| 1 | Climate Status | Text | Item |  |
| 2 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.project.use-profile` — EAW Use Profile

- GUID: `00089d9d-3cb0-56da-bc2e-670cded692c6`
- Palette: `01 Project`; exposure `Primary`.
- Resolves a normative B 8110-5 use profile. Catalog IDs are extensible strings and are not frozen as a C# enum.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Profile ID | CatalogId | Item | yes | default `WG_1_2` |
| 1 | Profile Source | Enum `ProfileSource` | Item | yes | default `Normative` |
| 2 | Building Category | Enum `BuildingCategory` | Item | no | default `Automatic` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Use Profile | Goo `eaw.gh.use-profile` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.project.model` — EAW Model

- GUID: `41f58211-c0fe-50a9-853e-6498bedf3dcc`
- Palette: `01 Project`; exposure `Primary`.
- Assembles the immutable calculation model without running calculations.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Project | Goo `eaw.gh.project-metadata` | Item | yes |  |
| 1 | Location | Goo `eaw.gh.location` | Item | yes |  |
| 2 | Building | Goo `eaw.gh.building` | Item | yes |  |
| 3 | Systems | Goo `eaw.gh.building-systems` | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Model | Goo `eaw.gh.model` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.zone` — EAW Zone

- GUID: `fe5794e8-9e8c-5957-9f40-f5b1698693a5`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates a zone from Rhino geometry. Gross floor area and conditioned volume are derived internally; Effective Heat Capacity is not a public input.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Geometry | Brep | List | yes |  |
| 1 | Name | Text | Item | yes | default `Zone 1` |
| 2 | Zone Use | Goo `eaw.gh.zone-use` | Item | yes |  |
| 3 | Conditioned | Boolean | Item | yes | default `True` |
| 4 | Heating Active | Boolean | Item | yes | default `True` |
| 5 | Cooling Active | Boolean | Item | yes | default `False` |
| 6 | Thermal Mass Class | Enum `ThermalMassClass` | Item | yes | default `Automatic` |
| 7 | Dwelling Units | Integer | Item | no |  |
| 8 | Conditioned Net Floor Area Override | Number | Item | no | m² |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Zone | Goo `eaw.gh.zone` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.opaque-construction` — EAW Opaque Construction

- GUID: `06abd34e-c0f0-58d8-9599-e4fff91f94b7`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates an opaque construction from typed layers or a declared U-value. Conductance is not exposed as an output.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Name | Text | Item | yes | default `Opaque Construction` |
| 1 | Construction Type | Enum `OpaqueConstructionType` | Item | yes | default `Wall` |
| 2 | Layers | Goo `eaw.gh.material-layer` | List | no |  |
| 3 | U-Value Override | Number | Item | no | W/(m²·K) |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Construction | Goo `eaw.gh.opaque-construction` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.window-construction` — EAW Window Construction

- GUID: `bee7dd61-24eb-5dc9-ac42-65608b436ac4`
- Palette: `02 Geometry`; exposure `Primary`.
- Resolves B 8110 transparent-component defaults or declared product data.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Name | Text | Item | yes | default `Window Construction` |
| 1 | Window Type ID | CatalogId | Item | no | default `B01` |
| 2 | U-Value Override | Number | Item | no | W/(m²·K) |
| 3 | g-Value Override | Number | Item | no | 1 |
| 4 | Effective Glazing Fraction | Number | Item | no | 1; default `0.7` |
| 5 | Visible Transmittance Override | Number | Item | no | 1 |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Construction | Goo `eaw.gh.window-construction` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.fixed-shading` — EAW Fixed Shading

- GUID: `4b37d4b2-07b1-52aa-8642-0304710e789d`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates permanent shading from Tables 12-14 angles or declared validated factors.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Source | Enum `FixedShadingSource` | Item | yes | default `GeometryAngles` |
| 1 | Horizon Angle | Number | Item | no | deg; default `0.0` |
| 2 | Overhang Angle | Number | Item | no | deg; default `0.0` |
| 3 | Side-Fin Angle | Number | Item | no | deg; default `0.0` |
| 4 | Declared Fs,H | Number | Item | no | 1 |
| 5 | Declared Fs,C | Number | Item | no | 1 |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Fixed Shading | Goo `eaw.gh.fixed-shading` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.solar-protection` — EAW Solar Protection

- GUID: `90b6ceb3-2dc9-5c09-8228-0ded93377df5`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates an operable solar-protection definition separately from fixed shading.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Control | Enum `SolarProtectionControl` | Item | yes | default `None` |
| 1 | Type | Enum `SolarProtectionType` | Item | yes | default `None` |
| 2 | Subcategory ID | CatalogId | Item | no | default `None` |
| 3 | Colour | Enum `SolarProtectionColour` | Item | no | default `VeryLight` |
| 4 | Declared gTot | Number | Item | no | 1 |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Solar Protection | Goo `eaw.gh.solar-protection` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.opaque-surface` — EAW Opaque Surface

- GUID: `e22df672-f344-50f1-8569-545362bc56c1`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates an opaque boundary. Area, orientation and tilt are derived from geometry and are not separate outputs.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Surface | Surface | Item | yes |  |
| 1 | Zone | Goo `eaw.gh.zone` | Item | yes |  |
| 2 | Construction | Goo `eaw.gh.opaque-construction` | Item | yes |  |
| 3 | Boundary Type | Enum `BoundaryType` | Item | yes | default `OutdoorAir` |
| 4 | Adjacent Zone | Goo `eaw.gh.zone` | Item | no |  |
| 5 | Surface Colour | CatalogId | Item | no | default `Grey` |
| 6 | Opaque Solar Source | CatalogId | Item | no | default `Automatic` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Opaque Surface | Goo `eaw.gh.opaque-surface` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.window` — EAW Window

- GUID: `b840362e-9b1a-51ef-8a07-d206e2eb627c`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates a transparent boundary with fixed shading and operable solar protection as separate typed inputs.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Surface | Surface | Item | yes |  |
| 1 | Zone | Goo `eaw.gh.zone` | Item | yes |  |
| 2 | Construction | Goo `eaw.gh.window-construction` | Item | yes |  |
| 3 | Boundary Type | Enum `BoundaryType` | Item | yes | default `OutdoorAir` |
| 4 | Fixed Shading | Goo `eaw.gh.fixed-shading` | Item | no |  |
| 5 | Operable Solar Protection | Goo `eaw.gh.solar-protection` | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Window | Goo `eaw.gh.window` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.thermal-bridge` — EAW Thermal Bridge

- GUID: `edeb7e0c-da66-5092-bb95-67ebcfecbb1d`
- Palette: `02 Geometry`; exposure `Primary`.
- Creates a linear or point thermal bridge. A resolved zero contribution is omitted from the building model.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zone | Goo `eaw.gh.zone` | Item | yes |  |
| 1 | Bridge Kind | Enum `ThermalBridgeKind` | Item | yes | default `Linear` |
| 2 | Value Source | Enum `ThermalBridgeValueSource` | Item | yes | default `NormativeTable` |
| 3 | Construction ID | CatalogId | Item | no | default `ParapetTopFloor` |
| 4 | Name | Text | Item | no | default `` |
| 5 | Length | Number | Item | no | m; default `10.0` |
| 6 | Point Count | Integer | Item | no | default `1` |
| 7 | Calculated Value | Number | Item | no | W/(m·K) or W/K |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Thermal Bridge | Goo `eaw.gh.thermal-bridge` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.geometry.building` — EAW Building

- GUID: `00e58afa-264c-5d82-b120-15279d1e0410`
- Palette: `02 Geometry`; exposure `Primary`.
- Assembles zones and envelope elements into a validated building graph.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Opaque Surfaces | Goo `eaw.gh.opaque-surface` | List | yes |  |
| 2 | Windows | Goo `eaw.gh.window` | List | yes |  |
| 3 | Thermal Bridges | Goo `eaw.gh.thermal-bridge` | List | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Building | Goo `eaw.gh.building` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.profile.zone-use` — EAW Zone Use

- GUID: `b7c9d519-5726-576f-92bc-d1bd7ba846c9`
- Palette: `03 Profiles`; exposure `Primary`.
- Binds a use profile to a zone and permits only explicitly classified project-data or validation overrides.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Use Profile | Goo `eaw.gh.use-profile` | Item | yes |  |
| 1 | Override Policy | Enum `ProfileOverridePolicy` | Item | yes | default `NormativeOnly` |
| 2 | Heating Setpoint Override | Number | Item | no | °C |
| 3 | Cooling Setpoint Override | Number | Item | no | °C |
| 4 | Hygienic Air Change Override | Number | Item | no | 1/h |
| 5 | Internal Gains Heating Override | Number | Item | no | W/m² |
| 6 | Internal Gains Cooling Override | Number | Item | no | W/m² |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Zone Use | Goo `eaw.gh.zone-use` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.profile.ventilation` — EAW Ventilation

- GUID: `13b06907-5e5d-5b1f-ae9f-a04f8e73a58f`
- Palette: `03 Profiles`; exposure `Primary`.
- Creates B 8110 ventilation and airtightness inputs. H 5057 RLT equipment is defined separately.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Ventilation Type | Enum `VentilationMode` | Item | yes | default `Natural` |
| 2 | Air Tightness n50 | Number | Item | yes | 1/h; default `1.0` |
| 3 | Mechanical Air Flow | Number | Item | no | m³/h |
| 4 | Heat Recovery Type | Enum `HeatRecoveryType` | Item | yes | default `None` |
| 5 | Declared Heat-Recovery Ratio | Number | Item | no | 1 |
| 6 | Mechanical Volume Fraction | Number | Item | no | 1; default `1.0` |
| 7 | Night Ventilation Available | Boolean | Item | yes | default `False` |
| 8 | Summer Heat-Recovery Bypass | Boolean | Item | yes | default `True` |
| 9 | Ground Heat Exchanger | Enum `GroundHeatExchangerType` | Item | yes | default `None` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Ventilation | Goo `eaw.gh.ventilation` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.profile.lighting` — EAW Lighting

- GUID: `599a7219-ac12-5b22-819d-30ea74fe34bb`
- Palette: `03 Profiles`; exposure `Primary`.
- Creates one H 5059 lighting-equipment share and its B 8110 room-load treatment.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zone | Goo `eaw.gh.zone` | Item | yes |  |
| 1 | Calculation Mode | Enum `LightingCalculationMode` | Item | yes | default `FastTrack` |
| 2 | Area Share | Number | Item | yes | %; default `100.0` |
| 3 | Luminaire Construction ID | CatalogId | Item | yes | default `RasterPrismatic` |
| 4 | Lamp Type ID | CatalogId | Item | yes | default `LedUnspecified` |
| 5 | Occupancy Control ID | CatalogId | Item | yes | default `ManualOnOff` |
| 6 | Constant-Light System ID | CatalogId | Item | yes | default `NonDimmable` |
| 7 | Emergency Lighting | Boolean | Item | yes | default `False` |
| 8 | Specific Connected Power Override | Number | Item | no | W/m² |
| 9 | Declared BelEB | Number | Item | no | kWh/(m²·a) |
| 10 | Room-Load Treatment | Enum `RoomLoadTreatment` | Item | yes | default `Standard` |
| 11 | Exhaust Air Path ID | CatalogId | Item | no | default `CeilingVoid` |
| 12 | Specific Airflow | Number | Item | no | m³/(h·W); default `0.2` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Lighting | Goo `eaw.gh.lighting-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.heating-preset` — EAW Heating System Preset

- GUID: `f38b78f3-fcde-58a7-a9f7-f623eb02ea9c`
- Palette: `04 Systems`; exposure `Primary`.
- Creates a complete H 5056 heating/DHW system from a stable preset catalog.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Preset ID | CatalogId | Item | yes | default `EFH_PELLET_LOW_TEMPERATURE_70_55` |
| 2 | Rated Power Override | Number | Item | no | kW |
| 3 | Carrier Override | Enum `EnergyCarrier` | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Heating System | Goo `eaw.gh.heating-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.rlt-preset` — EAW RLT System Preset

- GUID: `4db427ee-5387-505c-b654-29adf2b95cb7`
- Palette: `04 Systems`; exposure `Primary`.
- Creates a complete H 5057 system from a stable preset catalog.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Preset ID | CatalogId | Item | yes | default `AIR_RENEWAL_DEFAULT` |
| 2 | Supply SFP Override | Number | Item | no | W/(m³/s) |
| 3 | Extract SFP Override | Number | Item | no | W/(m³/s) |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | RLT System | Goo `eaw.gh.rlt-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.cooling-preset` — EAW Cooling System Preset

- GUID: `b2c6012e-ab63-540a-b333-fd9fcc12d3d8`
- Palette: `04 Systems`; exposure `Primary`.
- Creates a complete H 5058 system from a stable preset catalog.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Preset ID | CatalogId | Item | yes | default `AIR_COOLED_ROOM_COMPRESSION` |
| 2 | Rated Capacity Override | Number | Item | no | kW |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Cooling System | Goo `eaw.gh.cooling-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.building-systems` — EAW Building Systems

- GUID: `832df45b-03a9-5704-8b97-d6b6655e04b1`
- Palette: `04 Systems`; exposure `Primary`.
- Assembles all technical systems. Compatibility and duplicate-service checks are fail-closed.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Heating | Goo `eaw.gh.heating-system` | List | no |  |
| 1 | Ventilation | Goo `eaw.gh.ventilation` | List | no |  |
| 2 | RLT | Goo `eaw.gh.rlt-system` | List | no |  |
| 3 | Cooling | Goo `eaw.gh.cooling-system` | List | no |  |
| 4 | Lighting | Goo `eaw.gh.lighting-system` | List | no |  |
| 5 | Solar Thermal | Goo `eaw.gh.solar-thermal-system` | List | no |  |
| 6 | Photovoltaic | Goo `eaw.gh.photovoltaic-system` | List | no |  |
| 7 | Battery | Goo `eaw.gh.battery-system` | List | no |  |
| 8 | CHP / Fuel Cell | Goo `eaw.gh.chp-system` | List | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Systems | Goo `eaw.gh.building-systems` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.renewable.solar-thermal` — EAW Solar Thermal

- GUID: `d16dad9e-e013-531f-81a2-372d20bfbd92`
- Palette: `05 Renewables`; exposure `Primary`.
- Creates a thermal-solar system; monthly yield and heating/DHW allocation remain inside H 5056.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Collector Surfaces | Surface | List | yes |  |
| 1 | Collector Type ID | CatalogId | Item | yes | default `VACUUM_TUBE` |
| 2 | Served Service | Enum `CollectorService` | Item | yes | default `Combined` |
| 3 | Heating System | Goo `eaw.gh.heating-system` | Item | no |  |
| 4 | Horizon Angle | Number | Item | no | deg; default `0.0` |
| 5 | Pipe Length Override | Number | Item | no | m |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Solar Thermal | Goo `eaw.gh.solar-thermal-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.renewable.photovoltaic` — EAW Photovoltaic

- GUID: `1a3c6ac4-d8fa-5a7f-943f-56b05c47eccd`
- Palette: `05 Renewables`; exposure `Primary`.
- Creates a PV system; gross generation, building allocation and export are calculated by the core.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | PV Surfaces | Surface | List | yes |  |
| 1 | Installation Type | Enum `PvInstallationType` | Item | yes | default `Unventilated` |
| 2 | Peak Power Override | Number | Item | no | kWp |
| 3 | Solargebot | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Photovoltaic | Goo `eaw.gh.photovoltaic-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.renewable.battery` — EAW Battery

- GUID: `4d5e1f71-6642-501c-9c26-547c4e382fed`
- Palette: `05 Renewables`; exposure `Primary`.
- Creates a declared battery model. No normative capacity, efficiency or dispatch default is invented.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Usable Capacity | Number | Item | yes | kWh |
| 1 | Charge Efficiency | Number | Item | yes | 1 |
| 2 | Discharge Efficiency | Number | Item | yes | 1 |
| 3 | Maximum Charge Power | Number | Item | yes | kW |
| 4 | Maximum Discharge Power | Number | Item | yes | kW |
| 5 | Dispatch Strategy | Enum `BatteryDispatchStrategy` | Item | yes | default `SelfConsumptionPriority` |
| 6 | Declared Schedule | NumberTree | Item | no | kWh |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Battery | Goo `eaw.gh.battery-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.renewable.chp-fuel-cell` — EAW CHP / Fuel Cell

- GUID: `5faa939b-9c36-5976-b921-d67f794e7184`
- Palette: `05 Renewables`; exposure `Primary`.
- Creates a typed CHP or hydrogen fuel-cell authoring contract. The H 5056-2 Table-58 modulating fuel-cell state remains fail-closed until the missing Table-68 50%-load data are clarified.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Technology | Enum `ChpTechnology` | Item | yes | default `HydrogenFuelCell` |
| 1 | Fuel | Enum `EnergyCarrier` | Item | yes | default `Hydrogen` |
| 2 | Thermal Power | Number | Item | yes | kW |
| 3 | Electrical Power | Number | Item | yes | kW |
| 4 | Backup Generator | Goo `eaw.gh.heat-generator` | Item | no |  |
| 5 | Load Control | Enum `ChpLoadControl` | Item | yes | default `Modulating` |
| 6 | Operating Mode | Enum `ChpOperatingMode` | Item | yes | default `HeatLed` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | CHP System | Goo `eaw.gh.chp-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.calculate.validate-model` — EAW Validate Model

- GUID: `8029d20a-3cf9-5695-9d0d-b968c0f4c219`
- Palette: `06 Calculate`; exposure `Primary`.
- Performs structural, unit, source-closure and system-compatibility validation without running the energy calculation.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Model | Goo `eaw.gh.model` | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Is Valid | Boolean | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |
| 2 | Source Closure | Goo `eaw.gh.source-closure` | Item |  |

### `eaw.calculate.complete` — EAW Complete Calculation

- GUID: `fa3c305d-a701-5479-bcc3-73e5e9c327ce`
- Palette: `06 Calculate`; exposure `Primary`.
- Runs all six normative states asynchronously. Parallelism, policies and reconciliation profiles are internal and not public inputs.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Model | Goo `eaw.gh.model` | Item | yes |  |
| 1 | Run | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Result | Goo `eaw.gh.result` | Item |  |
| 1 | Status | Enum `CalculationStatus` | Item |  |
| 2 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.scenario-selector` — EAW Scenario Selector

- GUID: `dc9362cc-97ca-53fd-bf4a-de618dbb1684`
- Palette: `07 Results`; exposure `Primary`.
- Selects one of the six typed RK/SK states.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Result | Goo `eaw.gh.result` | Item | yes |  |
| 1 | Scenario | Enum `CalculationScenario` | Item | yes | default `Real_SK` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Scenario Result | Goo `eaw.gh.scenario-result` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.summary` — EAW Result Summary

- GUID: `2cb78c58-e931-5536-a882-c3d12c255688`
- Palette: `07 Results`; exposure `Primary`.
- Returns the annual indicator summary for one scenario.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Scenario Result | Goo `eaw.gh.scenario-result` | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Summary | Goo `eaw.gh.result-summary` | Item |  |
| 1 | HWB | Number | Item | kWh/(m²·a) |
| 2 | KB | Number | Item | kWh/(m²·a) |
| 3 | HEB | Number | Item | kWh/(m²·a) |
| 4 | HTEB | Number | Item | kWh/(m²·a) |
| 5 | KEB | Number | Item | kWh/(m²·a) |
| 6 | KTEB | Number | Item | kWh/(m²·a) |
| 7 | BelEB | Number | Item | kWh/(m²·a) |
| 8 | BefEB | Number | Item | kWh/(m²·a) |
| 9 | EEB | Number | Item | kWh/(m²·a) |
| 10 | PEB | Number | Item | kWh/(m²·a) |
| 11 | PEBnr | Number | Item | kWh/(m²·a) |
| 12 | PEBr | Number | Item | kWh/(m²·a) |
| 13 | CO2eq | Number | Item | kg/(m²·a) |
| 14 | PV Export | Number | Item | kWh/(m²·a) |
| 15 | Compliant | Boolean | Item |  |
| 16 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.monthly` — EAW Monthly Results

- GUID: `86c14ed0-2a1b-5b26-a381-255edfa8ffe4`
- Palette: `07 Results`; exposure `Primary`.
- Extracts a typed January-to-December metric series by stable metric catalog ID.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Scenario Result | Goo `eaw.gh.scenario-result` | Item | yes |  |
| 1 | Metric ID | CatalogId | Item | yes | default `HWB` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Monthly Series | Goo `eaw.gh.monthly-series` | Item |  |
| 1 | Values | Number | List |  |
| 2 | Annual | Number | Item |  |
| 3 | Unit | Text | Item |  |
| 4 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.carrier-ledger` — EAW Carrier Ledger

- GUID: `5fd0f8a8-4500-5f14-873c-d99798ef75dc`
- Palette: `07 Results`; exposure `Primary`.
- Returns the carrier- and service-resolved monthly ledger. Environmental heat and on-site electricity yields remain separate physical flows.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Scenario Result | Goo `eaw.gh.scenario-result` | Item | yes |  |
| 1 | Carrier Filter | Enum `EnergyCarrier` | Item | no |  |
| 2 | Service Filter | Enum `EnergyService` | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Carrier Ledger | Goo `eaw.gh.carrier-ledger` | Item |  |
| 1 | Values | NumberTree | Item | kWh |
| 2 | Paths | Text | List |  |
| 3 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.compliance` — EAW Compliance

- GUID: `10f550bb-a365-5c8c-a4eb-085b19e7e03d`
- Palette: `07 Results`; exposure `Primary`.
- Evaluates the applicable residential or non-residential requirement route.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Result | Goo `eaw.gh.result` | Item | yes |  |
| 1 | Requirement Route | Enum `RequirementRoute` | Item | yes | default `Automatic` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Compliance | Goo `eaw.gh.compliance-result` | Item |  |
| 1 | Is Compliant | Boolean | Item |  |
| 2 | Checks | Text | List |  |
| 3 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.comparison` — EAW Result Comparison

- GUID: `207cfa30-da27-524e-9222-0fcf1ebcb9b2`
- Palette: `07 Results`; exposure `Primary`.
- Compares two results with matching normative edition and compatible model fingerprint.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Result A | Goo `eaw.gh.result` | Item | yes |  |
| 1 | Result B | Goo `eaw.gh.result` | Item | yes |  |
| 2 | Scenario | Enum `CalculationScenario` | Item | yes | default `Real_SK` |
| 3 | Scope | Enum `ComparisonScope` | Item | yes | default `Summary` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Comparison | Goo `eaw.gh.comparison-result` | Item |  |
| 1 | Delta Summary | Text | List |  |
| 2 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.result.export` — EAW Export

- GUID: `61b34f69-9138-5c55-995f-84609f03baab`
- Palette: `07 Results`; exposure `Primary`.
- Exports result data. JSON is confined to evidence/export and is not used as an inter-component transport type.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Result | Goo `eaw.gh.result` | Item | yes |  |
| 1 | Format | Enum `ExportFormat` | Item | yes | default `ZipEvidenceBundle` |
| 2 | Path | FilePath | Item | yes |  |
| 3 | Include Evidence | Boolean | Item | yes | default `True` |
| 4 | Run | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Files | FilePath | List |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.audit.interpretation-profile` — EAW Interpretation Profile

- GUID: `9aafca73-3a00-5c78-b9e2-924e29a3b8b0`
- Palette: `08 Audit`; exposure `Secondary`.
- Shows active production and reconciliation profile identifiers. Audit-only component.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Model or Result | Goo `eaw.gh.model` | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Profile IDs | Text | List |  |
| 1 | Reconciliations | Text | List |  |
| 2 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.audit.source-closure` — EAW Source Closure

- GUID: `cefcf435-891a-55bb-a2d8-ae9667dd3894`
- Palette: `08 Audit`; exposure `Secondary`.
- Displays source-exact, reconciled, validation-only and source-open boundaries. Audit-only component.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Model or Result | Goo `eaw.gh.model` | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Source Closure | Goo `eaw.gh.source-closure` | Item |  |
| 1 | Status | Enum `SourceClosureStatus` | Item |  |
| 2 | Open Exceptions | Text | List |  |
| 3 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.audit.validation-replay` — EAW Validation Case Replay

- GUID: `c8154fe8-8d42-5038-bf5f-8258473900ad`
- Palette: `08 Audit`; exposure `Secondary`.
- Runs an isolated validation case. Part2Compatibility cannot be selected in EAW Complete Calculation.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Validation Case ID | CatalogId | Item | yes |  |
| 1 | Profile | Enum `ValidationReplayProfile` | Item | yes | default `Part2Compatibility` |
| 2 | Run | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Replay Result | Goo `eaw.gh.validation-replay-result` | Item |  |
| 1 | Status | Text | Item |  |
| 2 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.audit.identity-check` — EAW Identity Check

- GUID: `1a6bc3e3-137f-5ca5-becb-4195fbbb8c7b`
- Palette: `08 Audit`; exposure `Secondary`.
- Checks monthly and annual energy identities without target fitting.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Result | Goo `eaw.gh.result` | Item | yes |  |
| 1 | Tolerance | Number | Item | yes | kWh; default `1e-09` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Identity Result | Goo `eaw.gh.identity-check-result` | Item |  |
| 1 | Is Valid | Boolean | Item |  |
| 2 | Checks | Text | List |  |
| 3 | Maximum Absolute Residual | Number | Item | kWh |
| 4 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.audit.evidence-export` — EAW Evidence Export

- GUID: `00540b0b-3187-5d3b-8d59-984e457b1800`
- Palette: `08 Audit`; exposure `Secondary`.
- Writes machine-readable audit evidence and hashes. Audit-only component.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Result | Goo `eaw.gh.result` | Item | yes |  |
| 1 | Path | FilePath | Item | yes |  |
| 2 | Include Monthly | Boolean | Item | yes | default `True` |
| 3 | Run | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Files | FilePath | List |  |
| 1 | Manifest SHA-256 | Text | Item |  |
| 2 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.heat-emission` — EAW Heat Emission

- GUID: `d798dd2d-245d-5036-b5f4-553a124096de`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates the H 5056 emission route.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Emitter Type ID | CatalogId | Item | yes |  |
| 2 | Control Type ID | CatalogId | Item | yes |  |
| 3 | Design Supply Temperature | Number | Item | no | °C |
| 4 | Design Return Temperature | Number | Item | no | °C |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Heat Emission | Goo `eaw.gh.heat-emission` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.heating-distribution` — EAW Heating Distribution

- GUID: `fe080fe1-4de8-5ee7-b1c3-485a9eddbcc0`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates the H 5056 heating-distribution route.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Distribution Type ID | CatalogId | Item | yes |  |
| 1 | Location ID | CatalogId | Item | yes |  |
| 2 | Pipe Lengths | Number | List | no | m |
| 3 | Insulation ID | CatalogId | Item | no |  |
| 4 | Fittings Insulated | Boolean | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Heating Distribution | Goo `eaw.gh.heating-distribution` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.heating-storage` — EAW Heating Storage

- GUID: `9826915e-50f5-5476-814a-5f78f558216c`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates the H 5056 heating-storage route.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Storage Type ID | CatalogId | Item | yes |  |
| 1 | Volume | Number | Item | yes | l |
| 2 | Location ID | CatalogId | Item | yes |  |
| 3 | Connections Insulated | Boolean | Item | yes |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Heating Storage | Goo `eaw.gh.heating-storage` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.dhw-system` — EAW DHW System

- GUID: `7a1b3641-ceb8-579c-822e-b19768798480`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Assembles domestic-hot-water emission, distribution, storage and generation.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Distribution | Goo `eaw.gh.heating-distribution` | Item | no |  |
| 2 | Storage | Goo `eaw.gh.heating-storage` | Item | no |  |
| 3 | Generator | Goo `eaw.gh.heat-generator` | Item | yes |  |
| 4 | Circulation | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | DHW System | Goo `eaw.gh.dhw-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.boiler` — EAW Boiler

- GUID: `e34b73e8-0904-562f-89a8-afd3b6126158`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates a boiler generator with typed fuel carrier.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Fuel | Enum `EnergyCarrier` | Item | yes |  |
| 1 | Boiler Type ID | CatalogId | Item | yes |  |
| 2 | Year Class ID | CatalogId | Item | no |  |
| 3 | Rated Power | Number | Item | yes | kW |
| 4 | Combined DHW | Boolean | Item | yes | default `False` |
| 5 | Location ID | CatalogId | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Generator | Goo `eaw.gh.heat-generator` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.heat-pump` — EAW Heat Pump

- GUID: `c9388ba5-18f5-58c6-a93a-ea064f3a1f72`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates a typed heat-pump generator. Table 41 construction period is explicit; unsupported Table 43/45 source families and unresolved bivalent/combined semantics fail closed.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Heat Source | Enum `HeatSource` | Item | yes |  |
| 1 | Heat Sink | Enum `HeatSink` | Item | yes |  |
| 2 | Rated Power | Number | Item | yes | kW |
| 3 | Construction Period | Enum `HeatPumpConstructionPeriod` | Item | yes | exact H 5056-1 Table 41 column |
| 4 | Operating Mode | Enum `HeatPumpOperatingMode` | Item | yes | default `Monovalent` |
| 5 | Bivalence Point | Number | Item | no | °C |
| 6 | Buffer Storage | Goo `eaw.gh.heating-storage` | Item | no |  |
| 7 | DHW Operation | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Generator | Goo `eaw.gh.heat-generator` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.district-heat` — EAW District Heat

- GUID: `ab537570-e002-5014-8883-3b7aade4f817`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates a district-heating heat-exchanger route.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Stage | Enum `DistrictHeatStage` | Item | yes | default `Secondary` |
| 1 | Rated Power | Number | Item | no | kW |
| 2 | Combined DHW | Boolean | Item | yes | default `False` |
| 3 | Network ID | CatalogId | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Generator | Goo `eaw.gh.heat-generator` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.electric-heating` — EAW Electric Heating

- GUID: `6672b2ec-5fde-5f04-82f9-6801e2d7ae65`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates a direct-electric heating or DHW generator.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Type ID | CatalogId | Item | yes |  |
| 1 | Rated Power | Number | Item | no | kW |
| 2 | DHW Included | Boolean | Item | yes | default `False` |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Generator | Goo `eaw.gh.heat-generator` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.bivalent-generator` — EAW Bivalent Generator

- GUID: `dd14f4e5-0703-50dd-b6da-0f18e65e4f60`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates a carrier-resolved bivalent generator.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Primary Generator | Goo `eaw.gh.heat-generator` | Item | yes |  |
| 1 | Secondary Generator | Goo `eaw.gh.heat-generator` | Item | yes |  |
| 2 | Operating Mode | Enum `BivalentOperatingMode` | Item | yes |  |
| 3 | Bivalence Point | Number | Item | yes | °C |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Generator | Goo `eaw.gh.heat-generator` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.heating-system` — EAW Heating System

- GUID: `8096e5c2-f066-5ec8-90be-e8ef073e1601`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Assembles the complete H 5056 chain. Auxiliary energy is calculated internally.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Heat Emission | Goo `eaw.gh.heat-emission` | Item | yes |  |
| 2 | Distribution | Goo `eaw.gh.heating-distribution` | Item | no |  |
| 3 | Storage | Goo `eaw.gh.heating-storage` | Item | no |  |
| 4 | Generator | Goo `eaw.gh.heat-generator` | Item | yes |  |
| 5 | DHW System | Goo `eaw.gh.dhw-system` | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Heating System | Goo `eaw.gh.heating-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.rlt-unit` — EAW RLT Unit

- GUID: `60dd4d5b-390b-54c1-99c7-fd9b75746bf6`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates an advanced H 5057 RLT definition.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | System Kind | Enum `RltSystemKind` | Item | yes |  |
| 2 | Conditioning | Enum `RltConditioning` | Item | yes | default `None` |
| 3 | Design Air Flow | Number | Item | yes | m³/h |
| 4 | Heat Recovery Type | Enum `HeatRecoveryType` | Item | yes | default `None` |
| 5 | Supply SFP | Number | Item | no | W/(m³/s) |
| 6 | Extract SFP | Number | Item | no | W/(m³/s) |
| 7 | Operating Profile ID | CatalogId | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | RLT System | Goo `eaw.gh.rlt-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.cooling-distribution` — EAW Cooling Distribution

- GUID: `1bf47df8-3a47-5390-9ce6-17a2f06f8249`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates H 5058 cooling distribution and pump data.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Distribution Type ID | CatalogId | Item | yes |  |
| 1 | Declared Efficiency Override | Number | Item | no | 1 |
| 2 | Pump Definition ID | CatalogId | Item | no |  |
| 3 | Design Flow | Number | Item | no | m³/h |
| 4 | Design Pressure | Number | Item | no | Pa |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Cooling Distribution | Goo `eaw.gh.cooling-distribution` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.cooling-generator` — EAW Cooling Generator

- GUID: `63be83e0-ff39-5a9d-b7dc-26f797a9ca47`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Creates an H 5058 cooling generator.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Generator Type | Enum `CoolingGeneratorType` | Item | yes |  |
| 1 | Carrier | Enum `EnergyCarrier` | Item | yes | default `Electricity` |
| 2 | Rated Capacity | Number | Item | yes | kW |
| 3 | EER / COP Override | Number | Item | no |  |
| 4 | Rejection System ID | CatalogId | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Cooling Generator | Goo `eaw.gh.cooling-generator` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

### `eaw.system.advanced.cooling-system` — EAW Cooling System

- GUID: `d7564e56-05d9-5be9-ad12-933f45e613fa`
- Palette: `04 Systems Advanced`; exposure `Secondary`.
- Assembles the complete H 5058 route.

**Inputs**

| # | Name | Type | Access | Required | Unit/default |
|---:|---|---|---|---|---|
| 0 | Zones | Goo `eaw.gh.zone` | List | yes |  |
| 1 | Emission Type ID | CatalogId | Item | yes |  |
| 2 | Distribution | Goo `eaw.gh.cooling-distribution` | Item | no |  |
| 3 | Storage | Goo `eaw.gh.heating-storage` | Item | no |  |
| 4 | Generator | Goo `eaw.gh.cooling-generator` | Item | yes |  |
| 5 | RLT Link | Goo `eaw.gh.rlt-system` | Item | no |  |

**Outputs**

| # | Name | Type | Access | Unit |
|---:|---|---|---|---|
| 0 | Cooling System | Goo `eaw.gh.cooling-system` | Item |  |
| 1 | Diagnostics | Goo `eaw.gh.diagnostics` | Item |  |

## Compatibility rules

- Component GUID, contractId, input/output slot order, parameter name, access and semantic type are immutable within major version 1.
- Optional parameters may not become required within major version 1.
- New optional tail parameters require a minor contract version and a contract-regression test.
- JSON, dictionaries and untyped object payloads are forbidden between canonical components.
- Part2Compatibility is audit-only and cannot be exposed by EAW Complete Calculation.
- All geometry is converted from Rhino document units to SI before entering the calculation core.
- No core project may reference RhinoCommon or Grasshopper.

## Clean-development palette policy

The project is still in active development. Obsolete pre-Phase-4 Grasshopper components, GUIDs, adapters and old `.gh` compatibility are intentionally not retained. The canonical Phase 4 component registry is the only supported palette surface. Canonical GUIDs remain stable from the Phase 4.1 runtime onward unless the frozen contract itself is explicitly revised.

## Deferred implementation boundaries

- Phase 4.0 freezes contracts only; canonical component classes, icons, Goo implementations and Rhino runtime tests are Phase 4.1+ work.
- The `eaw.gh.material-layer` reference is reserved for the material-library contract to be frozen in Phase 4.2; until then the opaque construction accepts either core layer DTOs from an adapter or a declared U-value.
- Windows/Rhino 8/Grasshopper loading is not claimed by the Linux contract gate.
