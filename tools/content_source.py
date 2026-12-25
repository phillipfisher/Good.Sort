"""Resolve/validate a reviewed Content checkout. Local build/CI only; not app runtime."""
from pathlib import Path
import argparse, hashlib, json, os, re, shutil, subprocess, sys, tempfile
ROOT=Path(__file__).resolve().parents[1]
LOCK=json.loads((ROOT/'eng'/'content.lock.json').read_text())
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def activate(path=None, allow_unversioned=False):
    source=Path(path or os.environ.get('GOOD_SORT_CONTENT_ROOT') or ROOT/'.content-source').resolve()
    if not (source/'tools'/'content.py').is_file():
        raise SystemExit('Check out the pinned Good.Sort.Content source and set GOOD_SORT_CONTENT_ROOT (see content/README.md).')
    if LOCK['schemaVersion']!=1 or not re.fullmatch('[a-f0-9]{40}',LOCK['commit']):
        raise ValueError('Unsupported/invalid content lock')
    expected={'content/catalog.json','design/sprites/sprites.json','design/frames/frames.json'}
    if set(LOCK['sha256'])!=expected:raise ValueError('Invalid content lock manifest keys')
    try:
        # Ensure the source itself is the checkout root, not a sibling inside another repository.
        top=Path(subprocess.check_output(['git','-C',str(source),'rev-parse','--show-toplevel'],stderr=subprocess.DEVNULL,text=True).strip()).resolve()
        head=subprocess.check_output(['git','-C',str(source),'rev-parse','HEAD'],stderr=subprocess.DEVNULL,text=True).strip() if top==source else None
    except subprocess.CalledProcessError:head=None
    dev=allow_unversioned or os.environ.get('GOOD_SORT_CONTENT_ALLOW_UNVERSIONED')=='1'
    if head is None:
        if not dev:raise ValueError('Content checkout is unversioned; checkout the exact locked commit')
        print('Development-only unversioned content snapshot; checking locked manifests and all content hashes.',file=sys.stderr)
    elif head!=LOCK['commit']:
        raise ValueError('Content HEAD does not match lock')
    else:
        dirty=subprocess.check_output(['git','-C',str(source),'status','--porcelain','--untracked-files=no'],text=True)
        if dirty.strip():raise ValueError('Content checkout has modified tracked files')
    for relative,digest in LOCK['sha256'].items():
        if sha(source/relative)!=digest:raise ValueError('Locked manifest hash mismatch: '+relative)
    location=str(source/'tools')
    if location not in sys.path:sys.path.insert(0,location)
    return source
def validate(path=None,allow_unversioned=False):
    root=activate(path,allow_unversioned)
    # Execute trusted PINNED author tooling only after identity/manifest checks.
    import content
    if content.ROOT!=root:raise ValueError('Content Python module resolved to different root')
    content.validate();content.verify_art()
    return root
def stage(root,destination):
    """Fresh build-output directory; never overwrite source or a prior resource directory."""
    destination=Path(destination).resolve()
    if destination.exists() or destination==root or root in destination.parents:
        raise ValueError('Staging target must not exist or be inside Content source')
    destination.parent.mkdir(parents=True,exist_ok=True)
    tmp=Path(tempfile.mkdtemp(prefix='.good-sort-stage-',dir=destination.parent))
    try:
        catalog=json.loads((root/'content'/'catalog.json').read_text())
        shutil.copy2(root/'content'/'catalog.json',tmp/'catalog.json')
        for e in catalog['files']:
            name=e['path'];shutil.copy2(root/'content'/name,tmp/name)
            if sha(tmp/name)!=e['sha256']:raise ValueError('Staged package hash mismatch')
        for folder in ('sprites','frames'):
            source=root/'design'/folder; target=tmp/folder;target.mkdir()
            manifest=source/(folder+'.json');shutil.copy2(manifest,target/manifest.name)
            for e in json.loads(manifest.read_text())[folder]:
                name=e['file'];shutil.copy2(source/name,target/name)
                if sha(target/name)!=e['sha256']:raise ValueError('Staged art hash mismatch')
        if destination.exists():raise ValueError('Staging target appeared unexpectedly')
        tmp.rename(destination)
    finally:
        if tmp.exists():shutil.rmtree(tmp)
    print('Verified build resources staged: '+str(destination))
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source');parser.add_argument('--stage')
    parser.add_argument('--allow-unversioned-for-development',action='store_true')
    a=parser.parse_args();root=validate(a.source,a.allow_unversioned_for_development)
    if a.stage:stage(root,a.stage)
