#!/usr/bin/env python3
from __future__ import annotations
import argparse,csv,hashlib,json,re,sys
from pathlib import Path
from collections import defaultdict,Counter

EQ_MAX=334
RELEASE='0.6.0-alpha.78-phase5.0-h5056-rebaseline-equation-census'

SOURCE_CONFLICT_IDS={
'AUD-H5056-001','AUD-H5056-003','AUD-H5056-004','AUD-H5056-006','AUD-H5056-007','AUD-H5056-008','AUD-H5056-009','AUD-H5056-010','AUD-H5056-012','AUD-H5056-013','AUD-H5056-016','AUD-H5056-017','AUD-H5056-022','AUD-H5056-028','AUD-H5056-030','AUD-H5056-034','AUD-H5056-035','AUD-H5056-036','AUD-H5056-044','AUD-H5056-045','AUD-H5056-046','AUD-H5056-047','AUD-H5056-052'
}
CODE_IDS={
'AUD-H5056-002','AUD-H5056-011','AUD-H5056-014','AUD-H5056-015','AUD-H5056-018','AUD-H5056-019','AUD-H5056-021','AUD-H5056-024','AUD-H5056-025','AUD-H5056-026','AUD-H5056-027','AUD-H5056-029','AUD-H5056-031','AUD-H5056-032','AUD-H5056-033','AUD-H5056-037','AUD-H5056-038','AUD-H5056-039','AUD-H5056-040','AUD-H5056-041','AUD-H5056-042','AUD-H5056-043','AUD-H5056-048','AUD-H5056-049','AUD-H5056-050','AUD-H5056-051','AUD-H5056-053','AUD-H5056-054','AUD-H5056-055','AUD-H5056-056','AUD-H5056-057'
}
EDITORIAL_IDS={'AUD-H5056-023'}
RESOLVED_RECONCILED_IDS={'AUD-H5056-005'}
REJECT_IDS={'AUD-H5056-020'}

NEW_EQ_FINDING_MAP={
    14:['PH50-H5056-001'],15:['PH50-H5056-001'],19:['PH50-H5056-001'],25:['PH50-H5056-001'],74:['PH50-H5056-001'],
    **{n:['PH50-H5056-002'] for n in range(152,160)},
}

TARGET_PHASE_BY_ID={
    # 5.1 — contracts / fail-closed / public typed surface
    'AUD-H5056-038':'5.1','AUD-H5056-041':'5.1','AUD-H5056-054':'5.1','AUD-H5056-055':'5.1','AUD-H5056-056':'5.1','AUD-H5056-057':'5.1',
    # 5.2 — base chain, distribution, storage, Annex C/D foundation
    'AUD-H5056-001':'5.2','AUD-H5056-002':'5.2','AUD-H5056-003':'5.2','AUD-H5056-005':'5.2','AUD-H5056-010':'5.2','AUD-H5056-011':'5.2',
    # 5.3 — conventional generators and source conflicts
    'AUD-H5056-004':'5.3','AUD-H5056-006':'5.3','AUD-H5056-007':'5.3','AUD-H5056-008':'5.3','AUD-H5056-009':'5.3',
    # 5.4 — heat pumps and bivalence
    'AUD-H5056-012':'5.4','AUD-H5056-013':'5.4','AUD-H5056-014':'5.4','AUD-H5056-015':'5.4','AUD-H5056-016':'5.4','AUD-H5056-017':'5.4','AUD-H5056-018':'5.4',
    # 5.5 — solar thermal
    'AUD-H5056-019':'5.5','AUD-H5056-020':'5.5','AUD-H5056-021':'5.5','AUD-H5056-022':'5.5','AUD-H5056-023':'5.5',
    # 5.6 — air heating, frost, humidification
    'AUD-H5056-024':'5.6','AUD-H5056-025':'5.6','AUD-H5056-026':'5.6','AUD-H5056-027':'5.6','AUD-H5056-028':'5.6','AUD-H5056-029':'5.6','AUD-H5056-030':'5.6','AUD-H5056-039':'5.6','AUD-H5056-040':'5.6',
    # 5.7 — PV / electrical storage
    'AUD-H5056-031':'5.7','AUD-H5056-032':'5.7','AUD-H5056-033':'5.7','AUD-H5056-034':'5.7','AUD-H5056-035':'5.7','AUD-H5056-036':'5.7','AUD-H5056-037':'5.7',
    # 5.8 — CHP / fuel cell / electricity
    'AUD-H5056-042':'5.8','AUD-H5056-043':'5.8','AUD-H5056-044':'5.8','AUD-H5056-045':'5.8','AUD-H5056-046':'5.8','AUD-H5056-047':'5.8','AUD-H5056-048':'5.8',
    # 5.9 — Annex A/B and result/default surface
    'AUD-H5056-049':'5.9','AUD-H5056-050':'5.9','AUD-H5056-051':'5.9','AUD-H5056-052':'5.9','AUD-H5056-053':'5.9',
}
TEST_TARGET_PHASE_BY_ID={
    'AUD-TEST-H5056-002':'5.10','AUD-TEST-H5056-003':'5.2+5.10','AUD-TEST-H5056-004':'5.4+5.10',
    'AUD-TEST-H5056-005':'5.5+5.10','AUD-TEST-H5056-006':'5.6+5.10','AUD-TEST-H5056-007':'5.7+5.10',
    'AUD-TEST-H5056-008':'5.6+5.10','AUD-TEST-H5056-009':'5.8+5.10','AUD-TEST-H5056-010':'5.9+5.10',
    'AUD-TEST-H5056-011':'5.10','AUD-TEST-H5056-012':'5.2+5.10','AUD-TEST-H5056-013':'5.0+5.10','AUD-TEST-H5056-014':'5.10',
}

