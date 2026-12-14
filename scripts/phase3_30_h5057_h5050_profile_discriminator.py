#!/usr/bin/env python3
from __future__ import annotations
import argparse
import csv
import hashlib
import json
from datetime import datetime, timezone
from pathlib import Path

RELEASE = "0.6.0-alpha.66-phase3.30-h5057-h5050-profile-discriminator-closure"


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def fmt(value: float, digits: int = 6) -> str:
    return f"{value:.{digits}f}"


def metric_max(delta: dict) -> float:
    return max(abs(float(delta[k])) for k in ("Eeb", "Peb", "NonRenewable", "Renewable", "Co2"))


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", required=True)
    parser.add_argument("--artifact", required=True)
    args = parser.parse_args()
    root = Path(args.root).resolve()
    art = Path(args.artifact).resolve()
    art.mkdir(parents=True, exist_ok=True)

    dual_path = art / "h5057-h5050-phase3.30-dual-integrated-replay.json"
    census_path = art / "full-census/h5050-phase3.30-execution-census.json"
    frozen_path = root / "artifacts/phase3-dual-profile/h5057-part2-compatibility-formal-report.json"
    dual = json.loads(dual_path.read_text())
    census = json.loads(census_path.read_text())
    frozen = json.loads(frozen_path.read_text())

    assert dual["Release"] == RELEASE
    assert dual["ProductionProfileId"] == "AT2025-H5057-ReconciledProduction-v1"
    assert dual["CompatibilityProfileId"] == "AT2025-H5057-Part2Compatibility-v1"
    assert dual["CompatibilityBlockedInProductionContext"] is True
    assert abs(dual["SteamHumidificationEndEnergyFactor"] - 1.16) <= 1e-12
    assert {c["Combination"] for c in dual["Cases"]} == {"36", "37"}
    assert all(len(c["Climates"]) == 2 for c in dual["Cases"])
    assert frozen["formalCompatibilityGatePassed"] is True
    assert (frozen["passedVariants"], frozen["totalVariants"]) == (4, 4)
    assert (frozen["passedCells"], frozen["totalCells"]) == (672, 672)
    assert frozen["maxMonthlyAbsoluteDeltaKWh"] == 0

    climates = [(c["Combination"], c["Variant"], x) for c in dual["Cases"] for x in c["Climates"]]
    assert len(climates) == 4
    for combination, _, climate in climates:
        first = climate["FirstComponentDivergence"]
        assert first and first["Component"] == "QhStar" and first["Month"] == 1
        assert metric_max(climate["PublishedQhStarReplay"]["MetricDelta"]) > metric_max(climate["Production"]["MetricDelta"])
        if combination == "36":
            accepted = {x["Component"] for x in climate["ComponentComparisons"] if x["Accepted"]}
            assert {"Qc", "QLFh", "QLFc", "QHrlt", "QCrlt", "QStrlt"}.issubset(accepted)
        else:
            accepted = {x["Component"] for x in climate["ComponentComparisons"] if x["Accepted"]}
            assert {"QLFh", "QStrlt"}.issubset(accepted)
            humid = next(x for x in climate["AnnualTargetLedgerDecomposition"] if x["Category"] == "HumidificationElectricity")
            assert humid["IncludedInCurrentEebIndicator"] is False
            assert abs(humid["DeltaProductionMinusTarget"]) <= 0.011

    summary = census["summary"]
    assert census["passed"] is True
    assert summary["registered"] == 44 and summary["executedComplete"] == 44
    assert summary["executedPartial"] == 0 and summary["blocked"] == 0
    assert summary["scenariosMaterialized"] == 264 and summary["completeScenarios"] == 264
    assert summary["strictAccepted"] == 0 and summary["openBlockers"] == 10
    assert summary["productionTargetLookupHits"] == 0
    for cid in ("36", "37"):
        case = next(x for x in census["cases"] if x["id"] == cid)
        assert case["executionStatus"] == "EXECUTED_COMPLETE"
        assert case["completeScenarioCount"] == 6
        assert case["blockerCategory"] == "NONE"
        assert case["blockerId"] == f"CLOSED-P330-{cid}"

    max_component_only_effect = max(
        max(abs(float(x["ComponentsOnlyReplay"]["Metrics"][k]) - float(x["Production"]["Metrics"][k]))
            for k in ("Eeb", "Peb", "NonRenewable", "Renewable", "Co2"))
        for _, _, x in climates
    )
    max_production_residual = max(metric_max(x["Production"]["MetricDelta"]) for _, _, x in climates)

    closure_path = art / "H5050_PHASE3_30_H5057_PROFILE_DISCRIMINATOR_CLOSURE.md"
    issue_path = art / "H5050_PHASE3_30_SOURCE_ISSUE_REGISTER.md"
    status_path = root / "PHASE3_30_H5057_H5050_PROFILE_DISCRIMINATOR_STATUS.md"
    change_path = root / "PHASE3_30_CHANGE_REGISTER.md"

    lines = [
        "# Phase 3.30 — H 5057 / H 5050 profile-discriminator closure",
        "",
        f"Release: **{RELEASE}**",
        "",
        "## Scope and source boundary",
        "",
        "The phase audits H 5050 combinations `36` and `37` through two strictly separated H 5057 routes:",
        "",
        "1. `AT2025-H5057-ReconciledProduction-v1` — the only production-eligible route;",
        "2. `AT2025-H5057-Part2Compatibility-v1` — a validation-only frozen replay of the published H 5057-2 generator snapshot.",
        "",
        "Source anchors are H 5057-2 Tables 2–5, H 5056-1 Eq. (259) and Table 62, H 5050-1 §8/Eq. (83), and H 5050-2 Tables 91, 92, 94 and 95. The H 5050-2 document publishes annual rounded indicator rows, not a monthly carrier ledger; annual target-ledger values below are therefore explicitly marked as algebraic reconstructions.",
        "",
        "## Production corrections",
        "",
        "- H 5056 steam humidification now applies `QBefEB = QSt,RLT × fSt,EE`; the bounded electric electrode/resistance route uses `fSt,EE = 1.16`.",
        "- The orchestration layer transfers H 5057 `QSt,RLT` into the H 5056/H 5050 electricity ledger only when the typed RLT definition identifies a steam humidifier.",
        "- H 5050 EEB excludes `BefEB`, while primary-energy and CO₂ aggregation retain it. This matches the non-residential EEB equation and the separate H 5050-2 `BefEB` indicator row.",
        "- A published-`Qh*` H 5056 boundary exists only behind `H5056ExecutionContext.PublishedQhStarValidation(...)`; selecting it outside an explicit validation context throws.",
        "",
        "## Dual integrated replay",
        "",
        "Three branches are recorded for each combination and climate:",
        "",
        "- **ReconciledProduction** — physical B 8110/H 5057/H 5056/H 5050 chain;",
        "- **Part2Compatibility-ComponentsOnly** — production B 8110 demand retained, frozen H 5057 system vectors injected;",
        "- **Part2Compatibility-PublishedQhStarMapped** — frozen H 5057 `Qh*`/`Qc` additionally mapped to a validation-only H 5056 boundary.",
        "",
        "The third branch worsens H 5050 target agreement in all four audited climate branches. It is therefore retained as discriminator evidence and is prohibited as a production shortcut.",
        "",
        "## First monthly divergence",
        "",
        "| Combination | Climate | First upstream cell | Production − Part2, kWh | First carrier-ledger cell | Production − mapped replay, kWh |",
        "|---|---|---|---:|---|---:|",
    ]
    for combination, _, x in climates:
        u = x["FirstComponentDivergence"]
        l = x["FirstCarrierLedgerDivergence"]
        lines.append(f"| `{combination}` | {x['Climate']} | `{u['Component']}[M{u['Month']:02d}]` | {fmt(u['Delta'])} | `{l['Use']}/{l['Carrier']}[M{l['Month']:02d}]` | {fmt(l['Delta'])} |")

    lines += [
        "",
        "## H 5057 component discriminator",
        "",
        "- Combination `36`: `Qc`, `QLF,h`, `QLF,c`, `QH,RLT`, `QC,RLT` and `QSt,RLT` match the frozen Part-2 snapshot within the 0.011 kWh monthly tolerance. The first mismatch is the published `Qh*` snapshot in January.",
        "- Combination `37`: the carrier-relevant `QLF,h` and `QSt,RLT` vectors match within tolerance. `Qh*`, `Qc`, `QLF,c`, `QH,RLT` and `QC,RLT` expose the known hidden process/cooling generator state. Because the H 5050 case has no cooling equipment, the cooling-side hidden vectors do not create a KEB carrier flow.",
        "- Replacing only the H 5057 system vectors changes the H 5050 metrics by at most " + f"`{max_component_only_effect:.9f}`", 
        "  which demonstrates that the remaining annual H 5050 residual is not driven by the carrier-relevant H 5057 vectors.",
        "",
        "## Annual H 5050 target-ledger decomposition",
        "",
        "The target values are approximate final-energy values reconstructed from rounded H 5050-2 `PEB_total` rows and the OIB 2025 factors (`0.71` for CHP district heat, `1.43` for electricity). They are not monthly source data.",
        "",
        "| Comb. | Climate | Category | Target approx. | Production | Δ production−target | In EEB |",
        "|---|---|---|---:|---:|---:|---:|",
    ]
    for combination, _, x in climates:
        for row in x["AnnualTargetLedgerDecomposition"]:
            lines.append(f"| `{combination}` | {x['Climate']} | {row['Category']} | {fmt(row['TargetSpecificFinalEnergy'])} | {fmt(row['ProductionSpecificFinalEnergy'])} | {fmt(row['DeltaProductionMinusTarget'])} | {'yes' if row['IncludedInCurrentEebIndicator'] else 'no'} |")

    lines += [
        "",
        "The decomposition localizes the remaining EEB residual almost entirely to the `DistrictHeatChp` H 5056 annual route. Electric auxiliary, humidification, operational-electricity and lighting contributions are within source-rounding scale.",
        "",
        "## H 5050 metric residuals",
        "",
        "| Combination | Climate | Production max | Components-only max | Published-Qh* mapped max |",
        "|---|---|---:|---:|---:|",
    ]
    for combination, _, x in climates:
        lines.append(f"| `{combination}` | {x['Climate']} | {metric_max(x['Production']['MetricDelta']):.9f} | {metric_max(x['ComponentsOnlyReplay']['MetricDelta']):.9f} | {metric_max(x['PublishedQhStarReplay']['MetricDelta']):.9f} |")
    lines += [
        "",
        "Strict H 5050-2 numerical acceptance is not the Phase 3.30 gate. The remaining residual is preserved as a downstream H 5056 / validation-generator snapshot discrepancy; production formulas are not fitted to H 5050-2 targets.",
        "",
        "## Formal gate",
        "",
        "- combinations audited: **2/2** (`36`, `37`);",
        "- six-state scenarios: **12/12 complete**;",
        "- reference/site routes: **4/4**;",
        "- frozen H 5057 Part2Compatibility: **4/4 variants, 672/672 cells, max delta 0 kWh**;",
        "- production target lookups: **0**;",
        "- full H 5050 census: **44/44 complete, 264/264 scenarios**;",
        "- open classified special-route blockers: **10** (previously 12);",
        f"- maximum production H 5050 metric residual in this phase: **{max_production_residual:.9f}**;",
        "- strict H 5050-2 acceptance: **0/2**.",
        "",
        "Phase 3.30 closes the profile discriminator and carrier-transfer semantics. It does not claim that the printed Part-1 and Part-2 documents are numerically identical.",
    ]
    closure_path.write_text("\n".join(lines) + "\n")

    issue_path.write_text(f"""# Phase 3.30 — source issue register

Release: **{RELEASE}**

| ID | Classification | Evidence | Resolution |
|---|---|---|---|
| `P330-H56-259` | implementation residual | H 5056-1 Eq. (259) multiplies `QSt,RLT` by the Table-62 end-energy factor; the former route treated the factor as an efficiency divisor | Corrected in production; electric steam factor fixed at `1.16`; regression guard added. |
| `P330-H50-083` | implementation residual | H 5050-1 §8/Eq. (83) excludes `BefEB` from current EEB requirements, while H 5050-2 retains a separate `BefEB` PEB/CO₂ row | EEB excludes humidification; PEB, renewable/non-renewable PEB and CO₂ retain it; regression guard added. |
| `P330-H57-V1-QHSTAR` | validation-generator snapshot discriminator | Combination 36 first differs at January `Qh*`; all H 5057 system vectors match within 0.011 kWh/month | No production target fitting. Frozen replay remains validation-only. |
| `P330-H57-V2-HIDDEN` | Part-1/Part-2 hidden-state conflict | Combination 37 matches carrier-relevant `QLF,h` and `QSt,RLT`, but published `Qh*`, cooling/process and RLT-conditioning vectors require hidden generator state | `ReconciledProduction` remains production; exact Part-2 replay remains isolated. |
| `P330-H56-DH-ANNUAL` | downstream residual / source-snapshot boundary | Annual target-ledger reconstruction shows the remaining EEB residual is dominated by CHP district heat: combo 36 production is lower, combo 37 production is higher | Residual documented for later consolidated normative query; no H 5050 target injection. |
| `P330-QHSTAR-MAP` | rejected validation hypothesis | Mapping published H 5057 `Qh*` directly to the H 5056 boundary worsens target agreement in all four climate branches | Kept only as explicit negative discriminator evidence and blocked outside validation context. |

## Claim boundary

The register distinguishes corrected implementation defects from irreconcilable or under-specified validation-generator semantics. Closing the Phase 3.30 blocker means that the two profiles are correctly separated and the H 5050 carrier path is source-consistent; it does not mean strict H 5050-2 target reproduction.
""")

    status_path.write_text(f"""# Phase 3.30 — H 5057 / H 5050 profile-discriminator status

Release: **{RELEASE}**

## Status: PASS

- combinations `36` and `37`: **2/2 audited**;
- six-state scenarios: **12/12 complete**;
- dual reference/site routes: **4/4**;
- frozen H 5057 Part2Compatibility regression: **4/4 variants, 672/672 monthly cells, max delta 0 kWh**;
- H 5056 Eq. (259)/Table 62 electric steam route: **integrated**;
- H 5050 `BefEB` EEB/PEB discriminator: **integrated**;
- validation-only published-`Qh*` boundary: **production-blocked**;
- full H 5050 census: **44/44 complete, 264/264 scenarios**;
- remaining classified special-route blockers: **10**;
- production target lookups: **0**;
- strict H 5050-2 acceptance for combinations 36/37: **0/2**.

The remaining annual residual is localized to the downstream H 5056 CHP district-heat / validation-snapshot boundary. It is documented and not fitted away.
""")

    change_path.write_text(f"""# Phase 3.30 change register

Release: **{RELEASE}**

## Production code

- Corrected H 5056-1 Eq. (259) steam-humidification semantics from efficiency division to multiplication by `fSt,EE`.
- Added `H5056HumidificationCatalog.ElectricSteamEndEnergyFactor = 1.16`.
- Integrated typed H 5057 `QSt,RLT` → H 5056 humidification final energy → H 5050 electricity ledger transfer.
- Excluded `H5050EnergyUse.Humidification` from EEB while retaining it in PEB/CO₂ aggregation.
- Added an explicit, guarded H 5056 validation context for published H 5057-2 `Qh*` replay; generic production defaults remain unchanged.

## Validation and evidence

- Added dual integrated replay tool for combinations 36/37.
- Added first-divergence, monthly carrier-ledger and annual target-ledger decomposition CSVs.
- Added H 5056 Eq. (259), Table-62 and validation-context tests.
- Added H 5050 `BefEB` EEB-exclusion/PEB-inclusion test.
- Refreshed full H 5050 execution census and closed two profile-discriminator blockers (`12 → 10`).
- Preserved frozen H 5057 Part2Compatibility (`4/4`, `672/672`, max delta `0`).

## Explicit non-changes

- No H 5050-2 target values are read by production code.
- No generic production switch to Part2Compatibility was added.
- No published `Qh*` vector is injected into normal H 5056 execution.
- B 8110, H 5058 and previous Phase 3.29 heat-pump/bivalent production routes remain unchanged except for ordinary recompilation against the new release version.
""")

    formal_artifacts = [
        dual_path,
        art / "h5057-h5050-phase3.30-first-divergence.csv",
        art / "h5057-h5050-phase3.30-carrier-ledger-discriminator.csv",
        art / "h5057-h5050-phase3.30-annual-target-ledger-decomposition.csv",
        closure_path,
        issue_path,
        census_path,
        art / "full-census/h5050-phase3.30-case-census.csv",
        art / "full-census/h5050-phase3.30-blocker-matrix.csv",
        art / "full-census/h5050-phase3.30-branch-comparison.csv",
        art / "full-census/H5050_PHASE3_30_EXECUTION_CENSUS.md",
        art / "full-census/FORMAL_PHASE3_30_H5050_EXECUTION_CENSUS_PASS.json",
        frozen_path,
        status_path,
        change_path,
    ]
    for path in formal_artifacts:
        assert path.exists(), path

    marker = {
        "schemaVersion": "1.0",
        "release": RELEASE,
        "status": "PASS",
        "generatedUtc": datetime.now(timezone.utc).isoformat(),
        "auditedCombinations": "2/2",
        "auditedCombinationIds": ["36", "37"],
        "sixStateScenarios": "12/12",
        "referenceSiteIntegratedRoutes": "4/4",
        "productionProfileId": dual["ProductionProfileId"],
        "compatibilityProfileId": dual["CompatibilityProfileId"],
        "compatibilityBlockedInProductionContext": True,
        "frozenPart2Compatibility": {
            "variants": "4/4",
            "monthlyCells": "672/672",
            "maximumDeltaKilowattHours": 0,
        },
        "selectedProductionToPart2Comparison": {
            "matchingCells": dual["ProductionMatchingPart2CellsForSelectedCases"],
            "totalCells": dual["ProductionToPart2CellsForSelectedCases"],
            "note": "Discriminator evidence only; unlike the frozen compatibility replay this is not an acceptance count.",
        },
        "steamHumidificationEndEnergyFactor": 1.16,
        "componentOnlyReplayMaximumMetricEffect": max_component_only_effect,
        "publishedQhStarMappingWorsenedTargetAllFourRoutes": True,
        "maximumProductionMetricResidual": max_production_residual,
        "strictH5050Part2Accepted": "0/2",
        "productionTargetLookupHits": 0,
        "fullCensus": {
            "registered": "44/44",
            "executedComplete": "44/44",
            "scenarios": "264/264",
            "remainingSpecialRouteBlockers": 10,
            "strictAccepted": "0/44",
        },
        "claimBoundary": "Source-exact H 5057/H 5056/H 5050 profile separation and carrier-transfer closure for combinations 36 and 37. Strict H 5050-2 target reproduction, universal H 5057 Part2Compatibility and Windows Grasshopper loading are not claimed.",
        "formalArtifacts": [
            {"path": str(path.relative_to(root)), "sha256": sha256(path)} for path in formal_artifacts
        ],
    }
    marker_path = art / "FORMAL_PHASE3_30_H5057_H5050_PROFILE_DISCRIMINATOR_PASS.json"
    marker_path.write_text(json.dumps(marker, indent=2, ensure_ascii=False) + "\n")
    print("FORMAL PHASE3.30 H5057/H5050 PROFILE DISCRIMINATOR GATE PASS")
    print(marker_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
