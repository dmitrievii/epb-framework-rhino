# WP-23 R7H6 E4E3B — Seasonal multizone qualification

**Status: Dry-shoulder full-year PASS, abrupt annual HOLD. Overall production admission HOLD.**

## Source and fixture

All 714 production C# files are byte-identical to E4E3. Final production assembly hashes are identical to the E4E3 binaries. Only the qualification test DLL is recompiled. Final focused Release build used .NET SDK 8.0.423, existing verified dependencies, `BuildProjectReferences=false`, `UseGrasshopperStubs=true`; 0 warnings/errors. Inherited 457/457 topology assertions pass. Linux headless, DOTNET_PROCESSOR_COUNT=4, four-processor cgroup quota and 4 GiB memory ceiling. No monolithic or native Rhino build.

48 connected zones, 794 thermal nodes, 82 unique shared walls, 48 heating and 48 radiant cooling terminals, 24 AHUs: six heating coils, six standalone steam humidifiers, 12 automatic dry/wet cooling coils. Shared 120 kW heating heat pump, 200 kW room chiller, 80 kW AHU chiller; 500 L heating buffer, sequential storage, external charge request in winter. Separate cooling generators are necessary because shared room-ceiling and AHU-coil outlet temperatures are incompatible in the current contract. Heating and cooling setpoints 20/23 C; cold 5 C, 0.003 kg/kg; warm dry 30 C, 0.003 kg/kg; warm humid 30 C, 0.014 kg/kg. Warm internal gains 4 kW/zone, cold 20 W/zone. Synthetic stress conditions, not measured climate. No reheat, cooling storage or shortage qualification.

The initial 24 h pilot and first 168 h pair use winter/dry/humid thirds. Original annual scenario includes December replay and returns abruptly from warm humid to cold at annual hour 6552. Short four-regime reproduction starts autumn at zero-based hour 126. Alternative dry-shoulder scenario inserts 24 warm-dry hours (short) or 48 warm-dry hours (annual) before cold return. No recovery bypass in the dry-shoulder scenario. No source-model or tolerance changes.

## Rejected configurations

| Configuration | Result | Evidence |
|---|---|---|
| Original annual ram | HOLD | Exit 134; exhaust-recovery saturation guard; no result JSON |
| Original annual disk | HOLD | Exit 134; exhaust-recovery saturation guard; no result JSON |
| 168-hour autumn uncontrolled | HOLD | Accepted prefix 126, first rejected year hour 126; Exhaust recovery requires explicit condensation/frost model |
| 168-hour autumn bypass | HOLD | Accepted prefix 126, first rejected year hour 126; Invalid dry terminal or humidity boundary: CEIL0/Z1 |

Both original annual runs reject independently; the exact failing annual hour is not logged. The targeted reproduction logs the prior humidity range 0.010318517863301832–0.01400956255395663 kg/kg. Disk failure disposed the temporary archive. The 24-hour source-prescribed recovery bypass removes the first guard but encounters the dry-terminal guard. Its exact failing trial air temperature/dew point values were not captured; do not claim a proven individual subcondition. The guard includes the condition that dew point must not exceed the current trial room temperature. Stage J6 exists for independently executed zone-surface phase fluxes, but R7H6Ventilation explicitly excludes a bridge with independent surface phase physics. A full exhaust condensation/frost model and coupled zone moisture/temperature safety remain necessary. No guard was removed.

## Matched completed seasonal runs

| Fixture | Prepared hours | RAM s | Disk s | RAM/disk retained MiB | RAM/disk peak MiB | Scratch MiB | Exact physical fingerprints |
|---|---:|---:|---:|---|---|---:|---:|
| week | 168 | 10.798 | 12.485 | 99.92/80.99 | 524.34/508.07 | 42.06 | 5/5 |
| final_week | 168 | 12.144 | 12.593 | 100.15/80.85 | 522.96/510.16 | 42.00 | 5/5 |
| shoulder_annual | 9504 | 381.397 | 404.897 | 1287.14/127.93 | 1770.13/555.47 | 2416.76 | 5/5 |

