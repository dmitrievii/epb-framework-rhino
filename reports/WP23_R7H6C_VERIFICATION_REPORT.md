# WP-23 R7H6 C — Verification report

## Disposition
Compiled, focused numerical research candidate. Parent R7H6 B source gate PASS; production Calculate unchanged. See R7H6C_README.md for implementation details and limits.

## Executed tests (.NET SDK 8.0.423, Linux)
| Suite | Result |
|---|---:|
| R7C generation | 130/130 |
| R7E storage | 113/113 |
| R7H3–H6 coupled topology | 196/196 (14 new) |
| WP05 R5 multizone | 63/63 |
| Total | 502/502 |

New tests cover generator plus pump carrier receipts, matrix terminal and ambient reconciliation, two pipes sharing the same ambient zone, negative cooling heat / positive electricity, storage-only delivery without repurchase, charge/discharge closure, DHW useful enthalpy and carrier distinction, accepted-hour aggregation, duplicate hour, duplicate distribution receipt, corrupted zone gain, corrupted generator carrier receipt and foreign snapshot. Inherited tests include active heating/cooling, substeps, storage, generation allocation and transactional matrix behavior.

## Actual numerical example from test runner
- Direct hydronic coupled hour (first hour of two-hour synthetic fixture): electricity 0.11354015749699146 kWh, terminal heat 0.39453004638598083 kWh, ambient heat to zone 0.057511541424078189 kWh, maximum individual node closure residual 4.9960036108132044e-16 kWh.
- Sequential canonical DHW example: carrier input 0.5 kWh, actual useful DHW enthalpy 4.0705 kWh, with initial tank inventory supplying the balance. No double counting of tank energy.
- Tests verify matrix delivery and ambient heat exactly to numerical tolerance; the inherited ISO matrix first-law gate independently checks the thermal state. This is not an independent whole-building energy ledger closure across all end uses.

## Builds
- Ordinary Grasshopper stub target: PASS, zero warnings/errors (compiled via topology test project).
- Monolithic Grasshopper stub target: PASS, zero warnings/errors. This resolves the interrupted B monolithic check for the new C source.
- First ordinary build attempt encountered stale dependency metadata (missing Ivancalc namespace); ordinary restore resolved it before successful build. Monolithic separately restored.
- Source inventory: 696 production C# files; all source bytes compared equal to the compilation tree. No compiled binary is offered for Rhino installation.

## Remaining boundaries
District-cooling rejection/thermal network boundary and intermediate generator transfers are not available from the qualified source receipts and are rejected if active. Boiler/district-heating classification implemented but dedicated new ledger test fixtures for them not run. Unknown boiler fuel class explicitly unresolved. Generator conversion losses are retained as unallocated boundary flows, not inferred indoor gains. Whole building ventilation/lighting/renewable/electric export, dynamic controllers, shared hydraulic networks and production national reporting integration remain pending. No full-year benchmark, broad regression campaign, Windows Rhino execution or normative certification. Prior HF1 blockers and B3 external charging-control inconsistency remain open. Ledger is not additive to legacy reporting totals.
