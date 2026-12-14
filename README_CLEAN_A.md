# EPB CLEAN A — Architecture audit, naming registry and numerical baseline freeze

**Status: audit completed; no production refactor or deletion performed.** Base: `REF18E_CLEAN_COMPACT.zip`, SHA-256 `f6f7e225a0d5be91eb6812a0aba27d3de71aa5870256b9094a0672ee3578504e`. All 1,819 files in `src` and all existing distribution inputs (6,983 manifest entries) remain byte-identical. The existing native assembly/version and component IDs are not changed. The single cumulative ZIP includes the original compact executable validation and historical store.

## Use

- Install: `START.bat` (existing Rhino build/install; Windows Rhino qualification remains separate).
- Recheck numerical baseline: `VALIDATE.bat` or `VALIDATE.bat --quick`; Linux `bash VALIDATE.sh`.
- Reproduce the architecture audit on the unchanged tree: `AUDIT.bat` or `bash AUDIT.sh`. Requires Python and .NET 8; the audit rebuilds the managed project, runs two Roslyn syntax profiles, evaluates MSBuild items, and extracts managed IL metadata. Optional `--base-zip <path>` enables duplicate compressed-payload estimates. Results are written to `runs/audit/`, not the distribution manifests. Temporary/raw audit output may be hundreds of MB; do not include it in subsequent release packages.
- Verify original source and numeric references before edits: `python tools/clean_a/verify_freeze.py`.

## Main results

| Item | Count |
|---|---:|
| Production/standalone C# projects under src | 27 |
| C# files under src | 971 |
| Distinct syntax type identifiers (qualified name and generic arity) | 4,003 |
| Historical-name candidate types | 386 |
| C# files with candidate historical filename | 302 |
| C# files containing a candidate type declaration (including partial declarations) | 304 |
| Candidate types declared public | 358 |
| Candidate types with proposed draft name | 380 |
| Candidate types needing context before a name can be proposed | 6 |
| Candidate rows with proposed simple-name collisions | 8 |
| Historical-name identifier tokens (distinct spelling / source sites) | 689 / 6,436 |
| ComponentGuid declarations and unique literal GUIDs | 184 / 184 |
| Concrete component roster entries | 141 |
| Historical candidate types owning a GUID | 32 |
| Serialization-site union | 1,270 |
| Additional potential literal/name/reflection/resource anchors | 7,189 |
| Managed assemblies | 25 |
| Managed IL method-reference token sites / internal sites | 484,266 / 204,301 |
| Exact duplicate groups / redundant copies | 176 / 479 |
| Maximum duplicate compressed payload saving (not a deletion approval) | 2,482,773 bytes |

The broader inventory includes Ref/R/H, Stage, Phase, WP and infixed identifiers, not just filenames beginning with Ref. Names are candidates under explicit patterns; ordinary physical stage terminology must not be blindly removed. All proposed names are NOT_APPROVED; the registry is a migration worklist rather than an executable replacement map. 80 rows flagged CRITICAL, 288 HIGH, 18 REVIEW. The six types lacking proposals carry H5056 phase-specific finding/semantic-state meanings requiring context review. Eight draft rows collide with existing or other proposed simple names.

## Audit index (`audit/clean_a/`)