### Individually completed annual configurations

The 24-zone disk run resulted from a launch configuration error; its result is retained separately. Never pair it with a 48-zone RAM result.

| Fixture | Zones | Prepared/replay | Runtime s | Retained MiB | Peak MiB | Scratch MiB | Thermal residual J | Ledger residual kWh |
|---|---:|---|---:|---:|---:|---:|---:|---:|
| shoulder_annual_24_disk | 24 | 9504/744 | 210.545 | 104.42 | 437.54 | 1230.53 | 7.08867e-07 | 1.40998e-14 |

shoulder_annual_24_disk: reporting-only room heating 83182.316085 kWh, room cooling 19908.788280 kWh, carrier 48305.932363 kWh; prepared condensate 17939.181837 kg. No matched storage fingerprint claim for an unpaired size.


Measured runtime is the integrated H6 call (includes internal final reconciliation, excludes later fingerprint generation and explicit seasonal audit). Annual and short measurements overlap other workloads; not controlled repeated performance. Post-GC managed memory is whole-process, not a precise evidence heap census. Earlier shoulder_week retained the diagnostic bridge and its source calendars until result measurement; final_week releases it before measurement, and is the appropriate calibration holdout. The physical fingerprints between these revisions are identical.

| Fixture | Heating kWh | Cooling kWh | AHU H/C kWh | Humidifier water kg | Condensate kg | Charge/discharge kWh | Carrier kWh | Thermal J | Ledger kWh |
|---|---:|---:|---|---:|---:|---|---:|---:|---:|
| week | 2108.651334 | 757.374230 | 67.200000/2126.843879 | 182.916594 | 943.831350 | 36.047378/24.332636 | 1728.622933 | 1.20474e-06 | 3.16414e-14 |
| final_week | 2709.148425 | 499.364909 | 100.800000/1298.611571 | 244.977582 | 298.154196 | 49.680236/31.139370 | 1572.373194 | 1.09475e-06 | 3.16414e-14 |
| shoulder_annual | 195404.772931 | 40458.068146 | 6134.400000/83202.734147 | 12072.495218 | 35878.363673 | 2693.313751/2298.375624 | 105435.116578 | 1.45544e-06 | 4.70735e-14 |

All physical totals in the preceding table cover the prepared simulation, including any initialization hours. Original 0.001 J thermal tolerance and 1e-8 kWh ledger gate retained.

### final_week: reporting-only totals

Accepted prepared hours 168; reporting hours 168; replay flags and ledger/AHU chronology verified for 0 initialization hours. No bypass hours. Final canonical state index matches the accepted calendar.

| Regime | Reporting hours | Room H kWh | Room C kWh | AHU H kWh | AHU C kWh | Water kg | Condensate kg | Carrier kWh |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Winter | 84 | 2594.708220 | 0.000000 | 100.800000 | 0.000000 | 137.187446 | 0.000000 | 822.358299 |
| Warm dry | 66 | 114.440204 | 340.084293 | 0.000000 | 851.725928 | 107.790136 | 0.000000 | 538.753185 |
| Warm humid | 18 | 0.000000 | 159.280616 | 0.000000 | 446.885643 | 0.000000 | 298.154196 | 211.261710 |

### shoulder_annual: reporting-only totals

Accepted prepared hours 9504; reporting hours 8760; replay flags and ledger/AHU chronology verified for 744 initialization hours. No bypass hours. Final canonical state index matches the accepted calendar.

| Regime | Reporting hours | Room H kWh | Room C kWh | AHU H kWh | AHU C kWh | Water kg | Condensate kg | Carrier kWh |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Winter | 4368 | 166926.749448 | 0.000000 | 5241.600000 | 0.000000 | 7133.747174 | 0.000000 | 50601.140694 |
| Warm dry | 2280 | 115.526255 | 20950.678112 | 0.000000 | 29888.652554 | 3723.659239 | 0.000000 | 20877.324542 |
| Warm humid | 2112 | 0.000000 | 19507.390034 | 0.000000 | 53314.081594 | 0.000000 | 35878.363673 | 25354.028627 |

