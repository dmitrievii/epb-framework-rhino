# EPB Architecture Audit

Objective: trace the architecture from physical abstractions to normative implementations. Do not add successive hotfix execution layers or conflate a historical naming cleanup with consolidation.

## Reproducible scope

Use the exact Master integration commit, with audit-only changes. The audit initially modified no production files. The native semantic compilation subsequently exposed pre-existing CS0136 in EnvironmentalEquipmentDialog.EditDraft (local text shadows the parameter); the audit branch includes only the behavior-neutral local rename to cellText as a source correction. No numerical code, validation/, baselines/ or history/ is modified. The existing syntax-only WP22 tool is retained for historical reproducibility; the semantic extractor is its successor for this audit.

Run on Windows with .NET SDK 8.0.423 and Python:

    python tools/wp22_dependency_audit/run_semantic_audit.py --mode managed --output architecture-evidence
    python tools/wp22_dependency_audit/run_semantic_audit.py --mode native --output architecture-evidence
    python tools/wp22_dependency_audit/semantic_report.py architecture-evidence --commit <checkout SHA>

Managed means Grasshopper stubs and modular assemblies. Native means monolithic Grasshopper build and actual Rhino SDK packages; other source projects are also loaded individually. Duplicate physical declarations across assemblies and build contexts are intentional and remain separate semantic identities. Unloaded projects and uncovered files are explicit; extraction failure cannot be promoted to pass. Native compilation analysis does not execute Rhino.

The CI audit is isolated on audit/semantic-architecture. It publishes the managed/native JSON, consolidated searchable HTML, type and member inventories, semantic edges, static route candidates, review queue, equation identifier candidates and consolidation review. All source links are pinned to the audited commit.

## Interpretation

- Inheritance and interface relationships are resolved by Roslyn. Field/property type references indicate composition candidates, not proven physical ownership.
- Static calls use resolved overloads; interface/virtual dispatch candidates and external/dynamic/reflection boundaries are not observed execution. Route reachability deliberately includes conditional alternatives. Native and managed results remain separate.
- A source coverage pass is not proof of all preprocessor branches or dynamic execution; inspect uncovered files and compiler/workspace diagnostics and unresolved calls.
- Historical names, deep inheritance, missing incoming edges and wrappers are review candidates, not a deletion list. Equation candidates identify symbols with equation numbers, not verified normative clause ownership.
- Do not refactor while Master integration is unstable. Consolidation requires a passing numerical baseline, exact regression on all 44 configurations, six independent scenario/climate states, shared equipment ownership, complete H5050 service settlement, native host and public contract checks.
- Prefer physical composition and calculation strategies to artificial deep inheritance. Retain real differences between normative methods. A single physical equipment identity must not be duplicated by service, climate, scenario or zone ownership.
