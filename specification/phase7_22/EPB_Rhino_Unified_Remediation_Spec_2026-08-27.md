# EPB Rhino / EAW Calculator — Unified Remediation Specification

**Status:** review / implementation plan  
**Scope:** consolidated architectural, UX, ownership, provenance, calculation-contract and Grasshopper palette comments accumulated during the Phase 7.22 review.  
**Implementation rule:** this document is a remediation specification. It does **not** authorize silent normative assumptions. Where an exact normative mapping is not already source-backed, the implementation must fail closed or request the missing normative source.

---

# 0. Executive decision

The accumulated comments should **not** be implemented as one monolithic code change.

The changes affect:

- geometry and zone ownership;
- use / indoor-condition materialization;
- climate contracts and time resolution;
- construction and material authoring;
- ISO 6946 / ISO 13786 / ISO 52016-1 opaque-element semantics;
- windows, glazing, frames and solar protection;
- thermal bridges;
- lighting;
- calculation model orchestration;
- systems and renewables;
- ISO 52016-3 adaptive-control UI and runtime signal ownership;
- Grasshopper palette organization;
- reporting / provenance.

A single update would create too many simultaneous moving interfaces and make regression localization difficult.

## Recommended implementation strategy

Implement as **six staged closures**, each ending in a build/test/Grasshopper gate. The stages can live on one cumulative development branch, but each stage must be independently testable and packageable.

1. **Stage A — Contract freeze and compatibility scaffold**
2. **Stage B — M2 authoring and physical-input cleanup**
3. **Stage C — EPB Model / Calculate consolidation + final M2 acceptance**
4. **Stage D — Systems and renewable-generation redesign**
5. **Stage E — ISO 52016-3 adaptive-control UX redesign**
6. **Stage F — Palette/report cleanup + cumulative regression + immutable packaging**

The standing project rule remains: **finish and certify M2 before active downstream system-module integration proceeds.**

---

# 1. Cross-cutting architecture principles

These rules recur across almost every comment and should be treated as invariants.

## 1.1 One visible concept = one production component

Do not expose internal DTO/materializer stages as separate Grasshopper components when they represent the same user concept.

Examples:

- `Use Context` + `Indoor Conditions` + `Occupancy Profile` → one production `Indoor Conditions`.
- `Model` + `Resolved Model` → one production `EPB Model`.
- `Thermal Balance` + `Calculate` → one production `Calculate`.
- `Systems` + `Systems Context` → one production `Systems`.
- separate legacy and new thermal-bridge authoring components → one production architecture.

Internal types such as `ResolvedEpbModel`, audit DTOs, raw state bindings and normative helper calculators may remain in code.

## 1.2 Preset/default and custom paths must converge to the same typed contract

Examples:

- `Material Library` and custom `Material Layer` both output the same `MaterialLayer`.
- system preset and manually assembled heating system both produce the same `HeatingSystem`.
- automatic thermal-bridge resolution and thermal-bridge override both produce the same resolved bridge contract.
- catalogue glazing and custom glazing both produce the same resolved glazing contract.

Downstream solvers should not need special branches based on how a user authored the object.

## 1.3 Empty override must mean AUTO, not zero / disabled

Applies especially to:

- thermal bridges;
- construction defaults;
- system subsystem overrides;
- solar-protection overrides;
- glazing overrides.

## 1.4 Geometry-derived quantities must not be manually duplicated

Examples:

- zone net floor area;
- window orientation;
- window glazing fraction when real frame geometry exists;
- thermal-bridge length where analytical junction geometry exists.

## 1.5 Source/provenance belongs in reports, not long Value List labels

Lists should stay readable. The selected object retains:

- source;
- edition;
- table / annex;
- material/preset ID;
- library version;
- revision;
- default / override status.

## 1.6 Do not invent normative mappings

If the source does not define:

- B 8110-5 use → hourly EN 16798 occupancy schedule;
- construction topology → unique ISO 14683 Annex-C detail;
- arbitrary window geometry interpolation between reference tables;
- unsupported AVF pressure/through-flow physics;

then do not silently create one.

## 1.7 Conditional inputs should be genuinely conditional

Inputs that are irrelevant for the selected mode should be hidden/inactive.

Examples:

- Gas Gap / Gas for single glazing;
- Air Path / Specific Airflow unless `ExhaustLuminaire`;
- Passive State unless passive adaptive control;
- advanced pollutant inputs unless the chosen ventilation method requires them.

---

# 2. Climate

## 2.1 Remove duplicated climate components

### Current issue

There are overlapping visible concepts:

- Climate / Location;
- Weather Data;
- External Climate;
- reader/calculator behavior mixed into authoring.

### Target

One visible `Climate` authoring component and one visible `Climate Reader`.

```text
Climate Basis: EPW | Site | Reference
                 ↓
              Climate
                 ↓
            EpbClimate
                 ↓
           Climate Reader
```

