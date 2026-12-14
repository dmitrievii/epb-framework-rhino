#!/usr/bin/env python3
"""Source-contract checks only. NOT a substitute for C# compile or runtime tests."""
from pathlib import Path
from pygments import lex
from pygments.lexers.dotnet import CSharpLexer
from pygments.token import Token

root=Path(__file__).resolve().parents[2]
bridge=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Stage72R15NativeSharedStorageDispatchBridge.cs'
model=root/'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs'
calculate=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Phase44ComponentRuntime.cs'
request=root/'src/IVANCALC.Eaw.Orchestration/EawCalculationRequest.cs'
orchestration=root/'src/IVANCALC.Eaw.Orchestration/At2025EawCalculationOrchestrator.cs'
test=root/'tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests/Program.cs'
for file in (bridge,model,calculate,request,orchestration,test):
    assert file.is_file(),file
    tokens=list(lex(file.read_text(),CSharpLexer()))
    stack=[]
    pairs={')':'(',']':'[','}':'{'}
    for kind,value in tokens:
        if kind in Token.Punctuation:
            for c in value:
                if c in '([{':stack.append(c)
                if c in ')]}':
                    assert stack and stack.pop()==pairs[c],f'lexically unmatched {c} in {file}'
    assert not stack,f'lexical unbalanced delimiters in {file}: {stack}'

b=bridge.read_text();c=calculate.read_text();m=model.read_text();o=orchestration.read_text();r=request.read_text()
assert b.count('StageHHourlyStorageProductionRuntime.Step(')==1
assert b.count('StageHTankInTankDispatchRuntime.Step(')==1
assert b.count('StageHUniversalHourlyGenerationRuntime.Step(')==0
assert 'G.Audit(graph,sourceYears,plans)' in b
assert 'FROZEN_STORAGE_CAPACITY_NOT_PHYSICAL_ENTHALPY_RANGE' in b
assert 'INDEPENDENT_POTABLE_DRAWS_REQUIRED' in b
assert 'GENERATOR_STORAGE_SERVICE_FIRST_LAW' in b
assert 'H5050_NOT_POSTED' in b
assert 'Stage72R15SharedStorageCircuitPlans' in m
assert 'ResolvedHourlyStorage' in c
assert 'Stage72R15NativeSharedStorageDispatchBridge.TryExecute' in c
assert 'NativeR15SharedStorageDispatchStatus=r15Status' in c
assert 'NativeR15SharedStorageDispatchStatus' in r and 'NativeR15SharedStorageDispatchStatus' in o
assert 'EN15316-STAGE72R15-STORAGE-H5050-HOLD' in o
assert 'r14Status="HOLD: R14_R15_COMPETING_SOURCE_OWNERS"' in c
assert 'Graph(true)' in test.read_text() and 'Inputs(2024)' in test.read_text()
print('R15_STATIC_CONTRACT_AND_LEXICAL_CHECK: PASS (6 files; NOT compiled)')
