#!/usr/bin/env python3
"""WP-23 R4E: fail-closed, source-exact Batch D -> E runtime consolidation.
Usage: python migrate.py <extracted-qualified-Batch-D-dir> <new-empty-Batch-E-dir>.
Preserves historical DTO and static class identifiers; reuses explicitly reviewed method-body migration algorithm.
"""
from pathlib import Path
import importlib.util,sys,json
from legacy_migration_helpers import migrate as move
from legacy_migration_helpers import __dict__ as module_dict
import legacy_migration_helpers as impl

impl.MAP=[
 ('StageHPhysicalStorageRuntime','Storage','HomogeneousWaterStoragePhysicalModel',
  ['Definition','State','Request','StepResult'], ['Step','PassiveTemperatureCelsius']),
 ('StageHFiniteHeatExchangerRuntime','Storage','FiniteUaHeatExchangerPhysicalModel',
  ['Definition','Evaluation'], ['Evaluate']),
 ('StageHTankInTankRuntime','Storage','TankInTankPhysicalModel',
  ['InnerTank','Definition','State','Request','StepResult'], ['PreCharge','Step'])
]
if __name__=='__main__':
 if len(sys.argv)!=3:raise SystemExit(__doc__)
 original=Path(sys.argv[1]).resolve();target=Path(sys.argv[2]).resolve()
 proof=move(original,target)
 (target/'WP23_R4E_MIGRATION_PROOF.json').write_text(json.dumps(proof,indent=2)+'\n')
 print(json.dumps(proof,indent=2))
