# WP-23 R7H6 E4E3C — scientific verification

## Scope and admission

Conditional source candidate: nonfreezing recovery condensate closure and dry-emitter trial safety; explicit verified threshold bypass. Production admission HOLD. The original 48-zone synthetic abrupt humid-to-cold fixture uses 5 C cold air, not freezing climate. No drying shoulder or scheduled bypass in the primary repaired fixture.

## Source implementation

Five production C# files changed: shared AHU equilibrium drain, J2 preview/commit control, cooling terminal boundary, coupled trial availability, and canonical energy ledger. Nonfreezing exhaust closure solves the outlet saturated vapour inventory and liquid enthalpy at the final exhaust temperature while retaining the prescribed recovered-supply effectiveness. The result is an equilibrium outlet closure, not predictive local exchanger condensation/frost performance. No latent heat is injected into the zone or independently charged as carrier energy. Drain capability defaults false, and recovery drain receipt is distinct from wet-coil condensate. The source-controlled legacy method still fails closed. The verified frost strategy is an explicit opt-in source policy; it does not infer a general threshold or simulate ice growth/defrost. No physics acceptance tolerance is changed.

The unsafe coupled dry-terminal trial sets availability to zero and retains demand and conservative dew point. Active invalid boundaries remain rejected; final J2 zone air saturation and water balance remain mandatory. A qualification-only trace (not in release) measured hour 126, CEIL0/Z1, Tair=19.250359555357676 C, Tdew=19.250618139304276 C, request=0 W, prior availability=1 h. This is an inactive terminal intermediate trial boundary, not proof of accepted zone-air supersaturation.

## Targeted qualification

| Fixture | Hours | Heating kWh | Cooling kWh | Purchased kWh | Recovery condensate kg | Thermal residual J | Ledger residual kWh |
|---|---:|---:|---:|---:|---:|---:|---:|
| Abrupt RAM | 168 | 2713.215350 | 497.708207 | 1641.698808 | 8.847407034 | 1.08667e-06 | 3.16414e-14 |
| Abrupt disk | 168 | 2713.215350 | 497.708207 | 1641.698808 | 8.847407034 | 1.08667e-06 | 3.16414e-14 |
| Dry shoulder | 168 | 2709.148425 | 499.364909 | 1572.373194 | 0.000000000 | 1.09475e-06 | 3.16414e-14 |
| Verified +6 C threshold | 168 | 4244.886375 | 495.417760 | 2023.735153 | 0.000000000 | 1.17087e-06 | 5.66214e-14 |
| Isolated -5 C frost bypass | 168 | 5692.996676 | 375.769256 | 2193.115185 | 0.000000000 | 1.21897e-06 | 6.68354e-14 |
| Qualification-only scheduled-bypass trace | 168 | 3153.442338 | 497.708207 | 1751.773362 | 0.000000000 | 1.08667e-06 | 3.17524e-14 |

The abrupt pair is byte-identical for all five complete physical result fingerprints (thermal, plant, ledger, AHU and water-side receipts); the independently audited final RAM repeat is identical too. E4E3B dry-shoulder reference: five identical fingerprints. The frozen no-drain fixture continues to reject hour 126. Positive threshold and isolated actual -5 C controller cases execute exactly 84 bypass hours, without heat or moisture recovery in bypass. The full -5 C fixture fails after one accepted hour at the nonfreezing liquid-feed humidifier inlet guard. The isolated variant omits steam as an explicitly different test, not a production workaround.

## Independent transition receipt audit

| Quantity | Result |
|---|---:|
| DrainEvents | 24 |
| AcceptedCoolingLockouts | 0 |
| MaximumZoneHumidityResidualKg | 7.77156117238e-16 |
| MaximumZoneHumidityAboveSaturationKgKg | -0.00378834996468 |
| MaximumRecoveryVaporResidualKg | 1.22031884597e-09 |
| MaximumRecoveryEnthalpyResidualKwh | 1.26758507683e-09 |
| MaximumDrainEnthalpyResidualKwh | 0 |

Maximum zone humidity above saturation is negative: all accepted states are below saturation. No accepted cooling lockout in the primary abrupt fixture; the separate diagnostic bypass trace demonstrates transient trial lockouts. The direct test deliberately requests cooling on a locked terminal and establishes zero delivery with unmet demand retained.

## Annual original abrupt-season profile

| Mode | Prepared/replay hours | Reporting heating kWh | Reporting cooling kWh | Reporting purchased kWh | Recovery condensate kg (prepared) | Runtime s | Thermal residual J | Ledger residual kWh |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| annual | 9504/744 | 167048.180750 | 40454.787049 | 96970.065600 | 8.804373 | 415.127 | 1.23576e-06 | 4.95159e-14 |
| annualdisk | 9504/744 | 167048.180750 | 40454.787049 | 96970.065600 | 8.804373 | 478.209 | 1.23576e-06 | 4.95159e-14 |

Annual RAM/disk five-fingerprint parity: PASS. Annual calculations overlapped each other and qualification activity, so timing is observational. Production assemblies are identical to the final targeted candidate; subsequent harness revisions add isolated freezing and audit probes only.

## Regression and packaging

457/457 inherited assertions and 8/8 direct physical checks. Focused modified production projects and test harness compile with zero final warnings/errors against unchanged dependencies from E4E3B. The extra audit harness initial compilation had a local variable name collision corrected before final build. Diagnostic trace compilation uses one logging statement only, excluded from release. The final native automatic dry/wet changeover annual regression accepts 9,504 prepared hours and matches 15/15 archived E4E3 datasets byte-for-byte; this does not qualify native export of newly nonzero recovery condensate. The first disk repeat was interrupted by the tool execution time limit; scratch was removed manually and the subsequent normal disk run passed with automatic cleanup. The qualification runner is syntax-checked; actual qualification used equivalent direct commands.

## Remaining physical and production restrictions

Full moist-air chain capability flags are explicit source APIs; native authoring UI, materialization and provenance for these flags are not qualified. Stage J6 already accepts independently executed surface water/film flux and exposes corresponding convective/radiant gains through the Stage J bridge. R7H6 still rejects independently supplied surface phase-change physics. A dynamic surface-condensation model needs validated local surface conditions, mass transfer/film inventory and latent heat destination and transactional coupling; no fictitious flux is invented. No internal exchanger frost/ice growth, melt/defrost, or validated subfreezing steam-water treatment. The actual -5 C full fixture remains HOLD. Full 22-case annual campaign, monolithic compilation, native Windows/Rhino qualification, new nonzero-drain native export, and unrestricted climatic domain remain outstanding. Production admission HOLD.
