"""Compact physical source graph; assembly-qualified raw evidence remains authoritative."""
import collections
import csv
import json
import pathlib

def build(out, summary, types, members, edges, duplicates):
    ids, byloc, physical = {}, {}, []
    for t in types:
        key = (t["file"], t["line"])
        if key not in byloc:
            byloc[key] = len(physical)
            physical.append(dict(name=t["name"], kind=t["kind"], layer=t["layer"],
                file=t["file"], line=t["line"], identities=[], bases=[], interfaces=[]))
        idx = byloc[key]
        ids[t["mode"], t["id"]] = idx
        physical[idx]["identities"].append([t["mode"], t["id"]])
        physical[idx]["bases"].append([t["mode"], t["base"]])
        physical[idx]["interfaces"].extend([t["mode"], i] for i in t["interfaces"])
    owners = {(m["mode"], m["id"]): ids[m["mode"], m["owner"]] for m in members
              if (m["mode"], m["owner"]) in ids}
    links = collections.Counter()
    examples = {}
    cross = set()
    for e in edges:
        mode = e["mode"]
        a = owners.get((mode, e["from"]), ids.get((mode, e["from"])))
        b = ids.get((mode, e["targetType"]))
        if a is None or b is None or a == b:
            continue
        key = (a, b, e["kind"])
        links[key] += 1
        examples.setdefault(key, (e["file"], e["line"]))
        if physical[a]["layer"] in ("Core", "Normative") and physical[b]["layer"] == "Host":
            cross.add((a,b,e["file"],e["line"],e["kind"]))
    duplicates_by_location = {(d["hash"], d["file"], d["line"]): d for d in duplicates}
    review = dict(commit=summary["commit"], extraction=summary["verdict"],
        uniquePrimarySourceTypeLocations=len(physical), typeEdgeKinds=len(links),
        foundationToHostSourceEdgeLocations=len(cross),
        duplicateBodyGroups=len({d["hash"] for d in duplicates}),
        duplicateBodyLocations=len(duplicates_by_location),
        layers=dict(collections.Counter(p["layer"] for p in physical)),
        limitation="Source-location grouping coalesces linked assembly copies, and may coalesce configuration-specific identities at the same declaration. Edge counts include compilation contexts; not observed runtime calls.")
    (out/"PhysicalGraphSummary.json").write_text(json.dumps(review,indent=2),encoding="utf-8")
    with (out/"PhysicalTypeEdges.csv").open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.writer(f)
        writer.writerow(["from_index","to_index","kind","context_occurrences","example_file","example_line"])
        for (a,b,k),n in sorted(links.items()):
            writer.writerow([a,b,k,n,*examples[a,b,k]])
    with (out/"PhysicalTypeInventory.csv").open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.writer(f)
        writer.writerow(["type_index","name","kind","layer","file","line","assembly_contexts","bases","interfaces"])
        for i,p in enumerate(physical):
            writer.writerow([i,p["name"],p["kind"],p["layer"],p["file"],p["line"],
                             json.dumps(p["identities"]),json.dumps(p["bases"]),json.dumps(p["interfaces"])])
    with (out/"PhysicalDuplicateCandidates.csv").open("w",encoding="utf-8-sig",newline="") as f:
        writer=csv.writer(f)
        writer.writerow(["hash","tokens","symbol","file","line"])
        for _,d in sorted(duplicates_by_location.items()):
            writer.writerow([d["hash"],d["tokens"],d["symbol"],d["file"],d["line"]])
    compact=[]
    for p in physical:
        bases=sorted({ids[tuple(x)] for x in p["bases"] if tuple(x) in ids})
        ifaces=sorted({ids[tuple(x)] for x in p["interfaces"] if tuple(x) in ids})
        compact.append([p["name"],p["layer"],p["kind"],p["file"],p["line"],bases,ifaces])
    payload=json.dumps(dict(summary=review,types=compact,edges=[[a,b,k,n] for (a,b,k),n in sorted(links.items())]),ensure_ascii=False,separators=(",",":")).replace("<","\\u003c")
    template=pathlib.Path(__file__).with_name("physical_viewer.html").read_text(encoding="utf-8")
    (out/"ArchitectureViewer.html").write_text(template.replace("__GRAPH__",payload),encoding="utf-8")
    print("Physical graph:",json.dumps(review))
