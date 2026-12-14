# R7H2 Windows / Rhino acceptance checklist

1. Compile `build_fast.bat`; capture full stdout, `production.compile.binlog`, and gate summary. Stop at the first C# error.
2. Compile and run `build.bat`; verify existing R7C research tests including new R7H2 cases, R7H1 ownership tests, and source gate.
3. Open a clean GH definition, navigate `Zone Manager -> Systems -> Building`; verify Generation, Distribution and Storage are editable in the four-column table.
4. Create two different generator groups and a shared circuit; switch System Sets and verify the physical equipment list and generator IDs do not change.
5. Assign the same circuit to two zone emitters; change design supply/return once and verify both zone references show the new data.
6. Disable one emitter or set rated power to 0 W; verify other zones retain service and building generators/circuits/storage remain intact.
7. Create a plant + storage charge link; test deleting linked generator — fail closed and retain storage connection.
8. Open a legacy R7G R3/R7H1 .gh with identical shared generator definitions; ensure one building-owned generator after migration; save and reopen without duplicate records.
9. Open a legacy fixture with the same generator ID but different capacities in separate System Sets. Expect `EAW-R7H2-MIGRATION-HOLD`, preserved original JSON after save/reopen, and no accepted Calculate execution.
10. Confirm drafts are still excluded from accepted Calculate unless explicitly qualified, and all legacy model regression scenarios still produce matching results.

Qualification status on packaging: **NOT RUN**. No evidence of compiled native GHA or Rhino end-to-end tests is claimed.
