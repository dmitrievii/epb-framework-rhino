# EPB Rhino Stage 6B.6 cold-load census hotfix (2026-10-30)

## Reproduced failure

Native Windows build successfully compiled the monolithic stub assembly, but stopped at the `--cold-load` validation gate because the newest selected frozen census was the older EN 15316-2 Stage4C snapshot: 2,036 expected source-defined types versus 2,167 actual.

An independent Linux .NET SDK 8.0.423 strict-stub compilation and reflection produced **3,614 total CLR types, 2,167 source-defined types**, exactly matching the Windows .NET 11 RC log.

## Change

- Added new immutable Stage 6B.6 census `phase7_23_12_en15316_4_2_stage6b6_epw_rose_monolithic_component_snapshot.json`; historical Stage 4C census stays unchanged.
- Frozen the complete source-defined type-name inventory with SHA-256 `ffbfeb7cba8a005d9487198c725d60e49ab620b9c8ad9b441012c5742dbc572b` to detect equal-count substitutions.
- Preserved all 133 concrete GH component identities and existing GUID, hidden/palette, PriorityLoad and no-external-assembly tests.
- Added opt-in diagnostic `EAW_DUMP_SOURCE_TYPES=1` for source-type listing.
- No physics, H5056/H5050, EPW Construction Rose, or native GHA calculation sources changed.

## Validation caveat

.NET 8 strict-stub cold-load and Phase6B6 regressions are separate from running the compiled .gha inside Windows Rhino 8. Native Rhino 8 verification remains necessary.