### Actions

- delete visible `Weather Data`;
- merge `Location` + `Climate` where ownership overlaps;
- fold old `External Climate` reader/calculator behavior into the sole `Climate Reader`;
- keep legacy adapters internally if needed for old `.gh` files.

## 2.2 Climate basis and temporal resolution

`Climate` must carry explicit temporal resolution.

- Reference/Site normative route: monthly where the source is monthly;
- EPW: native hourly, 8760 or 8784 according to the file/calendar;
- never fabricate hourly normative data by interpolating 12 monthly values.

Conceptual contract:

```text
EpbClimate
{
    Basis
    TemporalResolution
    TimeAxis
    MonthlyData?
    HourlyData?
    Site
    Provenance
}
```

## 2.3 Climate Reader

One reader must support:

### Geometry mode

Input may be:

- Surface;
- Window;
- Boundary.

Orientation is derived automatically.

### Manual mode

If no geometry is supplied:

- Azimuth;
- Tilt.

If both geometry and manual orientation are supplied:

- geometry wins;
- manual orientation is ignored with visible diagnostic;
- expose `Resolved Azimuth` / `Resolved Tilt`.

Selectors depend on native resolution:

- Monthly → Month 1..12;
- Hourly → Month / Day / Hour or Hour Index.

Selectors must not scalarize the underlying climate object.

## 2.4 Remove validation/demo selectors from production UI

Old `NORMATIVE / DEMO_XLS` behavior is validation infrastructure, not a production user choice.

Validation routes stay in tests/internal APIs.

---

# 3. Zone / Building Model

## 3.1 Legacy `Zone` component should leave the production workflow

The current `Zone` duplicates `Zone Generator / BuildingCreator` and mixes geometry with use and physics.

### Remove from public Zone authoring

- `Conditioned`;
- `Heating Active`;
- `Cooling Active`;
- `Dwelling Units`;
- `Net Floor Area`;
- `Thermal Mass Class`.

### Main production path

```text
Geometry
   ↓
Zone Generator
   ↓
Building Model
```

Explicit user-drawn zones must also pass through `Zone Generator`, so they receive:

- stable `ZoneId`;
- storey/building ownership;
- boundaries;
- adjacency;
- openings;
- analytical surfaces;
- floor area;
- volume;
- analytical junctions.

## 3.2 Conditioned vs Cooling

These are different concepts, but neither belongs as a primary boolean in the geometry Zone component.

- indoor-use criteria belong to `Indoor Conditions`;
- installed heating/cooling availability belongs to `Systems`.

## 3.3 Dwelling count

Remove `Dwellings` from Zone.

Do not confuse:

- actual dwelling count;
- normative virtual dwelling count.

Where an Austrian normative module defines a virtual count, calculate it inside that normative owner. Do not store it as a per-zone geometry property.

## 3.4 Net floor area

Remove manual `Net Floor Area`.

The authoritative area is geometry-derived through the BC-01 analytical floor-area closure.

Any later normative conversion of gross/reference/useful area belongs to the relevant normative method.

---

# 4. Use / Indoor Conditions / Occupancy

## 4.1 Merge `Use Context`, `Indoor Conditions`, `Occupancy Profile`

Final production component:

# `Indoor Conditions`

The separate production components `Use Context` and `Occupancy Profile` should disappear or remain only as compatibility/internal contracts.

## 4.2 Full Use Profile list

The first/main selector must be the complete dynamic B 8110-5 / AT2025 use-profile catalogue from the existing service.

Do not use the current truncated generic `Space Type` list as the main authoring taxonomy.

## 4.3 Occupancy schedule ownership

Occupancy / operating profile is part of Indoor Conditions.

For use profiles with a source-backed hourly schedule mapping:

- resolve automatically.

For use profiles without a source-backed mapping:

- preserve the monthly/use definition;
- mark the hourly operating profile unresolved;
- require an explicit supported override if hourly calculation needs it.

Do not invent B 8110-5 → EN 16798 hourly mappings.

## 4.4 No floor-area input

`Indoor Conditions` must be area-independent and reusable.

It should expose/store normalized data such as:

- W/m²;
- person/m² or m²/person;
- ventilation requirement per area/person where prescribed;
- schedules;
- temperature criteria;
- moisture/humidity use properties.

Absolute zone values are materialized after assignment to a zone using geometry.

## 4.5 Advanced overrides

Values currently exposed from approximately `n` through `εv` must move into an `Indoor Conditions Override`.

Conditional visibility must follow the selected method.

Typical advanced values include:

- pollutant generation;
- indoor guideline concentration;
- supply concentration;
- ventilation effectiveness;
- occupancy-density override.

Absolute `n` should not be a normal reusable-definition input.

## 4.6 Preserve moisture metadata

Do not lose use-profile properties needed for future moisture/IAQ work, including humidity classes/excess where available.

---

# 5. Materials and EN ISO 10456 library

