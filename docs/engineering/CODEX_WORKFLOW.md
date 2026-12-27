# Universal Physical Engine — Codex workflow

## Session entry
Record git status --short, git branch --show-current and git rev-parse HEAD. Preserve user changes. Read AGENTS.md, ENERGY_CONTRACTS.md and relevant operator catalog entries. Historical alpha.45 task files are context, not proof of current status. Locate latest committed qualification evidence and CI for the exact HEAD; do not infer current pass counts from chat history.

## Physical target
Ordinary Austrian MONTHLY Zone Manager → EPB Model → Calculate must execute independent Actual/Reference/Zul × RK/SK states through a common physical graph. Target inventory: 44 configurations × six states = 264; reconcile against executable inventory before reporting. Materialize independent equipment and operating calendars, coupled heating/DHW/cooling/ventilation, distribution, storage, solar, CHP and bivalent dispatch. Bind Annex C two-pipe operating inputs and return temperatures to physical topology; recover heat only through documented service boundaries. These are targets, not claims of implementation.

## Scientific invariants
One physical owner and one energy settlement; preserve units, signs, monthly periods, energy carrier and service ownership. Missing authority is a typed blocker, never zero or guessed input. Use source-exact equations with provenance and applicability. No fixture-specific rules, replay of expected values, hidden historical provider fallback, tolerance relaxation or guard bypass. Preserve frozen fixtures and baseline locks. Record first divergent monthly operand and trace upstream before modifying a solver.

## Execution loop
1. Inspect relevant implementation, tests and normative authority; identify smallest causal defect.
2. Run baseline and targeted regression; record command, exit code and evidence path.
3. Implement generalized physical correction and positive/negative tests.
4. Run python build/dev_validate.py --quick; inspect script and use its supported full mode for integration. On Windows DEV_VALIDATE.bat is an interactive wrapper; prefer direct Python in automation. Use python build/managed.py --solution for managed build checks where applicable. Use existing AUDIT and VALIDATE scripts according to README and package/development distinction.
5. Iterate on failures locally; distinguish environment failures from physical failures. Never change scientific assertions to make CI green.
6. Run full ordinary Calculate inventory using existing registered harness; discover exact invocation from current source and CI rather than inventing a command. Report monthly vectors, residuals, state identity, source authority and first divergence. Native Rhino acceptance is separate; START.bat --build-only is a native build, not host acceptance.
7. Review git diff and commit scoped source/tests/documentation only. Do not commit generated outputs or credentials. Follow branch ownership; no force push or merge without approval. Verify CI against exact commit if accessible.

## Completion receipt
Record base/head SHA, changed files, commands and exit codes, exact test scope, passed/failed/blocked/unexecuted counts, evidence paths, remaining blockers with source locations, and next executable task. If a command cannot run, report NOT RUN and reason. A green managed suite alone is not native or statutory qualification.

## Local setup
Windows, .NET 8 SDK, Python 3, Rhino 8/Grasshopper for native tasks. Check dotnet --info and python --version; inspect pinned SDK/package requirements before restoring. Do not install or modify Rhino without user approval. Existing README governs build and package locks. Never overwrite user work or upload restricted normative documents.

## Normative PDF authority

The licensed library is maintained outside the repository and is read-only. Configure `EPB_NORMATIVE_LIBRARY` if it is outside `Documents/EPB_Normative_Library` under the current user's home directory. Run `python build/verify_normative_library.py` to verify manifest coverage, byte sizes, SHA-256 and the paths used by both registries. The normative registry records source contracts without embedding PDF content. Normative PDFs must never be copied into Git, committed, or uploaded.

Any implementation or correction to a physical calculation operator requires direct inspection of the applicable registry PDF before code changes. Evidence must name the applicable edition and exact clause/section, annex, table or equation plus PDF page. Do not rely on reconstructed equations, summaries, or previous chat context. A missing or hash-failing source is a qualification blocker.

## Worked-example qualification contract

Before changing a physical operator, use `docs/engineering/worked-example-registry.json` to locate existing validated inputs, intermediate quantities, expected outputs and qualification evidence. Reproduce that sequence from canonical execution, record the first numerical divergence, correct the underlying mechanism, and rerun every affected configuration and independent Actual/Reference/Allowable state. Preserve worked examples, intermediate results, frozen receipts and baselines. Do not introduce configuration-specific corrections, offsets, calibration factors, provider fallbacks or synthetic cases when an existing example applies. If the example and normative PDF disagree, record and investigate the conflict explicitly.

## Dual SDK policy

The compiler SDK lane and runtime target lane are separate contracts. A local SDK may compile the same `net8.0` and `net8.0-windows` targets with C# 12, but a local pass does not replace the .NET 8.0.423 CI result, exact numerical regression, native Rhino build, or Rhino runtime acceptance. Never change `global.json`, frozen manifests, tolerances, equations, fixtures or reference receipts to make a local SDK pass. Report local compatibility, authoritative qualification and native runtime status separately.

The native syntax validator uses the pinned `Microsoft.CodeAnalysis.CSharp` NuGet dependency rather than Roslyn binaries under `MSBuildSDKsPath`. This prevents a selected compiler SDK from injecting an incompatible Roslyn/System.Runtime pair into the `net8.0` syntax tool. The dependency is validation-only; it does not alter production compilation or scientific execution.

When local qualification reports receipt differences, classify the first divergence before any action: text/locale formatting, JSON serialization, sub-ULP arithmetic, compiler/reference resolution, or a physical/source-contract difference. Exact frozen receipts remain authoritative. Current local .NET 11 evidence has passed managed build, native syntax, ordinary route, wire compatibility, diagnostic registry, AHU, rebind, thermal balance, monthly request and all five executable integration suites. Remaining failures are owner-handoff/source closure and frozen monthly receipt comparisons; they include locale decimal formatting and sub-ULP values, plus pre-existing physical/source-authority holds. No numerical correction or tolerance relaxation is permitted.

The local native build's manifest refresh is transactional: it backs up both manifests, refreshes them only for the build, verifies the complete native source roster, and restores the original bytes in `finally`. A failed local build must leave both manifests unchanged. Native GHA compilation is not Rhino host qualification; the latter requires an executable Rhino/Grasshopper document harness and must be reported NOT RUN when unavailable.

## Initial migration acceptance
Verify local checkout and toolchain; reproduce existing managed baseline; discover and execute the current 264-state inventory; compare exact-HEAD CI; document remaining environment or physical blockers. Migration is not complete until these steps have executable evidence.
