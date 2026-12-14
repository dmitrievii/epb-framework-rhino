# Phase 7.23.12 — Stage E RC1 Repair7: OIB RL 6 September 2025 primary-source closure

## Primary source

- **OIB-Richtlinie 6, Ausgabe September 2025**, document ID **OIB-330.6-138/25**.
- User supplied PDF: `oib-rl_6_september_2025.pdf` (not embedded in the source ZIP; it remains with the requester).
- PDF SHA-256: `bc35d3dee230bd379eee954db3adef35bf93d26e8afa65c012a0d5b0d86d722d`.
- Normative reference sections **8 (printed page 15 / PDF page 17), 8.1 (16 / 18), 8.2.1–8.2.2 (16 / 18), 8.2.3–8.2.7 (17 / 19), 8.2.8–8.2.12 (18 / 20), 8.3 (19 / 21)**.

## Changes relative to Repair6

1. **OIB source verified**: all 12 §8.2 families and the §8.3 direct-electric comparison, instead of preliminary 2023 cross-edition claims. The source-verification state is `Oib2025Verified`; **all three H5056 numerical closure booleans stay false**.
2. §8.2.11 **Gas-Wärmepumpe**: family motor / gas absorption / adsorption/zeolite, sliding operation, unconditioned and building-central. Heating storage **none**; DHW **indirect heat-pump storage**, after-1994 loss family, unconditioned with insulated connections; DHW shared with heating.
3. §8.2.12 **Kraft-Wärme-Kopplung**: Otto, Diesel, fuel cell, Stirling, modulating/sliding, unconditioned and building-central; **no heating storage**, indirect post-1994 DHW storage, combined heat/DHW.
4. §§8.2.7–8.2.10: **declared physical family** (brine, borehole, groundwater, direct evaporator) explicitly distinguished from the printed **reference air/water heat pump**. `DeclaredPhysicalFamily` is not overwritten, and user-installed heating never changes due to OIB comparison.
5. §8.3: reference system is a non-modulating air/water HP, `f0=0.36`, 40/30 °C surface heating and electronic room regulation; heating storage none; indirect heat-pump DHW storage; combined heating/DHW, circulation OFF for category 1 and ON for categories 2–12; actual direct-electric heating remains independently selected.
6. OIB page 15 **A–F** boiler reference factors transcribed for manually-fed solid, automatic biomass, liquid, gas; `f0=0.36` for the air/water reference heat pump. These are **reference inputs**, NOT proven H5056 supplier model outputs.
7. §8.1 pipe-insulation ratios marked **“vor 2025”** are no longer forced indiscriminately when installation year is unknown. The reference contract has `DistributionForYear(year)` and uses nullable H5056 authoring fields. Unspecified attributes inherit project/provider values under section 8's introductory rule. This changes H5056 input preparation compared with Repair6 and **requires numerical regression**.
8. DHW heat-pump store preview **does not** report losses using ordinary `IndirectPost1994` H5056 formulas as an unsupported surrogate for the explicitly distinct `Wärmepumpenspeicher` loss family. Pending a validated H5056 HP-storage loss path, the preview remains null for HP storage; it must not be sold as a complete monthly computation.
9. `Zone Manager → Systems` reference rows and StageG diagnostic use **source-verified / H5056 numerical pending** instead of the outdated “OIB2025 unverified” text.
10. Informational and GHA filename versions updated to Repair7 (without changing `AssemblyVersion`, ComponentGuid, GH serialization, normative calculation engine).

## Coverage / exclusions

All 12 §8.2 sources and §8.3 are now source-described in `StageGOibReferenceEquipmentCatalog`. **This is NOT the same as 13 normatively executable H5056 routes.** Unvalidated generation, heat storage and DHW calculations still block `RequireNormativeClosure()` — deliberately. OIB's own introductory rule says unspecified reference-equipment attributes follow planned equipment. This must be implemented in its correct physical context, not by inventing defaults.

**Remaining numerical and integration tasks:** H5056-1 and H5056-2 strict independent fixture-by-fixture oracle for generator A–F, f0, storage losses incl. distinct heat-pump store, combined DHW, actual/reference ledger separation, monthly sensitivity with BF and Pn; true Windows Rhino/GH `.gha` build and `GetTypes/PriorityLoad`, full GH roundtrip, and binding verification of source readouts.

## Verification performed

- `python scripts/CHECK_REPAIR6_REFERENCE_EQUIPMENT.py`: **50 PASS / 0 FAIL**, updated to check old/new source verification states without lowering H5056 fail-closed condition.
- `python scripts/CHECK_REPAIR7_OIB2025_PRIMARY_SOURCE.py --pdf <official_pdf>`: **69 PASS / 0 FAIL**, including explicit PDF §8 heading / contents and A–F / f0 checks.
- CRC/inventory/hash of final full ZIP and comparison to Repair6 are reported in package manifest.
- **No .NET SDK or Windows Rhino runtime in this environment:** NO native C# compiler run, NO H5056 numerical regression run, NO native UI tests. Static checks and source verification alone do not imply release readiness.

## Important engineering separation

`OIB reference` = normative source used for deriving allowed `EEBzul` / `PEBzul` comparison (where applicable). `Actual physical system` = the installed system and user overrides. Choosing a system technology is permitted even if it differs from the reference. Only an unimplemented H5056 route, incomplete source-specific data or a real technical conflict may block calculation — not a reference-versus-actual difference by itself.
