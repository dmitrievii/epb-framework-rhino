#!/usr/bin/env python3
"""Build a reproducible architecture review from semantic compilations (no production edits)."""
import argparse
import collections
import csv
import html
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
CALL = {"calls", "constructs", "symbol-bound-call", "method-reference",
        "operator", "conversion", "contains-local-body", "property-access", "event-access", "accessor"}
HISTORICAL = re.compile(r"(?:\b|_)(?:REF\d|HF\d|Hotfix\d|Repair\d|Stage\d|Phase\d)|(?:Ref|HF)\d", re.I)
REVIEW = re.compile(r"Replacement|Migration|Fallback|Legacy|Closure|Replay|Compatibility|Diagnostic|Admission|Candidate|Materializ", re.I)
ROOTS = {
    "Ordinary Calculate (all statically possible branches)": ("BuildingEnergyCalculationCoordinator", {"ExecuteOrdinary", "Execute"}),
    "Native monthly": ("BuildingEnergyCalculationCoordinator", {"ExecuteNativeMonthly"}),
    "Austrian monthly core": ("At2025EawCalculationOrchestrator", {"Calculate", "CalculateMonthlyBasis"}),
    "Hourly physical coupling": ("PhysicalHourlyCalculationCoordinator", None),
}

def dump_csv(path, rows, columns):
    with path.open("w", encoding="utf-8-sig", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=columns, extrasaction="ignore")
        writer.writeheader()
        for row in rows:
            writer.writerow({k: json.dumps(v, ensure_ascii=False, separators=(",", ":"))
                             if isinstance(v, (list, dict)) else v for k, v in row.items()})

def source(row):
    d = row.get("declarations", [])
    return (d[0]["file"], d[0]["line"]) if d else ("", 0)

def layer(file):
    # Physical project boundary first, including host-owned Runtime/Standards.
    if file.startswith(("src/IVANCALC.Eaw.Grasshopper/", "src/IVANCALC.Eaw.BuildingCreator.Rhino/")):
        return "Host"
    if file.startswith(("src/EPB/Core/", "src/IVANCALC.Eaw.Core/")):
        return "Core"
    if file.startswith(("src/EPB/Standards/", "src/IVANCALC.Eaw.Normative.At2025/")):
        return "Normative"
    if file.startswith("src/IVANCALC.Eaw.Orchestration/"):
        return "Orchestration"
    if file.startswith("src/IVANCALC.Eaw.BuildingIntegration/"):
        return "Building integration"
    return "Contracts / services"

def reach(roots, adjacency):
    seen = set(roots)
    todo = collections.deque(roots)
    while todo:
        for target in adjacency.get(todo.popleft(), ()):
            if target not in seen:
                seen.add(target)
                todo.append(target)
    return seen