The uploaded built-in library already contains:

- categories;
- stable material IDs;
- revisions;
- thermal properties;
- water-vapour diffusion metadata;
- source/provenance;
- visual metadata;
- library/version information.

The library contains EN ISO 10456-derived entries as well as entries with other provenance; those sources must remain distinguishable.

## 5.1 Add `Material Library`

Production component:

```text
Material Library

Type
Material
Thickness

→ Material Layer
```

`Type` filters the dynamic material list.

### `Type`

Human-readable category list generated from library categories.

### `Material`

Dynamic Value List filtered by Type.

### `Thickness`

The only routine user-entered physical layer value.

## 5.2 Same output as custom `Material Layer`

Library and custom routes must converge:

```text
Material Layer ─────┐
                    ├→ Opaque Construction
Material Library ───┘
```

## 5.3 Preserve all material properties

For a library-selected material, retain at least:

- conductivity;
- density;
- specific heat;
- vapour resistance factor;
- dry vapour resistance factor;
- wet vapour resistance factor;
- ranges and notes where present;
- visual metadata;
- source;
- library ID/version;
- material revision.

`null` means not provided. Never coerce it to 0, 1 or infinity.

Do not prematurely choose dry vs wet μ. The future moisture normative owner decides which value applies.

## 5.4 Immutable project snapshot

When a built-in material is used, create a project snapshot retaining:

- `project_snapshot_of`;
- `source_library_version`;
- material revision;
- source/provenance.

This keeps old projects reproducible after library updates.

Built-in entries remain read-only.

---

# 6. Opaque Construction / ISO 6946 / ISO 52016-1 hourly heat capacity

## 6.1 Remove `Type`

`Opaque Construction → Type` is redundant.

Construction role is determined by the connection point in `Construction Set`:

- External Wall;
- Roof;
- Ground;
- Internal;
- etc.

The same physical construction definition may be reusable in different assignment contexts where allowed.

## 6.2 Fix U-only construction rejection

Current contradiction:

- `Opaque Construction` accepts a U-value-only construction;
- `Construction Set` rejects it because it is not layer-based ISO 6946.

This must be replaced with capability-based validation.

A U-only construction may be valid for routes that only require the declared thermal transmittance plus simplified dynamic properties.

## 6.3 Correct meaning of C Class

The relevant class is **EN ISO 52016-1 Table B.14** specific areal heat capacity of opaque elements:

\[
\kappa_{m;op}
\]

This is **not** the Austrian cumulative zone heat capacity.

Keep this separate from Mass Distribution.

Public terminology should be explicit, e.g.:

- `C Class` or `Heat Capacity Class`;
- `Mass Distribution`.

The existing B.14 classes must remain source-backed.

## 6.4 U-only hourly route

For an opaque element without layers, the simplified hourly route can use:

- declared U-value;
- Table-B.14 C Class;
- Mass Distribution.

Do not fabricate detailed physical layers.

## 6.5 Layer-based route

When layers exist:

- λ, ρ, c and thickness are retained;
- ISO 6946 U may be calculated;
- physical dynamic properties may be resolved;
- declared U may override U where contractually allowed while layers remain available for dynamics.

---

# 7. Dynamic Construction / ISO 13786

## 7.1 Remove `ANNEX_C_EFFECTIVE` from normal UI

The production `Dynamic Construction` should expose the full matrix route only.

Remove from the public component:

- Method selector if it exists only to choose `FULL_MATRIX / ANNEX_C_EFFECTIVE`;
- Annex-C-only authoring inputs.

## 7.2 Keep Annex C implementation in code

Do not delete:

- Annex-C equations;
- effective-thickness calculator;
- APIs;
- normative tests;
- validation cases.

It remains available internally / validation / API.

---

# 8. Construction Set / Opaque boundary assignment

## 8.1 Boundary type

Restore full boundary-type availability for manual surface authoring, while BuildingCreator derives topology automatically.

Examples include:

- Outdoor Air;
- Ground;
- Unconditioned Space;
- Adjacent Conditioned Zone;
- Adjacent Building.

## 8.2 Adjacent Zone

For BuildingCreator:

- automatic topology owns `AdjacentZoneId`.

For manual authoring:

- explicit `Adjacent Zone Override` may exist.

Never silently overwrite geometry-derived adjacency.

## 8.3 Remove `Solar Source`

The old `Solar Source` input is not a useful physical authoring property.

Solar absorptance / emissivity belong to physical construction/surface material properties and their provenance.

---

# 9. Thermal bridges

## 9.1 Remove duplicate thermal-bridge components

Do not maintain one legacy component in Geometry and a second independent component in Building Physics.

Thermal bridge geometry/topology belongs to the Building Model; thermal performance resolution belongs to the construction/materialization layer.

## 9.2 Main automatic workflow

```text
Building Model
  contains AnalyticalJunctions
        ↓
Construction Set materializer
        ↓
automatic ISO 14683 resolution
        ↓
resolved thermal bridges
```

