"""Export observed production ledgers; these are not independent oracle values."""
import argparse
import json
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('shared', type=Path)
p.add_argument('gross', type=Path)
p.add_argument('output', type=Path)
a = p.parse_args()
result = {'qualification': 'DIAGNOSTIC_SOURCE_OPEN', 'interpretations': {}}
for name, path in [('shared', a.shared), ('gross', a.gross)]:
    traces = json.loads(path.read_text(encoding='utf-8-sig'))
    rows = []
    for item in traces:
        z = item['data']['zone']
        ledger = z['dhwLosses']['intermediateLedger']
        assert len(ledger['eq38DhwAfterCreditKWh']) == 12
        assert all(v is not None and v >= 0 for v in ledger['eq38DhwAfterCreditKWh'])
        aggregation = z.get('annexDAggregation')
        actual = list((aggregation['meanUnitHeatingEnergyDemand'] if aggregation else z['heatingEnergyDemandKilowattHours']).values())
        assert ledger['hebAndFinalAuxiliaryKWh'] == actual
        rows.append({'id': item['id'], 'ledger': ledger,
                     'scope': 'mean dwelling unit' if aggregation else 'zone',
                     'aggregation': aggregation,
                     'stage13PostingResidualKWh': [x-y for x,y in zip(ledger['hebAndFinalAuxiliaryKWh'],actual)]})
    assert len(rows) == 4
    result['interpretations'][name] = {'months': 48, 'rows': rows}
a.output.write_text(json.dumps(result, indent=2, allow_nan=False)+'\n', encoding='utf-8')
print('48 months per interpretation; Stage 13 agrees with actual HEB in all 96 observations')
