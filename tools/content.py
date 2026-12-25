"""Reference authoring/validation oracle; NOT the app. Python 3.11+; standard library + jsonschema."""
from __future__ import annotations
import copy, hashlib, json, re, stat, sys, zipfile
from pathlib import Path
from collections import Counter
from jsonschema import Draft202012Validator, FormatChecker
from referencing import Registry, Resource
from build_schemas import MODES, DIFF, COLORS, SHAPES, OBJECTS
ROOT=Path(__file__).resolve().parents[1]
CONTENT=ROOT/'content'
SCHEMAS={p.stem.removesuffix('.schema'):json.loads(p.read_text()) for p in (ROOT/'schemas').glob('*.schema.json')}
REG=Registry().with_resources((s['$id'], Resource.from_contents(s)) for s in SCHEMAS.values())
def schema(name, value):
    Draft202012Validator(SCHEMAS[name],registry=REG,format_checker=FormatChecker()).validate(value)
def require(ok,msg):
    if not ok: raise ValueError(msg)
def canonical(x): return (json.dumps(x,ensure_ascii=False,sort_keys=True,separators=(',',':'))+'\n').encode('utf-8')
def digest(b): return hashlib.sha256(b).hexdigest()
def parse(b):
    require(len(b)<=8*1024*1024,'JSON too large')
    def pairs(p):
        d={}
        for k,v in p:
            require(k not in d,'duplicate JSON key'); d[k]=v
        return d
    def bad(x): raise ValueError('invalid numeric literal')
    result=json.loads(b.decode('utf-8'),object_pairs_hook=pairs,parse_constant=bad)
    def check(x,depth=0):
        require(depth<=32,'JSON nesting limit')
        if isinstance(x,dict):
            for k,v in x.items():check(k,depth+1);check(v,depth+1)
        elif isinstance(x,list):
            for v in x:check(v,depth+1)
        elif isinstance(x,str):require('\x00' not in x,'NUL in JSON')
    check(result)
    return result

class RNG:
    def __init__(self,seed): self.x=seed
    def next(self):
        x=self.x; x^=(x<<13)&0xffffffff; x^=x>>17; x^=(x<<5)&0xffffffff
        self.x=x&0xffffffff
        return self.x
    def choose(self,items): return items[self.next()%len(items)]
    def shuffle(self,items):
        for i in range(len(items)-1,0,-1):
            j=self.next()%(i+1); items[i],items[j]=items[j],items[i]

def stacks(p): return [list(c['items']) for c in p['containers']]
def group(p,k):
    attr={'color':'color','liquid':'color','shelf':'object','shape':'shape'}.get(p['mode'])
    return next(x[attr] for x in p['kinds'] if x['id']==k) if attr else k
def matches(p,k,target):
    return target is not None and next(x[target['attribute']] for x in p['kinds'] if x['id']==k)==target['value']
def solved(p,b):
    if p['mode'] in ('color','liquid','shelf'):
        return all(not items or len(items)==c['capacity'] and len({group(p,k) for k in items})==1 for c,items in zip(p['containers'],b))
    return all((len(items)==c['capacity'] and all(matches(p,k,c['target']) for k in items)) if c['role']=='target' else not items for c,items in zip(p['containers'],b))
def legal_count(p,b,i,j,index):
    if i==j or not (0<=i<len(b) and 0<=j<len(b)): return 0
    a,z=b[i],b[j]; cs,cd=p['containers'][i],p['containers'][j]
    space=cd['capacity']-len(z)
    if not (0<=index<len(a)) or space<=0:return 0
    mode=p['mode']; k=a[index]
    if mode=='shape': return int(cs['role']=='source' and cd['role']=='target' and matches(p,k,cd['target']))
    if mode=='shelf':return 1
    if index!=len(a)-1:return 0
    if mode=='mixed':return 1
    if z and group(p,z[-1])!=group(p,k):return 0
    if mode=='color':return 1
    n=0
    for v in reversed(a):
        if group(p,v)!=group(p,k):break
        n+=1
    return min(n,space)
def op(p,b,i,j,index):
    n=legal_count(p,b,i,j,index)
    if not n:return None
    return {'from':p['containers'][i]['id'],'to':p['containers'][j]['id'],'index':index,'count':n}
