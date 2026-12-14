# Start here — alpha.45 integration

**Goal:** complete actual ordinary Austrian MONTHLY Multi-AHU production, not another topology-only or diagnostics increment. Read `../../AGENTS.md`, `ENERGY_CONTRACTS.md`, your task below, then only the source paths indicated there. `OPERATOR_CATALOG.md` is a curated map; `operator-index.tsv` is a searchable static source index, not independent normative evidence. `CURRENT_BLOCKERS.md` gives exact starting call sites. `VALIDATION_CATALOG.md` explains what the old green results mean.

Baseline source archive: `EPB_Rhino_0.7.23-alpha.45_SOURCE_GRAPH_PARTIAL.zip`, SHA-256 `ce145897bf0ebbcd9cfb1a0bfcea3f9febacc58a3c6c50698838b2bdba325f0d`. Managed source graph authoring works for 2 heat/1 cold, 1 heat/2 cold, 2/2; new statutory Multi-AHU calculation remains blocked. Initial Git commit is created by INIT_GIT or PUBLISH_GITHUB. Confirm the SHA in each new dialog. Never treat latest main as an implicit base after work begins.

| Work package | Branch | Read first | Depends on |
|---|---|---|---|
| V — ventilation | `feature/monthly-ventilation` | [01](tasks/01_VENTILATION.md) | period/input contract; existing owner graph |
| H — heating | `feature/monthly-heating` | [02](tasks/02_HEATING.md) | agreed air/room/DHW inlet contract |
| C — cooling | `feature/monthly-cooling` | [03](tasks/03_COOLING.md) | agreed air/static inlet contract |
| M — model | `feature/monthly-model` | [04](tasks/04_MODEL.md) | canonical model contract |
| Master — integration | `feature/monthly-master` | [05](tasks/05_MASTER.md) | V/H/C/M; H5050/Calculate owner |

Master first confirms the contract and commits any required shared interface changes to `integration/monthly`; workers branch from that commit. While waiting for other actual calculated outputs, H and C may test using explicitly identified operator-level typed fixtures (not as production evidence). Review PRs individually and use target branch SHA in subsequent tasks. Do not let five dialogs independently rewrite the same orchestration file.

First target M01: two common CAV AHUs with shared heat/cold sources. Then M02 independent sources, M03 mixed CAV/VAV, M04 mixed/partially shared sources. Cases are target definitions, not implemented fixtures. Master must build a minimal ordinary model with positive loads and record its input parameters before running it. Do not delay the first complete run until every topology is supported. Preserve six-state normative assessment and make unsupported cases explicitly fail without claiming general admission.

CI checks declared ownership via `build/check_work_package.py`: feature branch names are enforced; edits outside the owning work package require Master coordination (Master branch can implement shared changes). A source-changing worker PR needs a registered new executable suite. New test files belong in the owner directory; evidence and regression are separate from statutory qualification. Branch protections must be configured on GitHub by the repository owner.
