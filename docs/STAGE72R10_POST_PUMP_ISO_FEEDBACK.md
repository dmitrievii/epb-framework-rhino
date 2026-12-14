# Stage 7.2R10 — Executed post-pump ISO 52016 thermal feedback

Date: 2026-11-01. Base: Stage 7.2R9 exact Full Source ZIP.

## Purpose and physical ownership

This is a **partial research/implementation release**, not Austrian H5050 normative closure. There is ONE effective EN 15316 + ÖNORM H 505x physics chain. The R10 seam attaches real in-room pipe heat and pump motor heat from the existing R9 thermal circuits to the actual ISO 52016 zone matrix as **system** sensible heat. It does not apply terminal power twice, assign generator fuel to heating/DHW fractions, add pump electricity to room gains, or post an additional H5050 row.

The circuit row source is `Stage72R9NativeHourlyCircuitGenerator.Output.Plans` and the verified source of pump electricity is R7 → R6. R10's operation is entirely downstream and non-additive. Source heat in a cooling circuit is signed negative only at the conditioned zone boundary; positive pump motor heat adds to the conditioned room if and only if its explicit physical destination is that zone.

For a one-hour ISO interval, the source heat injected into a distribution zone is:

`Q_system,zone [kWh] = sign(service) * Q_pipe-to-zone [kWh] + Q_pump-motor-to-zone [kWh]`

`P_convective [W] = 1000 Q_system,zone * f_convective`,
`P_radiant [W] = 1000 Q_system,zone * (1 - f_convective)`.

`f_convective` is **not guessed**, and needs explicit physical authoring `ZONE_MANAGER:...`. `sign(cooling)=-1`, `sign(heating/DHW)=+1`. The terminal heating/cooling delivery remains owned by the native ISO terminal system, not added to AdditionalSystem* gains. DHW hot-water draw is not treated as room terminal sensible heat.

## Implemented modules

- `src/IVANCALC.Eaw.Orchestration/Stage72R10PostPumpIsoFeedback.cs`: year-wide zone projection, exact attribution, no double system energy injection, strict axis/zone split requirements, executed-hour reconciliation.
- `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage72R10PostPumpIsoExecutionRuntime.cs`: materialize R10 system heat in `AdditionalSystemConvectiveHeatWatts` and `AdditionalSystemRadiantHeatWatts`, respecting 744 warmup hours when applicable, call **actual** `EawIso52016HourlyExecutor.ExecuteWithTrace` and read its delivered `Hourly.SignedLoadWatts`, and reject any mismatch between the rerun and original R9 physical circuit terminal delivery.
- `src/IVANCALC.Eaw.Orchestration/Stage72R9NativeHourlyCircuitGenerator.cs`: prevent fake ISO receipts supplied directly on source years; an asserted string with `ISO52016:POST_PUMP_FEEDBACK:` is NOT evidence of an actual rerun. The only admitted R10 path obtains numeric deliveries after an actual executor run.
- `tests/IVANCALC.Eaw.Stage72R10.PostPumpIsoFeedback.Tests`: year-wide numeric, sign, DHW, missing data, double-entry safeguards.
- `tests/IVANCALC.Eaw.Stage72R10.LiveIsoExecution.Tests`: real annual ISO matrix execution with explicit 1W distribution heat after warmup, two runs for exact comparison, and a deliberately mismatched terminal power case that must fail.

## Requirements and HOLD

R10 does **not** autonomously derive the original thermal circuit plan. This must come from the genuine hourly emission, distribution and storage solver. In addition, `Stage72R10PostPumpIsoExecutionRuntime.Execute` is an **explicit callable API**, not yet wired into the ordinary one-click production Calculate for both SITE and REFERENCE. It requires the full year materialization, complete source-backed terminal capacities for every zone, and authored convective/radiant zone fractions. Existing nonzero additional system gains must first be reconciled with a unique physical owner, otherwise R10 blocks the run.

Most importantly, R10 uses a one-shot second pass and checks the temperature/load consequences. If injection changes physical thermal demand so that the previously dispatched hourly circuit delivery no longer matches the ISO rerun, it rejects the result. A truly *coupled* simulation must iterate **ISO 52016 ↔ emitted/dispatch heat ↔ hydraulics** to convergence, honoring causal hourly zone state and using one canonical device/source ledger. A single accepted rerun fixture is not proof of that production coupling.

National H5056/H5058/H5050 automatic source-device component identities, generator/storage allocation, all other electrical auxiliaries, and real Windows Rhino 8 runtime remain HOLD.

## Audit / test requirements

- Full 8760/8784 annual axis, with warmup aligned, no fabricated hours.
- `P.Audit` numeric ISO cross-zone consistency when actual rerun succeeds.
- No H5050 posting in the feedback method.
- One physical PumpId and one physical electricity source, unchanged from R7/R6.
- R10 unit tests and live ISO test, plus regression R9…R2 and .NET8 Grasshopper strict-stub build/cold-load.
- Native Rhino 8 on Windows has NOT been tested.
