# EPB CLEAN B — qualified semantic migration candidate

One self-contained compact source/build/validation archive. This is a qualified **partial** migration, not the completed naming campaign. Based on EPB CLEAN A, not on a new calculation implementation.

## Run
- `START.bat`: native Rhino 8 build/install (Windows Rhino qualification still required; test on a new project first).
- `VALIDATE.bat`: full managed regression with additional legacy JSON wire compatibility gate; `--quick` for targeted qualification. Linux: `bash VALIDATE.sh` with .NET 8 and Python 3.
- `AUDIT.bat`: repeat source syntax, GUID/port and frozen numeric reference checks for CLEAN B.
- `VERIFY_HISTORY.bat`: verify recoverability of the original 20,516 files. History index no longer depends on changed active paths.

## Scope
386 original type mappings, 90 method mappings, 168 further property mappings (three overlapping type/property names already migrated in the first pass), 38 local/parameter mappings and one enum value. 683 of 689 distinct names from CLEAN A have mappings. 301 C# files renamed. Legacy numeric fingerprint field labels remain intentionally frozen (25 distinct names including mapped members used as anonymous JSON labels). `ScrewSlideSingleStageV` is a physical/normative term, not a development stage. Expanded inventory identifies 44 R7C–R7F types not covered by the original matcher. Additional historical namespace, path, diagnostic and wire-format migration remains open. No old CLR compatibility wrappers were added. External consumers of renamed public APIs must migrate and rebuild.

CLEAN B preserves old serialized property keys using explicit attributes and JSON naming policy resolver; it does not migrate the entire persisted schema to new wire names. The managed wire tests cover 160 serialized member metadata pairs, model and record old-key reads/writes and enum policy reads/writes (332 checks). 15 annotations apply to nonpublic properties absent from both serialized contracts; not counted. Native GH save/open and native compilation have not been run. 

## Results
See `audit/clean_b/FULL_REGRESSION.json` and `FULL_EVIDENCE.zip` (actual full second-pass run). `WIRE_COMPATIBILITY.json` separately records wire checks against the same compiled source; the runner was extended after that full run so future validation includes this gate. `MIGRATION_VERIFICATION.json` and the two residual CSVs record the migration boundary. All 184 GUIDs and 876 static port definitions unchanged; 90 baseline numerical reference files unchanged. Exact historical managed MONTHLY: 44 configurations, 88 full receipts, 528 state records; ordinary 15 projects, 155 targeted checks; HOURLY: 3 year runs, 280 checks, 15/15 byte-identical exports, 432 monthly vectors, 342144 device records. Full historical HOURLY and native 44-case qualification not run; new statutory multi-AHU MONTHLY remains unadmitted. Two naming collisions were found by compilation (type/method and local variable); both corrected before qualification. No normative equations were added or changed.

## Next
Complete the remaining naming families and compatibility boundaries before claiming CLEAN B finished. Later stages consolidate source layout, dead code, validation and release tooling. Do not remove historical proof or physical identifiers. Retain one compact archive.
