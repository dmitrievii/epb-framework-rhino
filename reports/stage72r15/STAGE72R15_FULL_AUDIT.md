# Stage 7.2R15 — native shared generator/storage dispatch: implementation candidate

**Basis:** R14 full ZIP, SHA-256 `ffe55491c62acb4c4d4a0ac4bd04db57ffb59b8395d94dcd44159a248a4223f5`.

**Status: PARTIAL / NOT BUILD-VERIFIED. Production H5050 closure: HOLD.**

## Implementation

1. `Stage72R15NativeSharedStorageDispatchBridge.cs` dispatches frozen physical generators into **one** explicitly declared physical store by invoking the existing `StageHHourlyStorageProductionRuntime.Step` (heating-only) or `StageHTankInTankDispatchRuntime.Step` (heating + explicit potable draws). Both call the existing Stage H native generator physics; R15 does not implement a second generator or storage algorithm.
2. A real hourly generation controller state and tank temperature state are propagated over 8,760 or 8,784 hours, independently for SITE and REFERENCE.
3. Generator-owned fuel/environmental input and conversion losses are emitted once per generator-hour. Heat transfer records use `generator → storage → heating/DHW`. There is never a generator → consumer storage-bypass, nor allocation of a physical generator's fuel to services.
4. Combined tank-in-tank keeps heating water and potable water thermodynamically separate. Potable draw volume, inlet temperature and minimum outlet temperature require explicit independent hourly evidence. The R13 *physical enthalpy edge* for DHW tracks energy drawn **relative to the cold-water inlet**, not certified useful DHW energy. Under-temperature, low-grade and unmet delivery are blocking. Above-setpoint energy remains physical enthalpy, not an asserted national useful-energy figure.
5. A fixed authored enthalpy reference is required. `R13.Node.StorageCapacityKwh` is checked against the physically calculated maximal enthalpy under the restricted uniform-tank model. It is not interchangeable with nominal *usable storage* over an arbitrary temperature span.
6. Both the locally calculated full heat balance and the existing R13 frozen graph audit must pass before a source-driven `SourceYear` is exposed. Signed ambient gains are rejected, not silently clipped, because the R13 storage-loss contract currently admits nonnegative losses only.
7. Standard `Phase44ComponentRuntime` conditionally selects R15 from model-supplied independent yearly plans and weather, and the **single frozen Zone Manager heating system's** `ResolvedGenerationPlant` and `ResolvedHourlyStorage`. Simultaneous R14/R15/R13/R9 ownership attempts are HOLD. H5050 posting totals are unchanged.
8. R15 status is transmitted as a distinct `NativeR15SharedStorageDispatchStatus` to the national orchestrator, which logs a non-posting `EN15316-STAGE72R15-STORAGE-H5050-HOLD` diagnostic.

## Source and test gates

| Gate | Status in this session |
|---|---|
| Baseline R14 ZIP SHA-256 | Verified, matches previously published value |
| Source structural/contract assertions and C# lexical delimiters | PASS (static Python/Pygments) |
| R15 test project (14 authored assertions, 8760/8784, heating, tank-in-tank, bivalence, negative cases) | **NOT EXECUTED** — .NET SDK unavailable |
| .NET 8 strict monolithic Grasshopper build | **NOT EXECUTED** — .NET SDK unavailable |
| Cold-load and component/type inventory | **NOT EXECUTED** |
| Full R2–R14 regression | **NOT EXECUTED** |
| Actual Windows/Rhino 8 | **NOT EXECUTED** |
| ZIP CRC / internal source inventory | Verified at packaging |

No pass counts, warnings, compiler success or production certification are inferred from previously published R14 results. Test and compilation output for R15 requires a real SDK in the verification environment.

## Physically/normatively unresolved (hard HOLD)

- The existing homogeneous tank and two-mass tank-in-tank runtimes explicitly identify as *research physical models*, not an independently audited complete implementation of EN 15316-5 Methods A/B. Real storage stratification, multiple exchangers, storage-mounted backup and control-dependent auxiliaries remain out of scope.
- Chillers, cold/ice stores, CHP, fuel cells, simultaneous direct bypass and storage, and multiple storage vessels are not admitted in the R15 physical route.
- R13 currently treats storage ambient losses as nonnegative; *real* ambient gains require a signed physical provenance operator, not clipped loss.
- Hourly circuit plans, potable draw and climate must originate in a real, independent source. R15 does not generate all services' hourly plans from Zone Manager or ordinary Calculate, and string evidence alone is not proof of upstream execution.
- R15 does not itself loop through the fully coupled R11/R12 ISO 52016 iteration or implement end-to-end convergence with source/storage dispatch on each iteration.
- National H5050/H5056/H5058 source-exact posting reconciliation is still absent. Existing national monthly results must not be replaced or augmented by the research R15 fuel receipts.

## Next required verification

Install/restore .NET 8 SDK; run `reports/stage72r15/RUN_STAGE72R15_OFFLINE.sh` and strict monolithic stub gate from a clean ZIP; resolve compilation/test failures if found; then complete real hourly circuit source integration, signed ambient heat exchange, EN 15316-5 method compliance, and physically identical H5050 carrier/device reconciliation before lifting HOLD.
