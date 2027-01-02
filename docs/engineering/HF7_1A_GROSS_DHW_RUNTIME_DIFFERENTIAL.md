# HF7.1A — Historical intermediate ledger and gross DHW runtime differential

## Scope and evidence at 400ed8f

This is a non-admission forensic ledger. Do not infer publication equivalence from internal conservation.
The historic report `docs/engineering/H5056_TWO_PIPE_BIVALENT_QUALIFICATION.md` records 0/4 Table 30/36 monthly matches for each of the two temperature modes, despite 1,152 internal arithmetic checks passing with maximum residual 7.28e-12 kWh. The January Table 30 RK HEB residual in the historical shared-geometry mode is 19,078.510 - 18,912.640 = 165.870 kWh.

A source-level audit identified three distinct actors:

1. Published immutable oracle `validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json`: monthly total HEB, not a fully published 13-stage intermediate ledger.
2. Legacy dedicated replay `scripts/AUDIT_WP23_R7H6_E5D5B12F.py`: computes `q=usefulDhw+emission+branch+storage-0.5*(distributionAuxiliary+exchangerAuxiliary)` and passes **net** DHW into the Eq. (3) fixed point.
3. Current authority `H5056TwoPipeEquationAuthority.Part2GrossServiceBalance`: already passes **gross** `usefulDhw+emission+branch+storage` into `Part2Runtime`, and applies the auxiliary Eq. (38) credit only downstream. This authority was already present in the repository's original imported history. Merely rewriting its formula is not a correction.

The B12Y forensic audit explicitly distinguishes `gross-runtime` from net `shared-runtime` modes. Production reachability must be proved independently; the existence of a normative diagnostic API is **not** evidence that ordinary `Calculate` calls it.

## Eq. (3) differential, no target fitting

Let `Qh` be the relevant source-prescribed heating demand, `Qg0` the DHW gross demand excluding the runtime-weighted shared pipes, `A` the Eq. (38) pump credit, `L` the full-time shared-pipe loss and `C=Pcombined*H` the corresponding rated monthly energy. The dedicated legacy assumption yields `r_net=(Qh+Qg0-A)/(C-L)`, whereas the Part-2 gross boundary yields `r_gross=(Qh+Qg0)/(C-L)`. Therefore `delta_r=A/(C-L)`, and `delta_Qshared=L*A/(C-L)`. Both calculations must use **identical** geometry, installed multiplicity, temperature prescription, power and calendar hours. Both fixed points must be physical (0<=r<=1), with no clipping and no implicit source-authority promotion.

The documented January RK DHW ledger is: useful 2555.900; emission 145.467; distribution 1192.826; storage 2669.772; gross 6563.966 kWh; auxiliary credit 870.929 kWh; net inlet 5693.037 kWh. **Important:** distribution 1192.826 contains runtime-weighted shared losses; do not insert the total distribution into `Qg0` and add `L*r` again. The 870.929 kWh credit is not itself the final-H EB delta. The legacy 165.870 kWh January residual is **not predicted** to close without the rest of the staged differential.

## Required executable ledger

For Tables 30 and 36, RK/SK and all months, reconstruct four columns for each identity, month and stage: `published` (or `unavailable`), `legacy dedicated`, `gross-authority diagnostic`, `ordinary Calculate`; report all independent differences against published where available and paired deltas against legacy. Include (01) useful heat demands, (02) one-time common pipe geometry, (03) thermal authority and temperature, (04) gross DHW components, (05) Eq.3 numerator/denominator/fraction/hours, (06) each pipe loss, (07) storage, (08) pump electricity and hours, (09) conditioned recovery posting, (10) thermal utilization, (11) individual generator inlets, (12) heat exchanger, (13) HEB and auxiliaries. Preserve source/quantity units, input hashes, executable mode, and per-stage first divergence. All quantities absent from the printed source must be marked `unavailable`, never assigned the legacy value.

## Admission gates

- First execute one **A/B** case with exactly the same legacy inputs and only `net` versus `gross` for Eq.3. Independently validate the analytic `delta_r` and `delta_Qshared`, then reconcile the monthly HEB; do not force equality with 165.870.
- Trace a real ordinary-Calculate path for configurations 18/24 through the production materializer and determine whether it uses the source-exact Eq.3 operator, Annex C, or a different common-pipe approximation. Do not mix the Annex C temperature prescription with Part-2 runtime merely to match the worked example.
- Use source-backed quantity ownership for Eq. 38 and the heating-period Eq. 23 recovery; do not double-post the same auxiliary credit. Do not aggregate full-time losses without scaling physical power by the same multiplicity.
- Retain all historical 220 equivalent identities and exact monthly assertions; no oracle or receipt values injected into production; no waiver, clipping, target-derived coefficients or silent numerical drift. Do not promote 18/24 Actual/Reference until the 12-month vectors and physical requirements pass.
- Re-run the existing B12F/B12Y modes and ordinary 264-state campaign in CI. Store machine-readable evidence with first-divergence ranking. The present source-level assessment is **HOLD** pending actual execution.

This document is a current-branch investigation record; it is not a completed numerical correction or claim of 264-state validation.