def apply(p,b,move):
    ids=[c['id'] for c in p['containers']]
    i=ids.index(move['from']); j=ids.index(move['to']); idx=move['index']; n=move['count']
    require(n==legal_count(p,b,i,j,idx) and n>0,'illegal move')
    new=[list(x) for x in b]
    start=idx-n+1
    vals=new[i][start:idx+1]; del new[i][start:idx+1]; new[j].extend(vals)
    return new
def key(p,b):
    # Exact order matters except interchangeable unlabeled stacks. Shelf item order has no rule effect.
    if p['mode'] in ('color','liquid','shelf'):
        return tuple(sorted(tuple(sorted(a)) if p['mode']=='shelf' else tuple(a) for a in b))
    return tuple(tuple(a) for a in b)
def verify_board(p,b):
    require(len(b)==len(p['containers']),'board size')
    kinds={k['id'] for k in p['kinds']}
    for c,items in zip(p['containers'],b):
        require(len(items)<=c['capacity'] and set(items)<=kinds,'capacity/unknown kind')
        if p['mode']=='shape' and c['role']=='target':
            require(all(matches(p,k,c['target']) for k in items),'shape mismatch')
    require(Counter(k for a in b for k in a)==Counter(k for a in stacks(p) for k in a),'inventory mismatch')
def verify_puzzle(p):
    schema('puzzle',p)
    require(p['themeId']=='toy-box' and p['themeRevision']==1,'unsupported theme key')
    ks=p['kinds']; cs=p['containers']; mode=p['mode']; ids=[k['id'] for k in ks]
    require(len(set(ids))==len(ids) and len({c['id'] for c in cs})==len(cs),'duplicate identifier')
    b=stacks(p); verify_board(p,b)
    inventory=Counter(k for a in b for k in a)
    require(set(inventory)==set(ids),'unused kind')
    for c in cs:
        if c['target']:
            a=c['target']['attribute']; v=c['target']['value']
            require(v in (COLORS if a=='color' else SHAPES),'bad target')
    if mode in ('color','liquid','shelf'):
        attr={'color':'color','liquid':'color','shelf':'object'}[mode]
        cap=cs[0]['capacity']
        require(2<=cap<=6 and all(c['role']=='stack' and c['target'] is None and c['capacity']==cap for c in cs),'stack roles/capacities')
        require(len({k[attr] for k in ks})==len(ks) and all(n==cap for n in inventory.values()),'one full stack per kind')
        require(len(cs)>len(ks),'no buffer')
    elif mode=='shape':
        require(len(cs)>=3 and cs[0]['role']=='source' and cs[0]['target'] is None,'shape source')
        require(all(c['role']=='target' and c['target'] and c['target']['attribute']=='shape' for c in cs[1:]),'shape targets')
        require(len({c['target']['value'] for c in cs[1:]})==len(cs)-1,'duplicate shape target')
        require(all(len(c['items'])==0 for c in cs[1:]) and len(b[0])==sum(c['capacity'] for c in cs[1:]),'shape initialization')
        require(all(sum(n for k,n in inventory.items() if matches(p,k,c['target']))==c['capacity'] for c in cs[1:]),'shape totals')
    else:
        require(all(c['role'] in ('target','buffer') and ((c['target'] is not None)==(c['role']=='target')) and 2<=c['capacity']<=6 for c in cs),'mixed roles')
        require(any(c['role']=='buffer' for c in cs) and sum(c['capacity'] for c in cs if c['role']=='target')==sum(inventory.values()),'mixed capacity')
    require(not solved(p,b),'already solved')
    for idx,m in enumerate(p['solution']):
        require(not solved(p,b),'proof continues after win'); b=apply(p,b,m)
    require(solved(p,b),'proof does not solve')
def make_kind(i,color=None,shape=None): return {'id':f'kind-{i+1}','color':color or COLORS[i%10],'shape':shape or SHAPES[i%10],'object':OBJECTS[i%10]}
def make_container(i,role,cap,items,target=None):return {'id':f'bin-{i+1}','role':role,'capacity':cap,'target':target,'items':list(items)}

