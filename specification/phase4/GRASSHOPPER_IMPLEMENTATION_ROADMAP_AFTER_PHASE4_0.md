# Grasshopper implementation roadmap after Phase 4.0

The canonical component, parameter and serialization contracts are frozen. The clean-development policy explicitly excludes obsolete components, compatibility adapters, reserved legacy GUIDs and support for old `.gh` definitions.

## Phase 4.1 — Clean runtime foundation — implemented in alpha.72

- 43 typed Goo classes and 43 typed Param classes;
- `GH_IO_CHUNK_V1` persistence header and contract fingerprint checks;
- 52 canonical component class shells with frozen canonical GUIDs and exact slot metadata;
- 44 UI enums with fixed ordinal values;
- zero legacy components, zero legacy GUID reservations and zero migration adapters;
- H 5058 components placed under `04 Systems` / `04 Systems Advanced`, not ventilation;
- compile-time Grasshopper API-stub gate on Linux;
- B 8110 cooling-service hotfix and H 5050 fail-closed completion guard;
- actual Rhino 8 / Grasshopper loading remains a separate Windows gate.

## Phase 4.2 — Project, geometry and profile adapters — implemented in alpha.73

- Rhino document-unit to SI conversion;
- project, location, use-profile, zone, construction, shading, envelope and building components;
- model fingerprinting for geometry and project data;
- material-layer library contract and construction validation;
- geometry-envelope completeness diagnostics.

## Phase 4.3 — Technical systems and renewables — implemented in alpha.74

- public presets and advanced H 5056/H 5057/H 5058 builders;
- heating emission, distribution, storage, generator and DHW authoring;
- independent H 5058 cooling authoring with optional typed RLT link;
- solar thermal, PV, declared battery and CHP/fuel-cell components;
- typed compatibility checks and source-closure propagation.

## Phase 4.4 — Calculation and results — implemented in alpha.75

- task-capable `EAW Complete Calculation`;
- cancellation, cache, progress and deterministic model fingerprint;
- six-scenario result container, summary, monthly results, carrier ledger and compliance;
- fail-closed result completeness when required technical-system branches are absent.

## Phase 4.5 — Audit and evidence runtime — implemented in alpha.76

- interpretation/source-closure/validation replay/identity/evidence components;
- audit-specific evidence bundle with per-file SHA-256 manifest;
- all 52 canonical Grasshopper components now have functional runtime implementations;
- validation replay remains isolated from production and preserves strict Part-2 boundaries without target fitting;
- real Windows/Rhino 8/Grasshopper load, instantiate, save/reopen and sample-definition certification remains an explicit external platform gate and is not claimed by the Linux/stub gate.
