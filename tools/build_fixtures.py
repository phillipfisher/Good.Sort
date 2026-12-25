"""Only synthetic profile/attempt IDs. Create state and cross-language vectors."""
import copy, json, uuid
from content import *
FIX=ROOT/'tests'/'fixtures'
def save(name,x): (FIX/name).write_bytes(canonical(x))
def initial():
    return {'schemaVersion':1,'profileId':'00000000-0000-4000-8000-000000000001','revision':0,
            'settings':{'littleHands':False,'symbols':True,'haptics':True,'reducedMotion':'system','appearance':'system','dragEnabled':True},
            'lastMode':None,'sessions':{m:None for m in MODES},
            'progress':{'authored':[],'generatedCompleted':{m:0 for m in MODES},'nextSeed':{m:{d:1 for d in DIFF} for m in MODES}},
            'frames':{'earned':[],'equipped':None,'announced':[]}}
def session(p,history,cursor,status):
    return {'puzzle':p,'attemptId':'00000000-0000-4000-8000-000000000002','base':[{'id':c['id'],'items':c['items']} for c in p['containers']],
            'baseMoves':0,'history':history,'cursor':cursor,'hintsUsed':0,'status':status}
def main():
    FIX.mkdir(exist_ok=True)
    save('player-empty.json',initial())
    with zipfile.ZipFile(CONTENT/'starter-color.goodsort') as z:
        p=parse(z.read('puzzles/starter-color-beginner-01.json'))
    a=initial();a['revision']=2;a['lastMode']='color';a['sessions']['color']=session(p,p['solution'][:2],1,'active')
    verify_state(a);save('player-active-undo.json',a)
    s=copy.deepcopy(a);s['revision']=3;s['sessions']['color']=session(p,p['solution'],len(p['solution']),'solved')
    s['progress']['authored']=[{'id':p['id'],'revision':1,'mode':'color','difficulty':'beginner','bestMoves':len(p['solution']),'completedUtc':'2026-12-24T00:00:00Z'}]
    s['frames']['earned']=['first-sort'];verify_state(s);save('player-solved.json',s)
    bad=copy.deepcopy(s);bad['frames']['equipped']='tidy-trails';save('invalid-unearned-frame.json',bad)
    bad=copy.deepcopy(a);bad['sessions']['color']['cursor']=99;save('invalid-history.json',bad)
    bad=copy.deepcopy(s);bad['progress']['authored']=[];save('invalid-missing-receipt.json',bad)
    for m in MODES:
        for d in DIFF:
            save(f'generator-{m}-{d}.json',generate(m,d,123456789))
    write_zip(FIX/'invalid-traversal.goodsort',{'manifest.json':b'{}','../escape.json':b'{}'})
    with zipfile.ZipFile(CONTENT/'starter-color.goodsort') as z:entries={n:z.read(n) for n in z.namelist()}
    n=next(n for n in entries if n.startswith('puzzles/'));entries[n]+=b' '
    write_zip(FIX/'invalid-digest.goodsort',entries)
if __name__=='__main__':main()
