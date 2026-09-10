# Verification

`Math` compiles the production sampling math and checks all distributions, band probabilities, fixed ranges, Poisson means/variances, silence, bursts and zero-rate behavior with fixed random seeds.

`Runtime` is a separate test-only RimWorld mod. It checks actual Harmony hooks, item generation, settings round trips, point selection, independent feature switches, event eligibility and scheduling against the installed game. The component runs only if the save-data path contains `RandyActual-test`. It writes `results.txt` there and requests process exit. Some Unity configurations require the test runner to terminate the completed process after that file appears.

The probe additionally references `UnityEngine.ScreenCaptureModule.dll` from the game. A save-data path ending in `-ui` captures all four settings pages instead of running the assertions.

Build:

```sh
dotnet build Tests/Runtime/Runtime.csproj -c Release -o Tests/Runtime/Assemblies
```

To stage the probe, copy **only** its `About/About.xml` and `Assemblies/RandyActualProbe.dll` into a separate `RandyActualProbe` mod directory. Do not copy the build output's `RandyActual.dll`: the real mod provides it.

Run RimWorld with an isolated `-savedatafolder` and `-quicktest`. The isolated `Config/ModsConfig.xml` should enable Harmony, Core, available DLCs, `lain.randyactual`, and `lain.randyactual.probe`, in that order. Use a separate log file. This creates a disposable test colony and leaves normal saves and the active mod list alone. Remove the test-only mod directory after verification.

On Windows, starting through an interactive scheduled task allows Unity and Steam to initialize normally. Running with `-batchmode -nographics` also executes the assertions, but Unity emits graphics/texture-atlas errors because rendering is disabled.
