# Reproducible validation and interpretation

Current commands after first Git commit: `python build/dev_validate.py --quick` / `--full` (existing managed regression + registered integration suites), `VALIDATE.bat` for verified distributed package, `python validation/compact/validate.py --list` for exact suite catalog. New independent test directories under `validation/suites/monthly-integration` are described in their README. Their baseline status is not implemented. A passing runner with zero registered new suites proves no new production functionality.

| Existing suite | Meaning | Key location |
|---|---|---|
| Historical conventional/local/NWG | 44 configurations, 88 exact full receipts, 528 both-path records; 264 direct report states | `validation/suites/monthly`, frozen `validation/baselines/monthly` |
| Ordinary | 15 ordinary models, 90 states, 155 targeted checks | `validation/suites/ordinary-monthly` |
| Guards | 24 unsupported/negative checks | `validation/suites/monthly/guards` |
| AHU | 58 + 32 rebind, 16 independent rebind | `validation/suites/ahu`, `hourly/Replay.csproj` |
| Requests / graph | 35 + 15; typed grouping, synthetic inlet vectors | `validation/suites/monthly-requests` |
| H5057 owner handoff | 20 checks, nonposting diagnostic mixed receipt | `validation/suites/ahu-monthly-handoff` |
| Independent source graph | 25 checks, three topology configurations, not Calculate admission | `validation/suites/ahu-monthly-handoff` |
| HOURLY | 3 annual runs, 280 checks, 432 monthly vectors, 15 energy exports | `validation/suites/hourly`, `validation/compact/hourly-baseline.json` |
| Compatibility | route 54, wire/fingerprint 396, diagnostic/UI 2227, equipment 40/28 | `validation/compact/validate.py` orchestrates dedicated tests |

Evidence for the baseline: `validation/compact/qualification/alpha45-source-graph/SUMMARY.json`, `EVIDENCE.zip`, `QUALIFIED_INPUT_MANIFEST.json`. The qualified manifest belongs to the calculation input tree before final packaging; it is not the new Git package manifest. The historical comparison reports zero statutory-source-closed states and no native original cases. Do not reinterpret exact replay as proof of new multi-AHU closure or full native admission. Existing old fixtures include tests requiring HOLD for unsupported conditions; when a specific formerly unsupported scope becomes qualified, keep the old diagnostic case isolated and add a real positive case. Do not edit frozen expectations to pass.

CI policy: PR to integration → quick regression and all registered new suites; PR to main / push main or integration → full managed regression; manually choose scope in Actions. Publish compact evidence even when a test fails. A full workflow may produce a verified ZIP on explicit dispatch; never label it native-qualified automatically. New case evidence must include source model, actual monthly values per owner and service, checks against independent balances, input perturbations, negative cases and status. Native Rhino acceptance remains manual Windows test via existing `validation/native` checklist; no Actions runner is assumed to have Rhino or a license.

Data lock: `docs/engineering/baseline-lock.json` protects catalog, 255 frozen fixture records plus hourly baseline, original evidence and historical archive. `build/git_guard.py` compares the lock against PR target commit. Never refresh the baseline to make CI green. `build/package.py --refresh` only refreshes transport/native input manifest for the current authorized tree, never rewrites numerical baselines.
