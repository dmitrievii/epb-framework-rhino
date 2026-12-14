# Stage 7.2R10 — implementation and normative boundary

**Decision:** one complementary EN 15316 + ÖNORM H 505x physical method, one device energy ledger, no dual normative profiles. Stage R10 is a physically motivated ISO 52016 re-execution bridge; it is **not** evidence that Austrian H5050 certification is complete.

## Closed operations

1. R9 circuit heat and pump heat partition projected onto explicit ISO 52016 zonal convective and radiant source arrays without creating another pump electricity owner.
2. Original ISO 52016 materialization/annual hour axis and initialization remain unchanged. Prior nonzero system heat sources block R10 to avoid double counting.
3. Real `EawIso52016HourlyExecutor.ExecuteWithTrace` is invoked with added sources; its hour-by-hour delivered terminal energy is compared against source circuit delivery. **Source-side text receipts alone cannot pass R9 anymore**.
4. Independent physical audit checks the actual post-feedback signed zone energy.
5. Injection-mismatch, missing source partitions, incomplete circuits, unknown zones, source-side spoofing, absent executor trace, and all-zero hour completeness tested.

## Open normative / production blockers

- Ordinary `Zone Manager → Calculate` is not yet an integrated fixed-point dispatcher that generates source-backed independent hourly heating/cooling/DHW circuit loads and immediately reruns ISO52016 for BOTH climate scenarios.
- R10 does **not** introduce new normative distribution or pump control coefficients. The explicit zone radiant/convective split is author-supplied rather than silently assumed.
- At present, R10 is callable from the Grasshopper runtime for a prepared plan and materialization, but there is no automatic complete production source-day/year construction across every physical circuit.
- No full H5050 device-identity proof for all pumps, fans, generators and auxiliaries; production `H5050 Closure` remains **HOLD**.
- Does not resolve shared-generator heat/fuel attribution or EN15316-5 storage ownership for every topology.
- Strict-stub API loads and numerical tests are not a substitute for native Windows Rhino 8 tests.

## Reproduction

Run `scripts/RUN_STAGE72R10_POST_PUMP_ISO.bat` on Windows with .NET 8, or Linux `scripts/RUN_STAGE72R10_POST_PUMP_ISO.sh` with .NET 8 and available offline NuGet packages. R10 live fixture uses an actual full-year ISO 52016 model, not a copied baseline result.

Final environment, explicit test counts, and hash inventory are recorded in the release manifest and `reports/Stage72R10_TEST_EVIDENCE.txt`.

## Final clean ZIP gate (2026-11-01)

Independent re-execution directly from the unpacked release snapshot:

- R10 core `12/12 PASS`.
- R10 actual annual ISO52016 `9/9 PASS` with 1W × 8760h = 8.760 kWh explicit added zone heat.
- Full strict-stub Grasshopper monolith .NET 8 build: `0 errors, 0 warnings`.
- Strict monolithic cold-load: `4137` reflection types, `2445` source-defined types, `135` GH components, `0` external IVANCALC assembly references.
- Build uses Linux .NET 8 stubs, not a Windows Rhino8 launch.
