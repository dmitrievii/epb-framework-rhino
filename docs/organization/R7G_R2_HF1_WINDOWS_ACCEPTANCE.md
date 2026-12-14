# WP-23 R7G R2 HF1 — Windows acceptance

1. Extract the HF1 full source into a **new** directory, or apply the HF1 patch to exactly the R7G R2 source directory. Do not layer the patch over R7G R1 HF1.
2. Run `build_fast.bat`; expect BUILD-PERF R7G R2 HF1 and successful native metadata gate. Run `build.bat` for Zone Manager UI regression and other focused tests. Both have to succeed before installation.
3. Run `install.bat`, restart Rhino 8 and Grasshopper, and reopen the target definition to avoid a previously loaded GHA.
4. In Zone Manager > Systems select Default and Heating; choose Heating Not installed and Cooling Not installed. The four-column table must contain an expanded Calculation scope and `Hourly HVAC temperature response`, even with no other settings.
5. Click the row and choose `Actual operation — zone-side installed capacities (HOURLY_EPW)`. Confirm once. Switch to Cooling and verify the same mode shows. Recompute and save/reopen Grasshopper; the policy must persist.
6. Connect Zone Manager Assignment Plan to EPB Model; EPW + SIA functional profile; calculate ISO 52016 HOURLY. Check `EAW-R7G-ACTUAL-EXECUTION` and per-zone PH=0W, PC=0W in actual-operation diagnostics; chart Report should show ACTUAL_CAPACITY (and the current result fingerprint).
7. Switch back to Ideal thermal needs in the Calculation scope and rerun. Keep both results separate; actual-operation and ideal-reference temperature trajectories should differ when the weather imposes heating/cooling need.
8. Confirm the R7F3 admission action is absent if there is no active draft and appears with an active qualified test draft. Retained draft configuration must remain intact.
9. If any step fails, share the build stage log or the EPB Model and Calculate diagnostics, not only the chart screenshot.
