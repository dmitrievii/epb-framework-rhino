"""Compare H 5056-2 conventional EFH worked examples to ordinary Calculate.

Run the full development validation first and pass its 44-case-national.json.
The correspondence is H 5056-2:2025-10 §4.1–4.2 (variants, equipment and
cases), as embodied in EPB fixtures 1–7. XML values are comparison-only.
"""

import argparse
import json
import math
from pathlib import Path


def compare(database, report, *, extended=False):
    source, = (r for r in database['records']
               if r['qualification'] == 'EXTRACTED_NATIVE_VALIDATION_EXPORT')
    cases = {(c['group'], c['configuration']): c for c in report['cases']}
    comparisons = []
    projects = [('conventional', i, f'10var{variant}_aus{equipment}')
                for i, (variant, equipment) in enumerate(
                    [(1, 1), (1, 2), (1, 3), (1, 4), (2, 1), (2, 2), (2, 3)], 1)]
    if extended:
        projects.extend([('local', 32, 'WPm'), ('local', 33, 'WPb'), ('local', 34, 'STh')])
    for group, configuration, suffix in projects:
        collection = f'ON_H_5056_2_2025_EFH_{suffix}'
        case = cases[group, f'{configuration}--base']
        if case['FromCalculate'] is not True:
            raise ValueError(f'{configuration}: missing ordinary Calculate evidence')
        for fall, scenario in [(1, 0), (2, 2), (3, 3)]:
            context, = (c for c in source['records']
                        if c['collection'] == collection and c['context'] == f'Fall {fall}')
            state, = (s for s in case['States'] if s['Scenario'] == scenario)
            if not state['Published']:
                continue
            monthly, = (s['Current'] for s in state['ThermalStageDeltas']
                        if s['Stage'] == 'SYS.HEATING.HEB')
            annual = state['Annual'][report['indicators'].index('HEB')]
            expected = {r['period']: r for r in context['numericalRecords']}
            if len(monthly) != 12 or len(expected) != 13 or len(context['numericalRecords']) != 13:
                raise ValueError(f'{collection} Fall {fall}: invalid period coverage')
            for period, actual in [(f'month-{i}', v) for i, v in enumerate(monthly, 1)] + [('annual', annual)]:
                external = expected[period]
                if not all(map(math.isfinite, (actual, external['value']))):
                    raise ValueError(f'Non-finite HEB at {external["sourceLocator"]}')
                delta = actual - external['value']
                comparisons.append(dict(configuration=configuration, scenario=scenario,
                    sourceLocator=external['sourceLocator'], period=period,
                    unit='kWh/(m²·a)' if period == 'annual' else 'kWh',
                    external=external['value'], calculated=actual,
                    delta=delta, equivalentAtTwoDecimals=abs(delta) <= 0.005))
    return comparisons


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('report', type=Path)
    parser.add_argument('--extended', action='store_true',
                        help='Include the H 5056-2 EFH heat-pump and solar thermal fixtures')
    parser.add_argument('--database', type=Path,
                        default=Path('validation/ExternalSoftware/evidence-database.json'))
    args = parser.parse_args()
    rows = compare(json.loads(args.database.read_bytes()), json.loads(args.report.read_bytes()),
                   extended=args.extended)
    print(json.dumps(dict(compared=len(rows), equivalent=sum(r['equivalentAtTwoDecimals'] for r in rows),
                          comparisons=rows), indent=2, allow_nan=False))
