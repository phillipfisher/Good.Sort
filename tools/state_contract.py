"""App-owned save schema/semantic test oracle; consumes immutable Content schema/rules."""
import json
from pathlib import Path
from content_source import activate
activate()
from content import *
APP_ROOT=Path(__file__).resolve().parents[1]
STATE_SCHEMA=json.loads((APP_ROOT/'schemas'/'player-state.schema.json').read_text())
STATE_REGISTRY=REG.with_resource(STATE_SCHEMA['$id'], Resource.from_contents(STATE_SCHEMA))
def validate_state_schema(value):
    Draft202012Validator(STATE_SCHEMA,registry=STATE_REGISTRY,format_checker=FormatChecker()).validate(value)

def verify_state(state, expected_profile=None):
    validate_state_schema(state)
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

