"""Generate the normative JSON Schema 2020-12 files. No runtime dependency."""
import json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
S=ROOT/'schemas'
MODES=['color','shelf','shape','liquid','mixed']
DIFF=['beginner','easy','medium','hard','expert']
COLORS=['rose','amber','mint','sky','violet','orange','teal','navy','lime','plum']
SHAPES=['circle','square','triangle','diamond','star','heart','hexagon','crescent','cross','oval']
OBJECTS=['apple','pear','leaf','ball','book','cup','boat','kite','flower','shell']
ID={'type':'string','pattern':'^[a-z0-9]+(?:-[a-z0-9]+)*$','maxLength':100}
SHA={'type':'string','pattern':'^[0-9a-f]{64}$'}
def enum(values):return {'type':'string','enum':values}
def integer(a,b):return {'type':'integer','minimum':a,'maximum':b}
def string(n):return {'type':'string','minLength':1,'maxLength':n}
def arr(i,a,b,unique=False):return {'type':'array','items':i,'minItems':a,'maxItems':b,**({'uniqueItems':True} if unique else {})}
def obj(props,optional=()):return {'type':'object','properties':props,'required':[k for k in props if k not in optional],'additionalProperties':False}
def ref(name):return {'$ref':name+'.schema.json'}
def version():return {'const':1}
def nullable(t):return {'anyOf':[t,{'type':'null'}]}
def write(name,body):
    data={'$schema':'https://json-schema.org/draft/2020-12/schema','$id':'https://good-sort.invalid/schemas/'+name+'.schema.json',**body}
    (S/(name+'.schema.json')).write_text(json.dumps(data,indent=2)+'\n')
def main():
    S.mkdir(exist_ok=True)
    m=enum(MODES); d=enum(DIFF)
    kind=obj({'id':ID,'color':enum(COLORS),'shape':enum(SHAPES),'object':enum(OBJECTS)})
    target=obj({'attribute':enum(['color','shape']),'value':enum(COLORS+SHAPES)})
    container=obj({'id':ID,'role':enum(['stack','source','target','buffer']),'capacity':integer(1,80),'target':nullable(target),'items':arr(ID,0,80)})
    move=obj({'from':ID,'to':ID,'index':integer(0,79),'count':integer(1,6)})
    write('move',move)
    write('puzzle',obj({'schemaVersion':version(),'id':ID,'revision':integer(1,2147483647),'mode':m,'difficulty':d,'label':string(80),'origin':enum(['authored','generated']),'generatorVersion':version(),'seed':integer(1,4294967295),'themeId':ID,'themeRevision':integer(1,2147483647),'kinds':arr(kind,2,20),'containers':arr(container,2,16),'solution':arr(ref('move'),1,4096)}))
    entry=obj({'path':{'type':'string','pattern':'^puzzles/[a-z0-9-]+[.]json$'},'id':ID,'revision':integer(1,2147483647),'sha256':SHA,'bytes':integer(1,524288)})
    write('pack',obj({'schemaVersion':version(),'format':{'const':'goodsort'},'id':ID,'revision':integer(1,2147483647),'title':string(80),'puzzles':arr(entry,1,500)}))
    write('theme-manifest',obj({'schemaVersion':version(),'format':{'const':'goodsorttheme'},'id':ID,'revision':integer(1,2147483647),'theme':obj({'path':{'const':'theme.json'},'bytes':integer(1,65536),'sha256':SHA})}))
    hexcolor={'type':'string','pattern':'^#[0-9A-F]{6}$'}
    palette=obj({c:hexcolor for c in COLORS})
    appearance=obj({k:hexcolor for k in ['surface','panel','ink','muted','outline','accent','selection','success']})
    write('theme',obj({'schemaVersion':version(),'id':ID,'revision':integer(1,2147483647),'title':string(80),'light':appearance,'dark':appearance,'colors':palette,'colorSymbols':obj({c:enum(SHAPES) for c in COLORS}),'objectLabels':obj({c:string(32) for c in OBJECTS})}))
    file=obj({'format':enum(['goodsort','goodsorttheme']),'id':ID,'revision':integer(1,2147483647),'path':{'type':'string','pattern':'^[a-z0-9-]+[.](goodsort|goodsorttheme)$'},'bytes':integer(1,33554432),'sha256':SHA})
    write('catalog',obj({'schemaVersion':version(),'files':arr(file,1,50)}))
    settings=obj({'littleHands':{'type':'boolean'},'symbols':{'const':True},'haptics':{'type':'boolean'},'reducedMotion':enum(['system','on']),'appearance':enum(['system','light','dark']),'dragEnabled':{'type':'boolean'}})
    base=obj({'id':ID,'items':arr(ID,0,80)})
    session=obj({'puzzle':ref('puzzle'),'attemptId':{'type':'string','format':'uuid'},'base':arr(base,2,16),'baseMoves':integer(0,2147483647),'history':arr(ref('move'),0,100),'cursor':integer(0,100),'hintsUsed':integer(0,2147483647),'status':enum(['active','solved'])})
    completion=obj({'id':ID,'revision':integer(1,2147483647),'mode':m,'difficulty':d,'bestMoves':integer(1,2147483647),'completedUtc':{'type':'string','format':'date-time'}})
    progress=obj({'authored':arr(completion,0,10000),'generatedCompleted':obj({mode:integer(0,2147483647) for mode in MODES}),'nextSeed':obj({mode:obj({difficulty:integer(1,4294967295) for difficulty in DIFF}) for mode in MODES})})
    frameId=enum(['first-sort','curious-sorter','tidy-trails'])
    frame=obj({'earned':arr(frameId,0,3,True),'equipped':nullable(frameId),'announced':arr(frameId,0,3,True)})
    write('player-state',obj({'schemaVersion':version(),'profileId':{'type':'string','format':'uuid'},'revision':integer(0,9007199254740991),'settings':settings,'lastMode':nullable(m),'sessions':obj({mode:nullable(session) for mode in MODES}),'progress':progress,'frames':frame}))
    write('frames',obj({'schemaVersion':version(),'frames':arr(obj({'id':frameId,'name':string(60),'file':{'type':'string','pattern':'^[a-z0-9-]+[.]png$'},'criterion':enum(['first-authored','three-modes','ten-authored']),'sha256':SHA,'bytes':integer(1,524288)}),3,3)}))
    write('sprites',obj({'schemaVersion':version(),'sprites':arr(obj({'id':enum(OBJECTS),'file':{'type':'string','pattern':'^[a-z0-9-]+[.]png$'},'sha256':SHA,'bytes':integer(1,524288)}),10,10)}))
if __name__=='__main__': main()
