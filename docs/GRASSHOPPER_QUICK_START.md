# IVANCALC EAW — Grasshopper quick start (Phase 6.7 independent PV workflow)

## Build and load

1. Close Rhino/Grasshopper before replacing an existing EAW GHA.
2. Run `build.bat` from the package root.
3. Confirm the build finishes with `SUCCESS` and writes the monolithic GHA to `dist`.
4. Install/copy that GHA into the Grasshopper Libraries folder and start Rhino 8 / Grasshopper.

## Fast start: geometry-first workflow

1. Drop **Create Workflow** from `EAW > 00 Workflow`.
2. Switch `Create` from `False` to `True`.
3. The component creates the standard 13-component geometry-first graph:
   `Location / Use Profile -> Zone Generator -> Building Physics Preset -> System Presets -> Model -> Complete Calculation -> Energy Charts / Energy 3D Viewer -> Scenario Selector -> Result Summary / Compliance`, with an independent `Photovoltaic -> System Presets` branch.
4. Supply one or more closed building Breps to **Zone Generator**, or explicit zone Breps, or use Hybrid mode.
5. **Zone Use** is no longer required in the standard chain; **Building Physics Preset** materializes normative use data directly from **Use Profile** unless the Advanced override component is deliberately inserted.
6. In **Building Physics Preset**, choose an OIB envelope preset. Optional project/product changes are supplied through the separate **Physics Override** component. klimaaktiv 2026.1 is not exposed as a duplicate element-U preset; it is a whole-building quality/compliance target and must be evaluated downstream.
7. Connect the generated `Zones` to **System Presets** and generated `Building` to **Model**. `Create Workflow` wires these automatically.
8. Select physical systems explicitly. No heating technology is guessed automatically.
9. In **Photovoltaic**, either enter active PV module area in m² or connect PV surfaces. Numeric area is treated as horizontal; connected surfaces supply their own area, tilt and azimuth. Area = 0 disables PV.
10. Set `Run` on **Complete Calculation** only when the model is ready. Use **Energy Charts** to inspect the stacked monthly balance; independent PV generation is plotted below zero.

The generated Location includes a visible Schladming / 750 m example. Replace it with the actual project location before calculation.

## Zone semantics

- Every generated surface retains a stable `ZoneId`.
- Roof loss belongs only to the zone owning an external roof boundary.
- Ground/foundation loss belongs only to the zone owning the ground boundary.
- Windows remain owned by their generated zone.
- Same-regime adjacent zones form internal interfaces and are excluded from external transmission.
- Adjacent zones with different conditioning regimes/setpoints fail closed because the current production kernel has no source-closed explicit inter-zone heat-flow term.
- Mixed residential/non-residential broad categories must follow the existing OIB/category calculation rules; Phase 6.3 does not silently collapse them into one category.

## Building-physics preset semantics

- OIB 6:2025 values are maximum permitted U-values, not recommended assemblies.
- Renovation method 2 uses a 24% undercut of the 4.5.1 values.
- klimaaktiv 2026.1 is **not** an element-U preset. The envelope authoring list contains only source-backed OIB element limits; klimaaktiv is reserved for downstream whole-building compliance/quality evaluation.
- **Physics Override / Glazing Type** selects the ÖNORM B 8110-6-1 Table 15 glazing typology. The typology supplies `Ug`, `g` and `Tv`; `Ug` is glazing transmittance and is not silently substituted for whole-window `Uw`. `Uw` remains an explicit whole-window/product override or the OIB envelope limit when no product value is supplied.
- Ground correction is depth-resolved with B 8110 Table 6; ground walls are split at 1.5 m below terrain where required.

## Public authoring rules

- Component display names do not repeat the `EAW` prefix; the plugin category already provides that context.
- Optional `Name` fields are auto-generated when omitted.
- The 43 typed EAW `Parameter` classes remain internal infrastructure and are hidden from the palette.
- Value Lists contain human-readable production choices, not H 5056-2 EFH/MFH validation fixture identifiers.
- Optional project/product values override the corresponding normative default only when connected.
- Validation-only modes and declared validation outputs are not exposed by production components.

