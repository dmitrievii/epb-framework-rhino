# WP-23 R7H6 D1C2 — moist-air enthalpy, reheat and humidity control
Parent: WP-23 R7H6 D1C. Research source candidate; production Calculate unchanged.

## Implemented
- Opt-in `WetParameters.FullEnthalpy=true`: common reference at 0 °C, moist-air enthalpy h = (cp_da + x cp_v) T + x h_fg,0; cp_v=1.86 kJ/(kg K), h_fg,0=2501 kJ/kg, cp_liquid=4.186 kJ/(kg K). Dry cp from existing AHU passport. Liquid condensate leaves at declared apparatus dew point (ADP); water-side cooling = dry-air mass times enthalpy decrease minus drain enthalpy. Constant constituent cp; not a real-fluid property correlation. Bisection of actual allocated cooling along ADP/BF contact line; explicit zero-degree liquid boundary; no frost model. Existing Stage G reconstructs and independently checks the same balance; fan and reheat temperature rise use moist cp at exit humidity. Legacy D1C callers retain their original convention.
- `CoilControl.Reheat=true` permits separate physical heating circuit after an exact wet coil on the same AHU, with finite-UA physical water side, generator allocation and water return receipt. Requires independent cooling and heating generator ownership (no shared reversible machine), one full-hour substep and both circuits enabled. Reheat demand is updated from prior iteration's actual post-coil state; acceptance checks reheat request consistency in addition to the existing moisture and thermal criteria. Positive heating and negative cooling postings remain separate. Invalid outlet/approach/peak configurations remain fail-closed.
- Optional `ZoneHumidityControl(ZoneId, TargetRelativeHumidity, Gain)` on WetParameters or SteamControl: target fraction 0–1 exclusive, causal proportional supply humidity target = baseline supply humidity ratio + gain*(zone target humidity ratio at previous accepted air temperature - previous accepted zone humidity ratio), clamped to [0,0.099]. Zone must belong to the AHU. This is not a fully implicit multizone humidity controller, and a zone setpoint need not be achieved with finite equipment.
- `SteamControl.FeedWaterCelsius` and `MaximumWaterKg` opt into ideal explicit liquid-water/steam enthalpy; steam injection at 100 °C, electrical input = mass*(steam enthalpy - liquid feed enthalpy), limited by maximum electrical power, water budget, target and saturation. Air temperature follows moist-air enthalpy; Stage G reconstructs it. Separate feed-water enthalpy ledger posting and steam enthalpy transfer; only electricity purchased. Legacy steam still available.
- `SteamControl.Evaporative=true` in exact feed-water mode enables ideal zero-power evaporation: air enthalpy rises only by feed-water enthalpy; sensible cooling supplies evaporation; limited by water budget, humidity target, saturation and nonfreezing condition. No auxiliary pump, water treatment, droplet carryover or equipment losses in this ideal model. Exact humidification currently requires isolated AHU treatment (no active coil on the same AHU). Other independent hydronic requests may operate.

## Verified numerical examples (first hour; synthetic fixtures)
- Exact wet cooling: 2.6612442825619436 kWh, condensate 1.68088841635531 kg. Legacy wet result 2.6094281232280556 kWh. Identical ADP/BF condition; different energy convention.
- Reheat: 0.9948174590790949 kWh, supply 24 °C; separate positive heating and negative cooling ledger postings.
- Exact steam: 0.19999999999999976 kWh electric, 0.27219731280763937 kg water, feed 10 °C. Ideal evaporation: 0.4999999999999995 kg water, final supply 11.529994979434305 °C, no additional carrier.

## Native verification (.NET SDK 8.0.423, Linux ordinary Grasshopper stubs)
| Suite | Result |
|---|---|
| Coupled topology | 264/264 (9 new) |
| Generation | 130/130 |
| Storage | 113/113 |
| WP05 R5 matrix | 63/63 |
| Stage J/J2 | 71/71 |
| Total focused assertions | 641/641 |
| Inherited Stage J2 annual | 8760/8760 hours |
| Ordinary compilation | 0 warnings, 0 errors |
| Monolithic / native Windows Rhino | Not rerun / pending |

New checks: exact drain and water energy closure, independently calculated moist-air enthalpy, RH-triggered cooling, simultaneous cooling/reheat, distinct ledger directions, steam water and electricity cap, steam and feed-water ledger, evaporative cooling and water cap, no fictitious evaporative carrier. Legacy 255 topology assertions remain passing. Initial compile failed due to convergence predicate placed in Preview instead of Apply; corrected. Build timestamp race left new assertions out of an initial test executable; forced recompilation; first evaporation fixture had an unowned coil circuit, corrected to a valid storage-fed room heating fixture with independent evaporative AHU. Final topology exit 0 with all 264 assertions. Full coupled annual calculation not performed. Test runner used DOTNET_GCConserveMemory=9 and a 0x50000000 heap hard limit for final run. Source lock and Windows launcher updated; native Windows launcher not tested.

## Remaining limits
Complete local wet-coil/humidifier enthalpy within stated ideal constant-property assumptions, not complete whole-AHU/exhaust/zone enthalpy. Upstream recovery and mixing use existing Stage J2 conventions; ISO sensible ventilation still uses its existing dry-air cp convention. No common whole-building moist-air enthalpy ledger yet. No subhour wet operation, wet-to-dry automatic regime switching, same-hour pressure-network or recirculation convergence, independent coil pump/pipe and mixed header resolution, reheat with same reversible unit, heat-recovery reheat, combined humidifier and active coil, manufacturer steam efficiency, evaporative pump energy, or automatic Zone Manager materialization. Controller is previous-hour causal proportional, not a fully implicit humidity setpoint optimizer. Earlier HF1 regression blockers, B3 charging-control inconsistency and hydraulic limitations remain. Production Calculate admission pending; Building Creator excluded from headless verification.
