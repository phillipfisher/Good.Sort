#!/usr/bin/env bash
# Builds the real app and captures it on a new simulator. Uses no Apple credentials.
source .github/scripts/good-games/common.sh
: "${CAPTURE_DEVICE:?}" "${CAPTURE_DIR:?}"
install_dotnet
install_python
stage_content
install_ios
dotnet build src/Good.Sort.App -f net11.0-ios -c Release -p:RuntimeIdentifier=iossimulator-arm64
python3 "$SCRIPTS/release.py" verify-app src/Good.Sort.App/bin/Release/net11.0-ios/iossimulator-arm64/Good.Sort.App.app

node --version
export APPIUM_HOME="$TEMP_ROOT/goodsort-appium"
npm install --silent --no-fund --no-audit --prefix "$TEMP_ROOT/goodsort-tools" appium@4.1.0
export APPIUM_BIN="$TEMP_ROOT/goodsort-tools/node_modules/.bin/appium"
"$APPIUM_BIN" driver install xcuitest@13.13.1
"$PYTHON" "$SCRIPTS/capture.py"
"$PYTHON" "$SCRIPTS/render.py"
