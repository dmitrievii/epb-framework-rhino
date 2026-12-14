# WP-23 R7H6 E4C2 — experimental verification

Parent E4C. .NET SDK 8.0.423 Linux x64. Production admission HOLD. Native selection unchanged.

## Method

Construction interiors eliminated first, with deterministic constrained minimum degree, no interior pivot swap (reject if unsafe), no coefficient dropping; retained nodes pivoted. Full original state reconstructed and row-wise backward error checked using unchanged E4C rule. Component-local thermostat responses require every room-facing surface to belong to its air node component, otherwise full response storage. Energy residual is compensated sum of per-node energy increments minus external/generated input. Existing 0.001 J first-law acceptance gate unchanged. Original dense and natural sparse paths unchanged.

Both benchmark modes use the same final E4C2 compiled ISO52016 assembly; natural mode follows inherited E4C implementation. No independently rebuilt E4C binary in this fresh timing campaign. One warmup and three repetitions, median times, actual thermal matrix/thermostat only; no full plant or annual integrated condensed qualification. Paired numerical checks use diagnostic thresholds of 1e-8 K, 1e-6 W, 1e-3 J for stored/external energy differences, unchanged 1e-3 J residual acceptance individually, and exact matching for other numeric fields. These comparison thresholds were specified for this qualification by the assistant, not new solver convergence tolerances.

| Case | Nodes | Hours | Natural s | Condensed s | Speedup | Natural allocation MiB | Condensed allocation MiB | Natural residual J | Condensed residual J |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| chain_4 | 47 | 168 | 0.016395 | 0.017184 | 0.954 | 2.701 | 2.992 | 3.92086804e-07 | 1.25288352e-07 |
| grid_24 | 382 | 168 | 0.368652 | 0.124730 | 2.956 | 168.369 | 125.957 | 1.52438879e-05 | 7.45582867e-07 |
| grid_48 | 794 | 48 | 0.619206 | 0.262402 | 2.360 | 160.691 | 101.180 | 3.68356705e-05 | 9.78152002e-07 |
| pairs_64 | 672 | 48 | 0.066284 | 0.067899 | 0.976 | 11.648 | 10.904 | 2.62260437e-05 | 1.23722702e-06 |
| chain_128 | 1659 | 24 | 0.125656 | 0.119375 | 1.053 | 24.277 | 32.829 | 8.21352005e-05 | 5.37247865e-06 |
| grid_200 | 3455 | 24 | 0.483166 | 0.284088 | 1.701 | 91.792 | 89.060 | 0.000349089503 | 6.38490633e-06 |
| chain_256 | 3323 | 24 | 0.244452 | 0.264719 | 0.923 | 70.646 | 100.743 | 0.000548958778 | 1.14012949e-05 |

457/457 inherited assertions; 7/7 matched physical thermal fixtures; 456021 numeric values compared. Direct factor probe: nine inherited natural/dense comparisons; known full-state Schur solution, unsafe interior pivot and cancellation pass.

## Limitations and decisions

- Experimental API only: native selection unchanged. No production admission.
- No new maximum node count or annual large-building integrated proof.
- Numerical rather than bitwise parity; full exported annual fingerprints not tested.
- Reordering can regress simple chains and increase allocations; no universal promotion.
- Factor fill count improvement not quantified; symbolic ordering rebuilt after numeric matrix changes; high-fill stress guard not separately qualified.
- Thermostat sensitivities remain quadratic inside a connected component; RHS solutions sequential.
- Compensated increments reduce cancellation but watt-input summation remains existing arithmetic.
- No full 22-case annual campaign, monolithic compile or Rhino/Windows qualification.
- Fresh benchmark compares two modes in the same compiled candidate, not separately built E4C baseline.

See comparison JSON and evidence for individual measured repetitions, raw result JSON, probe and regression logs.
