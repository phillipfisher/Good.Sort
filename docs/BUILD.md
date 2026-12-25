# Build and test

Needs the .NET SDK from `global.json`, the MAUI workloads (`dotnet workload install maui`), Git and Python 3.12 or later. Python and Git are used only while building.

1. Get, check and stage the pinned puzzles as described in [content/README.md](../content/README.md). The app refuses to build without staged content.
2. Check the local packages: `cd packages && sha256sum -c SHA256SUMS`.
3. Test: `dotnet test --project tests/Good.Sort.Tests`. Set `GOOD_SORT_STATE_OUTPUT` to a folder to write real saves and check them with `python tools/check_states.py <folder>`. Set `GOOD_SORT_PICTURES=1` to draw contact sheets of the boards.
4. Build:
   - Windows: `dotnet build src/Good.Sort.App -f net11.0-windows10.0.19041.0`
   - Android: `dotnet publish src/Good.Sort.App -c Release -f net11.0-android`
   - iOS (needs a Mac): `dotnet build src/Good.Sort.App -f net11.0-ios -p:RuntimeIdentifier=iossimulator-arm64`

iOS uses the bundle ID `com.phillipfisher.goodsort`. The application ID `com.example.goodsort.dev` of the other systems, the striped icon and the debug signing are for development only. TestFlight, screenshots and the store listing: [APPLE-RELEASE.md](APPLE-RELEASE.md). A Windows debug build uses the folder in `GOODFAMILY_TEST_STORE` instead of the real Good Family data. Its game saves still go to the normal local folder.
