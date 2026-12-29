"""Join the game trace and DS4Windows CSV using unconverted Windows perf counter ticks."""
import csv,re,sys
from collections import Counter,defaultdict
from pathlib import Path
tag=sys.argv[1]
p=Path(__file__).resolve().parent
assert re.fullmatch(r'(?:pbz|deathloop|self)[a-z0-9-]+',tag)
def load(suffix):
    with open(p/(tag+'-'+suffix+'.csv'),encoding='utf-8-sig') as f:return list(csv.DictReader(f))
log=(p/(tag+'.txt')).read_text()
print(log.strip())
start,hz=map(int,re.search(r'qpc=(\d+) hz=(\d+)',log).groups())
app=defaultdict(list)
if len(sys.argv)>2:
    with open(sys.argv[2],encoding='utf-8-sig') as f:
        h=next(f)
        start,apphz=map(int,re.search(r'origin_qpc=(\d+), qpc_hz=(\d+)',h).groups())
        assert hz==apphz
        for r in csv.reader(l for l in f if not l.startswith('#')):
            if not r or r[0]=='ms':continue
            if r[1] in ('ViiperControlRead','PlaybackMeter','ViiperAtomicMedia','PlaybackSession','GameCpu','PhysicalCross','PlaybackRecovery','HidComplete'):
                app[r[1]].append((float(r[0]),*map(int,r[3:8])))
    for v in app.values():v.sort()
def ms(r):return (int(r['qpc'])-start)*1000/hz
e=sorted(load('events'),key=ms)
w=load('waits')
s={r['id']:r['modules'] for r in load('stacks')}
if (p/(tag+"-audio.csv")).is_file():
    from audio_summary import summarize
    summarize(p/(tag+"-audio.csv"), s, ms, tag.startswith("self"))
    if tag.startswith("self"):
        assert "audioDecodeFailures=0" in log
event=lambda k: [r for r in e if r['description'].endswith('.'+k)]
dx=[r for r in e if r['kind']=='dxgi' and r['id'] in ('42','55')]
calls=event('IAudioClient__Start')
stops=event('IAudioClient__Stop')
print('frame submissions by thread',dict(Counter(r['tid'] for r in dx)))
print('audio start/stop and reset calls',len(calls),len(stops),len(event('IAudioClient__Reset')))
print('audio threads',Counter(r['tid'] for r in calls+stops).most_common(8))
for title,rows in [('start',calls),('stop',stops)]:
    stacks=Counter(r['stack'] for r in rows)
    for sid,n in stacks.most_common(4):
        print(title,'stack',sid,n,'calls',s.get(sid,'unavailable')[:600])
print('wait samples',len(w),'errors',dict(Counter(r['error'] for r in w if r['error']!='0')))
print('wait chains',Counter((r['role'],r['chain']) for r in w if int(r['depth'])>1).most_common(5))
if app['GameCpu']:
    print('foreground sample bounds',app['GameCpu'][0][0],app['GameCpu'][-1][0])
    print('activation samples',sum(r[2]==1 for r in app['PlaybackSession']))
def gaps(v):
    return sorted(((b-a,a,b) for a,b in zip(v,v[1:])),reverse=True)
ts=[ms(r) for r in dx]
times=gaps(ts)
print('frame submission gaps over 250 ms',sum(g[0]>250 for g in times))
if times:
    print('largest gaps ms',[(round(d,2),round(a,2),round(b,2))for d,a,b in times[:5]])
    for d,a,b in times[:6]:
        if d<250:break
        we=[r for r in w if a<ms(r)<b]
        print('  start',round(a,3),'ms; audio Starts',sum(a<ms(r)<b for r in calls),'Stops',sum(a<ms(r)<b for r in stops),'waits',Counter((r['role'],r['chain']) for r in we).most_common(6))
        if app:
            print('  activations',sum(a<t[0]<b and t[2]==1 for t in app['PlaybackSession']),'VIIPER controls',sum(a<t[0]<b for t in app['ViiperControlRead']),'VIIPER combined media',sum(a<t[0]<b for t in app['ViiperAtomicMedia']))
rpc={}
pair=[]
for r in e:
    if r['kind']!='rpc' or r['audio']!='1':continue
    tid=r['tid']
    if r['id']=='5':rpc[tid]=r
    elif r['id'] in ('1','7') and tid in rpc:
        old=rpc.pop(tid)
        pair.append((ms(r)-ms(old),ms(old),old['operation'],tid))
print('longest audio RPCs, ms / start ms / procedure / thread',[(round(d,3),round(t,3),op,tid)for d,t,op,tid in sorted(pair,reverse=True)[:5]])
if tag.startswith('self'):
    assert len(dx)==78 and len(event("AudioClientStart"))==6 and len(event("AudioClientStop"))==6
    assert 1050<times[0][0]<1700
    assert any('|1:6|' in r['chain'] for r in w)
    assert any('testwindow.exe+' in s.get(r['stack'],'').lower() for r in calls)
    assert 'lost=0 rtLost=0' in log and 'stop=0' in log
    print('Self-test passed')
