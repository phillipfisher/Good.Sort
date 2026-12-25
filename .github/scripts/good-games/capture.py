#!/usr/bin/env python3
"""Plays the real app on a new simulator and captures it. No mockups and no hooks in the app.

The session setup follows GoodPixel's capture tool. Every screen is checked by its accessibility IDs before the picture.
"""
import datetime
import hashlib
import http.client
import json
import os
from pathlib import Path
import subprocess
import time
import urllib.error
import urllib.request
import zipfile
import xml.etree.ElementTree as ET

from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
OUT = Path(os.environ["CAPTURE_DIR"])
RAW = OUT / "raw"
DEVICE = os.environ["CAPTURE_DEVICE"]
BUNDLE = os.environ["APP_BUNDLE_ID"]
APP = ROOT / "src/Good.Sort.App/bin/Release/net11.0-ios/iossimulator-arm64/Good.Sort.App.app"
URL = "http://127.0.0.1:4723"
# The 6.9-inch and 13-inch classes the App Store asks for, in order of preference, with their real portrait sizes.
CLASSES = {"iphone": (("iPhone 17 Pro Max", "iPhone 16 Pro Max"), {(1320, 2868)}),
           "ipad-13": (("iPad Air 13-inch (M4)", "iPad Pro 13-inch (M5)", "iPad Pro 13-inch (M4)"), {(2064, 2752), (2048, 2732)})}
SESSION = UDID = SERVER = None
shots = []


def sim(*args, timeout=300):
    return subprocess.check_output(["xcrun", "simctl", *args], text=True, timeout=timeout).strip()


