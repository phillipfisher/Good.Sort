#!/usr/bin/env bash
# Tests the exact source that will be released.
source .github/scripts/good-games/common.sh
python3 "$SCRIPTS/release.py" check-source
install_dotnet
install_python
stage_content
"$PYTHON" -m unittest discover -s "$SCRIPTS/tests" -p 'test_*.py'
"$PYTHON" -m unittest discover -s tests -p 'test_*.py'
GOOD_SORT_STATE_OUTPUT="$TEMP_ROOT/states" dotnet test --project tests/Good.Sort.Tests -c Release
"$PYTHON" tools/check_states.py "$TEMP_ROOT/states"
