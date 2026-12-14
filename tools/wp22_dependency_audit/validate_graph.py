#!/usr/bin/env python3
"""WP-22 R1 static source, graph and temporal-semantics regression gates."""
import sys,json,hashlib,unittest,pathlib,networkx as nx
ROOT=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else pathlib.Path.cwd()
OUT=pathlib.Path(sys.argv[2]) if len(sys.argv)>2 else ROOT/'WP22_RESULTS'
D=json.loads((OUT/'WP22_R1_MASTER_GRAPH.json').read_text())
S=json.loads((OUT/'WP22_R1_ROSLYN_SYNTAX_GRAPH.json').read_text())
N={r['id'] for r in D['nodes']}; E=D['edges']
def scc(edges):
 g=nx.DiGraph();g.add_nodes_from(N)
 g.add_edges_from((e['source'],e['target']) for e in edges)
 return [c for c in nx.strongly_connected_components(g) if len(c)>1]
class Tests(unittest.TestCase):
 def test_source_count(self): self.assertEqual(len(list(ROOT.glob('src/**/*.cs'))),S['file_count'])
 def test_source_manifest(self):self.assertEqual(S['type_count'],len(S['types']))
 def test_type_names_unique(self):self.assertEqual(len({t['Id'] for t in S['types']}),len(S['types']))
 def test_calls_source_file_and_line(self):
  for r in S['calls']:
   p=ROOT/r['File'];self.assertTrue(p.is_file(),str(p));self.assertGreaterEqual(r['Line'],1)
 def test_no_open_gap_in_scc(self):
  active=[e for e in E if e['temporal']=='same_hour' and e['confidence']=='SOURCE_CONFIRMED']
  self.assertEqual(len(scc(active)),len(D['same_hour_scc']))
 def test_one_lag_is_not_same_hour(self):
  self.assertIn(('air','stagej'),{(e['source'],e['target']) for e in E if e['temporal']=='lag_one_hour'})
  self.assertNotIn(('air','stagej'),{(e['source'],e['target']) for e in E if e['temporal']=='same_hour'})
 def test_actual_sources_and_lines(self):
  for e in E:
   self.assertIn(e['source'],N);self.assertIn(e['target'],N)
   if e['confidence']=='SOURCE_CONFIRMED':
    ref=e['evidence'];self.assertTrue(ref,str(e));p=ROOT/ref['file'];self.assertTrue(p.is_file());
    line=p.read_text(encoding='utf-8-sig').splitlines()[ref['line']-1]
    self.assertTrue(line.strip().startswith(ref['excerpt']),str(ref))
 def test_hydronic_scc(self):
  s=D['conditional_solver_scc']['hydronic_R2C'];self.assertTrue(any({'air','emit','available','matrix'}<=set(x['members']) for x in s))
 def test_solar_scc(self):
  s=D['conditional_solver_scc']['solar_lighting'];self.assertTrue(any({'air','shade','tau','lightctl'}<=set(x['members']) for x in s))
 def test_human_humidity_scc(self):
  s=D['conditional_solver_scc']['people_J2'];self.assertTrue(any({'people','vapor','humidity','matrix'}<=set(x['members']) for x in s))
 def test_core_does_not_invent_hydronic_plant(self):
  s=D['conditional_solver_scc']['core_only'];self.assertTrue(all('emit' not in x['members'] for x in s))
 def test_graphml_matches(self):
  g=nx.read_graphml(OUT/'WP22_R1_MASTER_GRAPH.graphml');self.assertEqual(g.number_of_nodes(),len(N))
 def test_physical_not_conflated_with_type_calls(self):
  self.assertNotEqual(S['type_count'],len(N));self.assertGreater(S['type_count'],len(N));
  self.assertIn('STATIC_SOURCE_REVIEW',D['qualification'])
 def test_clock_and_commit_source(self):
  s=(ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016UnifiedMultizoneMatrix.cs').read_text()
  self.assertIn('PreviewCandidate(h,previousAir,guessAir,guessMrt,trial)',s)
  self.assertIn('physicalHourlySource?.CommitAcceptedHour(h,previousAir,acceptedHour)',s)
 def test_no_regulatory_fake_physical_equality(self):
  self.assertTrue(any(e['confidence']=='OPEN_GAP' and e['target']=='h5059' for e in E))
  self.assertTrue(any(e['confidence']=='UNQUALIFIED_ROUTE' and e['target']=='h5050' for e in E))
if __name__=='__main__':
 suite=unittest.defaultTestLoader.loadTestsFromTestCase(Tests)
 r=unittest.TextTestRunner(verbosity=2).run(suite);sys.exit(0 if r.wasSuccessful() else 1)
