"""Read-only evidence checks. Static graph, replay, and operator results have independent revisions."""
import argparse
import calendar
import csv
import json
import math
from collections import Counter
from pathlib import Path


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        yield from csv.DictReader(stream)


def architecture(root):
    summary = read(root / "SUMMARY.json")
    require(summary["verdict"] == "SEMANTIC_EXTRACTION_PASS" and
            summary["coveredFiles"] == summary["expectedFiles"], "Incomplete extraction")
    types = {x["type_index"]: x for x in rows(root / "PhysicalTypeInventory.csv")}
    edges = Counter()
    incoming = {}
    for edge in rows(root / "PhysicalTypeEdges.csv"):
        a, b = [types[edge[k + "_index"]] for k in ("from", "to")]
        if a["layer"] != b["layer"]:
            edges[a["layer"] + " -> " + b["layer"]] += 1
        if b["name"] in {"EawEmissionSystem", "EawZoneEmitterView", "H5056EmitterType",
                         "EawTechnicalSystemTopologyResolution", "EawHourlyEmitterCapacitySchedule"}:
            incoming.setdefault(b["name"], set()).add(edge["example_file"])
    return dict(revision=summary["commit"], files=summary["coveredFiles"], types=len(types),
                staticEdges=edges, consumers={k: sorted(v) for k, v in incoming.items()},
                duplicateCandidates=len({r["hash"] for r in rows(root / "PhysicalDuplicateCandidates.csv")}))


def historical(path):
    data = read(path)
    cases = data["cases"]
    require(len({(c["group"], c["configuration"]) for c in cases}) == len(cases) == 44, "Case roster")
    routes, categories = Counter(), Counter()
    for c in cases:
        states = c["states"]
        require(len(states) == len({s["scenario"] for s in states}) == 6, c["configuration"])
        require(sum(s["source_closed"] is True for s in states) == c["source_closed_states"], "Closure count")
        categories.update(s["methodology"] for s in states)
        routes[c["route"]] += 1
    require(routes == data["routes"], "Route count")
    return dict(routes=routes, categories=categories, closed=sum(c["source_closed_states"] for c in cases))


def reconcile(root):
    # This evidence set has no exports. Do not silently apply its boundary to PV or CHP.
    states = read(root / "M01-result.json")["Receipt"]["States"]
    thermal = read(root / "M01-reference-thermal-Reference.json")
    require(thermal == read(root / "M01-reference-thermal-Site.json"), "Climate execution order dependence")
    actual = {"RealReferenceClimate", "RealSiteClimate"}
    require(len(states) == 6 and len(thermal) == 4 and
            {s["Scenario"] for s in states} == actual | set(thermal), "State roster")
    results = {}
    for state in states:
        name, e = state["Scenario"], state["PublishedEnergy"]
        flows = e["Ledger"]["Flows"]
        require(e["Scenario"] == name and flows and all(not f["IsExport"] for f in flows), name)
        monthly, residuals = [], []
        for m in calendar.month_name[1:]:
            amounts = [f["EnergyKilowattHours"][m] for f in flows]
            require(all(math.isfinite(x) and x >= 0 for x in amounts), (name, m))
            posted = math.fsum(x for x, f in zip(amounts, flows) if f["Use"] != "Humidification")
            monthly.append(e["FinalEnergyDemand"][m])
            residuals.append(abs(posted - monthly[-1]))
            require(residuals[-1] <= 1e-8, (name, m, residuals[-1]))
        annual = math.fsum(monthly) / e["GrossFloorAreaSquareMetres"]
        require(abs(annual - e["FinalEnergyKilowattHoursPerSquareMetreYear"]) <= 1e-8, name)
        results[name] = dict(monthlyKWh=monthly, annualPerM2=annual, maxResidualKWh=max(residuals),
                             sourceClosed=state["SourceClosed"])
        coverage = state["PublishedCoolingCoverage"]
        months = coverage["Months"]
        require(sorted(x["Month"] for x in months) == list(range(1, 13)), name)
        for row in months:
            split = row["InPeriodShortfall"] + row["OutsidePeriodDemand"]
            balance = row["CorrectedDemand"] + row["ExcessRlt"] - row["RltRoom"] - row["StaticUseful"]
            require(abs(row["Unallocated"] - split) <= 1e-8 and abs(balance - split) <= 1e-8,
                    (name, row["Month"], "cooling allocation"))
        active = math.fsum(x["InPeriodShortfall"] for x in months)
        require(abs(active - coverage["InPeriodShortfallKilowattHours"]) <= 1e-8, name)
        results[name]["inPeriodShortfallKWh"] = active
        if name in thermal:
            sizing = state["PublishedReferenceHeatPumpSizing"]
            bounds = sizing["Months"]
            require(sorted(x["Month"] for x in bounds) == list(range(1, 13)), name)
            for x in bounds:
                bound = max(x["JointMinimumKw"], x["HeatingDutyMinimumKw"])
                require(abs(bound - x["RequiredMinimumKw"]) < 1e-8 and
                        sizing["ExecutedNominalKw"] > bound, (name, x["Month"], "capacity"))
            peak = max(bounds, key=lambda x: x["RequiredMinimumKw"])
            require(abs(sizing["MinimumRequiredKw"] - peak["RequiredMinimumKw"]) < 1e-8, name)
            results[name]["peak"] = peak
    return results


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("architecture", "historical", "m01"):
        parser.add_argument("--" + key, type=Path)
    args = parser.parse_args()
    checks = {"architecture": architecture, "historical": historical, "m01": reconcile}
    if not any(vars(args).values()):
        parser.error("Provide at least one evidence source")
    print(json.dumps({k: checks[k](v) for k, v in vars(args).items() if v}, indent=2, allow_nan=False))
