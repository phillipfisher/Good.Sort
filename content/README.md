# Content lives in Good.Sort.Content

The authoritative library of all sorting puzzle files, theme packages, art, schemas, generator and validators is [Good.Sort.Content](https://github.com/phillipfisher/Good.Sort.Content). It contains all six version 1 packs and their exact original bytes. This repository owns runtime/save contracts, not duplicate content files.

The app pins a reviewed immutable source commit and catalog/sprite/frame manifest digests in [eng/content.lock.json](../eng/content.lock.json). For development or CI, clone/checkout that commit and set GOOD_SORT_CONTENT_ROOT, or put the separate checkout in `.content-source/` (not a checked-in submodule). Use Python 3.11+ for **build-time only** validation and staging:
```sh
git clone -c core.autocrlf=false https://github.com/phillipfisher/Good.Sort.Content .content-source
git -C .content-source checkout --detach "$(python -c 'import json;print(json.load(open("eng/content.lock.json"))["commit"])')"
python -m pip install -r .content-source/tools/requirements.txt
python tools/content_source.py --stage obj/good-sort-content
python -m unittest discover -s tests -v
```
The `autocrlf` option matters on Windows: every file is compared by its exact bytes. Staging validates commit, clean tracked source, locked manifest hashes, outer/inner content file hashes, schema and solution witnesses/PNGs. It copies catalog, five puzzle ZIPs, theme ZIP and PNGs/asset manifests only into a **fresh** output directory. Reuse a distinct generated build directory or remove only the previous disposable build output first. Resources must be embedded in the shipped app: program ordinary MAUI build/CI to include staged assets at Resources/Raw/GoodSortContent with relative paths; no Python or Git runtime dependency. Offline installed play remains unchanged.

For unversioned local snapshot inspection only, use `--allow-unversioned-for-development` or GOOD_SORT_CONTENT_ALLOW_UNVERSIONED=1 with a verified scratch copy; never use this option in release CI. Application runtime must validate bytes independently when loading. Future content adoption is a reviewed change to the lock (not a network fetch at runtime). No user imports or downloads in v1. See Content's publishing docs.
