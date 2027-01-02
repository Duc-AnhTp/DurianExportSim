"""Offline reference model. Python 3.12, no packages. Write results only to a new scratch directory."""
from itertools import product
from pathlib import Path
from statistics import median
from struct import pack,unpack
from functools import cache
from sys import argv
import csv
from hashlib import sha256
BASE='original' in argv
V='v2.2.1' if BASE else 'v2.2-lab'
CC,X,FZ,FX=(1.6,1.8,.18,.48) if BASE else (2.4,1,.115,.39)
CAL=list(zip([1.9,2,1.5,1.1,.9,.85,.95,1.05,1.1,1.25,1.75,2.1],[2.55,2.7,2.05,1.55,1.35,1.3,1.45,1.55,1.65,1.85,2.4,2.9],[2,3,2,2,3,4,4,5,2,3,3,4],[.08,.08,.10,.12,.16,.18,.20,.22,.12,.12,.10,.10]))
if not BASE: CAL=[(b,round(s*.913+1e-10,3),d,r) for b,s,d,r in CAL]
EVENTS=['farmer_breach','cny_drop','border_jam','gacc_crackdown','rain_damage','market_crash','late_payment','reefer_surge']
POOL=[tuple(j for j,(a,z) in enumerate([(1,12),(1,12),(5,12),(7,12),(5,8),(9,12),(1,12),(7,12)]) if j and a<=t<=z) for t in range(1,13)]
H='B5647C7D29BA' if BASE else sha256(Path(__file__).read_bytes()).hexdigest()[:12].upper()
def rolls(st):
 x=2166136261
 for c in st:x=((x^ord(c))*16777619)&0xffffffff
 x=x or 1
 while True:
  x^=(x<<13)&0xffffffff;x^=x>>17;x^=(x<<5)&0xffffffff
  yield x/4294967296
@cache
def draw(seed):
 it=rolls(V+'_'+seed)
 return [tuple(next(it) for _ in range(19)) for _ in range(12)]