## Source-backed automatic resources

- **Window Construction** (manual/advanced authoring): B 8110-6-1 Table 15 glazing defaults plus H05 modifiers. The UI/report distinguishes glazing `Ug` from whole-window `Uw`; product/declaration data override only the corresponding quantity.
- **Solar Protection**: exact Table 21 internal-protection combinations are resolved automatically at the Window because `g_tot` depends on glazing. Routes not source-closed by the selected public dimensions require declared/product data and fail visibly rather than inventing a value.
- **Ventilation**: heat-recovery type and installation period resolve B 8110-6-1 Table 7/9 temperature/moisture efficiencies; ground heat exchanger selection resolves Table 8/10 heating/cooling temperature-change ratios.
- **Material Layer**: creates typed layer data for opaque construction authoring/evidence. The current public opaque-construction route still requires a calculated/declared U-value; it does not silently invent surface-resistance assumptions.
- **Thermal Bridge**: accepts calculated/declared signed ψ or χ directly. The unresolved `NormativeTable` selector is no longer shown.

## Explicit fail-closed boundaries

The current Phase 6.2 public Opaque Surface materializer exposes only `OutdoorAir` in its standard Value List. Non-outdoor opaque boundaries require a dedicated B 8110 temperature-correction materializer and fail visibly if forced through the current contract; the previous silent neutral factor `1.0` is no longer accepted as production behavior.

Solar Thermal keeps the currently source-registered vacuum-tube route internally, but the misleading one-item collector-type selector is removed until a general source-backed collector catalogue is closed.

## Phase 6.7 — independent photovoltaic generation

- Standard default: monocrystalline silicon, roof-mounted / moderately ventilated modules.
- `PV Area` is active module area; the default slider is 0..10000 m² and 0 disables PV. Numeric area is evaluated as a horizontal PV plane.
- `PV Surfaces` accepts one or more actual surfaces; area, tilt and azimuth are geometry-derived and their irradiation is evaluated separately. Do not connect Area and Surfaces simultaneously.
- The default authoring route uses ηPVM = 0.150 and fPVA = 0.80; derived peak power is reported but is not a user input in Standard mode.
- Independent PV does not invent a legal SolG/Komp/Opt partition. Physical gross generation, self-consumption, technical export, grid import and operational CO₂ after PV are reported separately from the normative H 5050 legal PV-credit indicators.
- Self-consumption and self-sufficiency are monthly-balance indicators at the current EAW timestep; they are not an hourly load-matching simulation.

## Phase 6.4 — 3D energy visualization

The standard `Create Workflow` now places `Energy Charts` and `Energy 3D Viewer` automatically.

For a manually assembled workflow connect:

- `Complete Calculation / Result` -> `Energy 3D Viewer / Result`
- `Zone Generator / Zones` -> `Energy 3D Viewer / Zone Geometry`
- `Zone Generator / Zone IDs` -> `Energy 3D Viewer / Zone IDs`
- `Zone Generator / Surface Geometry` -> `Energy 3D Viewer / Surface Geometry`
- `Zone Generator / Surface IDs` -> `Energy 3D Viewer / Surface IDs`

Use `Display Mode = Building` for the aggregate of all calculation zones, `Display Mode = Zone` for spatial zone demand/gain/loss maps and `Display Mode = Surface` for metrics that are genuinely surface-resolved. Unsupported surface metrics are not offered by the standard metric selector.


## Zone Generator performance / solar geometry

- The EAW thermal model is materialized from stable topology plus exact `GrossArea`, `OpeningArea` and `NetOpaqueArea`; thermal area closure does not depend on Rhino successfully subtracting window Breps from a wall Brep.
- Exact `SolarTargets` net geometry is lazy. It is generated only when the `SolarTargets` output is actually connected or `PreviewMode = SolarTargets`. The normal EAW workflow therefore avoids hundreds of unnecessary window/opaque Brep subtraction operations.
- `AdjacentZone` / `AdjacentBuilding` boundaries remain in BuildingCreator topology but are not inserted into the external thermal envelope. Different zone setpoints remain fail-closed until a source-backed inter-zone heat-flow route is implemented.