def analyze(report, commit):
    mode = report["mode"]
    types = {x["id"]: x for x in report["types"]}
    members = {x["id"]: x for x in report["members"]}
    def owner(id):
        return members[id]["owner"] if id in members else id
    edges = report["edges"]
    adj = collections.defaultdict(set)
    typeadj = collections.defaultdict(set)
    reverse = collections.defaultdict(set)
    implementations = collections.defaultdict(set)
    violations = []
    def flag(severity, rule, id, file, line, explanation):
        violations.append(dict(mode=mode, severity=severity, rule=rule, symbol=id,
                               file=file, line=line, explanation=explanation))
    for t in types.values():
        f, line = source(t)
        t["layer"] = layer(f)
        t["file"], t["line"] = f, line
        if HISTORICAL.search(t["name"]):
            flag("review", "historical-type-identifier", t["id"], f, line,
                 "Inspect actual responsibility; naming alone is not proof of duplicate implementation.")
        if f.startswith("src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/"):
            flag("review", "host-owned-standard-runtime", t["id"], f, line,
                 "Host-owned standard runtime: inspect whether pure physics can move to a host-independent normative project; not a foundation-to-host violation.")
        if REVIEW.search(t["name"]):
            flag("review", "historical-responsibility-candidate", t["id"], f, line,
                 "Determine whether this is a physical operator, compatibility boundary, diagnostic, or superseded execution layer.")
        if t["inheritanceDepth"] >= 4:
            flag("review", "deep-inheritance", t["id"], f, line,
                 "Includes framework base classes; inspect internal hierarchy and substitutability.")
    for m in members.values():
        f, line = source(m)
        m["file"], m["line"] = f, line
        if HISTORICAL.search(m["name"]) and not m["implicit"]:
            flag("review", "historical-member-identifier", m["id"], f, line,
                 "Inspect active member; preserve normative and compatibility provenance.")
    for e in edges:
        a, b = owner(e["from"]), e.get("targetType")
        if a in types and b in types and a != b:
            typeadj[a].add(b)
            reverse[b].add(a)
            if types[a]["layer"] in ("Core", "Normative") and types[b]["layer"] == "Host":
                flag("violation", "foundation-to-host", e["from"], e["file"], e["line"],
                     "Core or normative source depends on a Rhino/Grasshopper host implementation.")
        if e["kind"] in CALL:
            adj[e["from"]].add(e["to"])
        if e["kind"] in {"interface-member", "overrides"}:
            implementations[e["to"]].add(e["from"])
    # These are upper-bound dispatch possibilities, not observed runtime call edges.
    conservative = collections.defaultdict(set, {k: set(v) for k, v in adj.items()})
    for e in edges:
        if e["dispatch"] and e["kind"] in CALL:
            conservative[e["from"]].update(reach([e["to"]], implementations))
    routes = []
    for label, (typename, methodnames) in ROOTS.items():
        roots = [m["id"] for m in members.values() if m["owner"] in types
                 and types[m["owner"]]["name"] == typename and m["kind"] == "Method"
                 and not m["implicit"] and (methodnames is None or m["name"] in methodnames)]
        direct = reach(roots, adj)
        possible = reach(roots, conservative)
        routes.append(dict(mode=mode, label=label, roots=sorted(roots),
                           direct=sorted(direct), possible=sorted(possible),
                           internalTypes=sorted({owner(x) for x in possible if owner(x) in types})))
        if not roots:
            flag("review", "missing-route-root", typename, "", 0, label)
    for t in types.values():
        id = t["id"]
        t["dependsOn"] = len(typeadj[id])
        t["usedBy"] = len(reverse[id])
        if not reverse[id] and t["accessibility"] != "Public":
            flag("review", "no-internal-incoming-type-edge", id, t["file"], t["line"],
                 "Not proof of dead code: reflection, host callbacks, serialization and external consumers may use it.")
    # Exact source-token duplicates; compare distinct physical locations only, not linked assemblies.
    bodygroups = collections.defaultdict(list)
    for body in report.get("bodies", []):
        bodygroups[body["hash"]].append(body)
    duplicates = []
    for hash, group in sorted(bodygroups.items()):
        locations = {(x["file"], x["line"]) for x in group}
        if len(locations) < 2:
            continue
        for body in group:
            duplicates.append(dict(mode=mode, **body, distinctLocations=len(locations)))
            flag("review", "identical-method-body", body["symbol"], body["file"], body["line"],
                 "Identical syntax tokens at distinct source locations; compare semantics, units and normative applicability before consolidation.")
    # Iterative Kosaraju on internal type dependencies. Cycles can be legitimate coupling.
    order, seen = [], set()
    for node in types:
        if node in seen: continue
        stack = [(node, False)]
        while stack:
            item, done = stack.pop()
            if done:
                order.append(item)
            elif item not in seen:
                seen.add(item)
                stack.append((item, True))
                stack.extend((n, False) for n in sorted(typeadj[item], reverse=True) if n not in seen)
    assigned, cycles = set(), []
    for node in reversed(order):
        if node in assigned: continue
        component, todo = set(), [node]
        while todo:
            item = todo.pop()
            if item in assigned: continue
            assigned.add(item)
            component.add(item)
            todo.extend(reverse[item] - assigned)
        if len(component) > 1:
            cycles.append(dict(mode=mode, size=len(component), types=sorted(component),
                               layers=sorted({types[x]["layer"] for x in component})))
    cycles.sort(key=lambda x: (-x["size"], x["types"]))
    # Identify equation references from declaration identifiers and retain source location.
    equation = re.compile(r"(?:Eq(?:uation)?)[_ ]?(\d+[A-Za-z]?)", re.I)
    normative = []
    for m in members.values():
        t = types.get(m["owner"], {})
        if t.get("layer") != "Normative":
            continue
        for match in equation.finditer(m["name"]):
            normative.append(dict(mode=mode, symbol=m["id"], equation=match.group(1),
                                  standard_path=m["file"].rsplit("/", 1)[0], file=m["file"],
                                  line=m["line"], status="identifier candidate; source clause requires review"))
    return types, members, edges, violations, routes, normative, duplicates, cycles

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=pathlib.Path)
    parser.add_argument("--commit", required=True)
    args = parser.parse_args()
    out = args.directory
    out.mkdir(parents=True, exist_ok=True)
    reports = [json.loads((out / (mode + ".json")).read_text(encoding="utf-8"))
               for mode in ("managed", "native") if (out / (mode + ".json")).exists()]
    all_types, all_members, all_edges, all_violations, all_routes, all_normative = [], [], [], [], [], []
    mode_summary = []
    all_duplicates, all_cycles, all_directives = [], [], []
    expected, active = set(), set()
    hashes = []
    for report in reports:
        mode = report["mode"]
        types, members, edges, violations, routes, normative, duplicates, cycles = analyze(report, args.commit)
        all_duplicates.extend(duplicates)
        all_cycles.extend(cycles)
        all_directives.extend(dict(mode=mode, **x) for x in report.get('conditionalDirectives', []))
        all_types.extend(dict(mode=mode, **x) for x in types.values())
        all_members.extend(dict(mode=mode, **x) for x in members.values())
        all_edges.extend(dict(mode=mode, **x) for x in edges)
        all_violations.extend(violations)
        all_routes.extend(routes)
        all_normative.extend(normative)
        expected.update(report["expectedFiles"])
        active.update(report["activeFiles"])
        hashes.append(report["sourceSha256"])
        mode_summary.append(dict(mode=mode, files=len(report["activeFiles"]), types=len(types),
            members=len(members), edges=len(edges), projects=len(report["projects"]),
            errors=sum(len(p["errors"]) for p in report["projects"]),
            workspaceFailures=sum(x.startswith("Failure:") for x in report["workspaceDiagnostics"]),
            unresolved=len(report["unresolved"]), unloadedProjects=report["unloadedProjects"]))
        dump_csv(out / ("Unresolved-" + mode + ".csv"), report["unresolved"],
                 ["file","line","kind","text","caller"])
    # Independent checkout manifest: do not infer coverage from a partial report.
    checkout = {p.relative_to(ROOT).as_posix() for p in (ROOT / "src").rglob("*.cs")
                if not {"obj", "bin"}.intersection(p.parts)}
    expected.update(checkout)
    missing = sorted(expected - active)
    complete_context = {x["mode"] for x in mode_summary} == {"managed", "native"}
    consistent = len(hashes) == 2 and hashes[0] == hashes[1]
    clean = all(not s["errors"] and not s["workspaceFailures"]
                and not (set(s["unloadedProjects"]) -
                         ({"src/IVANCALC.Eaw.BuildingCreator.Rhino/IVANCALC.Eaw.BuildingCreator.Rhino.csproj"}
                          if s["mode"] == "managed" else set())) for s in mode_summary)
    verdict = "SEMANTIC_EXTRACTION_PASS" if complete_context and consistent and clean and not missing else "INCOMPLETE"
    summary = dict(commit=args.commit, verdict=verdict, expectedFiles=len(expected),
                   coveredFiles=len(active), missingFiles=missing, contexts=mode_summary,
                   sourceHashesMatch=consistent, violationCount=sum(v["severity"]=="violation" for v in all_violations),
                   reviewCount=sum(v["severity"]=="review" for v in all_violations),
                   duplicateBodyRows=len(all_duplicates), dependencyCycles=len(all_cycles), conditionalDirectives=len(all_directives),
                   limitation="Static semantic graph, not observed runtime routes or proof of normative equivalence.")
    (out / "SUMMARY.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    dump_csv(out / "ClassInventory.csv", all_types,
             ["mode","id","name","kind","record","static","abstract","sealed","accessibility","layer","base",
              "interfaces","allInterfaces","containingType","inheritanceDepth","file","line","declarations","dependsOn","usedBy"])
    dump_csv(out / "MemberInventory.csv", all_members,
             ["mode","id","owner","name","display","kind","accessibility","implicit","methodKind","override","file","line","declarations"])
    dump_csv(out / "SemanticEdges.csv", all_edges, ["mode","from","to","targetType","kind","file","line","dispatch"])
    dump_csv(out / "ArchitectureViolations.csv", all_violations,
             ["mode","severity","rule","symbol","file","line","explanation"])
    dump_csv(out / "NormativeEquationCandidates.csv", all_normative,
             ["mode","symbol","equation","standard_path","file","line","status"])
    dump_csv(out / "IdenticalMethodBodies.csv", all_duplicates, ["mode","hash","symbol","file","line","tokens","distinctLocations"])
    dump_csv(out / "DependencyCycles.csv", all_cycles, ["mode","size","types","layers"])
    dump_csv(out / "ConditionalDirectives.csv", all_directives, ["mode","file","line"])
    (out / "ExecutionRoutes.json").write_text(json.dumps(all_routes, separators=(",", ":")), encoding="utf-8")
    # Compact source-level graph. Full overload-resolved evidence remains in CSV/JSON.
    from compact_graph import build as build_compact
    build_compact(out, summary, all_types, all_members, all_edges, all_duplicates)
    counts = collections.Counter(v["rule"] for v in all_violations)
    md = ["# Canonical implementation consolidation review", "", "Commit: " + args.commit,
          "Extraction: **" + verdict + "**.", "",
          "This is an inventory and evidence-based review queue, not approval to remove source.",
          "No physical model or numerical operator has been modified.", "",
          "## Review counts", "", "| Rule | Findings |", "|---|---:|"]
    md.extend("| " + k + " | " + str(v) + " |" for k,v in sorted(counts.items()))
    md.extend(["", "## Proposed decisions requiring inspection", "",
       "| Candidate family | Direction | Required evidence |",
       "|---|---|---|",
       "| Eaw.Core / Epb.Core | Retain distinct contracts where necessary; unify only equivalent physical concepts | Member, ownership and units comparison; migration and serialization tests |",
       "| Shared / independent H5050 execution | One physical graph settlement with one- and many-owner topologies | Exact six-state ledgers; single and shared equipment cases; no duplicate posting |",
       "| Replacement / Migration / Closure | Fold only superseded production wrappers into their authoritative implementation | Incoming/outgoing semantic edges, reachability, normative clause and numerical parity |",
       "| Host calculation code | Move host-independent physics into orchestration/standards without changing host contracts | Managed/native compilation, GUID/port preservation, ordinary Calculate regression |",
       "| Equation identifier candidates | Assign one owner per standard edition, clause and applicability domain | Normative source review and executable comparisons; no merge by identifier alone |",
       "", "## Admission gates", "",
       "Review unresolved, dynamic, external callback and reflection edges; compare both configurations. DependencyCycles.csv identifies strongly connected type components; IdenticalMethodBodies.csv identifies exact syntax-token duplicates, not equivalent physical equations. ConditionalDirectives.csv marks configurations requiring branch-coverage review.",
       "Finish Master integration and freeze a passing baseline before edits. Preserve 44 historical cases, Actual/Reference/Zul x RK/SK, shared ownership and full H5050 service settlement. Run complete numerical and native-host regressions after every approved consolidation batch.",
       "Do not replace physical distinctions with arbitrary inheritance or collapse independent normative methods. Do not remove historical evidence.",
       "", "See ClassInventory.csv, SemanticEdges.csv and ArchitectureViewer.html for source-level review."])
    (out / "ConsolidationPlan.md").write_text("\n".join(md) + "\n", encoding="utf-8")
    print(json.dumps(summary, indent=2))
    return 0 if verdict == "SEMANTIC_EXTRACTION_PASS" else 1

if __name__ == "__main__":
    sys.exit(main())
