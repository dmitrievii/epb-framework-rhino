# Phase 4.6 — System Preset & Universal Unpack Contract

Release: `0.6.0-alpha.77-phase4.6-system-presets-universal-unpack`

## 1. Purpose

Phase 4.6 introduces a compact Level-2 workflow between raw building authoring and detailed system construction. The goal is rapid comparison of complete source-registered technical-system configurations without exposing engineering override parameters, while keeping every generated object compatible with the detailed typed core contracts.

## 2. `EAW System Presets`

### Inputs

| Slot | Name | Type | Access | Required | Default |
|---:|---|---|---|---|---|
| 0 | Zones | `EawZone` | List | yes | — |
| 1 | Heating Preset ID | CatalogId | Item | yes | `AUTO_STANDARD` |
| 2 | Cooling Preset ID | CatalogId | Item | yes | `NONE` |
| 3 | Ventilation Preset ID | CatalogId | Item | yes | `NATURAL` |

### Outputs

| Slot | Name | Type | Access |
|---:|---|---|---|
| 0 | Systems | `EawBuildingSystems` | Item |
| 1 | Diagnostics | `EawDiagnostics` | Item |

### Contract rules

- No COP/EER/capacity/storage/pipe/pump/fan/bivalence engineering override inputs are permitted.
- DHW is resolved by the selected H 5056 heating preset.
- LED lighting is automatically created for every served zone through the H 5059 FastTrack typed route.
- Thermal bridges use the simplified B 8110 production policy rather than explicit bridge objects.
- Detailed user-authored values require the Phase 4.3 advanced components and `EAW Building Systems`.
- Unsupported/source-open routes fail visibly; no generic efficiency fallback is invented.

### Heating selector

`AUTO_STANDARD` resolves a category-compatible district-heating source-registered route:

- NWG → `NwgDistrictHeating60_35`;
- MFH/WG_10_PLUS → `MfhDistrictHeating`;
- other residential → `EfhDistrictHeating70_55`.

`NONE` disables H 5056 heating-system materialization. Other values are resolved only if registered by the H 5056 preset catalog.

### Cooling selector

Supported simplified identifiers include:

- `NONE`;
- `AIR_COOLED_ROOM_COMPRESSION`;
- `WATER_COOLED_CENTRAL_COMPRESSION`;
- `RLT_PLUS_FANCOIL_COMPRESSION`;
- `ABSORPTION_ACTIVATED_SLAB`;
- `DISTRICT_COOLING` (source-open network route when required inputs are not normatively closed).

`PASSIVE` is rejected until a source-closed H 5058 final-energy route exists.

The fixed 200 kW nominal capacity used by source-registered comparison presets is an explicitly declared Phase 4.6 authoring default, not a universal normative design value.

### Ventilation/RLT selector

Supported simplified identifiers include:

- `NATURAL`;
- `MECHANICAL_AIR_RENEWAL` / `AIR_RENEWAL_DEFAULT`;
- `PROCESS_HEATING`;
- `PROCESS_HEATING_HUMIDIFICATION_COOLING`;
- `VARIABLE_VOLUME_HUMIDIFICATION_COOLING`.

The component automatically creates the B 8110 ventilation definition and, where selected, a typed H 5057 RLT definition. Preset `n50=1.0 1/h` is an authoring default and is explicitly disclosed.

## 3. `EAW Unpack`

### Inputs

| Slot | Name | Type | Access | Required |
|---:|---|---|---|---|
| 0 | Data | Any typed EAW Goo | Item | yes |
| 1 | Key | Text | Item | no |

### Outputs

| Slot | Name | Type | Access |
|---:|---|---|---|
| 0 | Names | Text | List |
| 1 | Children | typed EAW Goo | List |
| 2 | Selected | typed EAW Goo | Item |
| 3 | Selected Name | Text | Item |
| 4 | Info | Text | List |
| 5 | Diagnostics | `EawDiagnostics` | Item |

### Behavior

- Data accepts all 43 Phase 4.6 typed Goo contracts.
- Deconstruction is one level per component instance.
- `Children` preserves typed values; no JSON, dictionary or untyped domain-object transport is introduced.
- `Key` matching is case-insensitive. `Cooling` selects the first child whose canonical name is `Cooling`/`Cooling[0]`.
- Objects with no dedicated deconstruction mapping use typed reflection fallback for direct EAW contract values and lists.
- Primitive metadata and assumptions are returned in `Info` rather than converted to fake child objects.

The output slot layout is stable. It intentionally does not mutate output parameters according to the incoming type, avoiding broken Grasshopper wires after type changes or document reopen.

## 4. Report/evidence requirement

Preset information must be visible through normal result/report exports, not a separate UI component. When a preset manifest exists, report/evidence data includes:

- authoring mode;
- heating/DHW preset ID;
- cooling preset ID;
- ventilation/RLT preset ID;
- lighting technology;
- thermal-bridge calculation method;
- user-overrides flag;
- declared default assumptions/source notes.

## 5. Clean-development policy

Phase 4.6 provides no backward compatibility for removed development components. Old component IDs/GUIDs, adapters, migration layers and obsolete `.gh` compatibility are out of scope by design.
