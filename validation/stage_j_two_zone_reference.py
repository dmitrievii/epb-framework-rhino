"""Independent numerical two-zone check for Stage J quadratic network (not a C# execution)."""
import numpy as np
from scipy.optimize import root

nodes=['MIX','SUP','Z1','Z2','RET','EXH']
ducts=[('OA','O','MIX',4000,1.),('REC','RET','MIX',2500,.7),
       ('VAV1','SUP','Z1',6000,1.),('VAV2','SUP','Z2',8000,1.),
       ('RETURN1','Z1','RET',5000,1.),('RETURN2','Z2','RET',5000,1.),
       ('EXHAUST','EXH','O',3000,1.)]
fans=[('SUPF','MIX','SUP',500,800,800),('EXF','RET','EXH',300,800,800)]

def solve(speed,rec_open=.7):
    def evaluate(p):
        ps=dict(zip(nodes,p));ps['O']=0
        flow={}
        for name,a,b,r,op in ducts:
            if name=='REC':op=rec_open
            dp=ps[a]-ps[b]
            flow[name]=np.sign(dp)*np.sqrt(abs(dp)/r)*op if op else 0.
        for name,a,b,p0,k,r in fans:
            flow[name]=np.sqrt(max(0,p0*speed*speed+ps[a]-ps[b])/(k+r))
        res={id:0 for id in nodes}
        for name,a,b,r,op in ducts:
            if a!='O':res[a]-=flow[name]
            if b!='O':res[b]+=flow[name]
        for name,a,b,p0,k,r in fans:
            if a!='O':res[a]-=flow[name]
            if b!='O':res[b]+=flow[name]
        return np.array(list(res.values())),flow
    fit=root(lambda p:evaluate(p)[0], np.zeros(len(nodes)),tol=1e-12)
    r,f=evaluate(fit.x)
    if not fit.success and np.linalg.norm(r)>1e-9:raise RuntimeError((fit.message,r,fit.x))
    return {k:v*3600 for k,v in f.items()},max(abs(r))*3600,fit.x

if __name__=='__main__':
    checks=0
    def confirm(test,text):
        global checks
        assert bool(test),text
        checks+=1
    for speed in [.2,.35,.5,.7,1.]:
        f,res,p=solve(speed)
        confirm(res<1e-6,'nodal conservation')
        confirm(abs(f['OA']+f['REC']-f['SUPF'])<1e-6,'supply mixer balance')
        confirm(abs(f['EXF']+f['REC']-f['RETURN1']-f['RETURN2'])<1e-6,'return mixer balance')
        confirm(abs(f['VAV1']-f['RETURN1'])<1e-6,'zone 1')
        confirm(abs(f['VAV2']-f['RETURN2'])<1e-6,'zone 2')
        confirm(f['OA']>0 and f['REC']>0 and f['EXF']>0,'direction of flow')
    f,res,p=solve(.5,.7)
    for k,ref in {'SUPF':558.971,'EXF':367.206,'OA':367.206,'REC':191.766}.items():
        confirm(abs(f[k]-ref)<.01,'numeric regression '+k)
    f0,_,_=solve(.5,0)
    confirm(abs(f0['REC'])<1e-8,'closed recirculation')
    confirm(abs(f0['OA']/f0['SUPF']-1)<1e-8,'100% outside air')
    last,low,high=None,0,.7
    for i in range(30):
        mid=(low+high)/2
        t,_,_=solve(1,mid)
        if t['OA']/t['SUPF']>=.8:low=mid;last=t
        else:high=mid
    confirm(last is not None,'outdoor control feasible')
    ratio=max(400/last['SUPF'],100/last['VAV1'],100/last['VAV2'])
    speed=max(.2,ratio)
    dispatched,err,_=solve(speed,low)
    confirm(dispatched['SUPF']>=400-1e-5,'design supply demand delivered')
    confirm(dispatched['OA']/dispatched['SUPF']>=.8-1e-5,'outside air fraction delivered')
    confirm(dispatched['VAV1']>=100-1e-5 and dispatched['VAV2']>=100-1e-5,
            'zone minimum flows delivered')
    confirm(err<1e-6,'dispatched mass continuity')
    kwh=(dispatched['SUPF']/3600*(500*speed**2-800*(dispatched['SUPF']/3600)**2)/.7+
        dispatched['EXF']/3600*(300*speed**2-800*(dispatched['EXF']/3600)**2)/.65)/1000
    confirm(kwh>0 and np.isfinite(kwh),'fan electricity from actual fan working points')
    print(f'Independent reference verification: {checks}/{checks} PASS; fan speed={speed:.6f}, supply={dispatched["SUPF"]:.6f} m3/h, OA fraction={dispatched["OA"]/dispatched["SUPF"]:.6f}, fan electricity={kwh:.8f} kWh')
