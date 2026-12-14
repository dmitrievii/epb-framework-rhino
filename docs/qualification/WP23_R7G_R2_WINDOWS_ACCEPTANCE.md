# R7G R2 — Windows / Rhino 8 Acceptance Checklist

1. Extract FULL source into a new clean folder (ZIP root is the project root). Run `build_fast.bat` and then `build.bat` using the preferred stable .NET SDK; inspect build evidence and R7G R2 C# smoke tests. Run `install.bat`, restart Rhino 8.
2. Climate: AT_NORMATIVE, retain both Reference and Site; verify actual Site monthly temperatures and solar radiation are present and Site elevation resolved.
3. Set every zone's Functional profile to source `SIA2024`, not AT/B8110 or generic EN16798. Use valid Construction, Systems and correct ground-region classification.
4. Connect `Zone Manager → Assignment Plan → EPB Model`. EPB Model diagnostics must show `EAW-R7G-R2-AT-SIA-MONTHLY` and `MONTHLY ready`.
5. Connect `EPB Model → Calculate`, select `MONTHLY`, set Run=true. Calculate must report `EAW-R7G-R2-CLIMATE-OWNER: AT_NORMATIVE SITE`. It should produce twelve month rows for each thermal zone and source-backed monthly useful heating/cooling needs, **without hourly EPW**.
6. Check January-December hours against `31/28/31/30/...` × 24 and yearly sum 8760; check that the operating-days fraction honors the chosen SIA profile.
7. Re-run with EPW+SIA monthly and compare zone/month differences, documenting differing climatic inputs and calendar methods; do not expect exact numerical equality.
8. Regression: AT_NORMATIVE + AT2025/B8110 MONTHLY unchanged. EPW + SIA MONTHLY unchanged. HOURLY_EPW ISO52016 and ISO13790 unchanged.
9. Negative tests: missing Site/Reference pair, missing elevation, unowned zone, generic non-SIA profile, missing ground-region data, unresolved installed equipment, dynamic AHU/night ventilation, external monthly incident-ray field — each must fail closed, not fabricate weather.
10. For monthly Results and Charts, verify monthly **energy needs** units; no new hourly temperature series should be presented as SIA monthly actual indoor temperatures.

**Acceptance gate:** no production promotion until native compile, executable C# tests and Rhino integration are PASS with evidence.
