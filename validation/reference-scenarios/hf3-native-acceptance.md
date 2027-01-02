# HF3 native acceptance

1. Copy the original `gh_test.gh` to a test location and keep the original closed.
   Record the installed EPB assembly path and SHA-256. Close Rhino before changing
   the installed candidate.
2. From the isolated HF3 checkout, run `python build/package.py --refresh` and
   then `START.bat`. The launcher rebuilds, checks the candidate receipt, and
   preserves the preceding installation in its backup folder. Verify the installed
   assembly hash against the newly generated `dist/*.gha.sha256`. Use a disposable
   checkout for this procedure so refreshed manifests remain separate from local edits.
3. Open Rhino 8 in .NET 8 or later mode. Open Grasshopper and load the copied
   document. Run Complete Calculation with MONTHLY and capture the six-state
   result, diagnostics, circuit IDs and final-energy ledger.
4. In Zone Manager's Functional view, click a zone's set cell and choose
   **Individual usage overrides**. Change one value for one zone at a time.
   For the published controls, use 4.5 W/m² heating gains, 25 °C cooling setpoint
   or 0.48 h⁻¹ hygienic air change. Check that the selected zone's effective
   value changes while neighboring zones continue to inherit their settings.
   Retain one common district generator and one PV posting in each installed
   state. Verify monthly carrier residuals against 1e-6 kWh.
5. Add a Functional Set, assign the edited zone, save the copy and reopen it.
   Verify that the zone retains its declared value and inherits any other
   parameters from its new set. Reset one declared value and verify that the
   inherited value returns. Check that editing or resetting triggers a new
   calculation and that the reopen reproduces the saved result.
6. On separate copies, try different heating setpoints, differing DHW densities
   or calendars, mixed mechanical and natural ventilation, and a shared
   heat-pump replacement. Record each hold and any genuine six-state result
   separately. Do not count a rejected or incomplete calculation as publication.

Managed verification covers the individual gain, cooling and hygienic-airflow
controls and the heating-setpoint hold. Full native authoring, generator
replacement, AHU settlement and mixed-plant operation remain acceptance checks.