- `AUDIT_SUMMARY.json`, `AUDIT_PROVENANCE.json`, `AUDIT_REPLAY_VERIFICATION.json`: scope, identity and independent replay.
- `semantic-naming-registry.csv`: per-type old qualified name, draft proposal, domain, risk, references, conditional profiles, contract flags and approval state.
- `historical-identifier-inventory.csv`, `external-name-references.csv`: historical identifiers beyond types, textual references outside production C# (tests, tools, contracts, etc.).
- `contracts-native-syntax.json.gz`, `contracts-managed-syntax.json.gz`: Roslyn source inventories, public declarations, GUIDs/port-registration syntax, persistence and reflection candidates, exact locations, conditional directives. Native syntax parsing is not native compilation.
- `project-edges.csv`, `project-graph.json`, `grasshopper-msbuild-*.json`: XML dependency declarations and evaluated Grasshopper project inputs for managed and native monolithic profiles. All literal project reference paths present in the scanned package.
- `managed-metadata.json.gz`, `managed-method-reference-graph.json.gz`, `managed-type-reference-graph.json.gz`, `managed-assembly-edges.csv`: compiled managed metadata and grouped IL method-token edges. Virtual calls identify declared targets; reflection, native-only methods, runtime dispatch and unresolved generic TypeSpec targets prevent a complete liveness proof. The 25 compiled assemblies are the managed GH build closure, not every project in the source tree. Type graph is a projection of observed method refs, not every possible type dependency.
- `grasshopper-guid-freeze.csv`, `grasshopper-port-contracts.json`, `serialization-anchor-freeze.json.gz`: compatibility anchors. 184 literal GUID sites include components/other GUID-bearing definitions, not 184 concrete components; concrete roster has 141 entries.
- `package-file-inventory.csv`, `duplicate-content-groups.csv`, `unreferenced-name-review.csv`: disposal policies, exact duplicates, candidates for additional reachability review. **No deletion is authorized.** Nine historical types lack observed nondeclaration name refs and bound managed internal target refs; five have Grasshopper GUIDs. Absence of these observations is not proof of dead code.
- `BASE_MANIFEST.json`, `source-freeze.json`, `numeric-reference-freeze.csv`, `FREEZE_VERIFICATION.json`: frozen source and numeric reference set (90 files: ordinary monthly + 88 full comparative receipts + hourly baseline digests).
- `BASELINE_VALIDATION.json`, `BASELINE_EVIDENCE.zip`: new full managed regression from the immutable CLEAN base, not copied prior PASS markers.
- `history-active-path-dependencies.json`, `HISTORY_VERIFICATION.json`: old archive restoration relies on 6,961 unique active paths, including all 1,819 source files. Before changing/removing these paths in CLEAN B, detach corresponding old bytes into the content-addressed history, update its index with exact old hashes, and run VERIFY_HISTORY. This is a mandatory migration gate, not implemented in A because no old files changed.

## Numerical baseline — fresh managed replay

- Managed build: 0 errors, 0 warnings.
- 15 ordinary MONTHLY projects, 90 states, 155 targeted checks; 44 historical configurations, 88 exact full receipts, 528 exact states; 24 guards.
- AHU: 58 original checks, 32 rebind checks (12 additional; total unique targeted count 70), 35 HF5 module checks.
- Three annual HOURLY scenarios: 280 checks, 342,144 device receipts, 432 monthly vectors, 15/15 byte-identical exports.
- Native branch syntax check: 5 existing scenario files, plus both audit syntax profiles (971 files each, zero parse errors).
- Historical archive content verification: 20,516 original files. All old source/input hashes preserved.
- No native Rhino compilation/host runtime or saved-GH compatibility replay, no entire historical HOURLY corpus, no new statutory multi-AHU MONTHLY admission. The 44-case result is managed historical parity, not a new independent normative source qualification.

The audit runner was replayed against unchanged inputs; managed and native syntax inventories and IL counts reproduced, and nine CSV tables and the summary were byte-identical. The combined command exceeded the execution limit during inventory output; that phase was rerun separately against the replayed raw inputs and completed. No calculated baseline reference was regenerated.

## CLEAN B mandatory policy

1. Preserve original bytes referenced by the history index before editing; verify complete historical recovery. Freeze component GUIDs, explicit parameter/port contracts, persistent keys, physical IDs, normative labels and resource logical names. Do not change runtime provenance strings merely to make them prettier.
2. Approve proposals by responsibility, resolve collisions, distinguish private symbols from public/serialized interfaces, and use symbol-aware rename or explicit scoped migration. Do not use global regex replacements. Include both conditional branches, tests, manifests, solution/build references and string/nameof/reflection anchors.
3. Keep the existing standard names (H5056/H5057/H5058/H5050, ISO/EN identifiers). Retain adapters or compatibility aliases where externally referenced; preserve old `.gh` files and public contracts until native qualification. Existing version and native assembly identity are unchanged by CLEAN A.
4. First batch: internal names with no contract dependency after review. Second: coordinated domain-specific runtime names. Last: GH/public/serialization names with explicit compatibility witnesses. Numeric source operators and equations unchanged. Run quick validation each batch and full validation at batch boundaries.
5. Do not remove any type based on token or IL call count. Remove only after reachability, native host discovery, persisted-file compatibility and validation references are closed. Consolidate historical tooling and reports without losing normative evidence. Do not accumulate raw audit outputs in new releases.

## Packaging

All original compact package files are retained. The audit is added to the same ZIP, with a new package manifest; no previous release or separate downloads required. The base source lock still protects the original build inputs. The audit-only payload is temporary project documentation; future campaigns should retain a concise final rename crosswalk and compatibility evidence rather than accumulating multiple complete scanner dumps.
