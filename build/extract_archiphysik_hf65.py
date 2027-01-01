"""Read-only replica reader for the identified HF65 database revision.

Only selected scalar records are decoded. Physical records and index hits do
not establish active records, execution edition or normative authority.
"""

import argparse
import hashlib
import json
import math
import mmap
import re
import struct
from collections import Counter, defaultdict
from pathlib import Path

DATA_SHA = '2daba2abf201a886283c733e5285d208f5509b7e4bc4074531fc72caba9ec01d'
INDEX_SHA = '4df516932964e77b9e41f673a8340318c4c506212369073528b89545697eb550'
TABLES = {6: 'Projekt', 129: 'Zones', 134: 'EAW_AUT_RLT', 136: 'ZoneAnlage', 153: 'EAW_AUT_KT'}
PROJECT_FIELDS = {'ProjSequNr', 'LokMarker', 'RLT_Lokmarker', 'BRI'}
RLT_FIELDS = {'ProjSequNr', 'AnlageArt', 'lfdNrRLT', 'KT_AnlageNr', 'RLT_Art', 'V_V', 'etaWRG', 'eta_t', 'eta_x'}
COOLING_FIELDS = {'ProjSequNr', 'AnlageArt', 'AnlageNr', 'P_N', 'EER', 'boolKälteVersRLT', 'boolKälteVerskonv'}
TARGETS = {2327, 2328, 2391, 2392, 2450, 2451, 2510, 2511, 2574, 2575}
ASSIGNMENT_FIELDS = {'ProjSequNr', 'AnlageTableNr', 'AnlageNummer', 'ZoneIndex', 'KT_RLT_lfdNr', 'Prozent'}
ALLOWED_FIELDS = {6: PROJECT_FIELDS, 129: {'ProjSequNr', 'ZoneIndex'}, 134: RLT_FIELDS,
                  136: ASSIGNMENT_FIELDS, 153: COOLING_FIELDS}


def read_schema(data):
    tables = {}
    prefix = data[:1311104]
    for match in re.finditer(b'FEDT', prefix):
        start = match.start()
        if start % 128 or start + 260 > len(prefix):
            continue
        size = struct.unpack_from('<I', prefix, start + 4)[0]
        table = struct.unpack_from('<I', prefix, start + 20)[0] + 1
        if table not in TABLES:
            continue
        end = min(start + size + 24, len(prefix))
        count = struct.unpack_from('<I', prefix, start + 212)[0]
        length = struct.unpack_from('<H', prefix, start + 44)[0]
        if table in tables or not 1 <= length <= 80 or size < 260:
            raise ValueError(f'Invalid or repeated schema for table {table}')
        if prefix[start + 46:start + 46 + 2 * length].decode('utf-16le') != TABLES[table]:
            raise ValueError(f'Schema name mismatch for table {table}')
        fields = {}
        for i in range(count):
            pos = start + 260 + 132 * i
            if pos + 2 > end:
                break
            length = struct.unpack_from('<H', prefix, pos)[0]
            if 1 <= length <= 48 and pos + 2 + 2 * length <= end:
                name = prefix[pos + 2:pos + 2 + 2 * length].decode('utf-16le')
                if name in ALLOWED_FIELDS[table]:
                    fields[i] = name
        tables[table] = fields
    if tables.keys() != TABLES.keys():
        raise ValueError('Missing HF65 schema tables')
    return tables


def scalar(kind, raw):
    formats = {3: '<h', 4: '<i', 6: '<d'}
    if kind in formats and len(raw) == struct.calcsize(formats[kind]):
        value = struct.unpack(formats[kind], raw)[0]
        return value if math.isfinite(value) else None
    if kind == 10 and len(raw) >= 4 and len(raw) == 4 + 2 * struct.unpack_from('<I', raw)[0]:
        return raw[4:].decode('utf-16le')
    if kind == 1 and len(raw) == 1 and raw[0] in (0, 1):
        return raw[0]
    return None