def request(method, path, body=None, timeout=180):
    req = urllib.request.Request(URL + path, data=json.dumps(body).encode() if body is not None else None, method=method,
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as response:
            return json.load(response)["value"]
    except urllib.error.HTTPError as exc:
        raise RuntimeError(exc.read().decode()[:2000]) from exc


def wd(method, path, body=None):
    return request(method, f"/session/{SESSION}{path}", body)


def find(name, timeout=20, required=True):
    """The last one on screen, because a page below may still have the same button."""
    deadline = time.monotonic() + timeout
    while True:
        items = wd("POST", "/elements", {"using": "accessibility id", "value": name})
        if items:
            return next(iter(items[-1].values()))
        if time.monotonic() >= deadline:
            if required:
                raise RuntimeError("Not on screen: " + name)
            return None
        time.sleep(.3)


def tap(name, **options):
    r = wd("GET", f"/element/{find(name, **options)}/rect")
    wd("POST", "/execute/sync", {"script": "mobile: tap", "args": [{"x": r["x"] + r["width"] / 2, "y": r["y"] + r["height"] / 2}]})
    time.sleep(.5)


def shot(identifier, *expected):
    for name in expected:
        find(name)
    time.sleep(1)  # Lets the last movement finish; what is shown was checked above.
    path = RAW / f"{identifier}.png"
    sim("io", UDID, "screenshot", "--type=png", str(path))
    with Image.open(path) as image:
        size = image.size
        colors = image.convert("RGB").resize((64, 64)).getcolors(4096)
    if size not in CLASSES[DEVICE][1]:
        raise RuntimeError(f"Unexpected screenshot size {size}")
    if len(colors) < 8:
        raise RuntimeError(f"{identifier} is empty")
    shots.append({"id": identifier, "raw": f"raw/{path.name}", "width": size[0], "height": size[1], "orientation": "portrait",
                  "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
    print("Captured", identifier, flush=True)


def puzzles():
    found = {}
    for pack in (ROOT / ".content-source/content").glob("*.goodsort"):
        with zipfile.ZipFile(pack) as archive:
            for name in archive.namelist():
                if name.endswith(".json"):
                    data = json.loads(archive.read(name))
                    if isinstance(data, dict) and "containers" in data:
                        found[data["id"]] = data
    return found


def open_puzzle(mode, tier):
    """From the list of puzzles of a mode."""
    identifier = f"starter-{mode}-{tier}-01"
    tap("tier-" + tier)
    tap(identifier)
    # Two questions may cover the board and hide it from accessibility: whether to replace an unfinished puzzle,
    # and the help on the first visit to a mode. The help opens a moment after the board.
    for _ in range(4):
        if find("sheet-yes", timeout=3, required=False):
            tap("sheet-yes")
        elif find("status", timeout=3, required=False):
            return PUZZLES[identifier]
    raise RuntimeError("The puzzle did not open: " + identifier)


def play(puzzle, count=None, hold=False):
    """Plays the checked solution, and with hold also picks up the next piece."""
    ids = [c["id"] for c in puzzle["containers"]]
    moves = puzzle["solution"]
    count = len(moves) if count is None else count

    def pick(move):
        source = ids.index(move["from"])
        tap(f"item-{source}-{move['index']}" if puzzle["mode"] in ("shelf", "shape") else f"container-{source}")

    for number, move in enumerate(moves[:count], 1):
        pick(move)
        tap(f"container-{ids.index(move['to'])}")
        if number < len(moves):
            expect_status("1 move" if number == 1 else f"{number} moves")
    if hold:
        pick(moves[count])
        find("put-back")


def expect_status(text):
    for _ in range(30):
        element = find("status")
        if wd("GET", f"/element/{element}/attribute/label") == text:
            return
        time.sleep(.2)
    raise RuntimeError(f"The board does not say '{text}'")


def go_home():
    for _ in range(4):
        if find("play", timeout=1, required=False):
            return
        tap("button-Back", timeout=5)
    find("play")


def modes():
    tap("play")
    shot("modes", "mode-color", "mode-shelf", "mode-shape", "mode-liquid", "mode-mixed")


def difficulty():
    tap("play")
    tap("mode-color")
    shot("difficulty", "tier-expert", "new-puzzle", "starter-color-beginner-01")


def partly(mode, tier, count):
    """A puzzle with some moves done and the next piece picked up."""
    def step():
        tap("play")
        tap("mode-" + mode)
        play(open_puzzle(mode, tier), count, hold=True)
        shot(mode, "put-back", "button-Hint")
    return step


def complete():
    tap("play")
    tap("mode-mixed")
    play(open_puzzle("mixed", "easy"))
    find("next")
    # The first solved puzzle earns a frame, shown after a moment.
    tap("maybe-later", timeout=10)
    shot("complete", "next", "again")
    tap("choose")


STORY = (("modes", modes), ("difficulty", difficulty), ("color", partly("color", "medium", 3)), ("shelf", partly("shelf", "medium", 2)),
         ("shape", partly("shape", "medium", 5)), ("liquid", partly("liquid", "hard", 2)), ("mixed", partly("mixed", "medium", 2)), ("complete", complete))


def story():
    """Every screen on its own, so that one run shows everything that is wrong. Any failure still fails the run."""
    failed = []
    find("play", timeout=90)
    for identifier, step in STORY:
        try:
            go_home()
            step()
        except (RuntimeError, OSError, subprocess.SubprocessError) as exc:
            failed.append(identifier)
            print(f"::error::{identifier}: {str(exc)[:500]}", flush=True)
            evidence(identifier)
            subprocess.run(["xcrun", "simctl", "terminate", UDID, BUNDLE], check=False, timeout=60)
            sim("launch", UDID, BUNDLE)
            find("play", timeout=90)
    if failed:
        raise RuntimeError("Incomplete capture: " + ", ".join(failed))


def evidence(identifier):
    """Diagnostics only. Without capture.json the workflow fails."""
    try:
        if UDID:
            sim("io", UDID, "screenshot", str(OUT / f"failure-{identifier}.png"), timeout=60)
        if SESSION:
            (OUT / f"failure-{identifier}.xml").write_text(wd("GET", "/source"), encoding="utf-8")
    except (RuntimeError, OSError, subprocess.SubprocessError) as exc:
        print("No evidence:", exc, flush=True)


def create_simulator():
    global UDID
    names, _ = CLASSES[DEVICE]
    runtimes = [r for r in json.loads(sim("list", "runtimes", "-j"))["runtimes"] if r.get("isAvailable") and ".iOS-" in r["identifier"]]
    runtimes.sort(key=lambda r: tuple(map(int, r["version"].split("."))), reverse=True)
    types = json.loads(sim("list", "devicetypes", "-j"))["devicetypes"]
    wanted = [t for name in names for t in types if t["name"] == name]
    (OUT / "simulators.json").write_text(json.dumps({"runtimes": [r["version"] for r in runtimes], "types": [t["name"] for t in wanted]}, indent=2))
    for runtime in runtimes:
        for device in wanted:
            try:
                UDID = sim("create", "Good Sort Capture", device["identifier"], runtime["identifier"])
            except subprocess.CalledProcessError:
                continue
            print("Simulator:", device["name"], runtime["version"], flush=True)
            return device["name"], device.get("modelIdentifier"), runtime["version"]
    raise RuntimeError(f"No simulator for {DEVICE}. Runtimes: {[r['version'] for r in runtimes]}, types: {[t['name'] for t in wanted]}")


def start(name, version):
    global SERVER, SESSION
    sim("boot", UDID)
    sim("bootstatus", UDID, "-b", timeout=900)
    if not APP.is_dir():
        raise RuntimeError(f"Simulator build not found: {APP}")
    sim("install", UDID, str(APP))
    SERVER = subprocess.Popen([os.environ["APPIUM_BIN"], "--address", "127.0.0.1", "--port", "4723"],
                              stdout=(OUT / "appium.log").open("w"), stderr=subprocess.STDOUT)
    # Usually seconds, but a new simulator can keep the runner busy for minutes.
    deadline = time.monotonic() + 300
    while True:
        try:
            request("GET", "/status", timeout=30)
            break
        except OSError:
            if SERVER.poll() is not None or time.monotonic() > deadline:
                raise RuntimeError("Appium did not start") from None
            time.sleep(1)
    # Without a window and without touching the booted simulator. The first session also builds WebDriverAgent.
    capabilities = {"platformName": "iOS", "appium:automationName": "XCUITest", "appium:udid": UDID, "appium:bundleId": BUNDLE,
                    "appium:noReset": True, "appium:platformVersion": version, "appium:deviceName": name, "appium:isHeadless": True,
                    "appium:orientation": "PORTRAIT", "appium:skipSyncUiDialogTranslation": True, "appium:newCommandTimeout": 300,
                    "appium:wdaLaunchTimeout": 300000, "appium:wdaConnectionTimeout": 180000, "appium:waitForIdleTimeout": 1}
    for attempt in range(3):
        try:
            SESSION = request("POST", "/session", {"capabilities": {"alwaysMatch": capabilities, "firstMatch": [{}]}}, timeout=900)["sessionId"]
            break
        except (OSError, http.client.HTTPException, RuntimeError) as exc:
            print(f"::warning::Appium session attempt {attempt + 1} failed: {str(exc)[:500]}", flush=True)
            time.sleep(10)
    else:
        raise RuntimeError("No Appium session")
    # Only now, because a new simulator is busy for minutes after booting and once never answered.
    for arguments in (("ui", UDID, "appearance", "light"),
                      ("status_bar", UDID, "override", "--time", "9:41", "--dataNetwork", "wifi", "--wifiMode", "active", "--wifiBars", "3",
                       "--batteryState", "charged", "--batteryLevel", "100")):
        for attempt in range(3):
            try:
                sim(*arguments, timeout=60)
                break
            except subprocess.SubprocessError:
                print(f"::warning::simctl {arguments[0]} did not answer", flush=True)
        else:
            raise RuntimeError(f"simctl {arguments[0]} never answered")


def main():
    RAW.mkdir(parents=True, exist_ok=True)
    try:
        name, model, version = create_simulator()
        start(name, version)
        story()
        project = ET.parse(ROOT / "src/Good.Sort.App/Good.Sort.App.csproj").getroot()
        report = {"app": "good-sort", "sourceSha": subprocess.check_output(["git", "rev-parse", "HEAD"], text=True, cwd=ROOT).strip(),
                  "version": project.findtext("./PropertyGroup/ApplicationDisplayVersion"), "device": name, "model": model, "runtime": version,
                  "class": DEVICE, "locale": "en-US", "appearance": "light", "build": "Release, iossimulator-arm64",
                  "capturedAt": datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds"), "screens": shots}
        (OUT / "capture.json").write_text(json.dumps(report, indent=2) + "\n")
    except BaseException:
        evidence("last")
        raise
    finally:
        if SESSION:
            try:
                request("DELETE", "/session/" + SESSION, timeout=20)
            except (RuntimeError, OSError):
                pass
        if SERVER:
            SERVER.terminate()
        if UDID:
            subprocess.run(["xcrun", "simctl", "shutdown", UDID], check=False)
            subprocess.run(["xcrun", "simctl", "delete", UDID], check=False)


if __name__ == "__main__":
    PUZZLES = puzzles()
    main()
