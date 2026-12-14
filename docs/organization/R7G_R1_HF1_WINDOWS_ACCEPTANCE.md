# R7G R1 HF1 — Windows/Rhino acceptance

- [ ] `build_fast.bat` compiles native GHA, native-shape gate PASS, published SHA-256 verifies.
- [ ] `build.bat` executes Standard `r7g-result-charts` tests and other baseline tests successfully.
- [ ] 0.1 W heating + uninstalled cooling (R7G actual mode) reports `ACTUAL_CAPACITY` and `heating capacity=0.1 W; cooling capacity=0 W` for target ZoneId.
- [ ] Ideal/reference run reports `IDEAL_LOAD`, not `ACTUAL_CAPACITY`.
- [ ] `Energy Charts → Report` shows new `Calculation fingerprint`, `Source-model fingerprint` and `Completed at UTC`; fingerprints correspond to the current Calculate result.
- [ ] `Thermal Temperatures` hourly `Totals` equals reporting-hour mean °C; monthly `Totals` agrees with that weighted annual mean.
- [ ] Hourly relative humidity `Totals` is mean %, not sum of percentages.
- [ ] Capacity-limited monthly energy graph is labelled delivered thermal energy; ideal mode is labelled useful need.
- [ ] Conflicting / partial per-zone policy diagnostics fail closed and clear chart-series outputs.
- [ ] A pure SIA monthly-only result cannot fabricate temperature curves; original monthly Thermal Need remains available.
- [ ] The original ideal reference numerical values are unchanged and all 137 Grasshopper component identities remain intact.

Note: The chart displays the provenance of its CONNECTED result. It cannot prove whether that result represents the current Zone Manager state unless the active Calculate connection/fingerprint is verified.
