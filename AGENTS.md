# EPB Rhino engineering instructions

Read `docs/engineering/START_HERE.md` and your assigned task only. Do not scan the entire repository or history by default. Use `OPERATOR_CATALOG.md` and `operator-index.tsv` to find the required functions, then read the exact implementation and its tests. The baseline is alpha.45 SOURCE_GRAPH_PARTIAL, NOT production admission for new Multi-AHU.

## Non-negotiable engineering rules
- Prioritize ordinary normative AT MONTHLY through Zone Manager → EPB Model → Calculate. Do not substitute aggregated hourly or a separate diagnostic route.
- Reuse previously qualified B8110/H505x operators and documented validated conventions. Do not reopen ArchiPHYSIK comparisons without a demonstrated discrepancy. Target historical normative agreement ≤0.01 kWh/(m²·a); retained exact managed regression is an additional separate criterion.
- Physical device IDs, GH GUIDs/ports, building/zone ownership and independent Actual/Reference/Zul × RK/SK stay intact. One physical equipment owner, one settlement. Never duplicate shared losses or fan electricity across branches. Presets populate editable physical inputs; no validation-case-specific production rules.
- Missing inputs are open/not supported, not zero. Do not bypass a guard or force `SourceInputsClosed`, `StatutoryAdmission`, or completed statuses. A source-open diagnostic is not national production evidence. Promote only after a real end-to-end case and relevant authority are established.
- No new equations without documented need, provenance, scope and tests. Do not recast a useful thermal load as a generator inlet; use the proper service/energy boundary. Heat and cold are distinct, including reversible equipment. No alternative production solver per configuration.
- Do not modify frozen fixtures, historical receipts, qualification records or `docs/engineering/baseline-lock.json`. Add new tests and evidence; changing historic baseline requires explicit human approval and separate review.
- Worker owns only its designated directories/files. Contract changes go to Master first. No worker edits `At2025EawCalculationOrchestrator`, ordinary Calculate dispatch, H5050 publication, common build/CI/validator, or other worker code without Master coordination. The model worker may change graph authoring, not unilaterally admit a solver. Only Master bumps version and packages release.
- Regenerate manifests locally before development validation; do not commit generated manifest changes on feature branches. `python build/dev_validate.py --quick` checks the frozen baseline, runs the existing regression and all registered new tests. Full mode is reserved for integration and release. Never commit bin/obj/runs/artifacts/dist or credentials.
- Report new actual calculated outputs, physical IDs, 12 monthly vectors, energy-balance residuals, negative controls and unresolved cases. Existing PASS counts alone do not complete a new task. State whether tests exercised managed stubs, ordinary Calculate, or native Rhino. No claim of native qualification without Windows/Rhino evidence.
- All changes through independent Git branches and reviewed PRs into `integration/monthly`; only the integration branch merges into main after full CI. No force pushes. Never publish rights-restricted reference materials publicly without approval.


## Universal Physical Engine — Codex execution contract
The alpha.45 description above is historical context, not a current qualification claim. At session start record git HEAD, branch, dirty status and latest available qualification evidence. Read docs/engineering/CODEX_WORKFLOW.md before implementation. Resolve conflicts between historical task descriptions and current evidence explicitly. The current program targets ordinary Calculate across 44 configurations × six independent states (264); verify the actual inventory and report blocked, failed, passed and unexecuted states separately.
Master integration work may modify shared orchestration within the assigned scope. Preserve all frozen baselines and scientific assertions. Never substitute historical providers, fixture-specific coefficients, reference-output replay or diagnostic-only routes for physical execution. Do not merge without explicit approval.

## Normative source access

The licensed normative PDF library is external to Git and must remain read-only. Set `EPB_NORMATIVE_LIBRARY` to its root. The default is `Documents/EPB_Normative_Library` under the current user's home directory. Run `python build/verify_normative_library.py` before physical qualification. The verifier checks manifest coverage, file sizes, SHA-256 and registered PDF paths. Never copy or commit normative PDFs.

Before implementing or correcting a physical calculation operator, inspect the applicable PDF in `docs/engineering/normative-source-registry.json` directly. Record the exact edition, clause/section, annex, table or equation, and PDF page in the implementation contract or qualification evidence. Repository summaries and reconstructed equations are not normative authority. If the manifest or required source fails verification, stop physical implementation and report the source-closure blocker.

## Worked-example qualification contract

Before changing a physical operator, consult `docs/engineering/worked-example-registry.json` and use existing validated inputs, intermediate values and expected outputs before synthetic cases. Reproduce the reference sequence, record the first canonical divergence, correct the physical mechanism, and rerun all affected configurations and independent Actual/Reference/Allowable states. Preserve examples, intermediates, frozen receipts and baselines. Do not add configuration-specific corrections, offsets, calibration factors or provider fallbacks. If a worked example conflicts with the PDF, document and investigate both sources; silently overriding either is prohibited.

## Dual SDK execution lanes

GitHub Actions and release qualification use the repository `global.json` with the validated .NET 8.0.423 CI SDK; this is the authoritative scientific lane. Local compatibility work may set `EPB_LOCAL_SDK=1`, which uses the exact SDK in `build/local-sdk.json` through `build/local_dotnet.py` without changing `global.json`, target frameworks, integrity manifests or qualification assertions. Local results are development compatibility evidence, never .NET 8 or native qualification.
