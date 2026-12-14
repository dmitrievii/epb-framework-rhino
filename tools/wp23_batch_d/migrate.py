#!/usr/bin/env python3
"""WP-23 R4 Batch D: deterministic source-only facade migration.
Usage: python migrate.py <batch_c_source> <batch_d_out>
The package is intentionally strict on shapes; unexpected public members fail closed.
"""
from pathlib import Path
import re, shutil, sys, json, hashlib

MAP=[
 ('StageGEn15316Part4BoilerPhysicalRuntime','Generation','En15316BoilerPhysicalCalculator', ['Hour','Plant','Result'],['InterpolatedPower','Step','StepExplicit','Audit']),
 ('StageGEn15316Part42HeatPumpNumericalRuntime','Generation','En15316HeatPumpPerformanceCalculator',['PointResult','VerifiedBin','SeriesResult','PlantResult','Result'],['ValidateMap','FullLoadAt','EvaluateInterval','EvaluateMethodA','PhysicalWeightsFromCumulativeDegreeHours','PhysicalEffectiveBinHours','EvaluateMethodB','FromCalculate']),
 ('Stage6C6En15316Part5StorageRuntime','Storage','En15316ThermalStorageModel',['Model','SourceType','ServiceType','Definition','State','Source','Demand','Request','SourceResult','DemandResult','StepResult'],['InitializeAtSetPoint','StoredEnergy','Step']),
 ('StageHDhwDrawResolutionRuntime','Storage','HourlyDomesticHotWaterDrawResolver',['Resolution'],['DistributeNormativeDailyEnergy','ExpandAuthoredLitres','Resolve']),
 ('StageGEn15316Part2AuxiliaryRuntime','Emission','En15316EmissionAuxiliaryEnergyModel',['FrozenAuxiliary','AuxiliaryMonth','AuxiliarySystemResult'],['Parse','Freeze','Compute'])
]
NS='IVANCALC.Eaw.Grasshopper.Runtime'

def sha(b):return hashlib.sha256(b).hexdigest()

def walk(source, begin, stop='}'):  # scan C# nested delimiters ignoring strings/comments
    stack=[];i=begin;state='normal'
    while i<len(source):
        c=source[i];n=source[i+1] if i+1<len(source) else ''
        if state=='line':
            if c=='\n':state='normal'
            i+=1;continue
        if state=='block':
            if c=='*' and n=='/':i+=2;state='normal'
            else:i+=1
            continue
        if state in ('string','verbatim','char'):
            if state=='verbatim' and c=='"' and n=='"':i+=2;continue
            if c=='\\' and state!='verbatim':i+=2;continue
            if c==('"' if state!='char' else "'"):state='normal'
            i+=1;continue
        if c=='/' and n=='/':state='line';i+=2;continue
        if c=='/' and n=='*':state='block';i+=2;continue
        if c=='@' and n=='"':state='verbatim';i+=2;continue
        if c=='"':state='string';i+=1;continue
        if c=="'":state='char';i+=1;continue
        if c in '({[':stack.append(c)
        elif c in ')}]':
            assert stack,('unbalanced',source[max(0,i-40):i+40]);stack.pop()
            if not stack:return i+1
        elif c==';' and not stack and stop==';':return i+1
        i+=1
    raise ValueError('unclosed from '+str(begin))

def decl_end(text,start):
    # top-level record/enum/field: first structural { or ; not enclosed by parentheses
    i=start;nest=[];state='normal'
    while i<len(text):
        c=text[i];n=text[i+1] if i+1<len(text) else ''
        if state=='line':
            if c=='\n':state='normal'
            i+=1;continue
        if state=='block':
            if c=='*' and n=='/':state='normal';i+=2
            else:i+=1
            continue
        if state=='string':
            if c=='\\':i+=2;continue
            if c=='"':state='normal'
            i+=1;continue
        if c=='/' and n=='/':state='line';i+=2;continue
        if c=='/' and n=='*':state='block';i+=2;continue
        if c=='"':state='string';i+=1;continue
        if c in '([':nest.append(c)
        elif c in ')]':
            if nest:nest.pop()
        elif c=='{' and not nest:return walk(text,i)
        elif c==';' and not nest:return i+1
        i+=1
    raise ValueError('no end')

def split_params(s):
    items=[]; buf='';nest=[]
    for c in s:
        if c in '([{<':nest.append(c)
        if c in ')]}>':
            if nest:nest.pop()
        if c==',' and not nest:items.append(buf.strip());buf='';continue
        buf+=c
    if buf.strip():items.append(buf.strip())
    args=[]
    for item in items:
        item=item.split('=')[0].strip()
        v=re.findall(r'[A-Za-z_]\w*',item)
        if not v:raise ValueError(('no arg',item))
        args.append(v[-1])
    return args

def methods(text,only=None):
    out=[]
    for m in re.finditer(r'(?m)^    public static\s+',text):
        start=m.start(); name=re.search(r'\b([A-Za-z_]\w*)\s*\(',text[m.end():])
        if not name:raise ValueError(('method name absent',text[start:start+150]))
        method=name.group(1)
        p=m.end()+name.end()-1
        if only is not None and method not in only:continue
        p_end=walk(text,p)
        k=p_end
        while text[k].isspace():k+=1
        if text[k]!='{': raise ValueError(('expected method body',method,text[k:k+50]))
        end=walk(text,k)
        out.append((method,start,p,p_end,k,end,text[start:k],text[k:end],split_params(text[p+1:p_end-1])))
    return out

