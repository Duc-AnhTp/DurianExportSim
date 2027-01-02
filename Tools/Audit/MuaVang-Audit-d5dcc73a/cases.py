"""Extra measurements for the audit. Python 3.12."""
from final import *
if BASE:
 for policy in [(3,10,0,10,0,1,0),'Random','old','first','Adaptive']:
  for offset,n in [(0,200),(20000,2000)]:
   print(policy,offset,n,sum(a=='C' and b>=4 for a,b,*_ in (run(str(i),policy) for i in range(offset,offset+n))))
 for seed,policy in [('0',(3,10,0,10,0,1,0)),('0',(3,10,0,10,0,0,0)),(' 0',(3,10,0,10,0,0,0)),('1',(5,10,0,10,1,1,1)),('1',(0,10,1,10,0,0,0)),('1',(0,0,1,10,0,0,0))]:
  print(repr(seed),policy,run(seed,policy,True)[4])
else:
 rows=[]
 for n,k in [(3,1),(4,0)]:
  for L,R in product(range(11),repeat=2):
   pol=(n,L,0,R,0,k,0)
   win=sum(a=='C' and b>=4 for a,b,*_ in (run(str(i),pol) for i in range(200)))
   rows.append((win,pol))
 print(sorted(rows,reverse=True)[:6])
 for _,pol in sorted(rows,reverse=True)[:3]:print(pol,sum(a=='C' and b>=4 for a,b,*_ in (run(str(i),pol) for i in range(20000,22000))))
 for j in ('noCold','noExpand'):
  diff=[(run(str(i),'Adaptive')[1]-run(str(i),j)[1],i) for i in range(20000,22000) if run(str(i),'Adaptive')[0]==run(str(i),j)[0]=='C']
  print(j,len(diff),sum(x>0 for x,i in diff),min(diff),max(diff))
  for x,i in (min(diff),max(diff)):print(i,[(run(str(i),p)[:3],run(str(i),p,True)[3]) for p in ['Adaptive',j]])
 print('unique first draws',len(set(next(rolls(V+'_'+str(i))) for i in [*range(200),*range(10000,11000),*range(20000,22000)])))
 print(run('1','Adaptive',True)[4][0])
 for i,(b,s,d,r) in enumerate(CAL,1):
  def ev(l=1,f=0,h=1):
   risk=1-(1-r*(1.4-.8*l))*(1-.08*(1-l))
   buy=b*(.98+.04*l)
   q=92-(max(0,d+3*f-3)*5 if h else 8+6*f)
   return (1-risk)*(s*1.03*q/90+.04-buy-(.16 if h else .12))-(.04 if f else .015)-(0 if f else risk*buy*.55)
  print(i,[round(x,4) for x in [ev(0,1,0),ev(1,1,0),ev(0,0,0),ev(1,0,0),ev(1,0,1)]])
