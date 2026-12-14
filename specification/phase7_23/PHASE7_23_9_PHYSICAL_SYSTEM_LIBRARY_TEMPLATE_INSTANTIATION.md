# Phase 7.23.9 — Physical System Library & Template Instantiation

## Contract

A Stage-D preset is an immutable authoring template, not the physical system instance itself.
Stage G exposes a `PhysicalSystemLibrary` on `EawZoneAssignmentPlan` with:

- immutable built-in templates (`BuiltIn`, read-only);
- project-owned physical system instances (`ProjectSystems`);
- per-service template provenance and canonical node IDs;
- explicit instance state (`Template`, `Modified`, `Custom`, `Incomplete`).

The numerical authority remains the 7.23.6–7.23.8 canonical-to-H505x adapter. 7.23.9 does not reconstruct H505x numerical payload from UI labels.

## Initial template sources

The built-in catalog is generated from the existing Stage-D AT2025 Heating/Cooling/Ventilation preset catalogs plus canonical `NOT_INSTALLED` templates. Existing preset IDs are preserved as capability identities.

## Project instances

Every non-default Zone Manager System Set materializes as a project physical-system instance. Sparse `INHERIT` services do not fabricate physical equipment. Preset selections retain the template ID; custom selections are explicitly marked custom. Canonical node IDs are linked when resolution is available.

## UI

The active system binding displays its template origin (`AT2025 / <preset>` or canonical absence) separately from the resolved physical layer. Thus a preset is no longer presented as an opaque terminal result.

## Deferred intentionally

Cross-project User Library persistence and arbitrary subsystem parameter editing require typed provider authoring contracts. They are not faked in 7.23.9; unsupported combinations remain capability-gated/fail-closed.

## Cold-load census

7.23.9 adds seven source-defined physical-system-library/runtime contract types. The cumulative strict monolithic census is therefore **1896 source-defined types** (2974 raw assembly types with the compiler used for the release gate). The frozen 7.23.8 snapshot remains unchanged; 7.23.9 owns a new cumulative snapshot.
