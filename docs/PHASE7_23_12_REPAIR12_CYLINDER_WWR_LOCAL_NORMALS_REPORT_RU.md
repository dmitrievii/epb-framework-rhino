# Phase 7.23.12 Repair12 — Curved WWR / local-normal resolution

Baseline: complete source ZIP Repair11 Unified Systems Parameter Editor; no GH GUID changes.

## Reproduced code defect
`BuildingCreatorSettings.OrientationBandCount` previously returned `OrientationValues.Count`, and the same value was used for mesh-cell orientation classification and curved-window authoring. Hence one WWR input generated a single 360-degree angular band. A full cylindrical facade's horizontal normals sum to approximately zero over this band, forcing unstable fallback orientation during window authoring. Providing 2–4 identical inputs merely changed internal geometry discretization.

## Repair
- Retain `OrientationBandCount` as the public **authoring** count (1..72), preserving original input semantics.
- Introduce `ComputationalBandCount` with a minimum of 24 azimuth segments and an integer multiple of the authoring count, maximum 72. For 1/2/3/4 input counts the same 24 local sectors are used, each 15 degrees wide.
- Introduce `AuthoringBandForComputationalBand()` mapping computational azimuth to the *nearest authoring direction*, including north wrap. Explicit uneven directional WWR ratios are preserved.
- Introduce `ComputationalOrientationValues()`; in WWR, each local sector receives the authored WWR. In GFR, normalized shares are distributed across the local sector count.
- Replace the coarse authored band count in `BuildingCreatorEngine` for orientation profiling, cached wall masks, window allocations, surface-element directional ownership and snapshot normalization.
- Invalidate GH topology and result caches (`...CYLINDER_FIX1`); cache key records both authored and computational band counts.
- Emit `BC_WWR_ZONE_SUMMARY` for each zone, including authored sector count, local sector count, allocated automatic glazing area and actual analytical area.
- Emit `BC_WINDOW_ZONE_ALLOCATION_MISMATCH` as an error if generated analytical area differs from the allocated amount beyond max(0.01 m², 0.01% of allocated area). This deliberately prevents apparently valid calculation output for inconsistent curved masks.
- When openings exist, **do not expose the uncut gross opaque host** as a net-opaque `SolarTarget`; emit `BC_SOLAR_OPAQUE_RESIDUAL_GEOMETRY_DEFERRED`. Analytical opaque area remains included in thermal calculations. The precise geometrical solar target for the opaque residual requires future trim-aware subtraction; it is not silently fabricated.

## Tests performed
- `tests/repair12_cylinder_wwr_local_normals_static_gate.py`: **119/119 PASS**, verifies source contract, scalar-vs-repeated WWR/GFR field equivalence at 0.58/0.73/0.99/1.0, input direction mapping for 1..72, cache invalidation, fail-closed solar geometry behavior.
- `tests/repair11_unified_systems_static_gate.py`: **37/37 PASS**.
- C# runtime regression cases also added in `tests/IVANCALC.Eaw.BuildingCreator.WindowSemantics.Tests/Program.cs` but **NOT EXECUTED**; .NET SDK is unavailable in this execution environment.
- ZIP CRC and byte-count checked after packaging.
- Windows Rhino 8 native build, RhinoCommon curved geometry runtime, 15-storey cylindrical numerical heating-load comparison and compiled GH cold-load still **PENDING**. No full numerical closure is claimed.

## Rhino acceptance checks
1. Restart Grasshopper / rebuild plugin to invalidate the previous binary/mesh caches.
2. Create a 15-storey closed cylinder; set WWR=0.58,0.73,0.99,1.00 with 1 input, then with 2,3,4 **identical** values.
3. Compare `BC_WWR_ZONE_SUMMARY`, `A_window`, `A_opaque`, cardinal orientation areas and zone heating results. For homogeneous central floors no material difference should arise from the cardinality of identical input parameters.
4. Repeat with solar OFF to isolate the thermal-area route, and solar ON for orientation/shading. If zone-to-zone differences remain, inspect `BC_WINDOW_ZONE_ALLOCATION_MISMATCH`, preview support and all `BC_SOLAR_OPAQUE_RESIDUAL_GEOMETRY_DEFERRED` warnings.
5. Confirm curved-window faceted preview is not mistaken for authoritative analytical coverage. Exact smooth curved visual modules are separate from this numerical bug fix.

## Known limitations
- Computational 24-band discretization is a deterministic approximation, not exact integration over continuous facade normal distribution.
- The full exact geometry of the net opaque solar receiver remains deferred on walls with windows. Skipping a false receiver is safer than using the full gross wall, but its solar gains are not recovered by this patch alone.
- StageC's downstream average azimuth path may still lose high-order sub-sector information. This release corrects BuildingCreator's band-level ownership but does not claim end-to-end annual solar validation.
- 24 small curved sectors increase window authoring/geometry computation versus one 360-degree band.