No mandatory `Junction` wire should be required in normal workflow.

## 9.3 Construction Set input

`Construction Set` exposes exactly one optional:

```text
Thermal Bridges Override
```

Empty input means AUTO.

Connected overrides replace only matching Target/Junction IDs and do not disable the rest of automatic detection.

## 9.4 One unified override component

Do not create a separate point-thermal-bridge override.

One advanced component supports:

- Linear → ψ;
- Point → χ.

Conceptual internal contract:

```text
ThermalBridgeOverride
{
    TargetId
    Kind = Linear | Point
    Psi?
    Chi?
    Length?
    Count?
    AnnexDetail?
    Method
    Provenance
}
```

## 9.5 Fail closed on ambiguity

If geometry and construction assignment narrow an ISO 14683 family/detail uniquely, resolve automatically.

If multiple valid Annex-C details remain:

- show candidates;
- require selection/override;
- do not guess.

If detailed 2D numerical ψ is required, that belongs to ISO 10211 scope, not a guessed rule.

## 9.6 Visualization

Analytical junctions should be visible in 3D from the same geometry/provenance used for their lengths.

Expose status such as:

- automatic;
- overridden;
- unresolved;
- invalid.

Report:

- Junction ID;
- topology;
- length;
- zones;
- boundaries;
- ISO 14683 family/detail;
- ψ or χ;
- source;
- resolution status.

---

# 10. Windows and glazing

The current `Window Construction` is overloaded because it mixes:

- glazing catalogue;
- glazing thermal physics;
- glazing optical properties;
- frame;
- spacer;
- reference frame fraction;
- solar glazing;
- shutters;
- U-value overrides;
- detailed optical coefficients.

## 10.1 `Glazing Type` becomes the first/main selector

Value List order:

1. `Custom`;
2. `Override`;
3. catalogue entries.

Default selection remains a normal production catalogue entry (e.g. existing B01), not `Custom`.

Catalogue labels should directly show useful values, e.g.:

```text
B01 — ... | Ug=... | g=... | Tv=...
```

Do not include long source text in the item name.

## 10.2 One glazing catalogue owns both thermal and solar values

Remove the separate `Solar Glazing Type` duplication.

A catalogue glazing record should resolve:

- Ug;
- g;
- Tv;

from one source-backed record.

## 10.3 Dynamic `Custom`

Only under `Glazing Type = Custom` expose inputs such as:

- Thermal Glazing;
- Emissivity Group;
- Gas Gap;
- Gas.

For `SINGLE` glazing:

- Gas Gap hidden;
- Gas hidden;
- any other unused parameters hidden.

No UI input may remain visible if the solver ignores it.

## 10.4 Dynamic `Override`

Under `Glazing Type = Override`, expose declared performance fields such as:

- Uw;
- Uf;
- Ug;

according to the final override contract.

Detailed solar/optical coefficients should not overload the main Window Construction component.

## 10.5 `Glazing Optical Override`

Move advanced optical inputs into a dedicated component, including the existing detailed range from τe through ρv back where source-supported.

It may contain:

- g;
- Tv;
- τe front/back;
- ρe front/back;
- τv front/back;
- ρv front/back.

All conservation/applicability checks remain normative.

## 10.6 Frame Family ownership

For a catalogue frame preset:

- frame family is derived from the preset;
- do not expose an independent contradictory selector.

Only custom-frame authoring may expose Frame Family when it is actually needed.

## 10.7 `Af %` 20/30

The current 20/30% values are reference-table nodes, not a universal allowed physical frame-area range.

Do **not** simply replace them with a 0–100 slider under the same lookup logic.

For real geometry:

- derive Ag;
- derive Af;
- derive glazing perimeter \(l_g\);
- derive glazing fraction.

## 10.8 `Fg`

When real geometry exists:

\[
F_g = A_g / A_w
\]

It must not be an independent user input.

Reference/default Fg may exist only as an explicit fallback with provenance.

## 10.9 ψg

Remove ψg from the ordinary Window Construction UI.

However, **do not move it into building thermal bridges**.

Glazing-edge ψg is a window-product property used in Uw. ISO 14683 building junctions are a separate physical ledger.

ψg should remain internal to the window thermal product model or a dedicated advanced window thermal override.

## 10.10 Closed shutter

Remove duplicate closed-shutter authoring from Window Construction where the same physical device is already represented by Solar Protection.

Shutter thermal closed-state effects should be owned by the solar-protection/shutter state model.

---

# 11. Fixed Shading

## 11.1 Do not expose angle-based public authoring

Use physical geometry relative to the window.

## 11.2 Separate small authoring components

Create:

- `Overhang`;
- `Side Fin`;
- `Shading Obstacle`;
- `Shading Geometry`.

Each outputs a typed `FixedShadingElement`.

Then:

