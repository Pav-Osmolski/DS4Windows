# DS4Windows standard installer

`build-installer.ps1` composes the standard x64 distribution as a WiX 5 Burn
bundle with a custom WPF interface. It contains the managed DS4Windows MSI,
the release's hash-pinned VIIPER backend, USB-IP 0.9.8.1, and optional
HidHide/FakerInput packages.
The VIIPER payload is accompanied by its generated dependency-license notice
and a validated provenance record containing the exact source commit and
SHA-256 used by this release.

The installer intentionally has no portable mode or destination selector. The
portable ZIP remains a separate CI artifact. The standard installer places
VIIPER under protected `%ProgramFiles%\DS4Windows\VIIPER`. The marked portable
ZIP instead starts its bundled, hash-verified broker when needed and does not
create or retarget installed startup tasks. A verified matching running copy
can be reused. Recovery identifies conflicting brokers by executable, process ID
and start time before stopping them; it never kills an unrelated port owner.
An access-denied stop leaves DS4Windows open with actionable guidance.
Installed startup tasks continue to target the verified installed broker;
portable repair stays in the portable folder.

From the repository root, follow [Publish and package](../docs/development.md#publish-and-package)
through the post-build step, then compose the installer from the staged app.
Use the same `$localPackageVersion` as the post-build step. The installer build
checks it against `DS4Windows.release` in the staged directory.

```powershell
[xml]$appProject = Get-Content -Raw .\DS4Windows\DS4WinWPF.csproj
$productVersion = $appProject.SelectSingleNode("/Project/PropertyGroup/AssemblyVersion").InnerText
.\installer\build-installer.ps1 `
  -PublishRoot .\bin\x64\Release\DS4Windows `
  -ProductVersion $productVersion `
  -BundleVersion $productVersion `
  -DisplayVersion $localPackageVersion `
  -SkipApplicationPublish
```

Installer logs are written by Burn and by the elevated helpers. Process
preflight diagnostics are stored in
`%ProgramData%\DS4Windows\Installer\setup-actions.log`; VIIPER, USB-IP, startup
task, and runtime verification is stored in
`%ProgramData%\DS4Windows\Installer\infrastructure-actions.log`. The in-app
repair host records failures that occur before its helper starts in
`%ProgramData%\DS4Windows\Installer\viiper-setup-host.log`.
One transaction ID is preserved across Burn, setup actions, the infrastructure
backend, and reboot resume so those logs can be correlated without timestamp
guesswork. For setup checks from the app, see [Controller/Driver Setup](../docs/user-guide.md#controllerdriver-setup).

Installer composition also runs a non-mutating startup-task simulation. It
schema-parses the exact-SID XML in memory, mocks registration and verification,
checks value escaping and the original two-name root-task allowlist, verifies
durable backup before installer-authorized replacement of reserved names,
and exercises partial-pair failure and Task Scheduler errors. These task-only
errors now warn and use verified direct launch instead of canceling setup.
Automatic logon startup may still need Repair. Runtime launch, uninstall and
failure containment retain strict task-content checks; no arbitrary task is
trusted just because its name matches. Backups are retained under the installer
log directory's `task-backups` folder.

Set `DS4W_SIGN_CERT_PATH` plus `DS4W_SIGN_CERT_PASSWORD`, or use
`DS4W_SIGN_CERT_THUMBPRINT` for a protected certificate-store identity. Set
`DS4W_SIGN_EXPECTED_THUMBPRINT` to the independently approved signer and,
optionally, set `DS4W_SIGN_TIMESTAMP_URL`. Signed release
builds pass `-RequireSigning`; they fail closed unless the first-party DS4Windows
application, setup hosts, MSI, and final EXE have that valid timestamped
signature. The bundled upstream VIIPER executable remains byte-identical and
unsigned; its fixed SHA-256 and complete source/build provenance are validated
instead. Signed GitHub release jobs require the `DS4W_SIGN_CERT_BASE64`,
`DS4W_SIGN_CERT_PASSWORD`, and `DS4W_SIGN_EXPECTED_THUMBPRINT` secrets.

This fork uses numeric release tags starting at `5.0.14`, published as
Latest with the prerelease flag cleared. These releases remain unsigned;
the workflow records that status explicitly and retains exact source,
package hash, pinned dependency and installer validation. Build the draft
first, test it, then publish the same bytes. See the
[current release process](../docs/release-process.md). Historical named RC
receipts remain verifiable. Other release types still require signing.

Signed Burn bundles use WiX's required two-part flow: detach and sign the
cached engine, reattach that engine to the original bundle, then sign the
whole bundle. Composition verifies the detached engine immediately after
signing it. After outer signing and before atomic publication, it extracts the
final attached container and checks the MSI, setup-actions host, and
bootstrapper hashes against their signed inputs.

The PowerShell infrastructure backend is the sole VIIPER/USB-IP mutation
engine. Burn and the in-app repair surface only validate, stage, elevate, and
report that same engine. HidHide and FakerInput are optional non-vital packages:
their failure is reported without rolling back a healthy DS4Windows + VIIPER
installation.

VIIPER's legacy Windows network installer is developer-only and fail-closed by
default. It cannot silently create a second LocalAppData/HKCU owner beside this
managed infrastructure transaction.

The transaction state machine, failure containment, pinned identities, reboot
boundary, and release gates are documented in
[`docs/INSTALLER_VALIDATION_STRATEGY.md`](../docs/INSTALLER_VALIDATION_STRATEGY.md).