G='0123456789A'
@cache
def share(i):return unpack('f',pack('f',i/10))[0]
def run(seed,policy,trace=False,replay=None):
 cash,debt,rec,pl,phc,ft,bt,kready,xready,end=6.,0.,0.,0.,80,75,75,0,0,'C'
 history=[];reports=[];rng=rolls('DECIDE.'+seed)
 for t,((b,s,d,r),a,pool) in enumerate(zip(CAL,draw(seed),POOL),1):
  frozen=0<kready<=t;wide=0<xready<=t;cap=6 if wide else 4
  cash+=rec;cost=(FX if wide else .30)+debt*.01
  if replay is not None:
   j=replay[t-1];n,L,f,R,p,k,x=int(j[0]),G.index(j[1]),j[2]=='F',10-G.index(j[3]),j[4]=='D',int(j[5]),int(j[6])
  elif isinstance(policy,tuple):n,L,f,R,p,k,x=policy
  elif policy in ('Random','RandomSafe'):
   n,L,f,R,p,k,x=int(next(rng)*(cap+2)),int(next(rng)*11),next(rng)<.5,int(next(rng)*11),next(rng)<.5,next(rng)<.5,next(rng)<.5
   if policy=='RandomSafe':
    n=min(n,cap)
    while n and debt+max(0,n*(b*(.98+.04*L/10)+.12+.04*R/10+(.04 if f else .015))+cost+CC*(k and not kready and t<=10)+X*(x and not xready and t<=11)-cash)>2.8:n-=1
  else:
   f=r>=.16;L=10;R=0 if f or d>=4 else 10
   k=t==3 and policy!='noCold';x=t==4 and policy!='noExpand'
   n=cap;p=bt<60
   if policy=='old':
    n=cap if b<=1.5 else 3;p=cash<3.5;x=x and cash>=4
   else:
    if policy!='first':
     R=0 if f else 10
     x=x and cash>=5.5
    while n and debt+max(0,n*(b*(1.03 if BASE else 1.02)+(.16 if R else .12)+(.04 if f else .015))+cost+k*CC+x*X-cash)>(3.3 if policy=='first' else 2.8):n-=1
  k=int(k and not kready and t<=10);x=int(x and not xready and t<=11)
  if trace:history.append(str(n)+G[L]+('F' if f else 'P')+G[10-R]+('D' if p else 'C')+str(k)+str(x))
  if k:kready=t+2
  if x:xready=t+1
  n=min(n,cap+1);l,h=share(L),share(R);over=n>cap;red=phc<50
  e=0 if a[0]<(.35 if ft<75 else .15) else pool[int(a[2]*len(pool))] if a[1]<.35 else -1
  days=d+3*(e==2)+4*red+3*f
  rd=max(0,days-3)*5*((.6 if BASE else .8) if frozen else 1)
  sea=8+12*red+(0 if BASE else 6)*f
  q=round(max(30,min(100,92-over*15-(15 if BASE else 12)*(e==4)-(rd*h+sea*(1-h)))))
  risk=1-(1-(r+.08*(e==3))*(1.4-.8*l))*(1-((1-l)*.08+.06*over))
  buy=b*((1.08 if BASE else 1.09) if e==0 else 1)*(1+(.03 if BASE else .02)*l-.02*(1-l))
  forced=bt<40 and p;p=p and bt>=40
  sell=s*(.95 if e==1 else .88 if e==5 else 1)*(.98 if p else 1.03-((.04 if BASE else .07) if bt<60 else 0))*q/(100 if BASE else 90)
  transport=h*.16*(1.2 if e==7 else 1)+(1-h)*.12*(1.5 if e==7 else 1)
  goods=ops=sales=salv=0.;good=bad=destroy=0
  for j in range(n):
   ops+=.04 if f else .015
   fail=a[3+j*2]<risk
   if fail and f:bad+=1;continue
   goods+=buy
   if fail:destroy+=1;salv+=buy*.45;continue
   good+=1;ops+=transport;sales+=sell;salv+=FZ if frozen else .04
  inv=k*CC+x*X;costs=goods+ops+(FX if wide else .30)+debt*.01
  cash-=costs+inv
  debt+=max(0,-cash);cash=max(0,cash)
  peak=debt
  if debt>4 and not BASE:sales=salv=0.
  rev=sales+salv;gain=rev-costs-.5*inv;pl+=gain
  if n or BASE:
   phc=min(100,max(0,phc+((-12*destroy-3*over) or 1)))
   ft=min(100,max(0,ft+(3 if l>=.5 else -4)))
  if good or BASE:bt=min(100,max(0,bt+(3 if q>=75 else -6)))
  rec=0.
  if debt>4:end='B'
  else:
   rec=sales*(0 if p else .6+.2*(e==6));cash+=rev-rec
   pay=min(debt,max(0,cash-2));cash-=pay;debt-=pay
   if phc<20:end='F'
  if trace:reports.append((t,e,n,good,bad,destroy,q,risk,rev,costs,inv,gain,pl,cash,peak,debt,rec,phc,ft,bt,forced,kready,xready,end))
  if end!='C':break
 return end,pl,phc,'-'.join(history),reports
def check(seed,policy):
 a=run(seed,policy,True)
 code=f'{V}|{H}|SV|{seed}|'+a[3]
 v,h,id,key,hist=code.split('|')
 assert (v,h,id,key)==(V,H,'SV',seed)
 draw.cache_clear()
 assert a==run(key,None,True,hist.split('-'))
 return code
if __name__=='__main__':
 offset,N=int(argv[1]),int(argv[2])
 outfile=f'final-{V}-{offset}'
 print(V,H,CAL)
 rows=[];tests=0
 policies=list(product([3,4,5,6,7],[0,5,10],[1,0],[0,10],[1,0],[0,1],[0,1]))+['Random','RandomSafe','first','old','Adaptive','noCold','noExpand']
 seeds=list(map(str,range(offset,offset+N)))
 for pol in policies:
  games=[run(s,pol) for s in seeds]
  rows.append((str(pol),sum(a=='C' and b>=4 for a,b,*_ in games),sum(a=='B' for a,*_ in games),sum(a=='F' for a,*_ in games),median(g[1] for g in games),sum(a=='C' and b>=6 and c>=80 for a,b,c,*_ in games)))
 for pol in policies:
  for seed in seeds[:2] if isinstance(pol,tuple) else seeds:
   code=check(seed,pol);tests+=1
   if seed==seeds[0] and pol=='Adaptive':print(code)
 print('N',N,'replays',tests,'>=50%',sum(r[1]*2>=N for r in rows[:480]))
 for row in sorted(rows[:480],key=lambda r:(-r[1],-r[4]))[:6]+rows[480:]:print(row)
 with open(outfile+'.csv','w',newline='') as file:
  out=csv.writer(file);out.writerow(['strategy','won','bankrupt','license','median','S']);out.writerows(rows)

