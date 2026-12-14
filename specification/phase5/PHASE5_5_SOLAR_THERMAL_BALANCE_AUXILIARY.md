# Phase 5.5 — H 5056 solar thermal balance and auxiliary contract

Release candidate: `0.6.0-alpha.83-phase5.5-h5056-solar-thermal-balance-auxiliary`.

## Scope

Phase 5.5 repairs the H 5056-2 Table-49 solar-thermal example without using Table-50 targets to choose production equations or input bindings.

### Accepted implementation repairs

- `AUD-H5056-019`: materialize a typed Section-13 auxiliary row for the solar-thermal/wood-chip preset and execute H 5056-1 Eq. (257), Tables 59–60.
- `AUD-H5056-021`: remove the phantom DHW storage and materialize the heating load-balancing storage.
- `PH50-H5056-001`: materialize recoverable collector-pipe losses inside the heated envelope through Eq. (25) and propagate them into the heating balance.
- `PH55-H5056-001`: correct the Eq. (173) collector-pipe runtime weighting to the printed `I_S/I_S,ges` horizontal-global irradiation ratio; S45 remains the collector-plane input of Eq. (176)/(177).
- `AUD-TEST-H5056-005`: add an immutable Table-50 validation-only fixture and a strict REAL_REFERENCE/REAL_SITE compatibility runner. Final all-vector certification remains Phase 5.10.

### Source-open / reconciliation boundaries

- `AUD-H5056-022`: H 5056-1 gives an aggregate heating-period solar cap but no monthly curtailment allocation. Proportional monthly scaling is retained only under `AT2025-H5056-SOLAR-20PCT-HEATING-PERIOD-PROPORTIONAL-RECONCILIATION-v1`; it cannot be promoted to source-exact.
- `AT25-REQ-13`: H 5056-2 Table 49 does not provide a dedicated collector-pipe insulation/emission row. The 0.20 W/(m K) value is retained only under a named source-open reconciliation.
- `NAQ-H5056-015`: applicability of the additional Table-32 solar-register storage connection pair is not printed. The source-registered heating storage uses the explicit base insulated connections only and remains `SourceTranscribed=false`.
- `AUD-H5056-023`: Table-50 site-climate numbering conflict is indexed by semantic case (`REAL_REFERENCE`, `MAX_REFERENCE`, `REAL_SITE`), never by inventing a Fall 4 row.
- `AUD-H5056-008`: combined biomass shared-feed allocation remains the Phase-5.3 source gap.

### Rejected finding

`AUD-H5056-020` is **not** implemented as originally proposed. Phase-5.0 rebaseline rejected the target-driven S45 substitution on normative grounds. The printed symbols distinguish monthly global irradiation `I_S` from oriented-surface irradiation `I_S,ON,j`; Eq. (257) therefore remains bound to the horizontal-global `I_S/I_S,ges` series. S45 is used by the collector-yield equations, not by Eq. (257).

## Claim boundary

Phase 5.5 can certify source/static integration and independent equation identities. It cannot certify strict H 5056-2 Table-50 numerical compatibility unless the dedicated compatibility runner actually passes. A Table-50 mismatch must be reported as evidence; it is not permission to change the irradiation plane, storage topology, collector-pipe row or monthly cap allocation to minimize residuals.