def decode_fields(data, start, size, count, names):
    end = start + size
    if not (0 <= start < end <= len(data)) or not 0 < count < 500 or end + 8 * count > len(data):
        raise ValueError('Record extends outside source')
    directory = [struct.unpack_from('<II', data, end + 8 * i) for i in range(count)]
    offsets = [offset for offset, _ in directory]
    if offsets[0] != 0 or offsets != sorted(offsets) or offsets[-1] > size:
        raise ValueError('Invalid field directory offsets')
    fields = {}
    for i, (offset, kind) in enumerate(directory):
        if i not in names:
            continue
        next_offset = offsets[i + 1] if i + 1 < count else size
        value = scalar(kind, data[start + offset:start + next_offset])
        if value is not None:
            fields[names[i]] = value
    return fields


def read_rows(data, schema):
    rows = {table: [] for table in TABLES}
    rejected = Counter()
    for match in re.finditer(b'1cer', data):
        offset = match.start()
        if offset % 128 or offset + 32 > len(data):
            continue
        _, size, _, _, _, record, table, count = struct.unpack_from('<8I', data, offset)
        if table not in schema or not 0 < size < 1000000 or not 0 < count < 500:
            continue
        try:
            fields = decode_fields(data, offset + 32, size, count, schema[table])
        except (ValueError, UnicodeError, struct.error):
            rejected[table] += 1
            continue
        rows[table].append({'offset': offset, 'recordId': record, 'fields': fields})
    return rows, rejected


def join(rows):
    def key(row, number):
        fields = row['fields']
        return tuple(fields.get(k) for k in ('ProjSequNr', number, 'AnlageArt'))

    cooling = defaultdict(list)
    ventilation = defaultdict(list)
    projects = Counter(row['fields'].get('ProjSequNr') for row in rows[6])
    for row in rows[153]:
        cooling[key(row, 'AnlageNr')].append(row)
    for row in rows[134]:
        ventilation[key(row, 'KT_AnlageNr')].append(row)
    resolved, unresolved = [], []
    for identity, sources in ventilation.items():
        project, number, kind = identity
        if not isinstance(number, int) or number <= 0:
            continue
        targets = cooling[identity]
        if project is None or kind is None or projects[project] != 1 or len(sources) != 1 or len(targets) != 1:
            unresolved.extend(row['offset'] for row in sources)
        else:
            resolved.append((identity, sources[0], targets[0]))
    return resolved, unresolved


def sha(stream):
    return hashlib.file_digest(stream, 'sha256').hexdigest()


def catalogue_index(data, index):
    result = []
    for year in (2010, 2015, 2019):
        key = f'AUT_RLT_nWG_{year}_WRG'
        marker = re.escape(key.encode('utf-16le'))
        headers = [struct.unpack_from('<9I', data, m.start() - 36) for m in re.finditer(marker, data)
                   if m.start() >= 36 and data[m.start()-36:m.start()-32] == b'1cer']
        data_ids = [h[5] for h in headers if h[8] == len(key)]
        entries = [struct.unpack_from('<3I', index, m.start() - 12) for m in re.finditer(marker, index)
                   if m.start() >= 12]
        index_ids = [record for _, record, length in entries if length == len(key)]
        result.append({'key': key, 'dataRecords': len(data_ids), 'indexEntries': len(index_ids),
                       'dataRecordsWithIndexHit': sum(record in index_ids for record in data_ids),
                       'duplicateDataIds': sum(n > 1 for n in Counter(data_ids).values())})
    return result


def catalogue_options(data):
    options = []
    for match in re.finditer('AUT_RLT_nWG_2019_WRG'.encode('utf-16le'), data):
        at = match.start()
        start = at - 36
        if start < 0 or data[start:start + 4] != b'1cer' or at + 46 > len(data):
            continue
        header = struct.unpack_from('<9I', data, start)
        if header[6:] != (126, 23, 20):
            continue
        selector, count = struct.unpack_from('<HI', data, at + 40)
        pos = at + 46 + count * 2
        if not 0 < count < 200 or pos + 33 > len(data):
            raise ValueError('Malformed HF65 catalogue option')
        if struct.unpack_from('<II', data, pos) != (0, 0):
            raise ValueError('Unexpected HF65 catalogue string layout')
        first, second = (struct.unpack_from('<d', data, pos + d)[0] for d in (13, 25))
        if not (0 <= first <= 100 and 0 <= second <= 100):
            raise ValueError('Invalid HF65 catalogue scalar')
        options.append({'selector': selector, 'recordOffset': start, 'fieldOffsets': [pos + 13, pos + 25],
                        'rawValues': [first, second]})
    options.sort(key=lambda row: row['selector'])
    if [row['selector'] for row in options] != list(range(1, 19)):
        raise ValueError('Incomplete or repeated HF65 catalogue option selectors')
    return options


