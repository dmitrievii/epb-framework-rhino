# WP-23 R7H6 E4E3D2 — Predictive local liquid-surface phase change

**Partial physical candidate; production HOLD.** Source-locked E4E3D parent. Final focused .NET 8 release build (ISO, BuildingIntegration, Grasshopper stubs and harness) zero warnings/errors. 457 inherited assertions, 8 E4E3C probes, 13 new direct checks pass.

## Contracts and discretization

Explicit opt-in per-surface area, mass-transfer coefficient beta [kg/(m2 h Pa)], constant source-declared vaporization enthalpy [kWh/kg], initial film [kg], executed/measured provenance. Geometry owner and area checked against actual ISO matrix faces, including shared-wall side IDs. Each surface uses q=min(committed film, beta*A*duration*(p_sat(T_surface)-p_zone)); negative q means condensation, positive evaporation. A common zone vapor pressure is obtained by bisection of x-x_base-k*sum(q)=0, where k is the exact affine response of J2 causal humidity transport to a uniform source over the step. No humidity clipping. Liquid surface domain 0..50 C; reject subzero surfaces. No drainage, runoff, sorption, porous transport, ice, liquid sensible storage or spatial moisture stratification modeled. The mass-transfer law is an implicit end-hour approximation with explicit coefficients, not a source-verified normative material correlation.

Local latent heat -q*h_fg is inserted at the actual ISO face node; the first-law diagnostic includes that heat exactly once. It is an internal phase-change contribution, not a purchased carrier. No separate latent-energy ledger account added; Stage J2 receipt holds local signed flux, heat and film. Same-hour outer feedback re-evaluates surface mass transfer against latest solved surface temperature and current AHU humidity transport, then updates next trial only. Per-face convergence criterion 1e-8 kg; inherited thermal/plant/AHU criteria and saturation guard unchanged. Accepted receipt retains the applied converged flux (and previous-iteration constitutive state); audit reconstructs from final actual thermal/moisture states. No film advancement during failed iterations. Predictive commit requires converged trial and is causal. No persistent rollback/restart contract for other already committed plant state on a downstream commit error.

## Qualification fixture

48 zones, 794 nodes, 168 hours, same synthetic winter/warm-dry/warm-humid/return-to-winter sequence as E4E3D. Only two Z1 surfaces use predictive model: 4 m2 window and 20 m2 exterior wall; beta=2e-5 kg/(m2 h Pa), h_fg=0.68 kWh/kg. Exterior wall starts with 0.01 kg liquid; window zero. Z1 window U=4.5 W/(m2 K) and authored Z1 moisture generation 1.2 kg/h for first 6 source hours (explicit synthetic forcing). Initial well-insulated window and poorer-glazing-only attempts completed physics but produced no condensation; their coverage assertions failed and logs retained. No claim these coefficients are a calibrated material model.

| Case | Hours | Room heating kWh | Room cooling kWh | Thermal residual J | Ledger residual kWh | Runtime s |
|---|---:|---:|---:|---:|---:|---:|
| predictive_ram | 168 | 2720.236707032 | 504.557523837 | 1.15603537e-06 | 3.55271368e-14 | 10.077851 |
| predictive_disk | 168 | 2720.236707032 | 504.557523837 | 1.15603537e-06 | 3.55271368e-14 | 11.329798 |
| abrupt | 168 | 2713.215349804 | 497.708207333 | 1.08666883e-06 | 3.16413562e-14 | 10.335938 |
| sourced | 168 | 2713.215333433 | 497.708186095 | 1.25468469e-06 | 3.13638004e-14 | 11.714659 |

Predictive RAM/disk: all 5 fingerprints exact; no scratch directory contents remain after disposal. Earlier no-flux abrupt and prescribed-flux runs have all 10 fingerprints matching E4E3D; those runs used previous test harness without modified predictive-only glazing/moisture forcing; three affected production DLL SHA-256 hashes match final build. A redundant later final-harness no-flux run was interrupted by command limit before result; incomplete log preserved. Direct tests: surface area mismatch, duplicate owner, first trial replay, un-converged commit rejection, simultaneous condensation/evaporation, film immutability, latent heat closure, implicit vapor closure, repeated trial convergence, exact film commit, duplicate commit rejection, ice-domain rejection, failed trial film immutability.

Independent accepted-state audit: {"CondensationKg": 0.0074240012477258645, "EvaporationKg": 0.017424001247725866, "FinalFilmKg": {"Z1/EXT-Z1": 0, "Z1/WIN-0": 0}, "MaxFilmErrorKg": 0, "MaxHeatErrorW": 8.881784197001252e-16, "MaxHumidityResidualKg": 8.881784197001252e-16, "MaxLawErrorKg": 8.625353730079902e-09}

## Limitations and decisions

Only nonfreezing liquid-film physics and opt-in direct harness route qualified. No generic coefficient calibration, surface water runoff or porous transport, full-year predictive run, high condensation load or strong-coupling convergence campaign, native Zone Manager authoring/export, native Windows/Rhino, full monolithic compilation or 22-case campaign. The frost/defrost branch remains outstanding. Initial build property mismatch and harness naming collisions corrected. Initial integrated fixtures without condensation failed coverage, not physical convergence. An unnecessary repeated test sequence hit command timeout; completed parity runs have independently verified production hashes. No relaxed conservation or thermal convergence tolerances. The new 1e-8 kg constitutive tolerance is a separate numerical criterion, not a normative material accuracy claim. Production admission HOLD.
