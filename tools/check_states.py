"""Verify saves written by the C# tests with the reference state contract. Local build/CI only.

GOOD_SORT_STATE_OUTPUT=artifacts/states dotnet test --project tests/Good.Sort.Tests
python tools/check_states.py artifacts/states
"""
from pathlib import Path
import json, sys
import content_source

def main(folder):
    content_source.activate()
    from state_contract import validate_state_schema, verify_state
    files = sorted(Path(folder).glob('*.json'))
    if len(files) < 10:
        raise SystemExit(f'Expected at least 10 saves in {folder}, found {len(files)}.')
    for file in files:
        raw = file.read_bytes()
        state = json.loads(raw)
        validate_state_schema(state)
        verify_state(state)
        if raw != (json.dumps(state, sort_keys=True, separators=(',', ':'), ensure_ascii=False) + '\n').encode():
            raise SystemExit(f'{file.name} is not in canonical form.')
    print(f'Verified {len(files)} saves written by the app code.')

if __name__ == '__main__':
    main(sys.argv[1])
