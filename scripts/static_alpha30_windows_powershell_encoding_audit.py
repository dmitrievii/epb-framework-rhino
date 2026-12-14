from pathlib import Path
import sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
stage=R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA30_COMPILED_NUMERICAL_CLOSURE.ps1'
rootps=R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1'
for p in [stage,rootps]:
    b=p.read_bytes()
    ck('single-bom:'+p.name,b.startswith(b'\xef\xbb\xbf') and not b.startswith(b'\xef\xbb\xbf\xef\xbb\xbf'))
    ck('no-embedded-bom:'+p.name,b[3:].find(b'\xef\xbb\xbf')<0)
    ck('crlf:'+p.name,b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
for p in [R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd',R/'RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    b=p.read_bytes()
    ck('ascii:'+p.name,all(x<128 for x in b))
    ck('no-bom:'+p.name,not b.startswith(b'\xef\xbb\xbf'))
    ck('crlf:'+p.name,b'\r\n' in b and b'\n' not in b.replace(b'\r\n',b''))
    ck('alpha30-stage:'+p.name,b'ALPHA30_COMPILED_NUMERICAL_CLOSURE.ps1' in b)
for p in R.rglob('*.ps1'):
    ck('no-double-bom:'+str(p.relative_to(R)),not p.read_bytes().startswith(b'\xef\xbb\xbf\xef\xbb\xbf'))
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'alpha30 Windows encoding audit: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