def migrate(base,out):
    if out.exists():shutil.rmtree(out)
    shutil.copytree(base,out,ignore=shutil.ignore_patterns('bin','obj','.vs','.git'))
    r=out/'src/IVANCALC.Eaw.Grasshopper/Runtime'
    report=[];changes=[]
    for legacy,domain,canonical,dtos,api in MAP:
        f=r/(legacy+'.cs');txt=f.read_text(); idx=txt.index('public static class '+legacy)
        head=txt[:idx]
        cstart=idx+len('public static class '+legacy)
        brace=txt.index('{',cstart)
        assert not txt[walk(txt,brace):].strip(),legacy
        segments=[]
        for name in dtos:
            pattern=r'(?m)^    public (?:sealed record|enum) '+re.escape(name)+r'\b'
            ms=list(re.finditer(pattern,txt))
            if len(ms)!=1:raise ValueError(('missing/duplicate DTO',legacy,name,len(ms)))
            s=ms[0].start();e=decl_end(txt,s)
            segments.append((s,e,txt[s:e],name))
        # one copy of all original public constants, also retained in core
        consts=[]
        for m in re.finditer(r'(?m)^    public const\s+',txt):
            e=decl_end(txt,m.start())
            consts.append(txt[m.start():e])
        members=methods(txt,api)
        if sorted(x[0] for x in members)!=sorted(api):raise ValueError(('public surface mismatch',legacy,[x[0] for x in members]))
        # canonical: strictly move the original algorithm unchanged; nested DTO remain in facade namespace
        core=txt
        for s,e,_,_ in sorted(segments,reverse=True):
            core=core[:s]+core[e:]
        core=core.replace('public static class '+legacy,'public static class '+canonical,1)
        core=core.replace('namespace '+NS+';','namespace '+NS+'.'+domain+';',1)
        aliases='using '+NS+';\n'+''.join(f'using {name} = global::{NS}.{legacy}.{name};\n' for name in dtos)
        # insert using aliases before the namespace (C# file-scoped)
        core=core.replace('namespace '+NS+'.'+domain+';',aliases+'\nnamespace '+NS+'.'+domain+';',1)
        folder=r/domain;folder.mkdir(exist_ok=True)
        target=folder/(canonical+'.cs');target.write_text(core)
        facade=head+'public static class '+legacy+'\n{\n'
        for s,e,part,name in segments:facade+='\n'+part+'\n'
        for part in consts:facade+='\n'+part+'\n'
        # Nested old storage DTO Validate() calls to old Valid and Require; preserve these unchanged
        if legacy=='Stage6C6En15316Part5StorageRuntime':
            facade+='''\n    private static bool Valid(double x)=>double.IsFinite(x);
    private static void Require(bool ok,string code,string message)
    { if(!ok) throw new InvalidOperationException($"EN15316-5-6C6-{code}: {message}"); }
'''
        for method,start,p,pend,k,end,signature,body,args in members:
            facade+='\n'+signature+f'=> global::{NS}.{domain}.{canonical}.{method}('+','.join(args)+');\n'
        facade+='}\n'
        f.write_text(facade)
        for meth,*rest in members:
            original_body=rest[-2]  # tuple with signature,body,args
            cm=[x for x in methods(core,api) if x[0]==meth]
            if len(cm)!=1 or cm[0][7]!=original_body:raise ValueError(('body mismatch',legacy,meth))
        report.append({'legacy':legacy,'canonical':canonical,'domain':domain,'public_forwarders':len(api),'frozen_nested_dto_enums':len(dtos),'physical_bodies_exact':len(api),'source_sha256':sha(txt.encode()),'facade_path':str(f.relative_to(out)),'canonical_path':str(target.relative_to(out))})
    # redirect direct physical method invocations, keep legacy DTO/enum and public signatures
    def canonical_target(name,method):
        for legacy,domain,canonical,dtos,api in MAP:
            if legacy==name and method in api:return f'global::{NS}.{domain}.{canonical}.{method}'
        raise KeyError((name,method))
    for f in sorted(r.rglob('*.cs')):
        if f.parent==r and any(f.stem==v[0] for v in MAP):continue
        if any(f.stem==v[2] and f.parent==r/v[1] for v in MAP):continue
        raw=f.read_text();changed=raw
        for legacy,domain,canonical,dtos,api in MAP:
            for meth in api:
                changed=re.sub(r'\b'+re.escape(legacy)+r'\.'+re.escape(meth)+r'(?=\s*\()', canonical_target(legacy,meth),changed)
        if f.name in ('UnifiedStorageLedgerRuntime.cs','SolarStorageTransactionRuntime.cs'):
            for meth in ('InitializeAtSetPoint','StoredEnergy','Step'):
                changed=re.sub(r'\bTank\.'+meth+r'(?=\s*\()',canonical_target('Stage6C6En15316Part5StorageRuntime',meth),changed)
        if changed!=raw:
            f.write_text(changed);changes.append({'path':str(f.relative_to(out)),'before_sha256':sha(raw.encode()),'after_sha256':sha(changed.encode())})
    # independent check: facade contains original DTO as exact character sequences
    for info,(legacy,domain,canonical,dtos,api) in zip(report,MAP):
        old=(base/'src/IVANCALC.Eaw.Grasshopper/Runtime'/(legacy+'.cs')).read_text()
        new=(r/(legacy+'.cs')).read_text()
        for name in dtos:
            m=re.search(r'(?m)^    public (?:sealed record|enum) '+re.escape(name)+r'\b',old)
            assert m and old[m.start():decl_end(old,m.start())] in new,(legacy,name)
        assert new.count('=> global::'+NS+'.')==len(api),'forwarders must be delegated'
    return {'status':'SOURCE MIGRATION COMPLETE','families':report,'internal_callsite_files':changes}

if __name__=='__main__':
    if len(sys.argv)!=3:raise SystemExit(__doc__)
    proof=migrate(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve())
    print(json.dumps(proof,indent=2))
