# REF7U — coupled building/storage thermal boundary

Status: PARTIAL PASS, technical comparison only. The production scenario materializer remains unchanged. This is a new entry point within the existing Stage6C7 physical operator, not a separate thermal solver.

## Implemented

`RunCoupledBuildingStorage` takes an independently established, climate-specific monthly building and downstream service boundary and a frozen hourly physical storage plan. The transfer and base gains must already be weighted by fH; recoverable terms must exclude the shared tank. Hourly heating/DHW values are used as profile weights, not as the monthly authority. No provisional carrier records are permitted. Reuse H5056 Eq. (17)–(21), (74), (38), with zero tank storage loss and solar offset at the downstream outlet because both are included in the physical tank. A single physical recovery term is counted in the heating-side gain sum; this does not assert normative allocation of mixed tank losses to H or DHW.

Replay the entire year from the identical initial state, iterating the measured monthly recoverable storage loss. Convergence requires both recovery and required service duty residuals <= 1e-6 kWh/month by default, maximum 40 iterations. These are engineering numerical controls; neither is an explicitly prescribed normative tolerance. Final service delivery must satisfy each requested monthly duty and the physical operator must conserve energy. The method fails closed for lack of convergence, inconsistent ownership/calendar, missing positive-duty hourly shape, unmet service, or pre-existing carrier posting. The result is a thermal comparison, not a national carrier settlement.

## Qualification

Two Method B synthetic 8760-hour years (separate forcing labelled REFERENCE/SITE) with 1000 L tank, 4 m2 collector, two non-solar generators and explicit 50% recoverable fraction: 78 checks each; two passes per year. Method A stratified tank with actual temperature-dependent losses and explicit 30% recoverable fraction: 52 checks including zero-recovery and unmet service controls; four passes for coupled case. 208 new assertions; 70,080 committed calculation steps for the three converged coupled cases, excluding control and negative tests. The 50%/30% recovery fractions and hourly demand shape are test inputs, not default normative assumptions. All test climates are synthetic, not actual B8110-5 RK/SK weather.

## Still open

- Materialize the independent monthly boundary from a real H5056 building scenario rather than from explicitly authored test inputs; verify the heating-period authority and recoverable ownership of the mixed tank, including H5050 effects on demand and cooling.
- Obtain generator-specific heating/DHW charging duty and temperature/time states from physically authored dispatch. Mixed tank withdrawals alone do not establish which generator supplied which service. Do not infer this via a 60/40 or other proportional allocation.
- Connect the converged thermal trajectory to national generator conversion and final H5050 posting (including auxiliary energy, generation loss recovery and the full energy/service boundary). Current result deliberately cannot authorize posting, and existing REF7T recovery guards are retained.
- Determine independent solar Zul reference materialization; no new OIB interpretation, copied results or artificial zero solar offset is introduced.
- Independent AP/GEQ and real Rhino/GHA execution are not performed in REF7U.

Normative source reviewed: original OENORM H 5056-1:2025-10-15 section 6.3, equations (17)–(21); the existing Eq. (74)/(38) operator is reused with explicitly changed downstream boundary. No new normative coefficients were introduced.

Reproduce: `bash scripts/VERIFY_REF7U.sh /absolute/path/to/output` with .NET 8 SDK and Linux Grasshopper stubs.