## Frozen resource model and holdouts

The E4E3 coefficient set (3072 RAM bytes/zone-hour; 6144 scratch bytes/zone-hour; 256 MiB fixed, 8 MiB/zone and 128 bytes/zone-hour working allowance) is unchanged. This is fixture-specific and cannot be a universal admission guarantee. C# `EvidenceResourceAdmission.Select` passed 15/15 synthetic decisions using a 9504-hour prepared axis, including RAM, disk, and HOLD. It does not autonomously estimate arbitrary model memory. Annual 96/192-zone cases remain extrapolations.

| Fixture | Resource | Observed MiB | Estimated MiB | Covered |
|---|---|---:|---:|---|
| final_week | RamBytes | 19.31 | 23.62 | True |
| final_week | DiskBytes | 42.00 | 47.25 | True |
| final_week | WorkingBytes | 510.16 | 640.98 | True |
| final_week | Combined RAM peak (additional check) | 522.96 | 664.61 | True |
| shoulder_annual | RamBytes | 1159.20 | 1336.50 | True |
| shoulder_annual | DiskBytes | 2416.76 | 2673.00 | True |
| shoulder_annual | WorkingBytes | 555.47 | 695.69 | True |
| shoulder_annual | Combined RAM peak (additional check) | 1770.13 | 2032.19 | True |
| week | RamBytes | 18.93 | 23.62 | True |
| week | DiskBytes | 42.06 | 47.25 | True |
| week | WorkingBytes | 508.07 | 640.98 | True |
| week | Combined RAM peak (additional check) | 524.34 | 664.61 | True |

### Individual annual resource checks

| Fixture | Resource | Observed MiB | Estimated MiB | Covered |
|---|---|---:|---:|---|
| shoulder_annual_24_disk | WorkingOrCombinedPeakBytes | 437.54 | 475.84 | True |
| shoulder_annual_24_disk | DiskBytes | 1230.53 | 1336.50 | True |
| shoulder_annual_disk | WorkingOrCombinedPeakBytes | 555.47 | 695.69 | True |
| shoulder_annual_disk | DiskBytes | 2416.76 | 2673.00 | True |
| shoulder_annual_ram | WorkingOrCombinedPeakBytes | 1770.13 | 2032.19 | True |

## Remaining bottlenecks

Original short-season RAM phase data are caller-thread exclusive, not complete CPU attribution. Annual timing, if available, overlaps other work and is observational.