```text
Overhang ─────────┐
Side Fin ─────────┤
Shading Obstacle ─┼→ Fixed Shading → Window
Shading Geometry ─┘
```

`Fixed Shading` is a collector.

## 11.3 Local frame

Use a common window local frame:

- X along façade/window;
- Y outward normal;
- Z vertical.

This is required for rotated/sloped/freeform façades.

## 11.4 Preview

Authoring and calculation must use the same physical geometry/provenance.

Preview each shading element and the complete collected assembly.

Do not reconstruct apparently exact geometry from legacy angle-only records.

## 11.5 Normative gate

Exact physical-dimension → shading-angle/factor mapping must be verified against the integrated normative shading source.

If the current standards corpus is insufficient, request the missing Austrian/EPB shading source.

---

# 12. Solar Protection

## 12.1 Remove contradictory `Type + Position`

For preset protection:

- preset owns Position;
- user does not select a separate contradictory Position.

For override:

- Position is explicit.

## 12.2 Simple production component

`Solar Protection` is preset-oriented and should expose only source-closed selections and useful defaults.

## 12.3 Advanced override

A dedicated `Solar Protection Override` contains full manufacturer/product/research values such as:

- position;
- solar transmittance/reflectance front/back;
- visible transmittance/reflectance front/back;
- thermal IR properties;
- emissivities;
- optional declared gTot if the route supports it.

Exact coefficient naming must be checked against the existing ISO 52022 implementation.

## 12.4 Defaults and provenance

Report resolved values and their source/default/override status.

Do not present informative ISO/TR example data as Austrian normative defaults unless the source actually says so.

---

# 13. Lighting

## 13.1 Conditional exhaust-luminaire inputs

`Air Path` and `Specific Airflow` appear only when:

```text
Room Load = ExhaustLuminaire
```

Otherwise hidden/inactive.

## 13.2 Remove Zone from Lighting definition

Lighting equipment properties are reusable definitions and do not belong to one zone.

## 13.3 Remove Area Share from Lighting definition

Area share is an assignment property, not a luminaire property.

Final concept:

```text
Lighting
├─ Calculation Mode
├─ Luminaire
├─ Lamp
├─ Occupancy Control
├─ Constant-Light Control
├─ Emergency Lighting
├─ specific-power override if applicable
├─ Room Load
│   └─ ExhaustLuminaire:
│       ├─ Air Path
│       └─ Specific Airflow
└→ Lighting
```

Assignment/materialization owns:

- ZoneId;
- Area Share.

---

# 14. EPB Model and Calculate

## 14.1 Merge `Model` and `Resolved Model`

Use one production component, preferably named:

# `EPB Model`

This avoids confusion with the geometry-only `Building Model`.

Production workflow:

```text
Building Model
Construction Context
Climate
Indoor Conditions
Systems
        ↓
      EPB Model
```

Internally, a resolved DTO may still exist.

## 14.2 Remove `Ground Audit` input

Ground context is derived internally from:

- Building Model;
- ground contact regions;
- construction/soil context;
- climate;
- indoor/use context.

A standalone Ground Audit may remain as optional inspection/validation, not a required wire.

## 14.3 Remove `qV,zy`

Remove the public interzone airflow input from EPB Model.

Do not arbitrarily relocate it yet. Its final ownership must be analysed separately.

## 14.4 Move EPB Model to `06 Calculate`

It is part of calculation assembly, not authoring physics.

## 14.5 Merge `Thermal Balance` and `Calculate`

Keep one production solver component:

# `Calculate`

```text
EPB Model
    ↓
Calculate
    ↓
Results
```

Thermal balance remains:

- an internal calculation;
- part of typed Results;
- optionally inspectable through a reader/audit component.

Do not expose a second competing production calculation path.

---

# 15. Systems architecture

## 15.1 Remove `Systems Context`

It is an internal collector/materializer that became a user-facing component.

Keep only a clean production:

# `Systems`

## 15.2 Final Systems inputs

The preferred architecture is subsystem-oriented:

```text
Systems

Heating
Cooling
Ventilation
DHW
Solar Thermal        optional
Photovoltaic         optional
```

Each main subsystem input accepts either:

1. a preset reference/list selection; or
2. a manually assembled typed subsystem from `04 Systems Advanced`.

Both resolve to the same canonical type.

Example:

```text
Heating input
=
PresetReference<HeatingSystem>
OR
HeatingSystem
```

No separate `Heating Override` input is needed.

## 15.3 Preset-first but independently replaceable

Each subsystem can independently be:

- preset;
- custom.

Example:

```text
Heating      = preset
Cooling      = custom
Ventilation  = preset
DHW          = preset
```

The surrounding `Systems` component does not change.

## 15.4 Remove EN 16798 requirement fallback from Systems

Ventilation requirement is owned by Indoor Conditions/use.

Systems owns how ventilation is delivered, not the occupancy/use-derived required airflow.

