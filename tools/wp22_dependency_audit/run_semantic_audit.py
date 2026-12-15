#!/usr/bin/env python3
"""Read-only semantic architecture audit; restore the actual projects, then extract."""
import argparse
import pathlib
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
TOOL = ROOT / "tools/wp22_dependency_audit/SemanticExtractor/SemanticExtractor.csproj"

def run(args):
    print("+", *map(str, args), flush=True)
    subprocess.run(list(map(str, args)), cwd=ROOT, check=True)

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", choices=["managed", "native"], required=True)
    parser.add_argument("--output", required=True, type=pathlib.Path)
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    managed = args.mode == "managed"
    props = ["-p:Configuration=Release", "-p:EnableWindowsTargeting=true",
             "-p:UseGrasshopperStubs=" + str(managed).lower(),
             "-p:MonolithicGhaBuild=" + str(not managed).lower()]
    projects = sorted((ROOT / "src").rglob("*.csproj"))
    projects = [p for p in projects if not {"obj", "bin"}.intersection(p.parts)
                and not (managed and "IVANCALC.Eaw.BuildingCreator.Rhino" in p.parts)]
    for p in projects:
        run(["dotnet", "restore", p, *props, "--verbosity", "quiet"])
    run(["dotnet", "run", "--project", TOOL, "--configuration", "Release", "--",
         ROOT, output / (args.mode + ".json"), args.mode])

if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as e:
        sys.exit(e.returncode)
