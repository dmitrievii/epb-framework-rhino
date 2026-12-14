#!/usr/bin/env python3
"""Extend existing E5C2 probe with E5C3 persistence and wall orientation fixture."""
import sys, subprocess
from pathlib import Path
root=Path(__file__).resolve().parents[1]
subprocess.run([sys.executable,str(root/'scripts/PREPARE_WP23_R7H6_E5C2_TEST.py'),*sys.argv[1:]],check=True)
p=Path(sys.argv[2])/'Program.cs';s=p.read_text();anchor='    Console.WriteLine($"E5C2 TARGETED FINAL: {n2}/{n2} PASS");';assert s.count(anchor)==1
p.write_text(s.replace(anchor,(root/'tests/IVANCALC.Eaw.R7H6.E5C3.Tests/FixtureInjection.cs.txt').read_text()+'\n'+anchor))