def generate(mode,difficulty,seed,origin='generated',number=1):
    """Normative v1 generation; deterministic enumeration + xorshift. No unverified board escapes."""
    require(mode in MODES and difficulty in DIFF and 1<=seed<=0xffffffff,'bad generator args')
    d=DIFF.index(difficulty); rng=RNG(seed)
    count=[2,3,4,6,8][d]; cap=[2,3,4,4,5][d]
    kinds=[make_kind(i) for i in range(count)]
    if mode=='shape':
        count=[2,3,4,5,8][d]; cap=[2,3,3,4,4][d]
        kinds=[];pool=[]
        for i in range(count):
            a=make_kind(2*i,COLORS[i],SHAPES[i]);z=make_kind(2*i+1,COLORS[(i+1)%count],SHAPES[i])
            kinds.extend([a,z]);pool.extend([a['id']]*(cap-1)+[z['id']])
        rng.shuffle(pool)
        cs=[make_container(0,'source',len(pool),pool)]+[make_container(i+1,'target',cap,[],{'attribute':'shape','value':SHAPES[i]}) for i in range(count)]
    elif mode=='mixed':
        # Adjacent goals alternate color and shape. Each target has two kinds, some
        # qualify for both goals, including the other's overlap kind. Proof ensures assignment.
        count=[2,3,4,5,6][d]; cap=[2,3,3,4,4][d]
        kinds=[]; cs=[]
        for i in range(count):
            attr='color' if i%2==0 else 'shape'
            val=COLORS[i//2] if attr=='color' else SHAPES[i//2]
            k1=make_kind(2*i,COLORS[i//2],SHAPES[i//2])
            k2=make_kind(2*i+1,COLORS[i//2] if attr=='color' else COLORS[(i//2+1)%10],SHAPES[(i//2+1)%10] if attr=='color' else SHAPES[i//2])
            kinds.extend([k1,k2]); cs.append(make_container(i,'target',cap,[k1['id']]*(cap-1)+[k2['id']],{'attribute':attr,'value':val}))
        cs.append(make_container(count,'buffer',cap,[]))
        if d<2:cs.append(make_container(count+1,'buffer',cap,[]))
    else:
        cs=[make_container(i,'stack',cap,[k['id']]*cap) for i,k in enumerate(kinds)]
        cs.extend(make_container(count+i,'stack',cap,[]) for i in range(2 if d<3 else 1))
    pid=f'gen-{mode}-{difficulty}-{seed:08x}' if origin=='generated' else f'starter-{mode}-{difficulty}-{number:02d}'
    p={'schemaVersion':1,'id':pid,'revision':1,'mode':mode,'difficulty':difficulty,'label':f'{difficulty.title()} {mode.title()} {number}' if origin=='authored' else f'{difficulty.title()} {mode.title()}','origin':origin,'generatorVersion':1,'seed':seed,'themeId':'toy-box','themeRevision':1,'kinds':kinds,'containers':cs,'solution':[]}
    b=stacks(p)
    if mode=='shape':
        while not solved(p,b):
            j=next(j for j in range(1,len(b)) if matches(p,b[0][0],cs[j]['target']))
            m=op(p,b,0,j,0);p['solution'].append(m); b=apply(p,b,m)
    else:
        seen={key(p,b)}; inverse=[]; wanted=[4,7,12,17,24][d]
        for step in range(wanted):
            candidates=[]
            for i,a in enumerate(b):
                for j,z in enumerate(b):
                    if i==j or not a or len(z)>=cs[j]['capacity']:continue
                    indices=range(len(a)) if mode=='shelf' else [len(a)-1]
                    for idx in indices:
                        for n in range(1,min(len(a),cs[j]['capacity']-len(z))+1 if mode=='liquid' else 2):
                            start=idx-n+1
                            if start<0:continue
                            new=[list(x) for x in b]; vals=new[i][start:idx+1];del new[i][start:idx+1];new[j].extend(vals)
                            if key(p,new) in seen or solved(p,new):continue
                            m=op(p,new,j,i,len(new[j])-1)
                            if m is None or m['count']!=n:continue
                            check=apply(p,new,m)
                            # shelf order visually compacts; proof needs exact state, so reverse only tail removals
                            if check!=b:continue
                            candidates.append((new,m))
            if not candidates:break
            b,m=rng.choose(candidates);seen.add(key(p,b));inverse.insert(0,m)
        require(len(inverse)>0,'no scramble')
        for c,a in zip(cs,b):c['items']=a
        p['solution']=inverse
    verify_puzzle(p)
    return p

def entry(path,data):return {'path':path,'bytes':len(data),'sha256':digest(data)}
def write_zip(path,entries):
    with zipfile.ZipFile(path,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
        for name,data in sorted(entries.items()):
            info=zipfile.ZipInfo(name,(1980,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED
            info.external_attr=0o100644<<16;z.writestr(info,data,compresslevel=9)
def read_zip(path):
    require(path.stat().st_size<=32*1024*1024,'archive too large')
    with zipfile.ZipFile(path) as z:
        result={};total=0;infos=z.infolist()
        require(1<=len(infos)<=501,'entry limit')
        for i in infos:
            name=i.filename
            require(name not in result and re.fullmatch(r'(manifest|theme)[.]json|puzzles/[a-z0-9-]+[.]json',name) is not None,'unsafe/duplicate path')
            require(not i.is_dir() and not (i.flag_bits&1) and i.compress_type in (0,8) and (i.external_attr>>16 & 0o170000) in (0,stat.S_IFREG),'unsafe ZIP entry')
            require(0<i.file_size<=524288,'entry size');total+=i.file_size
            require(total<=32*1024*1024,'expanded limit')
            with z.open(i) as f:
                data=f.read(524289)
            require(len(data)==i.file_size,'length mismatch');result[name]=data
    return result
def verify_zip(path):
    entries=read_zip(path); manifest=parse(entries['manifest.json'])
    if path.suffix=='.goodsort':
        schema('pack',manifest); expected={'manifest.json'}
        ids=set()
        for e in manifest['puzzles']:
            require(e['path'] not in expected and e['id'] not in ids,'duplicate manifest entry')
            expected.add(e['path']); ids.add(e['id']); data=entries[e['path']]
            require(entry(e['path'],data)=={k:e[k] for k in ('path','bytes','sha256')},'digest mismatch')
            p=parse(data);verify_puzzle(p)
            require(p['id']==e['id'] and p['revision']==e['revision'] and p['origin']=='authored' and e['path']=='puzzles/'+p['id']+'.json','manifest/puzzle mismatch')
        require(set(entries)==expected,'unexpected entries')
    elif path.suffix=='.goodsorttheme':
        schema('theme-manifest',manifest); require(set(entries)=={'manifest.json','theme.json'},'unexpected theme members')
        data=entries['theme.json']; require(entry('theme.json',data)==manifest['theme'],'theme digest')
        t=parse(data);schema('theme',t);require((t['id'],t['revision'])==(manifest['id'],manifest['revision']),'theme id/rev')
        require(len(set(t['colorSymbols'].values()))==len(COLORS),'symbols not distinct')
    else:raise ValueError('extension')
    return manifest

def build():
    CONTENT.mkdir(exist_ok=True)
    t=json.loads((CONTENT/'toy-box.theme.json').read_text());schema('theme',t); data=canonical(t)
    tm={'schemaVersion':1,'format':'goodsorttheme','id':t['id'],'revision':t['revision'],'theme':entry('theme.json',data)}
    tp=CONTENT/'toy-box.goodsorttheme';write_zip(tp,{'manifest.json':canonical(tm),'theme.json':data})
    files=[{'format':'goodsorttheme','id':t['id'],'revision':1,**entry(tp.name,tp.read_bytes())}]
    allkeys=set()
    for mi,mode in enumerate(MODES):
        entries={};manifest={'schemaVersion':1,'format':'goodsort','id':'starter-'+mode,'revision':1,'title':mode.title()+' Sort','puzzles':[]}
        for di,difficulty in enumerate(DIFF):
            for i in (1,2):
                seed=100000+mi*10000+di*100+i
                for _ in range(100):
                    p=generate(mode,difficulty,seed,'authored',i)
                    k=(mode,difficulty,key(p,stacks(p)))
                    if k not in allkeys:break
                    seed+=1
                else:raise ValueError('duplicate generation')
                allkeys.add(k);path='puzzles/'+p['id']+'.json';data=canonical(p);entries[path]=data
                manifest['puzzles'].append({'id':p['id'],'revision':1,**entry(path,data)})
        entries['manifest.json']=canonical(manifest);path=CONTENT/(manifest['id']+'.goodsort');write_zip(path,entries)
        files.append({'format':'goodsort','id':manifest['id'],'revision':1,**entry(path.name,path.read_bytes())})
    (CONTENT/'catalog.json').write_bytes(canonical({'schemaVersion':1,'files':files}))
def validate():
    cat=parse((CONTENT/'catalog.json').read_bytes());schema('catalog',cat)
    count=Counter();ids=set();seen=set();themes=set()
    for e in cat['files']:
        require(e['id'] not in ids,'duplicate pack id');ids.add(e['id'])
        path=CONTENT/e['path']
        require(e['path']==e['id']+'.'+e['format'],'catalog path/format')
        require(entry(path.name,path.read_bytes())=={k:e[k] for k in ('path','bytes','sha256')},'catalog digest')
        m=verify_zip(path);require((m['format'],m['id'],m['revision'])==(e['format'],e['id'],e['revision']),'catalog identity')
        if e['format']=='goodsorttheme':themes.add((m['id'],m['revision']))
        else:
            z=read_zip(path)
            for item in m['puzzles']:
                p=parse(z[item['path']]); require(p['id'] not in seen and (p['themeId'],p['themeRevision']) in themes,'duplicate level or missing theme')
                seen.add(p['id']);count[(p['mode'],p['difficulty'])]+=1
    require(all(count[(m,d)]>=2 for m in MODES for d in DIFF),'missing starter difficulty')
    print(f'Validated {len(seen)} puzzles; {len(ids)} packs; all proofs replayed.')

def verify_state(state, expected_profile=None):
    schema('player-state',state)
    import uuid
    require(str(uuid.UUID(state['profileId']))==state['profileId'],'noncanonical profile UUID')
    require(expected_profile is None or state['profileId']==expected_profile,'wrong profile')
    prog=state['progress']; entries=prog['authored']
    require(len({r['id'] for r in entries})==len(entries),'duplicate receipt')
    receipts={r['id']:r for r in entries}
    require(all(not r['id'].startswith('gen-') and r['completedUtc'].endswith('Z') for r in entries),'bad receipt')
    modes={r['mode'] for r in entries}
    earned=set(state['frames']['earned'])
    qualified=({'first-sort'} if entries else set())|({'curious-sorter'} if len(modes)>=3 else set())|({'tidy-trails'} if len(entries)>=10 else set())
    require(earned==qualified and set(state['frames']['announced'])<=earned and (state['frames']['equipped'] is None or state['frames']['equipped'] in earned),'frame/receipt mismatch')
    attempts=set()
    for mode,s in state['sessions'].items():
        if s is None:continue
        require(s['attemptId'] not in attempts,'duplicate attempt ID');attempts.add(s['attemptId'])
        p=s['puzzle'];verify_puzzle(p);require(p['mode']==mode,'session mode mismatch')
        if p['origin']=='generated':
            require(p['id']==f"gen-{mode}-{p['difficulty']}-{p['seed']:08x}",'generated identity')
        require(str(uuid.UUID(s['attemptId']))==s['attemptId'],'noncanonical attempt UUID')
        require([c['id'] for c in s['base']]==[c['id'] for c in p['containers']],'base board identity/order')
        b=[c['items'] for c in s['base']];verify_board(p,b)
        require(s['baseMoves']>0 or b==stacks(p),'invalid history base')
        require(s['cursor']<=len(s['history']),'cursor beyond history')
        current=b
        for idx,m in enumerate(s['history']):
            require(not solved(p,b),'history after win');b=apply(p,b,m)
            if idx+1==s['cursor']:current=b
        win=solved(p,current)
        require(win==(s['status']=='solved'),'status mismatch')
        require(not solved(p,b) or s['cursor']==len(s['history']),'redo after win')
        require(s['baseMoves']+len(s['history'])<=2147483647,'move count overflow')
        if win and p['origin']=='authored':
            r=receipts.get(p['id'])
            require(r is not None and (r['mode'],r['difficulty'])==(mode,p['difficulty']),'missing solved receipt')
        if win and p['origin']=='generated':require(prog['generatedCompleted'][mode]>=1,'missing generated completion')

def verify_art():
    from PIL import Image
    for category,size,expected in [('sprites',128,OBJECTS),('frames',512,['first-sort','curious-sorter','tidy-trails'])]:
        folder=ROOT/'design'/category; data=parse((folder/(category+'.json')).read_bytes())
        schema(category,data); entries=data[category]
        require({e['id'] for e in entries}==set(expected),'art IDs')
        for e in entries:
            require(e['file']==e['id']+'.png','art path')
            path=folder/e['file'];raw=path.read_bytes()
            require(len(raw)==e['bytes'] and digest(raw)==e['sha256'],'art integrity')
            with Image.open(path) as im:
                require(im.format=='PNG' and im.mode=='RGBA' and im.size==(size,size),'PNG type/dimensions')
                im.load()
                require(im.getpixel((0,0))[3]==0 and im.getchannel('A').getbbox() is not None,'art transparency')
                if category=='frames':require(im.getpixel((size//2,size//2))[3]==0,'opaque frame center')
if __name__=='__main__':
    if '--build' in sys.argv:build()
    validate()
    verify_art()