def sha(p:Path)->str:
    h=hashlib.sha256();
    with p.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024),b''): h.update(b)
    return h.hexdigest()

def norm(s:str)->str: return re.sub(r'\s+',' ',s).strip()

def extract_eqs_from_ref(s:str)->set[int]:
    out=set()
    # ranges Eq.(71)-(72), equations (101)-(118), Eq. 317-321
    for a,b in re.findall(r'(?:Eq\.?|equations?|Gleichung(?:en)?)\s*\(?\s*(\d{1,3})\s*\)?\s*(?:-|–|—|bis|to)\s*\(?\s*(\d{1,3})\s*\)?',s,re.I):
        aa,bb=int(a),int(b)
        if 1<=aa<=EQ_MAX and aa<=bb<=EQ_MAX: out.update(range(aa,bb+1))
    for x in re.findall(r'(?:Eq\.?|equations?|Gleichung(?:en)?)\s*\(?\s*(\d{1,3})\s*\)?',s,re.I):
        n=int(x)
        if 1<=n<=EQ_MAX: out.add(n)
    # parenthesized sequences in normative refs that explicitly mention Eq earlier on same field
    if re.search(r'Eq\.|equation|Gleichung',s,re.I):
        for x in re.findall(r'\((\d{1,3})\)',s):
            n=int(x)
            if 1<=n<=EQ_MAX: out.add(n)
    return out

def code_equation_refs(root:Path):
    refs=defaultdict(list)
    for p in list((root/'src').rglob('*.cs'))+list((root/'tools').rglob('*.cs')):
        if '/obj/' in str(p).replace('\\','/') or '/bin/' in str(p).replace('\\','/'): continue
        try: lines=p.read_text(encoding='utf-8',errors='ignore').splitlines()
        except: continue
        rel=p.relative_to(root).as_posix()
        for i,line in enumerate(lines,1):
            nums=set()
            for a,b in re.findall(r'Eq(?:uations?)?\.?\s*\(?\s*(\d{1,3})\s*\)?\s*(?:-|–|—|To|to|/)\s*\(?\s*(\d{1,3})\s*\)?',line):
                aa,bb=int(a),int(b)
                if 'To' in line or 'to' in line or '-' in line or '–' in line or '—' in line:
                    if 1<=aa<=bb<=EQ_MAX: nums.update(range(aa,bb+1))
                else:
                    if 1<=aa<=EQ_MAX: nums.add(aa)
                    if 1<=bb<=EQ_MAX: nums.add(bb)
            for x in re.findall(r'Eq(?:uation)?\.?\s*\(?\s*(\d{1,3})\s*\)?',line,re.I):
                n=int(x)
                if 1<=n<=EQ_MAX: nums.add(n)
            for a,b in re.findall(r'\bEq(\d{1,3})To(\d{1,3})\b',line):
                aa,bb=int(a),int(b)
                if 1<=aa<=bb<=EQ_MAX: nums.update(range(aa,bb+1))
            for x in re.findall(r'\bEq(\d{1,3})(?:Or\d+)?\w*',line):
                n=int(x)
                if 1<=n<=EQ_MAX: nums.add(n)
            for n in nums:
                refs[n].append(f'{rel}:{i}')
    return refs

