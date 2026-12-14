# WP-23 R7H6 D1C — moist-air treatment research candidate
Parent: R7H6 D1B2. Production Calculate unchanged.

## Scope
- Optional `CoilControl.Wet = new R7H6MoistAir.WetParameters(ADP Celsius, bypass fraction, target supply humidity ratio kg/kg)` enables wet cooling with declared `WaterSide` flow and specific heat. Wet capacity uses independently declared contact parameters, not dry UA (the WaterSide UA is not used in wet mode). The dry-coil model is unchanged. Wet mode is currently one full-hour substep; one cooling coil and no other active treatment per AHU in wet mode. Fixed declared water flow; water-side approach bound, maximum power, total sensible/latent allocation and condensate mass are checked. A capacity-curtailed coil interpolates along the declared contact line. Supersaturated exits are rejected rather than implicitly condensing droplets. ADP must not exceed entering air temperature or be below water supply plus approach; operation outside this envelope is rejected, not automatically scheduled.
- `Calculate(..., steam: [new R7H6MoistAir.SteamControl(AhuId, target supply humidity ratio kg/kg, maximum electric kW)])` adds ideal electric steam limited by saturation and power. One owner per AHU; simultaneous cooling and humidification excluded. Steam uses the native constant evaporation enthalpy, with ideal conversion, no feed-water sensible heating or casing loss. Steam can operate over an hour with independent hydronic substeps.
- Stage J2 supply state carries the actual post-cooling coordinates and steam mode. Native ConfirmHour independently reconstructs sensible/latent treatment, condensate, steam water and moisture transport. Trial humidity and conservative max(initial,end) dew point are updated after allocation and passed into the next plant iteration. Acceptance additionally requires zone humidity ratio change <= 1e-10 kg/kg between trial previews. Airflow and entering mixed-air state remain causal hourly values. Not fully implicit same-hour airflow/recirculation convergence.
- Wet coil total heat enters existing generation dispatcher; separate condensate is not a second carrier charge. Steam useful latent electricity is posted once with a dedicated AHU-scoped owner. Existing generator, storage, hydronic and fan accounting retained. The native constant cp and latent enthalpy convention is used, not complete moist-air enthalpy with vapor sensible and condensate drain enthalpy.

## Verification (.NET 8.0.423, ordinary Linux Grasshopper API stubs)
| Suite | Result |
|---|---|
| Coupled topology | 255/255 (11 new) |
| Generation | 130/130 |
| Storage | 113/113 |
| WP05 R5 matrix | 63/63 |
| Stage J/J2 | 71/71 |
| Total focused assertions | 632/632 |
| Inherited Stage J2 annual | 8760/8760 hours |
| Ordinary build | 0 warnings, 0 errors |
| Monolithic / Windows Rhino | Not rerun / pending |

Actual first-hour wet fixture: 2.6094281232280556 kWh total cooling, 1.68088841635531 kg condensate, supply humidity ratio 0.010498149132741259 kg/kg. Steam fixture: 0.2 kWh. New tests cover actual moisture extraction, water-side and ledger closure, zone humidity mass balance, power-limited steam, reduced latent/sensible delivery at capacity limit, invalid ADP, nonconvergence and unchanged accepted moisture state. Initial compile failed nullable analysis; corrected. Initial steam test hit single-step guard; corrected to apply only to wet coil; repeated successful build and regression. Full combined annual run not performed.

## Remaining work
Complete temperature-dependent moist-air enthalpy, condensate outlet energy, evaporative humidification, combined wet cooling and reheat, dynamic humidity/temperature control and same-hour air network feedback, wet subhour scheduling, coil pump/pipe and pressure-network integration, Zone Manager materialization, production admission. Existing hydraulic and HF1 regression blockers and B3 control discrepancy remain. Building Creator excluded from headless scope. Windows build launcher was found pointing at R7H4A source lock; updated to D1C, but PowerShell/native execution not tested here.
