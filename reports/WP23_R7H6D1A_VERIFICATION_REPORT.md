# WP-23 R7H6 D1A — Verification report

## Disposition
Compiled and tested causal passive ventilation increment, not complete D1. Production Calculate unchanged. See R7H6D1A_README.md for supported inputs and limitations.

## Executed checks (.NET SDK 8.0.423 Linux)
| Suite | Result |
|---|---:|
| R7C generation | 130/130 |
| R7E storage | 113/113 |
| R7H3–H6 coupled topology | 212/212 (16 new) |
| WP05 R5 matrix | 63/63 |
| Stage J/J2 | 71 assertions, PASS; inherited 8760/8760 hours |
| Total focused assertions | 589/589 |

New checks: two accepted shared-AHU/hydronic hours, fan device identity, native CO2/humidity residuals, passive mixing, consecutive state evolution, one carrier posting, thermal boundary replacement, deterministic retry, active treatment rejection, duplicate ventilation ledger rejection, failed thermal convergence, unchanged previous plant and AHU state, pressure-aware dew point and actual cooling branch control.

## Numerical evidence
- Two-zone heating/storage fixture, first hour: fan electricity 0.01631085763232054 kWh; auxiliary 0.005 kWh; total carrier 0.021310857632320542 kWh; room air Z1 19.232703525941385 C; end humidity ratio 0.0039057948090792725 kg/kg; end CO2 676.0883454359341 ppm.
- Humid cooling fixture: safe water temperature limit 21.244058547656092 C; branch supply 21.244058547656092 C; actual zone cooling -1760.219944953864 W. The native moisture source replaced the fixed input dew point.
- Original Stage J2 annual test passes; combined R7H6 tests use short two-zone fixtures, not a full year.

## Build
Ordinary Grasshopper stub target (via topology test build): PASS, 0 warnings/errors. Monolithic build status recorded below. Windows/Rhino runtime not verified.

## Open work
Active AHU useful loads require a shared physical generation owner and cannot be admitted using a balancing plug. Same-hour variable airflow/active humidity feedback, whole-air-stream enthalpy closure, precise electrical dissipation destinations, canonical authoring, production Calculate and full-year coupled qualification remain outstanding. Existing R7H6 and HF1 limitations remain.
Monolithic Grasshopper stub build: unverified for this release; no successful result captured.