def zone_candidates(rows, identity, rlt):
    project, number, _ = identity
    branch = rlt['fields'].get('lfdNrRLT')
    candidates = []
    for row in rows[136]:
        a = row['fields']
        if a.get('ProjSequNr') != project or not (
                a.get('AnlageTableNr') == 157 and a.get('AnlageNummer') == branch or
                a.get('AnlageTableNr') == 178 and a.get('AnlageNummer') == number and a.get('KT_RLT_lfdNr') == branch):
            continue
        zone = a.get('ZoneIndex')
        matches = [z['offset'] for z in rows[129] if zone is not None and
                   z['fields'].get('ProjSequNr') == project and z['fields'].get('ZoneIndex') == zone]
        candidates.append({'assignment': row, 'zoneOffset': matches[0] if len(matches) == 1 else None})
    return candidates


def fixture_fingerprint(path):
    source = json.loads(path.read_bytes())
    keys = ('Project', 'ClimateBasis', 'Policies', 'SiteDesignTemperature', 'HeatingDhwDefinitions',
            'RltDefinitions', 'CoolingDefinitions', 'LightingDefinitions')
    payload = {key: source[key] for key in keys}
    canonical = json.dumps(payload, sort_keys=True, separators=(',', ':'), allow_nan=False).encode()
    return {'fixture': path.name, 'inputSummarySha256': hashlib.sha256(canonical).hexdigest(),
            'scope': 'Recorded fixture inputs only. The executed envelope is bound separately.'}


def extract(database, index):
    with database.open('rb') as f, index.open('rb') as g:
        if sha(f) != DATA_SHA or sha(g) != INDEX_SHA:
            raise ValueError('Source database or index does not match the reviewed HF65 revision')
        with mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as data, mmap.mmap(g.fileno(), 0, access=mmap.ACCESS_READ) as ix:
            if data[24:40] != ix[24:40]:
                raise ValueError('Database and index identities differ')
            catalogue = catalogue_index(data, ix)
            options = catalogue_options(data)
            rows, rejected = read_rows(data, read_schema(data))
    linked, unresolved = join(rows)

    def select(row, keys):
        return {**row, 'fields': {k: v for k, v in row['fields'].items() if k in keys}}

    return {'schema': 'epb.archiphysik-hf65-candidate-evidence.v1', 'databaseSha256': DATA_SHA, 'indexSha256': INDEX_SHA,
            'productionAuthority': False, 'activeRecordStatus': 'UNVERIFIED', 'executionEditionStatus': 'UNVERIFIED',
            'decodedCounts': {str(t): len(r) for t, r in rows.items()}, 'rejectedCounts': dict(rejected),
            'catalogueIndex': catalogue, 'catalogue2019Options': options, 'catalogueOptionSemantics': 'UNVERIFIED',
            'structuralJoinCount': len(linked), 'unresolvedLinkOffsets': unresolved,
            'projects': [select(r, PROJECT_FIELDS) for r in rows[6] if r['fields'].get('ProjSequNr') in TARGETS],
            'equipmentCandidates': [{'key': key, 'ventilation': select(rlt, RLT_FIELDS), 'cooling': select(cold, COOLING_FIELDS),
                                     'zoneAssignmentCandidates': zone_candidates(rows, key, rlt)}
                                    for key, rlt, cold in linked if key[0] in TARGETS],
            'epbEquivalence': 'UNVERIFIED'}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('database', type=Path)
    parser.add_argument('index', type=Path)
    parser.add_argument('--epb-fixture', type=Path, action='append', default=[])
    args = parser.parse_args()
    report = extract(args.database, args.index)
    report['epbInputFingerprints'] = [fixture_fingerprint(path) for path in args.epb_fixture]
    print(json.dumps(report, indent=2, allow_nan=False))
