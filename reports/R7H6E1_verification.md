# WP-23 R7H6 E1 — Annual native physical qualification

**Nine of nine selected annual synthetic cases passed; research candidate only.**

## Scope and source lineage
Native EPB Model → R7H6PHYSICAL Calculate → accepted result → Result Export V3 under ordinary Grasshopper API stubs, .NET SDK 8.0.423 Debug. No Rhino Building Creator/native Windows qualification. Each case has 744 initialization hours and 8760 reporting hours (9504 accepted hours); 85,536 accepted, 78,840 reporting and 6,696 initialization hours across independent cases. These are separate scenarios, not one building or additive annual consumption. Synthetic two-zone geometry, assigned constructions, profiles and explicitly sourced equipment; AHU has constant 5 °C outdoor conditions, cooling fixture has intentionally warmer synthetic weather. No claim of measured-building validation or Austrian compliance.

## Actual results
| Case | Heating kWh | Cooling kWh | DHW kWh | Carrier kWh | Init carrier kWh | Max thermal residual J | Max ledger node residual kWh |
|---|---:|---:|---:|---:|---:|---:|---:|
| heating | 1153.163527 | 0.000000 | 0.000000 | 288.290882 | 67.386890 | 3.586e-07 | 0.000e+00 |
| shared | 1961.967241 | 0.000000 | 0.000000 | 490.491810 | 114.222205 | 3.492e-07 | 1.110e-16 |
| curve | 1364.302077 | 0.000000 | 0.000000 | 341.075519 | 82.125403 | 3.469e-07 | 0.000e+00 |
| pump | 1043.036002 | 0.000000 | 0.000000 | 298.368016 | 69.499241 | 3.641e-07 | 6.661e-16 |
| cooling | 0.000000 | 2102.049029 | 0.000000 | 525.512257 | 0.000000 | 4.107e-07 | 4.441e-16 |
| buffer | 885.837340 | 0.000000 | 0.000000 | 365.070723 | 71.850398 | 3.587e-07 | 5.940e-15 |
| dhw | 0.000000 | 0.000000 | 730.000000 | 182.500000 | 15.500000 | 3.567e-07 | 1.776e-15 |
| ahu | 3217.220356 | 0.000000 | 0.000000 | 990.988202 | 81.589523 | 1.725e-07 | 0.000e+00 |
| lighting-comfort | 1762.010721 | 0.000000 | 0.000000 | 1223.062680 | 137.569000 | 3.466e-07 | 0.000e+00 |

Purchased electricity only for these fixtures. Heating/cooling useful energies are positive magnitudes of zone terminal postings. DHW useful delivery is separate. The pump case consumes 1.560065 kWh at the pump; the lighting-comfort case consumes 782.56 kWh lighting electricity; AHU fans consume 142.883113 kWh, auxiliaries 43.8 kWh. Buffer inventory change across reporting year is -1.98146e-9 kWh. DHW 730 kWh is delivered heat under an explicitly limited 2 kW one-hour daily charging schedule, not full satisfaction of the authored 100 L/day demand. E1 gates conservation and nonzero exercise; unmet setpoints and load service satisfaction are not admission criteria.

## Independent evidence audit
All nine ZIPs were parsed by Python independently of C# runtime. Reconstructed hourly carrier postings from both CSV and JSONL, per-substep internal equipment balances, source calendar including exact replay, reporting and initialization totals, monthly and device totals, and thermal residual rows. All passed. AHU dry-air, vapor and enthalpy balances reconstructed for all 9504 rows. Maximum AHU dry-air residual 7.74268187e-08 kg, vapor residual 5.01554354e-10 kg, enthalpy residual 6.72714329e-10 kWh.

## Discovered defect and correction
1. First AHU attempt was a correct configuration hold: annual AHU treatment/demand schedules have 8760 rows, whereas the exterior pressure source must have 9504 prepared rows. The fixture was corrected to replay the last 744 pressure rows and reindex the prepared axis.
2. The corrected fixture passed preflight but failed in actual execution: R7H6Ventilation passed prepared-hour indices into the EN16798-7 receipt while Stage G/J2 verifies source-year hour. The R7H6 preview now explicitly converts prepared index to source-year index, following the existing native hourly materializer. The same normalized frame is reused by active-treatment iterations. No changes to physics, tolerances, legacy Calculate, or other equipment. Final GH and test compilation passed with 0 warnings/errors; final AHU and DHW runs include all 421 inherited checks, and completed 9504 hours each.
3. Seven other annual cases ran before this isolated AHU correction and are unchanged-source evidence for non-AHU paths. They were not rerun against final source. Heating and buffer supervisor exit codes were not captured when rearranging independent execution lanes; their completed JSON records, logs and independently audited archives are present. The other seven processes have exit code 0. The initial test compilation naming collision was corrected.

## Reproduce and scope
Run `python scripts/RUN_WP23_R7H6_E1.py --output E1_evidence_new` from the source root. Nine cases run in isolated processes with independent evidence audit; source gate is `python scripts/CHECK_WP23_R7H2_SOURCE_GATE.py`. Runner syntax checked; the actual campaign executed equivalent individual test invocations via shell, not a separate full invocation of the new Python runner. E1 does not yet test annual adaptive-envelope, active AHU coils/reheat/humidification, simultaneous complex multi-system operation, full annual fuel/district/bivalent cases, or native Rhino. Earlier restrictions remain; broad independent regression suites, monolithic build, and native Windows launcher not rerun. Memory measurements in results are observational process peak working sets from different concurrent debug executions, not comparable performance benchmarks. Physical result schema remains research-only. E2 should qualify the remaining interactions and explicitly measure unmet service before production admission.
