# Stage J — reproducible partial source audit

| Gate | Status | Evidence |
|---|---|---|
| Stage I source intact | Source tree retained; runtime regression 17589/17589 PASS | Full Stage I source from supplied ZIP |
| H5057 direct primary normative check | PASS, selected clauses only | Primary PDF p.4 scope, p.24 Table 2, pp.26–27 VAV defaults, p.63 Annex A |
| Independent 2-zone graph mass closure | 42/42 PASS | `python validation/stage_j_two_zone_reference.py` |
| C# Stage J physical-flow & Stage I/G coupling tests | 30/30 PASS | .NET SDK 8.0.423 and runtime 8.0.29 |
| .NET clean monolithic build | PASS | .NET SDK 8.0.423 native source compile |
| Grasshopper cold-load | PASS | strict stub 135 components, 2547 source types, 0 external IVANCALC DLL |
| Stage J native Calculate | HOLD | Explicit rejection prevents fake physical receipts |
| Full ISO 52016 hourly co-simulation | HOLD | No causal same-hour thermal/humidity feedback and no Zone Manager scheduler integration |
| H5057/H5050 original ledger closure | HOLD | Device-level electrical posting incomplete; source-only, read-only |

## Expected full-acceptance sequence

1. Native SDK compilation and C# regression execution, independent Python parity, actual graph connectivity/pressure residuals at full and part load.
2. Extend real fan mode to sampled Q–Δp–P/efficiency maps; validate damper maps and independent fan speed controllers.
3. Inject solved mechanical paths into EN16798-7 within every ISO 52016 simulation hour, coupled to window priority, infiltration, CO2, moisture, thermal AHU controls and operating mode.
4. Read actual equipment heat gains and auxiliary electricity once, map physically stable IDs to H5057/H5050, validate monthly/annual handoffs with national permitted applicability.
5. 8,760/8,784-hour SITE/REFERENCE and full GH stub/cold-load acceptance; package production ZIP separately only after that gate.

## Known methodological limitations in current source

- Constant air density and quadratic passive duct resistance with source-calibrated coefficient; no thermal/stack/wind pressure terms.
- No detailed manufacturer 3D performance/power maps; fan curve is quadratic with specified aggregate efficiency.
- Two fans are operated at one shared normalized speed. Zone terminal dampers are fixed/explicitly overridden, not independently commanded to VAV setpoints.
- No automatic hourly heat/cool/dehumidify/humidify coil dispatch in network solver; Stage G currently verifies physical states from upstream.
- No direct H5057/H5050 postings. Refuse to mix physical hourly AHU fan receipts and simplified national fan totals as additive energy.
- `Calculate` blocks selected Stage J until the production feedback interface is implemented. This is intentional fail-closed behavior.

### 2026-11-02 Native validation addendum

- Stage J C# numerical/contract tests **30/30 PASS**, 0 compiler errors/warnings.
- Stage I 17589/17589, H 55/55, G 53/53, F 479/479, E 243/243, EN 16798-7 C 24/24, Shared Storage R15 14/14 PASS.
- Strict monolithic .NET 8 Grasshopper stub cold-load **PASS**: 4348 assembly types, 2547 source-defined, 135 concrete components, 0 external IVANCALC DLL references. Stage J adds 11 source-defined types; the other 2536 types precisely match the Stage I roster SHA-256.
- The above is a source-level Linux stub validation, **not a Windows/Rhino functional UI test**. Native Calculate, ISO 52016 temporal co-simulation and H5057/H5050 production ownership remain HOLD by design.
