#!/usr/bin/env python3
"""Extend E5C1 reproducible probe without modifying inherited regression source."""
import sys, subprocess
from pathlib import Path
r=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(r/'scripts/PREPARE_WP23_R7H6_E5C1_TEST.py'),*sys.argv[1:]],check=True)
p=Path(sys.argv[2])/'Program.cs'
s=p.read_text(); anchor='Console.WriteLine($"R7H6D4A FINAL: {n}/{n} PASS");'
assert s.count(anchor)==1
s='using PB=IVANCALC.Eaw.Grasshopper.Runtime.Generation.R7H6ProfileBoundaries;\n'+s.replace(anchor,anchor+'\n'+(r/'tests/IVANCALC.Eaw.R7H6.E5C2.Tests/FixtureInjection.cs.txt').read_text())
p.write_text(s)
