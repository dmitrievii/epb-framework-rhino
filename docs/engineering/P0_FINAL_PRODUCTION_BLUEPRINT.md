# P0 — Final canonical monthly production integration blueprint

Baseline: b0f4dead4622ac78e1ef18ff141bc747d4d9b612; PR 11, no merge. Managed CI 52327649427 passed. 150/192 blind comparative states, 234/264 historical precision-equivalent states, 7519 blind checks. Statutory closure and native Rhino runtime remain separate. This is a preparation document, not a qualification receipt.

## Reuse map (inspected at baseline)

- Core/TechnicalSystems/EawCanonicalGeneratorDispatch.cs: physical path, candidate roster, control policy, interval availability and allocation. National provider owns interval capacities and temperature-bin rules. Extend existing binding; do not introduce a second dispatcher.
- Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs: ApplyRenewableRoutes currently gates solar and changes biomass preset to Ef h solar woodchip; typed EawSolarDhwLoop currently only compares volume. Bind actual physical storage/register identity, not volume equality. Preserve backup generator identity.
- H5056PhysicalSolarIntegration: separate horizontal DHW preheat store, EN Method 2, HP-only validation; not applicable unchanged to shared gas-backed cylinder.
- H5056SolarStorageLossReconciliation: all-or-nothing same-owner loss replacement; independent pump evidence. Reuse ownership invariants.
- SolarStorageTransactionRuntime: hourly EN Method 3 + EN15316-5 atomic four-pass transaction; useful ownership precedent, not a monthly weather generator.
- H5056OrdinarySharedDistrictSettlement and H5050OrdinaryDistrictProduction: common district settlement and outer monthly posting. Existing admission scoped to residential natural ventilation or limited NWG DX; expand by independent service ownership, not a case-name branch.
- H5056BivalentMonthlyDispatchReceipt: validation-only temperature-bin trace; not production settlement. Reuse existing equation operators and canonical dispatch with joint runtime constraints.
- H5056ChpPhysicalDispatch: declared full/half/standby operating states, fuel HHV, heat, rejected heat, gross electricity, auxiliary, conversion loss; heating-only priority-year method. Extend to joint service inlet and actual storage ownership.
- H5050ScenarioMaterializer: independently materialize scenario equipment and topology; never copy installed energy into Allowable. Inspect call sites before modifying.

Paths are relative to src/IVANCALC.Eaw.* projects; H5056 classes reside in Normative.At2025/Standards/AT/OENORM_H_5056_1_2025; H5050 orchestration classes in Orchestration/National/H5050. Inventory is targeted, not exhaustive.

## Normative authority and method boundaries

H5056-1:2025-10 §10.1 directly checked: monthly solar delivery boundary is storage or external exchanger; external exchanger loss is handled separately under §7.5.4.1/2. Eq160 net yield = max(0, 0.95 * gross yield - collector-loop loss). Monthly usable yield limited by relevant demand including applicable losses. Use §10.1–10.2, Eqs160–177 and Tables50–51 for the national monthly method; verify exact remaining equations locally before coding. Do not apply an hourly controller or fabricated hourly weather to a monthly normative calculation. Explicit project inputs and normative fixed values are different authorities. Do not import Table49 fixture parameters.

H5056-1 §9.3 Eq145 and §9.4: directly checked combined HP runtime and part-load must use sum of heating and DHW runtimes in each temperature interval; DHW sink follows Table16. Alternative/parallel boundary ownership must be explicit. §18 boiler selection and Tables41–45 HP performance require applicable product/default evidence. Exact joint interval allocation remains source-open where marginal data do not determine it.

H5056-1 Table68 directly checked as default efficiency/standby authority; verify actual technology, load mode, HHV/LHV and applicable rows locally. Missing half-load data must not be inferred. Heat-led scheduling is separate from rating.

H5058-1 Eq25 purchased cooling and OIB RL6 §7 conversion factors: existing blind README reports missing district cooling factor. Recheck original documents locally. Separate physical cooling energy from PEB/CO2 indicators; no district heating factor substitution. H5056 Eq15 zero floor retained.

## Implementation sequence

P1 Solar: complete small case using actual cylinder ID/register/return and pipe loss authority; distinguish national monthly method from hourly engineering method. Bind to H5056 definition, resolve monthly gross/net and demand cap, storage/exchanger loss and pump ownership, reduce backup inlet once before generator settlement. Keep source-open comparative classification where appropriate. Then complete large recipe independently. Negative controls absent register, wrong zone, disconnected return, same-volume wrong cylinder. Zero solar, zero demand, surplus, backup-only, energy balance, pump uniqueness. Target +12 conditional.

P2 District: use existing shared heating settlement, compose independently owned cooling and ventilation ledgers, do not duplicate common mains, exchanger or generator. Preserve zero heating duty with nonzero DHW/cooling. Verify explicit authorized district cooling factors or keep affected indicators held. Target +6 conditional.

P3 Bivalent: author actual boiler selector and connected plant; use canonical dispatch and national interval availability; alternate and parallel policy, exact threshold owner, joint heating/DHW runtime and capacity, independent backup conversion and auxiliaries. Test threshold, overload, zero demand, backup-only, HP-only, conservation. Target +12 conditional.

P4 CHP: author through Zone Manager before graph freeze, not mutation of plan.Systems.Chp. Explicit rating/efficiency, heat-led schedule, storage and backup. Reuse H5056ChpPhysicalDispatch; extend joint heating/DHW service allocation. Gross electricity is coproduct, not automatic credit; post electricity separately in H5050. Test full/half/standby, zero load, rejected heat, backup and HHV/LHV consistency. Target +12 conditional.

## Common acceptance

One autonomous Codex campaign; separate locally qualified commits P1–P4; one final push. No merge. No diagnostic-only completion. Keep original incomplete recipes as negative controls where completed designs differ; record new inputs before running, never fit historical receipts. Six independent scenario identities through ordinary Calculate, no historical IDs or provider fallback, no frozen baseline changes or relaxed tolerances. Preserve 150 blind and 234 historical states; target 192 blind, then requalify 264 historical. Report holds by missing input, missing implementation or unresolved source authority. Monthly service conservation and unique owner posting; independent analytical checks, not just self-consistency. Pinned .NET8 managed and five suites; local quick exact-comparison failures tracked separately; native Rhino host acceptance still required. Do not equate comparative results with statutory admission. Run full regression before push; report commit sequence, state counts, residuals, remaining source gaps and CI status.

## Preparation limitations

No production code changed by P0. Targeted code inspection and H5056 source excerpts only; exact remaining source clauses and all call sites require local verification before implementation. No new numerical or runtime qualification is claimed. The 192/264 targets are conditional, not permission to invent missing normative data.