If the requirement is unresolved, fail/diagnose at the appropriate materialization stage. Do not invent a fallback inside Systems.

## 15.5 Carrier ownership

Energy carrier belongs to the generator/system technology.

Do not expose an independent unrestricted `Cooling Carrier` list.

Examples:

- compression cooling → electricity;
- district cooling → district cooling;
- thermal-driven absorption route → carrier choices restricted by the selected technology.

If carrier is uniquely determined, hide the selector.

## 15.6 Explicit Not Installed state

For optional services, use a typed `Not Installed`, not an ambiguous null.

---

# 16. `04 Systems Advanced` palette

Keep one common tab/category but separate visible sub-panels:

- Heating;
- Cooling;
- Ventilation;
- DHW;
- Shared.

Each panel contains the manual building blocks and the subsystem assembler.

Example:

### Heating

- Generator;
- Storage;
- Distribution;
- Emission;
- Controls;
- `Heating` assembler.

### Cooling

Analogous.

### Ventilation

- AHU;
- Fan;
- Heat Recovery;
- Air Distribution;
- Controls;
- `Ventilation` assembler.

### DHW

Analogous.

The main `Systems` component remains outside the advanced toolbox.

---

# 17. Photovoltaic

The current production component has degraded to almost an area selector with hardcoded technology/installation assumptions.

## 17.1 Restore full physical authoring

Final normal component should include:

```text
Photovoltaic

PV Surface / Area
Module Type
Installation
Peak Power Override    optional
```

## 17.2 Module Type

Use the existing source-backed catalogue.

Display short labels with useful performance values.

Do not hardcode one technology in the normal workflow.

## 17.3 Installation

Restore the source-backed installation class including ventilation semantics/performance factor.

Do not expose a contradictory independent `Ventilated` boolean if the normative installation preset already owns that characteristic.

## 17.4 Geometry and orientation

If surfaces are supplied:

- area;
- tilt;
- azimuth

are derived automatically.

If only area is supplied:

- explicit Tilt/Azimuth inputs should appear unless a source-backed reference orientation is intentionally selected.

Do not silently assume horizontal geometry.

## 17.5 Custom

If a Custom module/installation route is supported, expose only the corresponding source-defined override inputs dynamically.

---

# 18. Solar Thermal

## 18.1 Remove `Heating` input

The current Heating connection duplicates service ownership and has no meaningful calculation effect in the present architecture.

`Solar Thermal` already declares its served service:

- DHW;
- Space Heating;
- Combined.

That is the correct ownership mechanism.

## 18.2 Connect Solar Thermal once to Systems

Solar thermal may serve more than one service, so it should be a shared optional system object connected once to `Systems`.

Do not require duplicate connections into heating and DHW.

## 18.3 Collector type audit

The current implementation appears to have degraded/hardcoded part of the collector-type authoring.

Restore only the collector types that are source-closed in the already integrated H 5056 corpus.

If the full catalogue is not certified by the current source implementation, do not expose invented alternatives.

---

# 19. ISO 52016-3 adaptive-control architecture

The current UI exposes too many internal standard/runtime objects.

## 19.1 `State #`

The raw state number is not an understandable physical-product state.

It refers to a reference-control state in the Annex-C control mapping.

Remove raw `State #` from normal workflow.

In validation/advanced mode, rename to:

- `Reference Control State`;

and show descriptive Value List labels rather than bare numbers.

## 19.2 Adaptive Product

Current component should be simplified.

Normal user inputs should be closer to:

```text
Adaptive Product

Element / Window
Product Type
Physical States      optional/custom
Override             optional
```

The following should be automatic or advanced-only:

- primary/secondary axes;
- compatibility matrices;
- raw state numbers;
- extension IDs;
- U/g/τv ownership flags;
- provenance strings.

Product family/catalogue defines valid states and extensions.

## 19.3 Adaptive States

Move the raw mapping component to Advanced/Validation and rename conceptually:

# `Adaptive State Catalog Override`

It should not be required for normal production workflow.

## 19.4 Detailed State

Rename / position as:

# `Detailed State Override`

It is expert low-level multi-node input, not ordinary authoring.

Optional defaults such as surface heat-transfer coefficients must be visible as defaults rather than hidden solver assumptions.

## 19.5 Adaptive Signals

Most current inputs are internal runtime values:

- incident plane irradiance;
- solar height;
- occupancy;
- previous-24h heating need;
- previous-24h cooling need;
- previous-24h operative temperature;
- outdoor-temperature rolling values;
- etc.

Normal users should not connect these.

Signals should be materialized inside the hourly runtime from:

- Climate;
- Indoor Conditions;
- previous ISO 52016-1 state;
- rolling solver history.

Keep the raw signal component only for validation/debugging.

## 19.6 Adaptive Settings / ScenarioId

Current default state is invalid because Annex-C reference control requires ScenarioId.

`ScenarioId` should not be normal user input.

Resolve it from:

