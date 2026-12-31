# Development

[Documentation index](README.md) · [Contributing](../contributing.md)

## Build on Windows

Use Windows x64, Git and the **exact SDK declared in `global.json`** (currently
10.0.405). Automatic roll-forward and prerelease selection are disabled. Install
that SDK before running the commands below; a different .NET 10 SDK is not an
interchangeable build input. Python 3.10 or newer is used by packaging scripts.
The current VIIPER distribution targets Windows x64 even though legacy x86
project configurations remain in the solution.

From the repository root:

```powershell
dotnet restore .\DS4WindowsTests\DS4WindowsTests.csproj -p:Platform=x64 --locked-mode
dotnet build .\DS4Windows\DS4WinWPF.csproj -c Release -p:Platform=x64 --no-restore
dotnet test .\DS4WindowsTests\DS4WindowsTests.csproj -c Release -p:Platform=x64 --no-restore --logger trx --results-directory TestResults/main --blame-hang-timeout 5m

dotnet restore .\utils\Switch2UsbHardwareVerify.Tests\Switch2UsbHardwareVerify.Tests.csproj --locked-mode
dotnet test .\utils\Switch2UsbHardwareVerify.Tests\Switch2UsbHardwareVerify.Tests.csproj -c Release --no-restore --logger trx --results-directory TestResults/standalone --blame-hang-timeout 5m
```

The main test project's restore includes its application reference. The standalone
hardware-verifier project has its own unit-test suite; running it does not connect
to or qualify hardware. Explicit hardware opt-in tests remain separate. For a
focused main-suite run, add `--filter` with the relevant test class/method; use
both complete suites before release qualification.

