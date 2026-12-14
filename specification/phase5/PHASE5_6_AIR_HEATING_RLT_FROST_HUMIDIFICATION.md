# Phase 5.6 — Air Heating, RLT, Frost Protection & Humidification

Release candidate: `0.6.0-alpha.84-phase5.6-h5056-air-heating-rlt-frost-humidification`.

## Scope

- H 5057 → H 5056 §11 handoff and H 5057 Eq. (104).
- H 5056 Eq. (178)–(189) air-heating losses/supply and Eq. (26) recoverable losses.
- H 5056 Eq. (190)–(196) frost-preheater numerical surface.
- H 5056 Eq. (258)–(260), Tables 61/62 humidification energy and carrier identity.
- H 5050 carrier-resolved handoff for humidification.
- Canonical Grasshopper RLT authoring surface.

## Fail-closed boundaries

- Direct/combined air-heating Qcorr allocation remains blocked (`EAW-H5056-AIR-028`).
- Central mixed-air/recirculation remains blocked (`EAW-H5056-AIR-029`).
- Automatic frost runtime/duration derivation is prohibited; explicit runtime or temperature-duration bins are required (`EAW-H5056-AIR-030`).
- District-steam humidification is source-exact in H 5056 but remains downstream-blocked in H 5050 until an authoritative district-steam conversion-factor mapping exists (`EAW-H5050-HUM-STEAM-CARRIER`).
- Source-open H 5057 values may not enter H 5056 (`EAW-H5057-XSTD-015`).

No H 5056-2 output vector is used as a production input or target-fitting oracle.