- product family;
- control type;
- use/space context;
- heating/cooling context;

only when an actual normative scenario exists.

Do not invent missing scenario combinations.

Advanced scenario override may remain for validation.

## 19.7 Conditional inputs

Examples:

- Passive State only for Passive control;
- TINT thresholds in advanced override;
- Occupant correction in advanced override.

---

# 20. AVF / actively ventilated façade

The current state component mixes authoring with calculated outputs.

## 20.1 Normal AVF authoring

Normal inputs should describe the physical configuration:

- product/detailed state;
- ventilation type;
- natural openings where applicable;
- mechanical airflow where applicable;
- supported physical configuration.

## 20.2 Remove calculated quantities from normal inputs

Values such as:

- resolved qV;
- pressure difference;
- buoyancy result;
- cavity temperature;
- cavity velocity;
- node heat flux;
- zone convective heat flux;
- mechanical-flow resolution status

are solver outputs/internal state, not ordinary user inputs.

## 20.3 Capability gate

The current native AVF bridge does not justify pretending that every wind/hybrid/through-flow configuration is solved.

Supported cases calculate automatically.

Unsupported cases must return explicit unsupported/fail-closed diagnostics.

Keep raw state binding only in Advanced/Validation.

---

# 21. ISO 52016-3 palette grouping

Collect the adaptive-control components more compactly.

Suggested adjacent panels:

## `04 Adaptive`

- Adaptive Product;
- Adaptive Settings;
- Adaptive Control.

## `04 Adaptive Advanced`

- Adaptive Product Override;
- Adaptive State Catalog Override;
- Detailed State Override;
- Explicit Adaptive Control;
- Adaptive Signals — Validation.

## `04 Adaptive AVF`

- Active Facade;
- Active Facade Control;
- Active Facade State Binding — Validation.

Avoid scattering the same workflow across unrelated Building Physics / Controls tabs.

---

# 22. Results / readers / diagnostics conventions

Across the redesigned components:

- avoid generic opaque output names like `Results` where a more specific typed object exists;
- provenance goes to Report/Diagnostics;
- source-derived defaults are visible;
- unresolved conditions are explicit;
- native temporal resolution is retained;
- building and zone aggregation must preserve existing deterministic M2 contracts.

---

# 23. Implementation staging

## Stage A — Contract freeze and compatibility scaffold

### Purpose

Prevent accidental loss of old project readability while removing duplicate production components.

### Work

- inventory all affected GH component GUIDs;
- identify which visible components become deprecated/hidden;
- define compatibility shims;
- freeze new canonical DTO interfaces;
- add static gates so deprecated components cannot re-enter the production palette;
- define migration diagnostics.

### No normative physics changes

This stage changes contracts/visibility only.

### Exit gate

- source builds;
- legacy `.gh` deserialization smoke gate;
- canonical contract tests;
- component-count/palette snapshot.

---

## Stage B — M2 authoring and physical-input cleanup

This stage is the highest priority because it is directly on the M2 path.

### Includes

- Climate consolidation;
- Zone legacy removal / Zone Generator ownership;
- Indoor Conditions merge;
- full dynamic Use Profile list;
- normalized per-area use values;
- Material Library;
- Opaque Construction Type removal;
- U-only + C Class + Mass Distribution support;
- Dynamic Construction public full-matrix-only cleanup;
- Window Construction redesign;
- Fixed Shading redesign;
- Solar Protection redesign;
- Thermal Bridge automatic/override integration;
- Lighting definition/assignment cleanup.

### Why this is one stage

These are all inputs to the zone/building energy-need model. They must stabilize before final M2 certification.

### Exit gate

- mixed-use ownership regression;
- BC-01/BC-02 portable tests;
- ISO 6946 / 13786 / 52016-1 targeted tests;
- window/solar/shading contract tests;
- thermal bridge resolution tests;
- lighting/use materialization tests;
- Grasshopper dynamic input/list tests;
- no duplicate source-of-truth fields;
- Windows/Rhino native gate for geometry-sensitive items.

---

## Stage C — EPB Model / Calculate consolidation and final M2 acceptance

### Includes

- `Model + Resolved Model` → `EPB Model`;
- remove Ground Audit input;
- remove qV,zy public input;
- move EPB Model to `06 Calculate`;
- `Thermal Balance + Calculate` → one `Calculate`;
- thermal balance becomes typed result/reader;
- final result-contract cleanup.

### Exit gate

- complete monthly and hourly zone/building result contract;
- deterministic aggregation;
- simultaneous building peak logic retained;
- mixed-use goldens;
- native Rhino BC-01/BC-02 acceptance;
- full M2 acceptance/certification package.

**Do not begin active downstream systems integration before this gate is passed.**

---

## Stage D — Systems and renewables redesign

### Includes