Committed `packages.lock.json` files make dependency changes reviewable. CI uses
locked restore. For ordinary local validation, use `--locked-mode` too. An
intentional package/SDK change requires refreshing and reviewing the affected
locks as described in [Dependency maintenance](dependency-maintenance.md#sdk-and-dependency-locks);
do not bypass a lock mismatch to make CI pass.

The WPF application project is `DS4Windows/DS4WinWPF.csproj`. Open
`DS4WindowsWPF.sln` for Visual Studio development and install a compatible Windows
SDK for the project's target. UI regression tests use a shared process-lifetime
STA dispatcher; follow the existing fixture helpers when adding WPF tests instead
of creating competing application dispatchers.

Building does not install drivers or establish controller compatibility. Use a
supported matching package for hardware testing.

## .NET 10 compatibility

**Users have confirmed that DS4Windows runs on 64-bit Windows 10 Home and Pro
22H2 (build 19045).** See the [Windows 10 Pro report](https://github.com/Pav-Osmolski/DS4Windows/issues/138)
for one example.

The application, tests, installer hosts and diagnostic tools target .NET 10.
Published x64 packages include the runtime; users do not need to install a
separate .NET Desktop Runtime. Startup logs and **Log > Copy Text** identify
the runtime actually in use.

These reports describe DS4Windows compatibility. Windows 10 Home and Pro 22H2
are outside Microsoft's [.NET 10 support matrix](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md).
The app's compile-time Windows API target remains `windows10.0.19041.0`.

See the [migration validation record](validation/2026-10-19-net10-migration.md)
for automated evidence, compatibility changes and the Windows 10/11 hardware
acceptance checks. Runtime migrations need real USB/Bluetooth, game feedback and
audio testing in addition to the automated suites. Do not infer lower latency
from a newer runtime alone.

## Publish and package

For self-contained Windows x64 publishing, install PowerShell 7.6 or later,
the Visual Studio C++ x64 build tools and Windows SDK 10.0.19041 or later.
The native startup host in `utils/StartupHost` checks whether Windows can run
the bundled .NET runtime with the current process policy. It copies icon,
version and manifest resources from the SDK host before signing. Keep the
desktop and both installer launchers CET-compatible. The two single-file
Setup payloads are signed first when signing is configured, then pinned by
their respective launchers. Rebuild the bundle whenever either file changes.

Restore the application's declared runtime graph without overriding it with `-r`,
then publish x64 with `--no-restore`. This preserves the reviewed x64/x86 lock
graph instead of rewriting it to a single runtime identifier.

```powershell
dotnet restore .\DS4Windows\DS4WinWPF.csproj -p:Platform=x64 -p:SelfContained=true --locked-mode
dotnet publish .\DS4Windows\DS4WinWPF.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true --no-restore -o .\bin\x64\Release\output

# Local package label only; this command does not create an official release.
$localPackageVersion = "local-dev"
python .\utils\post-build.py .\bin\x64\Release\output . $localPackageVersion
```

The final argument is a package label, not an instruction to change the compiled
app version. Official releases coordinate package, app/file and installer versions
through the [release process](release-process.md).

The post-build script requires the complete offline payload, adds the portable
backend and marker, and places satellite assemblies under `Lang/<culture>`.
It creates the staged `bin/x64/Release/DS4Windows` directory and ZIP. Do not
publish a partial build directory or manually repack selected files. See
[Translations](dev/translations.md) for resource-loading checks and
[satellite-resource probe](../utils/SatelliteResourceProbe/README.md) for packaged
resource checks.

Installer authoring and validation are documented in
[installer/README.md](../installer/README.md). Run the checks appropriate to
packaging/installer changes, including integrity, install/repair/uninstall and
prior-version upgrade verification. A successful local ZIP is not a substitute
for the exact-source release pipeline.

## Hosted builds and test evidence

CI tests branch revisions and proposed PR merges. When a branch has an open PR,
its downloadable package normally comes from the proposed merge, avoiding a
second package build for the same contribution. Branches without PRs retain
package builds. Use the PR run's package to test the proposed merged source;
check the run revision rather than assuming every artifact belongs to the branch
head. The [build/test audit](build-test-audit.md) records the policy and tradeoffs.

NuGet caching, removal of redundant restores and cancellation of superseded CI
runs reduce repeated work. Test reports and hang diagnostics are retained. The
release pipeline runs both suites against the exact source before packaging and
keeps translation and installer checks. Installer-stage timing diagnostics help
locate slow phases without removing validation. Do not use an obsolete run's
success as evidence for a newer revision.

## Measuring idle CPU

Compare the same controller, connection, profile, virtual output and enabled
audio routes. Allow startup to settle, then measure visible and minimised states
separately for at least 30–60 seconds. Record average CPU and the highest sample,
the sampling interval and logical processor count. With process CPU-time deltas,
divide by elapsed wall time and processor count to obtain whole-machine CPU
percentage rather than the percentage of one core.

UI inspectors and accessibility clients can add substantial work inside the
application by repeatedly querying its controls. Take an uninstrumented baseline
and repeat after disconnecting the inspection client. Do not disable the app's
accessibility providers or remove visual effects just to improve a benchmark.
Identify the busy threads before calling a cost rendering-related: a native
UI Automation worker can otherwise be mistaken for the WPF render thread.

Use per-thread CPU deltas to distinguish busy work from waits. A sampled
thread-time trace also includes blocked threads; its inclusive time is not, by
itself, proof of CPU consumption. Measure expensive status probes independently,
then verify the improvement in the running app and check that endpoint changes,
controller reconnects, audio and haptics still follow the same contracts.

## Code and evidence

| Location | Contents |
| --- | --- |
| `DS4Windows/DS4Forms` | WPF views and handlers |
| `DS4Windows/DS4Control` | Controller, mapping and settings services |
| `DS4WindowsTests` | Automated regression tests |
| `utils` | Packaging, validation and diagnostic tools |
| `installer` | Installer projects and scripts |
| `docs/protocols` | Runtime and transport contracts |
| `docs/validation` | Dated investigations and test records |

CI runs the full x64 suite and packaging/installer checks. Run focused tests
while developing, then the checks relevant to your change before proposing it.
Document opt-in hardware tests and skipped checks explicitly. Avoid rewriting
older evidence to make a newer result look like it was tested historically.

## Documentation changes

Keep README concise, user instructions in `docs`, and release history in
CHANGELOG.md. Update links after moves and remove redundant pointer files.
Preserve substantive historical records, third-party notices and contributor attribution.

The documentation site stages the repository Markdown and builds with the pinned
packages in [website/requirements.txt](../website/requirements.txt). To run the
same build and link checks as the Pages workflow, use Python 3.12 from the
repository root.

```powershell
python -m venv .pages/venv
.\.pages\venv\Scripts\python.exe -m pip install -r website/requirements.txt
.\.pages\venv\Scripts\python.exe website/prepare.py
.\.pages\venv\Scripts\zensical.exe build --clean
.\.pages\venv\Scripts\python.exe website/check.py
```

Edit the source pages in `docs/`. The generated site is written to
`.pages/site/`. When adding a technical record, link it from the
[protocol index](protocols/README.md) or [validation archive](validation/README.md).