| Fixture | Operator | RAM s | Disk s | RAM allocated MiB | Disk allocated MiB |
|---|---|---:|---:|---:|---:|
| week | emitter_operating_point | 1.7889 | 2.0778 | 19.52 | 20.02 |
| week | plant_canonical_materialization | 1.3261 | 1.5109 | 266.09 | 266.09 |
| week | coupled_setup_and_final_reconciliation | 1.2000 | 1.1967 | 245.43 | 461.91 |
| week | thermal_matrix_and_iterations | 0.5499 | 0.6598 | 325.62 | 359.37 |
| week | plant_terminal_receipt_finalization | 0.5418 | 0.5603 | 97.21 | 97.21 |
| week | matrix_sparse_factorization | 0.5336 | 0.5225 | 387.39 | 387.39 |
| week | plant_building_dispatch | 0.5279 | 0.5510 | 335.96 | 336.02 |
| week | cooling_control_parallel_batch | 0.5203 | 0.4598 | 11.31 | 14.40 |
| week | matrix_rhs_solve | 0.5179 | 0.4907 | 470.88 | 470.88 |
| week | ahu_preview | 0.4633 | 0.4519 | 273.88 | 273.88 |
| final_week | emitter_operating_point | 2.2503 | 2.0176 | 20.62 | 20.32 |
| final_week | plant_canonical_materialization | 1.5184 | 1.3515 | 263.13 | 263.13 |
| final_week | coupled_setup_and_final_reconciliation | 1.4384 | 1.4080 | 245.40 | 462.30 |
| final_week | matrix_sparse_factorization | 0.6149 | 0.5812 | 387.39 | 387.39 |
| final_week | plant_building_dispatch | 0.6056 | 0.5520 | 338.09 | 337.91 |
| final_week | thermal_matrix_and_iterations | 0.5974 | 0.6901 | 323.25 | 356.99 |
| final_week | matrix_rhs_solve | 0.5445 | 0.5222 | 470.01 | 470.01 |
| final_week | matrix_assembly | 0.4792 | 0.4763 | 0.25 | 0.25 |
| final_week | plant_terminal_receipt_finalization | 0.4658 | 0.5436 | 96.30 | 96.30 |
| final_week | ahu_treatment_apply | 0.4644 | 0.4260 | 78.88 | 78.88 |
| shoulder_annual | emitter_operating_point | 86.4528 | 69.8562 | 815.21 | 770.04 |
| shoulder_annual | plant_canonical_materialization | 44.4937 | 35.5352 | 10963.50 | 10963.67 |
| shoulder_annual | thermal_matrix_and_iterations | 24.8815 | 26.8672 | 15102.32 | 17002.58 |
| shoulder_annual | matrix_rhs_solve | 24.5912 | 22.3983 | 25430.30 | 25430.30 |
| shoulder_annual | plant_building_dispatch | 21.1770 | 19.4633 | 14635.55 | 14635.23 |
| shoulder_annual | plant_terminal_receipt_finalization | 20.3080 | 19.0748 | 4026.40 | 4026.40 |
| shoulder_annual | matrix_sparse_factorization | 18.6663 | 15.9295 | 21916.78 | 21916.78 |
| shoulder_annual | ahu_treatment_apply | 16.3904 | 15.4196 | 3599.02 | 3599.02 |
| shoulder_annual | ahu_preview | 15.2041 | 14.1989 | 13737.46 | 13736.71 |
| shoulder_annual | plant_terminal_hydraulic_preparation | 13.1835 | 12.3084 | 6530.81 | 6530.83 |

## Production admission restrictions

Uncontrolled abrupt humid-to-cold annual execution remains HOLD in RAM and disk. A dry-shoulder fixture does not resolve phase-change physics or prove unrestricted climate admission. The large integrated harness exercises H6 directly, not native Grasshopper snapshot materialization, ZIP export or Austrian reporting. Previous E4E3 small native annual export evidence remains in the prior package. Full 22-case annual campaign, monolithic compilation, native Windows/Rhino, integrated annual 96/192 zones, fully general resource estimator and controlled repeated timing remain outstanding. No universal multicore speed claim. Final report summaries and fingerprints rather than complete hourly payloads are distributed. Focused initial test builds had two local-name collisions and corrected source; prior fixture iterations were rejected for overlapping coil/steam ownership and shared outlet mismatch; the first short fixture did not activate room cooling until setpoint was changed to 23 C. All final build checks pass. No physical equations or constraints changed.

## Next milestone

E4E3C — Exhaust Heat-Recovery Condensate/Frost Balance, Coupled Zone Humidity and Dry-Emitter Safety, Abrupt Seasonal Transition Qualification. First diagnose exact failed trial values; qualify a source-grounded moisture/enthalpy balance and explicit controller lockout without clipping humidity, changing tolerances or replacing physical energy with normative values. Integrate Stage J6 only with independently justified fluxes or a qualified dynamic surface moisture model, and verify thermal, water, equipment and accepted-ledger closure. Reuse the 126-hour prefix and short transition cases as targeted regression tests, then repeat original annual scenarios. E5 remains HOLD.
