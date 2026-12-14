# Phase 5.2 normative/runtime contract — Base Chain, Storage & Distribution

Release: `0.6.0-alpha.80-phase5.2-h5056-base-chain-storage-distribution`

## Scope

This contract applies only to H 5056-1 Annex D, Eq. (66)–(72), Tables 25–34, the shared Table-10/27 insulation domain, and the authoring contracts necessary to reach those calculations.

## Annex D

Production precedence is: explicit actual dwelling count → project dwelling count → virtual `BGF/125 m²` if the actual count is unavailable and virtual resolution is enabled. Catalog equipment multiplicity identifies decentralized topology only; it is not an implicit production value of `n`.

For `n != 1`, the complete nonlinear monthly route is evaluated on the exact mean unit and all extensive outputs are aggregated by `n`. Non-integer virtual `n` is legal in the contract.

## Heating distribution

- Eq. (66) uses heating days × daily heating operating hours.
- Eq. (67) materializes conditioned distribution, riser and branch terms.
- Eq. (68) materializes unconditioned distribution and riser terms.
- Tables 25–28 are represented by typed physical values; explicit pipe lengths override only the Table-26 default lengths.
- The current-edition equal-diameter row remains 0.20 W/(m·K). The pre-2025 0.24 row is only selected by an explicitly pre-2025 input; it is never chosen to fit Part-2 targets.

## Heating storage

Eq. (71) is evaluated as the sum of the normalized daily test-loss term and the connection-loss term, multiplied by Eq. (72) temperature difference, heating days and 24 h/day. Table 29 controls the daily test loss; Table 30 the default volume; Tables 31/32 connection losses; Table 33 mean storage temperature; Table 34 the 45 K test temperature difference.

No BGF-derived storage-volume proxy and no declared annual heating-storage loss are accepted by the canonical detailed authoring path.

## Source conflicts

Annex C and H 5056-2 §5.2.17 remain distinct policies. Ordinary production cannot execute the Part-2 two-pipe algorithm. Table-47 heating-storage temperature remains blocked pending authoritative clarification. Pump-recovery and partial-month semantics remain outside the source-clear repair surface.

## Validation boundary

Phase 5.2 must pass independent discriminators for Tables 25–34, Eq. (66)–(72), Annex-D actual and virtual counts, and profile separation. H 5056-2 numerical acceptance remains 0/113 in this phase by design.
