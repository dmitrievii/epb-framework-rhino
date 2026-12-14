# IVANCALC.Epb.Iso13786 — Phase 7.5

Country-neutral EN ISO 13786:2017 / ISO 13786:2017 corrected 2018-03 owner for EPB M2-9 (building dynamics / thermal mass).

Implemented scope:
- Formulae (1)–(26), full 1D complex transfer-matrix route;
- ISO 6946 hand-off for Rsi/Rse/Ra and U0;
- dynamic material inputs λ, ρ, c with provenance;
- Annex C Formulae (C.1)–(C.5), Table C.1 and Annex-B effective-thickness policy;
- reversed construction matrix/report capability;
- explicit fail-closed boundary for non-plane/major-thermal-bridge periodic numerical models;
- `ISO13786-SRC-001`: Formula (26) literal `arg(Z12)` retained separately from ISO/TR 52019-2 Annex-I periodic-transmittance time-shift semantics based on `Y12=-1/Z12`.

Not in scope:
- ISO 10211 finite-element/finite-difference solver;
- automatic replacement of AT2025/B 8110 thermal-mass classes;
- hourly AT2025 engine. `T=1 h` is a property-calculation period, not a building simulation timestep.
