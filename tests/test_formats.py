import copy, json, sys, unittest, zipfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from content import *
from build_fixtures import FIX
class ContractTests(unittest.TestCase):
    def test_catalog(self):validate()
    def test_art(self):verify_art()
    def test_schemas(self):
        for s in SCHEMAS.values():Draft202012Validator.check_schema(s)
    def test_vectors(self):
        for m in MODES:
            for d in DIFF:
                p=parse((FIX/f'generator-{m}-{d}.json').read_bytes())
                self.assertEqual(p,generate(m,d,123456789));verify_puzzle(p)
    def test_seed_sweep(self):
        for seed in (1,17,0xffffffff,12345):
            for m in MODES:
                for d in DIFF:verify_puzzle(generate(m,d,seed))
    def test_state(self):
        for path in FIX.glob('player-*.json'):verify_state(parse(path.read_bytes()),'00000000-0000-4000-8000-000000000001')
        for path in FIX.glob('invalid-*.json'):
            with self.assertRaises(Exception,msg=path.name):verify_state(parse(path.read_bytes()))
    def test_wrong_profile(self):
        with self.assertRaises(ValueError):verify_state(parse((FIX/'player-empty.json').read_bytes()),'00000000-0000-4000-8000-000000000003')
    def test_invalid_zip(self):
        for path in FIX.glob('invalid-*.goodsort'):
            with self.assertRaises(Exception,msg=path.name):verify_zip(path)
    def test_bad_json(self):
        for b in (b'{"a":1,"a":2}',b'{"v":NaN}',b'\xff'):
            with self.assertRaises(Exception):parse(b)
    def test_illegal_move(self):
        p=generate('liquid','hard',1);b=stacks(p);m=copy.deepcopy(p['solution'][0]);m['count']=0
        with self.assertRaises(ValueError):apply(p,b,m)
        self.assertEqual(b,stacks(p))
    def test_proof_reject(self):
        p=generate('color','expert',77);p['solution']=p['solution'][:-1]
        with self.assertRaises(Exception):verify_puzzle(p)
    def test_inventory_conserved(self):
        for m in MODES:
            p=generate(m,'expert',67);b=stacks(p)
            for move in p['solution']:
                b=apply(p,b,move);verify_board(p,b)
            self.assertTrue(solved(p,b))
    def test_mode_edges(self):
        p=generate('liquid','easy',1);p['containers'][0]['capacity']=4;p['containers'][1]['capacity']=4
        b=[['kind-1','kind-2','kind-2','kind-2'],['kind-2','kind-2']]+[[] for _ in p['containers'][2:]]
        self.assertEqual(legal_count(p,b,0,1,3),2)
        p=generate('shelf','easy',1);b=[['kind-1','kind-2','kind-1'],['kind-3']]+[[] for _ in p['containers'][2:]]
        m=op(p,b,0,1,1);self.assertEqual(apply(p,b,m)[:2],[['kind-1','kind-1'],['kind-3','kind-2']])
        p=generate('shape','easy',1);b=stacks(p)
        idx=next(i for i,k in enumerate(b[0]) if matches(p,k,p['containers'][1]['target']))
        self.assertEqual(legal_count(p,b,0,1,idx),1)
        self.assertEqual(legal_count(p,b,0,2,idx),0)
    def test_theme_symbols(self):
        t=parse((CONTENT/'toy-box.theme.json').read_bytes())
        self.assertEqual(len(COLORS),len(set(t['colorSymbols'].values())))
if __name__=='__main__':unittest.main()