- remove Systems Context;
- canonical `Systems` collector;
- per-subsystem preset-or-custom union inputs;
- carrier compatibility by generator technology;
- remove EN 16798 requirement fallback;
- `04 Systems Advanced` sub-panels;
- restore PV module/installation authoring;
- remove Solar Thermal Heating input;
- solar thermal / PV shared connection to Systems;
- source-backed collector-type audit.

### Exit gate

- every preset resolves to a canonical subsystem;
- every custom assembler produces the same canonical subsystem type;
- incompatible carrier combinations impossible in UI/materializer;
- preset/custom substitution regression tests;
- PV/Solar Thermal source/provenance tests.

---

## Stage E — ISO 52016-3 adaptive-control UX redesign

### Includes

- simplify Adaptive Product;
- remove raw State # from normal workflow;
- internalize Adaptive Signals;
- automatic ScenarioId resolver;
- Detailed State / State Catalog moved to advanced override;
- AVF physical-definition cleanup;
- unsupported AVF cases fail closed;
- compact palette grouping.

### Exit gate

- Annex-C regression vectors retained;
- Table 7–18/state materialization regressions;
- same-hour Part1↔Part3 feedback gate;
- adaptive automatic/manual/passive control tests;
- AVF supported-case physics gates;
- no normal workflow requires internal runtime signal inputs.

---

## Stage F — Cumulative UI/report cleanup and immutable packaging

### Includes

- final short Value List labels;
- provenance/report harmonization;
- component descriptions/tooltips;
- auto sliders/value lists;
- palette ordering;
- deprecation diagnostics;
- full regression replay;
- deterministic package build;
- fresh-extraction replay;
- Windows/Rhino cold-load gate.

---

# 24. Dependency order

```text
Stage A
  ↓
Stage B
  ↓
Stage C  ← M2 CERTIFICATION GATE
  ↓
Stage D
  ↓
Stage E
  ↓
Stage F
```

Within Stage B:

```text
Zone Generator / Building Model
        ↓
Climate + Indoor Conditions
        ↓
Materials
        ↓
Opaque / Window / Shading / Solar Protection
        ↓
Construction Set
        ↓
Thermal Bridges
        ↓
Lighting assignment
        ↓
M2 materializer
```

Window geometry-aware calculations should be implemented before final window thermal/solar acceptance because they resolve the current Af/Fg inconsistencies.

---

# 25. What must not regress

1. Stable `ZoneId` independent of use assignment.
2. Exact mixed-use ownership and deterministic aggregation.
3. Geometry-derived zone floor area.
4. Analytical opening ownership/source-area closure.
5. Monthly normative climate must remain monthly.
6. EPW native hourly chronology must remain intact.
7. Layer-based ISO 6946 / ISO 13786 physics.
8. Table-B.14 C Class semantics must remain distinct from zone heat capacity.
9. ISO 14683 automatic junction detection must not silently zero unresolved bridges.
10. Window ψg must not be double-counted as a building thermal bridge.
11. Material moisture metadata must survive even while unused by M2.
12. Solar-protection source/default provenance must survive.
13. H 5059 lighting physics must not change merely because authoring/assignment is separated.
14. Annex-C effective dynamic-construction implementation remains available internally.
15. ISO 52016-3 Annex-C/state catalog/regression data remain available.
16. Unsupported AVF physics must not be invented.
17. Internal validation/demo routes must not leak into production selectors.
18. Preset and custom systems must materialize to identical canonical contracts.
19. No downstream component should guess the temporal resolution of climate/results.
20. Final M2 certification remains blocked until the required native Rhino geometry gate passes.

---

# 26. Normative source gaps / gates to watch

No new equations should be created by inference.

Potential additional source needs:

1. **Fixed shading geometry → normative shading factors/angles**  
   If the currently integrated shading source does not fully define the conversion from physical overhang/fin/obstacle geometry, request the relevant Austrian/EPB source before certifying that path.

2. **Full hourly operating schedules for all B 8110-5 Use Profiles**  
   Existing mappings do not justify inventing schedules for every use category. A source defining those schedules/mappings is required for complete automatic hourly coverage.

3. **Arbitrary detailed thermal bridges**  
   ISO 10211 is required for numerical 2D bridge calculation beyond source-backed ISO 14683 catalogue/detail resolution.

4. **Solar Thermal collector-type catalogue**  
   Restore only variants already certified by the integrated H 5056 source/contracts; request additional source if the current code corpus does not contain a complete normative catalogue.

5. **AVF unsupported pressure / hybrid / through-flow cases**  
   Do not synthesize missing façade airflow physics from architectural intuition.

---

# 27. Final recommendation

Do **not** implement this as one giant update.

The safest practical plan is:

- one cumulative development branch;
- six explicit staged closures;
- mandatory regression gate after every stage;
- **Stage C is the M2 certification boundary**;
- only then proceed to system/renewable and adaptive-control redesign.

This keeps the user-facing redesign coherent while retaining the ability to identify exactly which architectural change causes any regression.

