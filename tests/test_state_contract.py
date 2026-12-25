"""Game-only state validation; puzzle/rules goldens and content tests live in Content."""
import copy, json, sys, unittest, tempfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from state_contract import *
from content_source import stage, LOCK
FIX=APP_ROOT/'tests'/'fixtures'
class StateContractTests(unittest.TestCase):
    def test_schema(self):Draft202012Validator.check_schema(STATE_SCHEMA)
    def test_state(self):
        for path in FIX.glob('player-*.json'):verify_state(parse(path.read_bytes()),'00000000-0000-4000-8000-000000000001')
        for path in FIX.glob('invalid-*.json'):
            with self.assertRaises(Exception,msg=path.name):verify_state(parse(path.read_bytes()))
    def test_wrong_profile(self):
        with self.assertRaises(ValueError):verify_state(parse((FIX/'player-empty.json').read_bytes()),'00000000-0000-4000-8000-000000000003')
    def test_embedded_puzzle_matches_content(self):
        s=parse((FIX/'player-solved.json').read_bytes())['sessions']['color']['puzzle']
        archive=read_zip(CONTENT/'starter-color.goodsort')
        self.assertEqual(s,parse(archive['puzzles/'+s['id']+'.json']))
    def test_stage_resources(self):
        with tempfile.TemporaryDirectory() as tmp:
            target=Path(tmp)/'staged';stage(ROOT,target)
            self.assertEqual(len(list(target.glob('*.goodsort'))),5)
            self.assertEqual(len(list(target.glob('*.goodsorttheme'))),1)
            self.assertEqual(len(list((target/'sprites').glob('*.png'))),10)
            self.assertEqual(len(list((target/'frames').glob('*.png'))),3)
            self.assertFalse(any(target.rglob('*invalid*')))
            self.assertEqual(digest((target/'catalog.json').read_bytes()),LOCK['sha256']['content/catalog.json'])
            with self.assertRaises(ValueError):stage(ROOT,target)
if __name__=='__main__':unittest.main()