def section_headings(lines):
    heads=[]
    body_start=next((i for i,l in enumerate(lines) if re.search(r'\b5 Objektdaten\b',l)),0)
    pat=re.compile(r'^\s*((?:[5-9]|1[0-8])(?:\.\d+){0,3})\s+([^\.].*?)\s*$')
    annex_pat=re.compile(r'^\s*Anhang\s+([A-F])\s*$')
    for i,l in enumerate(lines[body_start:],body_start):
        s=norm(l)
        m=pat.match(s)
        if m and not re.search(r'\.\.\.+\s*\d+$',s): heads.append((i,m.group(1),norm(m.group(2))))
        ma=annex_pat.match(s)
        if ma: heads.append((i,'Annex '+ma.group(1),'Annex '+ma.group(1)))
    return heads

def nearest_heading(heads,line_idx):
    last=('UNKNOWN','UNKNOWN')
    for i,n,t in heads:
        if i>line_idx: break
        last=(n,t)
    return last

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--root',required=True)
    ap.add_argument('--h5056-1-text',required=True)
    ap.add_argument('--h5056-2-text',required=True)
    ap.add_argument('--audit-root',required=True)
    ap.add_argument('--out',required=True)
    a=ap.parse_args()
    root=Path(a.root); audit=Path(a.audit_root); out=Path(a.out); out.mkdir(parents=True,exist_ok=True)
    lines=Path(a.h5056_1_text).read_text(encoding='utf-8',errors='ignore').splitlines()
    heads=section_headings(lines)
    # first body occurrence of every printed equation number
    occurrences={}
    body_start=next(i for i,l in enumerate(lines) if re.search(r'\b5 Objektdaten\b',l))
    for i,l in enumerate(lines[body_start:],body_start):
        for m in re.finditer(r'\((\d{1,3})\)',l):
            n=int(m.group(1))
            if 1<=n<=EQ_MAX and n not in occurrences: occurrences[n]=i
    if set(occurrences)!=set(range(1,EQ_MAX+1)):
        missing=sorted(set(range(1,EQ_MAX+1))-set(occurrences)); raise SystemExit(f'Normative equation census incomplete; missing {missing}')

    defects_path=audit/'01_MASTER_REGISTERS/MASTER_H5056_DEFECT_REGISTER.csv'
    defects=list(csv.DictReader(defects_path.open(encoding='utf-8-sig',newline='')))
    audit_by_eq=defaultdict(list)
    for d in defects:
        if d['ID'].startswith('AUD-TEST-'): continue
        for n in extract_eqs_from_ref(d.get('normative_reference','')): audit_by_eq[n].append(d['ID'])
    refs=code_equation_refs(root)

    rows=[]
    for n in range(1,EQ_MAX+1):
        li=occurrences[n]; sec,title=nearest_heading(heads,li)
        aids=sorted(set(audit_by_eq.get(n,[])) | set(NEW_EQ_FINDING_MAP.get(n,[])))
        code_refs=sorted(set(refs.get(n,[])))
        if any(x.startswith('PH50-H5056-') for x in aids): status='REPAIR_REQUIRED'
        elif any(x in CODE_IDS for x in aids): status='REPAIR_REQUIRED'
        elif any(x in REJECT_IDS for x in aids): status='SOURCE_LITERAL_REVIEW_AUDIT_FINDING_REJECTED'
        elif any(x in SOURCE_CONFLICT_IDS or x in EDITORIAL_IDS for x in aids): status='SOURCE_CONFLICT_OR_CLARIFICATION'
        elif code_refs: status='CODE_REFERENCE_PRESENT_NOT_YET_RECERTIFIED'
        else: status='NO_DIRECT_CODE_REFERENCE_REVIEW_REQUIRED'
        rows.append({
            'equation':n,'section':sec,'section_title':title,'source_text_line':li+1,
            'direct_code_reference_count':len(code_refs),'direct_code_references':' | '.join(code_refs[:16]),
            'audit_finding_ids':' | '.join(aids),'phase50_status':status,
            'claim_boundary':'Direct code reference does not prove integration or numerical correctness.'
        })
    with (out/'H5056_1_EQUATION_CENSUS_1_334.csv').open('w',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=rows[0].keys()); w.writeheader(); w.writerows(rows)

    # Annex numbered equations A/E + annex presence
    annex_rows=[]
    for annex in 'ABCDEF':
        for num in sorted({int(x) for x in re.findall(r'\('+annex+r'\.(\d+)\)', '\n'.join(lines))}):
            label=f'{annex}.{num}'
            hits=[]
            for p in (root/'src').rglob('*.cs'):
                if '/obj/' in p.as_posix() or '/bin/' in p.as_posix(): continue
                for i,l in enumerate(p.read_text(errors='ignore').splitlines(),1):
                    if label in l or f'Annex {annex}' in l or f'Annex{annex}' in l: hits.append(f'{p.relative_to(root).as_posix()}:{i}')
            annex_rows.append({'annex':annex,'equation':label,'direct_code_references':' | '.join(sorted(set(hits))[:20]),'status':'REVIEW_REQUIRED'})
    with (out/'H5056_1_ANNEX_NUMBERED_EQUATION_CENSUS.csv').open('w',encoding='utf-8',newline='') as f:
        fields=['annex','equation','direct_code_references','status']; w=csv.DictWriter(f,fieldnames=fields);w.writeheader();w.writerows(annex_rows)

    # 70-finding disposition
    disp=[]
    for d in defects:
        i=d['ID']
        if i.startswith('AUD-TEST-'): cat='CONFIRMED_TEST_OR_GATE_DEFECT'; decision='ACCEPT_FOR_REPAIR'
        elif i in REJECT_IDS: cat='REJECTED_NORMATIVE_BASIS'; decision='DO_NOT_CHANGE_PRODUCTION_FROM_THIS_FINDING'
        elif i in CODE_IDS: cat='CONFIRMED_CODE_INTEGRATION_OR_CLAIM_DEFECT'; decision='ACCEPT_FOR_REPAIR'
        elif i in RESOLVED_RECONCILED_IDS: cat='CONFIRMED_SOURCE_DEFECT_RECONCILED_PRODUCTION'; decision='KEEP_NAMED_RECONCILIATION_AND_REQUEST_CORRIGENDUM'
        elif i in SOURCE_CONFLICT_IDS: cat='CONFIRMED_SOURCE_CONFLICT_GAP_OR_AMBIGUITY'; decision='BLOCK_OR_RECONCILE_NO_TARGET_FITTING'
        elif i in EDITORIAL_IDS: cat='CONFIRMED_EDITORIAL_DEFECT'; decision='KEEP_SEMANTIC_ID_AND_REQUEST_CORRIGENDUM'
        else: cat='REVIEWED_NO_AUTOMATIC_DISPOSITION'; decision='HOLD'
        target_phase=(TEST_TARGET_PHASE_BY_ID.get(i,'5.10') if i.startswith('AUD-TEST-') else TARGET_PHASE_BY_ID.get(i,'5.1-5.9'))
        source_clarification_required = cat.startswith('CONFIRMED_SOURCE') or cat.startswith('CONFIRMED_EDITORIAL')
        disp.append({'id':i,'severity':d['severity'],'short_title':d['short_title'],'phase50_classification':cat,'phase50_decision':decision,'target_phase':target_phase,'source_clarification_required':str(source_clarification_required).lower(),'original_status':d['status']})
    with (out/'H5056_PHASE5_0_FINDING_DISPOSITION.csv').open('w',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=disp[0].keys());w.writeheader();w.writerows(disp)

    # New independent finding from Phase 5.0 census
    new=[{
      'id':'PH50-H5056-001','severity':'S2 MAJOR','classification':'CONFIRMED_NEW_CODE_INTEGRATION_DEFECT',
      'normative_reference':'ÖNORM H 5056-1:2025-10 Eq.(19), Eq.(25), Eq.(14)/(15)/(74)',
      'title':'Recoverable solar-pipe losses QSol,beh required by Eq.(25) are never materialized; production passes zero into the utilization-factor/heating-balance routes.',
      'code_evidence':'H5056FullSystemCalculator.cs: Eq19HeatingGainLossRatio(..., recoverableSolarLosses=0.0, recoverableAirHeatingLosses=0.0); no production symbol/materialization for QSol,beh. H5056NormativeEquationKernel exposes a recoverableSolarLosses parameter only.',
      'repair_phase':'5.5 (with 5.2 balance propagation regression)','status':'OPEN'
    },{
      'id':'PH50-H5056-002','severity':'S2 MAJOR','classification':'CONFIRMED_NEW_NORMATIVE_SURFACE_GAP',
      'normative_reference':'ÖNORM H 5056-1:2025-10 §9.4.2 Eq.(152)-(159)',
      'title':'The complete bivalent-parallel heat-pump branch is absent from the H 5056 production runtime.',
      'code_evidence':'The normative source defines Eq.(152)-(159) for bivalent-parallel operation. No production C# reference exists for Eq.(152)-(159); H5056HeatPumpGenerationCalculator implements monovalent and §9.4.1 bivalent-alternative only, while the generic fallback uses a binary bivalence-temperature switch. Grasshopper exposes a BivalentParallel enum but no H 5056 normative production route resolves it.',
      'repair_phase':'5.4','status':'OPEN'
    }]
    with (out/'H5056_PHASE5_0_NEW_FINDINGS.csv').open('w',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=new[0].keys());w.writeheader();w.writerows(new)

    # Validation scope
    official=list(csv.DictReader((audit/'04_NUMERICAL_EVIDENCE/03_H5056_OFFICIAL_VALIDATION_SCOPE.csv').open(encoding='utf-8-sig',newline='')))
    current=list(csv.DictReader((audit/'04_NUMERICAL_EVIDENCE/03_H5056_CURRENT_CLOSURE_CORPUS.csv').open(encoding='utf-8-sig',newline='')))
    official_census=[]
    for vr in official:
        x=dict(vr)
        x['phase50_status']='INVENTORIED_NOT_RECERTIFIED'
        x['phase50_note']='Phase 5.0 inventories the complete official H 5056-2 vector surface. Numerical replay/acceptance is deferred to Phase 5.10 after repairs.'
        official_census.append(x)
    with (out/'H5056_2_OFFICIAL_VALIDATION_VECTOR_CENSUS_113.csv').open('w',encoding='utf-8',newline='') as f:
        fields=list(official_census[0].keys()); w=csv.DictWriter(f,fieldnames=fields);w.writeheader();w.writerows(official_census)
    family_counts=Counter(x['family'] for x in official)
    with (out/'H5056_2_VALIDATION_SCOPE_SUMMARY.csv').open('w',encoding='utf-8',newline='') as f:
        fields=['family','official_vector_count','phase50_status']; w=csv.DictWriter(f,fieldnames=fields);w.writeheader()
        for fam,count in sorted(family_counts.items()): w.writerow({'family':fam,'official_vector_count':count,'phase50_status':'INVENTORIED_NOT_RECERTIFIED'})
        w.writerow({'family':'TOTAL','official_vector_count':len(official),'phase50_status':'113/113 INVENTORIED; 0 NUMERICALLY RECERTIFIED IN PHASE 5.0'})
    # Audit handoff archive-index integrity. The index intentionally/self-referentially
    # includes itself; all payload rows except that self-entry must hash exactly.
    index_path=audit/'00_START_HERE/ARCHIVE_INDEX.csv'
    index_rows=list(csv.DictReader(index_path.open(encoding='utf-8-sig',newline='')))
    audit_hash_matches=0; audit_hash_mismatches=[]
    for ir in index_rows:
        rel=ir.get('relative_path') or ir.get('path') or ir.get('file') or ''
        expected=(ir.get('sha256') or ir.get('SHA256') or '').strip().lower()
        fp=audit/rel
        if not rel or not expected or not fp.exists():
            audit_hash_mismatches.append({'path':rel,'reason':'missing-row-field-or-file'})
            continue
        actual=sha(fp).lower()
        if actual==expected: audit_hash_matches+=1
        else: audit_hash_mismatches.append({'path':rel,'expected':expected,'actual':actual})

    counts=Counter(r['phase50_status'] for r in rows)
    sections=defaultdict(lambda:Counter())
    for r in rows: sections[r['section']][r['phase50_status']]+=1
    section_summary=[]
    for sec in sorted(sections,key=lambda s:(999 if s.startswith('Annex') else int(s.split('.')[0]),s)):
        rr=[r for r in rows if r['section']==sec]
        section_summary.append({'section':sec,'equation_count':len(rr),'repair_required':sum(r['phase50_status']=='REPAIR_REQUIRED' for r in rr),'source_conflict_or_clarification':sum(r['phase50_status']=='SOURCE_CONFLICT_OR_CLARIFICATION' for r in rr),'no_direct_code_reference':sum(r['phase50_status']=='NO_DIRECT_CODE_REFERENCE_REVIEW_REQUIRED' for r in rr),'code_reference_present_not_recertified':sum(r['phase50_status']=='CODE_REFERENCE_PRESENT_NOT_YET_RECERTIFIED' for r in rr),'rejected_audit_basis':sum(r['phase50_status']=='SOURCE_LITERAL_REVIEW_AUDIT_FINDING_REJECTED' for r in rr)})
    with (out/'H5056_1_SECTION_EQUATION_SUMMARY.csv').open('w',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=section_summary[0].keys());w.writeheader();w.writerows(section_summary)

    summary={
      'schemaVersion':'1.0','release':RELEASE,'gate':'H5056_PHASE5_0_REBASELINE_AND_EQUATION_CENSUS',
      'decision':'PASS_AUDIT_INVENTORY_ONLY_NOT_NORMATIVE_VALIDATION',
      'normativeEdition':'ÖNORM H 5056-1/-2:2025-10','equationsPrinted':EQ_MAX,'equationsCensused':len(rows),
      'annexNumberedEquationsCensused':len(annex_rows),'externalFindings':len(defects),
      'externalFindingsS1':sum('S1' in d['severity'] for d in defects),'externalFindingsS2':sum('S2' in d['severity'] for d in defects),'externalFindingsS3':sum('S3' in d['severity'] for d in defects),
      'externalTestFindings':sum(d['ID'].startswith('AUD-TEST-') for d in defects),'rejectedExternalFindings':[x for x in REJECT_IDS],
      'newIndependentFindings':[x['id'] for x in new],
      'officialH5056Part2Vectors':len(official),'formerClosureCorpusVectors':len(current),
      'formerClosureCorpusCoverageFraction':len(current)/len(official),
      'equationStatusCounts':dict(counts),
      'claimChanges':[
        'Former audited ten-case H5056 heating/DHW closure claim withdrawn.',
        'H5056NormativeCoverage no longer reports the entire surface as Implemented/ImplementedParametric.',
        'No production numerical equation was changed in Phase 5.0.'
      ],
      'sourceIntegrity':{
        'auditDefectRegisterSha256':sha(defects_path),
        'h5056_1TextSha256':sha(Path(a.h5056_1_text)),'h5056_2TextSha256':sha(Path(a.h5056_2_text)),
        'auditArchiveIndexRows':len(index_rows),
        'auditArchiveIndexHashMatches':audit_hash_matches,
        'auditArchiveIndexHashMismatches':audit_hash_mismatches,
        'auditArchiveIntegrityInterpretation':'All payload hashes must match. A mismatch confined to the ARCHIVE_INDEX.csv self-entry is classified as a packaging/self-hash defect and does not invalidate the audited payload files.'
      }
    }
    (out/'FORMAL_PHASE5_0_H5056_REBASELINE_CENSUS.json').write_text(json.dumps(summary,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')

    # machine checks
    assert len(rows)==334 and [r['equation'] for r in rows]==list(range(1,335))
    assert len(defects)==70
    assert len(official)==113 and len(current)==35
    assert 'AUD-H5056-020' in REJECT_IDS
    assert len(new)>=2 and any(x['id']=='PH50-H5056-002' for x in new)
    assert len(index_rows)>0
    nonself=[x for x in audit_hash_mismatches if not x.get('path','').endswith('00_START_HERE/ARCHIVE_INDEX.csv') and x.get('path','')!='00_START_HERE/ARCHIVE_INDEX.csv']
    assert not nonself, f'Audit payload checksum mismatch(es): {nonself}'
    print(json.dumps(summary,indent=2,ensure_ascii=False))

if __name__=='__main__': main()
