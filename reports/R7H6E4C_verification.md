# WP-23 R7H6 E4C — verification

Parent: E4B3. Production admission HOLD. .NET 8.0.423 Linux x64 headless.

## Method

Sparse assembly retains original ordered additions and all nonzero coefficients; signed zeros are normalized. Sparse LU preserves natural node order, partial pivoting and first-index tie breaks inside each actual connected component. No numerical coefficient dropping. Independent zero-RHS components have exactly zero solution. The factorization is reused only when the sparse coefficient keys and raw bits match. Each nonzero RHS solve is independently checked for scaled rowwise backward error (1e-11 with unit floor), while the existing hourly first-law gate remains 1e-3 J.

All eight matched physical fixtures were compiled independently against frozen E4B3 and E4C DLLs. Dense reference cap was explicitly raised for benchmark only. One warmup followed by three repetitions (five in 4-zone case). Each reported median covers full matrix/thermostat simulation of indicated hours, no plant/AHU/export.

| Case | Nodes | Hours | Dense s | Sparse s | Speedup | Dense alloc MiB | Sparse alloc MiB | Residual J | SHA-256 parity |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| chain_128_static | 1659 | 24 | 1.917984 | 0.117666 | 16.300 | 103.063 | 24.277 | 8.21352005e-05 | Exact |
| chain_12_changing | 151 | 168 | 0.120450 | 0.156704 | 0.769 | 31.043 | 32.480 | 2.6775524e-06 | Exact |
| chain_4_static | 47 | 168 | 0.012528 | 0.021016 | 0.596 | 2.625 | 2.701 | 3.92086804e-07 | Exact |
| grid_24_hot | 382 | 168 | 0.718658 | 0.345801 | 2.078 | 164.036 | 168.368 | 1.52438879e-05 | Exact |
| grid_24_static | 382 | 168 | 0.198421 | 0.177659 | 1.117 | 17.556 | 15.748 | 1.08331442e-05 | Exact |
| grid_48_changing | 794 | 48 | 1.620394 | 0.637196 | 2.543 | 199.538 | 160.691 | 3.68356705e-05 | Exact |
| grid_64_static | 1072 | 48 | 0.620256 | 0.182632 | 3.396 | 47.356 | 27.303 | 3.71336937e-05 | Exact |
| pairs_64_static | 672 | 48 | 0.232936 | 0.066794 | 3.487 | 22.684 | 11.647 | 2.62260437e-05 | Exact |

## Larger sparse automatic-selection cases

| Graph | Zones | Nodes | Walls | Hours | Median s | Peak working set MiB | Residual J |
|---|---:|---:|---:|---:|---:|---:|---:|
| chain | 256 | 3323 | 255 | 24 | 0.234929 | 96.902 | 0.000548958778 |
| grid | 128 | 2189 | 233 | 168 | 0.393385 | 150.496 | 0.000122308731 |
| grid | 200 | 3455 | 371 | 24 | 0.427598 | 103.441 | 0.000349089503 |
| pairs | 256 | 2688 | 128 | 24 | 0.192462 | 91.750 | 0.000165611506 |

Legacy default dense 192-node HOLD and scalable 4096-node resource HOLD both reproduced. The latter held a 5225-node case before matrix allocation. The fill ceiling is implemented but not separately stress-qualified.

## Direct factor probes

Nine RHS comparisons (bitwise except signed zero) pass, including pivot swaps, fill, pivot ties and interleaved independent blocks. Singular matrix, nonfinite coefficient/RHS and cancellation all correctly reject. Inherited topology assertions 457/457 PASS. Release compilation 0 warnings and 0 errors.

## Annual integrated physical qualification

Annual comparisons use the retained E4B3 accepted export evidence, not fresh matched timing baselines. Normal candidate heating uses dense; qualification-only forced selector adaptive and storage/AHU use sparse (verified in exclusive phase profile).

| Case | Selector | Accepted hours | Purchased electricity kWh | Thermal residual J | Factorizations | Export parity | Seconds (single run) |
|---|---|---:|---:|---:|---:|---|---:|
| heating | default | 9504 | 288.290881633 | 3.58559191e-07 | 2557 | 15/15 byte-identical | 8.387791 |
| e2b-envelope | forced | 9504 | 1017.866533912 | 3.72063369e-07 | 7345 | 15/15 byte-identical | 13.832186 |
| e2b-buffer-coil | forced | 9504 | 1521.046004989 | 2.44937837e-07 | 8776 | 15/15 byte-identical | 46.842659 |

### Scope and holds

- Production admission HOLD; Linux headless only.
- Full-year native path forced-sparse qualification uses a one-line selector-only build variant, not the distributed binary.
- Large networks are thermal/thermostat only, not annual integrated plant/AHU tests.
- Natural-order sparse LU with exact independent-component blocks only; connected-block Schur condensation/fill reduction not implemented.
- Dense zone response matrix remains quadratic.
- 4096 nodes / 512 zones / 2 million assembly and factor entries are provisional resource ceilings, not universal qualification.
- Row residual check and 1e-3 J energy gate retained; no automatic fallback or tolerance relaxation.
- No full 22-case campaign, monolithic build, Rhino/Windows or high-fill stress qualification.

See comparison JSON for exact hashes and all individual measurements.
