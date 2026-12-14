from math import exp, log, pi
from pathlib import Path
import json, sys
root=Path(__file__).resolve().parents[1]
fail=[]
def close(name,a,b,t=1e-12):
    if abs(a-b)>t: fail.append(f'{name}: expected {b!r}, got {a!r}')
close('B5-1',5+(-.65)*700/100,.45)
close('B5-2',.0001*500**2-.02*500+100,115)
close('B5-3',100*1.25,125)
base=-10; h=1800; emin=800
close('B5-5',base-.2*(1500-emin)/100-.5*(h-1500)/100,-12.9)
close('B5-8 exact',20-.5*(1800-1500)/100,18.5)
close('B6-1',1000/500,2)
close('B6-2',10+20+30+4+1,65)
close('B6-4',100*(50+10)/(100+50+10),37.5)
close('B6-23',.07*1,.07)
close('B6-25',1-(1-.8)*(1-.15),.83)
close('B6-27',min(1,.95+.16*.65),1)
close('B6-89',-.01*110+2.3,1.2)
close('B6-93',(1-.5**2)/(1-.5**3),6/7)
close('B6-99',(1-.5**-2)/(1-.5**-3),3/7)
close('B6-106',12000/(600/3),60)
if fail:
    print('\n'.join('FAIL: '+x for x in fail)); sys.exit(1)
print('STATIC EQUATION ORACLE AUDIT PASS: 15 scalar/branch checks.')
