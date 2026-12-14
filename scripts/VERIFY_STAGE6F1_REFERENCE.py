"""Read-only EN 15316-4-8 Python v1.1 provenance and inventory gate.

Validates frozen reference bytes; does not assert legal/normative certification or
execute C# numerical equations (none are added at Stage 6F.1).
"""
from pathlib import Path
import csv
import hashlib
import io
import zipfile

root = Path(__file__).resolve().parent.parent
reference = root / 'references' / 'en15316_4_8_2017' / 'EN15316_4_8_2017_standard_package_v1.1_final_2017_spreadsheet_validation.zip'
expected_sha256 = '198dd8060ced72ef2380b16c032eb3f9375dee78fa8473d1d23c415b22e73415'
actual = hashlib.sha256(reference.read_bytes()).hexdigest()
assert actual == expected_sha256, f'Python v1.1 reference bytes changed: {actual}'
with zipfile.ZipFile(reference) as z:
    assert z.testzip() is None
    assert len(z.namelist()) == 142
    path = 'standard_package/audit_inventory/'
    def csv_rows(name):
        return list(csv.DictReader(io.StringIO(z.read(path+name).decode('utf-8-sig'))))
    equations = csv_rows('equation_inventory.csv')
    tables = csv_rows('table_inventory.csv')
    procedures = csv_rows('procedure_inventory.csv')
    issues = csv_rows('source_issue_register.csv')
    assert len(equations)==99 and sum(r['equation_number'].isdigit() for r in equations)==81
    assert len(tables)==60 and sum(r['implementation_status']=='external_reference_required' for r in tables)==22
    assert len(procedures)==21 and sum(r['implementation_status']=='external_reference_required' for r in procedures)==1
    assert len(issues)==37
    for name, expected in [
        ('equation_inventory.csv',equations),('table_inventory.csv',tables),
        ('procedure_inventory.csv',procedures),('source_issue_register.csv',issues)
    ]:
        f = root / 'audit_inventory' / 'en15316_4_8' / name
        assert list(csv.DictReader(f.open(encoding='utf-8-sig',newline=''))) == expected, f'{name} differs from frozen reference'
print('Stage 6F.1 Python v1.1 provenance and inventories: PASS (142 ZIP entries; 99 equations/rules; 60 tables; 21 procedures; 37 issues)')
