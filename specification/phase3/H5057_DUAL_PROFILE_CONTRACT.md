# H5057 dual execution profiles — Phase 3.1

## ReconciledProduction

- Profile ID: `AT2025-H5057-ReconciledProduction-v1`
- Production eligible: **yes**
- Published-generator snapshot: **prohibited**
- Claim: source-grounded H5057-1 execution with explicit Part1/Part2 reconciliations.
- Numerical boundary: V1/V3 are hard regression guards; V2/V4 remain fail-visible where H5057-2 encodes hidden generator states not derivable from published Part-1 inputs.

Resolved decisions retained:

- `AT25-H57-003` — cooling-sign discriminator;
- `AT25-H57-007` — V2 KVS full-month/no-night building-balance topology;
- `AT25-H57-009` — V4 independent 73% heat / 50% moisture mapped to the H5057 Table-4 effective process axis `0.81`.

Open decisions retained:

- `AT25-H57-008` — V2 hidden cooling state near `0.4948215`;
- `AT25-H57-010` — V4 hidden building-cooling identity near `0.6290475`;
- `AT25-H57-011` — V4 uncapped Eq.(23) process-load generator state.

## Part2Compatibility

- Profile ID: `AT2025-H5057-Part2Compatibility-v1`
- Production eligible: **no**
- Validation-only: **yes**
- Purpose: exact replay of the published H5057-2 generator snapshot while the provenance questions remain unresolved.
- Generic H5057-1 claim: **none**.

The profile is blocked by code in a generic production context. Its payload is isolated under `validation/H5057_2_2025/profiles/` and is cryptographically tied to the corrected local H5057-2 target corpus.

## Formal gate

- Variants: `4/4`
- Monthly cells: `672/672`
- Tolerance: `0.011 kWh`
- Maximum absolute delta: `0 kWh`

This gate proves compatibility with the published result vectors only. It does not convert target-derived states into production equations.
