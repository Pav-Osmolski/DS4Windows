# Release process

New releases in this fork use numeric tags, starting with **5.0.14**. They
are normal GitHub releases with **Latest** selected and **Set as a
pre-release** cleared. The former `VIIPERRC4.x.x` names are historical.

For each release, advance all of these together:

- Release tag, package and informational version: `5.0.15`.
- Assembly, file, MSI product and installer bundle version: `5.0.15.0`.
- Installer: `DS4Windows_5.0.15.0_Setup_x64.exe`.
- Portable package: `DS4Windows_5.0.15_x64.zip`.

Every subsequent release increments the numeric version. Keep change lists
and upgrade notes in [CHANGELOG.md](../CHANGELOG.md); the README stays concise.
Use explicit Markdown links for every PR and issue reference in new changelog
entries (`[#123](https://github.com/Pav-Osmolski/DS4Windows/pull/123)`
for PRs, or `/issues/123` for issues). Check that these links work in the
entire rendered changelog before each release, including older entries and
its tagged copy. Verify each reference targets the correct repository and
uses `/pull/` for a PR or `/issues/` for an issue.

Always read and write Markdown and release-note files with an explicit UTF-8
encoding; never rely on the Windows default text encoding. Preserve existing
BOMs when editing files that use them. Run
`python utils/test-text-encoding.py --self-test` before release preparation,
and run it with the release-note file path before uploading notes. CI and the
draft release build reject invalid UTF-8 and common garbled punctuation/accent
sequences. The check reports problems without rewriting historical text.

Builds use the SDK in `global.json` and committed NuGet lock files. Main CI
runs both .NET suites and validates the final portable and installer packages.
The normal release workflow promotes those exact tested bytes without rebuilding.
For dependency or SDK changes, follow [dependency maintenance](dependency-maintenance.md#sdk-and-dependency-locks).

1. Commit the intended new numeric version before merging. Merge reviewed
   changes and wait for the `main` CI **checks** gate, package checks and
   installer lifecycle/upgrade checks to pass. Keep the CI run ID. Its
   **DS4Windows_Release_Candidate_...** artifact contains the final-version
   portable ZIP, installer and `CANDIDATE-BUILD.json`; retention is 30 days.
   Temporary artifact cleanup preserves this promotion window and the latest
   branch packages; see [Actions artifact retention](actions-artifact-retention.md).
2. Create a draft targeting that exact `main` commit. Use a three-part numeric
   tag such as `5.0.15` and the release title `DS4Windows 5.0.15`. Clear the
   prerelease flag and link the release body to the tagged `CHANGELOG.md`.
   Link each related issue/PR in the release notes, including upstream reports
   in their original repository. Verify the reporter's GitHub handle and thank
   them beside the relevant change. Check the title, links and credits against
   the previous release and source issues before publication.
   Credit follow-up suggestions in each release that implements them, even when
   the same reporter was thanked in an earlier release. Before publication,
   explicitly check each issue-driven change against its requester/reporter and
   confirm the thank-you appears in both the release body and changelog.
   In the GitHub release body, write credits as plain `@username` mentions so
   GitHub can recognize the contributor. In `CHANGELOG.md`, use profile links
   such as `[@username](https://github.com/username)` instead.
3. Run **.NET Release** from **main**, entering the draft tag, **mode: promote**,
   and the successful main **candidate_run_id**. The selected workflow commit,
   tag, candidate source commit and embedded versions must agree exactly.
   The workflow creates a missing tag only when the draft target matches the
   selected commit. It verifies the successful same-repository main run, every
   required test/installer gate, the exact run attempt, artifact digest and
   package hashes. It also verifies the installer and portable ZIP attestations
   against the main CI workflow and the selected source commit before uploading
   the original tested bytes,
   matching source archives, release-information ZIP, checksums and
   `RELEASE-BUILD.json` into the draft. Branch and PR artifacts are never eligible.
4. Test those downloads. Complete the [security and verification checklist](#security-and-verification)
   before publishing. For promotions you can start the scan as soon as you
   verify the main candidate, then compare it with the draft installer. Existing release assets are never overwritten.
5. Before publishing DS4Windows, confirm its bundled VIIPER version has a
   public release in [Pav-Osmolski/VIIPER](https://github.com/Pav-Osmolski/VIIPER/releases).
   Verify the tag commit and the SHA-256 hashes of the Windows x64 executable
   and corresponding-source ZIP against the bundled artifacts. When bundling
   a new VIIPER build, publish its tested VIIPER draft first and link that
   release from the DS4Windows release notes. Reuse the existing VIIPER release
   when the verified backend is already public.
   Refer to the bundled backend as **VIIPER (DS4Windows fork)** in the release
   notes and changelog. Give its version and link to the matching release in
   Pav-Osmolski/VIIPER. Users should use the backend included in their
   DS4Windows package.
6. Publish the tested DS4Windows draft with **Latest** selected. The publication
   workflow verifies the successful draft run, source identity and every recorded
   asset hash without rebuilding, then explicitly selects that release as Latest.

These numeric releases are currently **unsigned**. Latest describes the
GitHub release channel; it does not claim an Authenticode signature. The
maintainer has approved unsigned numeric releases for this fork while trusted
signing is investigated separately. Include the signing status in release
notes. Source, digest, dependency and installer validation remain mandatory.
Other release types retain the certificate, signer and timestamp checks.

To exercise attestations on a branch before enabling changes on main, dispatch
**CI Build** with **package: installer** and **test_attestations** enabled.
The job verifies both preview files and rejects altered copies. The release
workflow only accepts attestations tied to the selected main commit.

### Security and verification

Every release needs a completed VirusTotal scan of the official x64 installer.
This is a maintainer check in addition to CI. Use the following steps for both
promoted and rebuilt releases.

1. Compute the SHA-256 of `DS4Windows_<version>.0_Setup_x64.exe` with
   `Get-FileHash -Algorithm SHA256`. For promotions, use the installer from
   the verified main candidate. For rebuilds, download the draft installer first.
2. Look up the hash on [VirusTotal](https://www.virustotal.com/gui/home/search).
   If there is no completed report for these bytes, submit only the official
   installer via [File upload](https://www.virustotal.com/gui/home/upload).
   Submissions may be shared. Keep private logs, credentials and local profiles
   out of the upload. Wait for analysis to complete and review any detections
   before proceeding. A hash-based URL alone does not establish that a scan ran.
3. Check that the SHA-256 in the report matches the downloaded draft installer,
   `SHA256SUMS.txt` and `RELEASE-BUILD.json`. If the binary changes, repeat the
   scan check. Resolve any mismatch or unexplained detection before publication.
4. Include **🛡️ Security & verification** before **Downloads** in the release
   notes. Replace `VERSION` with the three-part tag and `HASH` with the
   installer SHA-256 in lowercase. Check the actual draft and reopen its report.
   Keep the signing disclosure. A scan is one piece of evidence and cannot
   guarantee that a file is safe.

```markdown
## 🛡️ Security & verification

This release was built in public GitHub Actions workflows, tested automatically and verified against its source commit before publication.

- [VirusTotal report](https://www.virustotal.com/gui/file/HASH) — Scan results for the official VERSION installer.
- [SHA-256 checksums](https://github.com/Pav-Osmolski/DS4Windows/releases/download/VERSION/SHA256SUMS.txt) — Check your downloads.
- [Source code](https://github.com/Pav-Osmolski/DS4Windows/tree/VERSION) — Inspect this release’s source.
- [Build verification records](https://github.com/Pav-Osmolski/DS4Windows/releases/download/VERSION/RELEASE-BUILD.json) — Check the source commit, build provenance and assets.
```

### Explicit rebuild fallback

If the candidate is missing or expired, run **CI Build** from the intended main
commit with **package: installer** to produce and validate a fresh candidate,
then promote that explicit run ID. There is no automatic search for a newer
artifact, another branch or an older attempt. If a documentation-only commit
becomes the intended release source, this manual main build is also required.

Alternatively select **mode: rebuild** in .NET Release. This deliberately runs
the full test/build/package path again, including installer layout, install,
repair, uninstall and both upgrade baselines. It is an explicit recovery path,
not the default. Existing assets are never overwritten in either mode.

Current packages keep the application DLL and both .NET sidecars under
`Runtime`. DS4Updater 2.0.10 added support for that layout and the previous
layout, including removal of obsolete files recorded in the portable ownership
manifest. Older DS4Windows releases can fetch the latest updater before an
update, so preserve both layouts when changing DS4Updater.

The schema-1 release receipt format remains compatible with DS4Updater 2.0.9.
Promoted releases additionally record the candidate CI run, attempt and artifact
ID. The receipt's `runId` identifies the successful release-preparation run;
`candidateRunId` identifies the original binary-producing main CI run.

### Branches, previews and required checks

- Branches without an open PR run the application test suite. When a matching
  same-repository PR is open, its proposed-merge validation replaces duplicate
  push tests. An API lookup failure retains branch tests.
- Ordinary PRs run tests. Installer, dependency, workflow and infrastructure
  changes also build and validate both packages before merging. An unknown
  changed-file set takes the full pre-merge package path.
- To get a preview, run **CI Build** on the desired branch with **package:
  portable** (default) or **installer**. This runs the full test gate first.
  WIP branches remain independent; syncing main into one requires fresh tests.
- Known documentation-only and issue-template-only changes run lightweight
  text, issue-form/chooser YAML and site validation, without Windows tests or
  installer builds. Changes in `.github/ISSUE_TEMPLATE/` qualify when they
  affect Markdown or YAML files directly in that directory. Mixed application,
  dependency or workflow changes retain their full
  gates. Manual runs still perform the requested full validation. The always-present
  **checks** job fails if any selected CI gate fails or is cancelled, and can
  be required by main's branch protection without waiting for skipped jobs.
- Main application/infrastructure changes build once with final numeric
  identities. CI publishes one candidate artifact rather than duplicate copies
  of its packages. Already-compressed package artifacts use no outer compression.
- Cancel superseded development runs within their own branch/event or PR.
  Release preparation/publication is serialized per release tag and is not
  cancelled by WIP activity. Documentation publication remains separate.

Both the legacy **RC4.5.5** baseline and numeric **5.0.43** baseline exercise
application-only MSI upgrade, repair, uninstall and preservation of test
profiles on disposable hosted Windows runners. Their installers and MSI
payloads have immutable hash pins. Update the numeric baseline deliberately
as releases progress; do not replace it with a moving `latest` URL. These
fixtures never install drivers or run on a developer's computer.

Packaging uses Python 3.12, matching the documentation workflow and the hosted
runner cache. The full application suite remains the release gate; optimising
duplicate work does not mean reducing test coverage.

The receipt remains schema 1 for compatibility with DS4Updater 2.0.9.
Historical named RC receipts remain verifiable. Numeric releases carry a
four-part Windows version and a three-part release marker, so existing fork
builds can move from the RC channel to a newer normal release.

The matching VIIPER corresponding-source ZIP is bundled offline and copied
byte-for-byte into release records. The workflow checks its pinned hash and
the public VIIPER tag commit. The backend release may stay in draft during
combined hardware testing. Publish it before the paired DS4Windows release.
See the [USB/IP upgrade guide](usbip-upgrade.md).

## Download files

Future releases upload seven assets: the installer, portable ZIP, matching
DS4Windows and VIIPER source ZIPs, `DS4Windows-<version>-RELEASE-INFO.zip`,
`SHA256SUMS.txt` and `RELEASE-BUILD.json`. GitHub also supplies its own automatic
source downloads; these are separate from the seven uploaded assets.

The release-information ZIP contains the licence, VIIPER licences, notices,
build notes, provenance and `SOURCE-REVISIONS.txt` previously uploaded separately.
The portable and installed distributions retain their existing bundled notices
and VIIPER source. Both matching source archives remain individually downloadable.
The build receipt records the information ZIP and each file inside it, and
publication checks their hashes and exact membership. Its schema remains 1;
the updater continues to use the standalone receipt and package digest.
Existing published releases retain their original assets and verification path.

Use this wording in release notes, without duplicating the asset links:

- **Most users:** download the `Setup_x64.exe` installer.
- **Portable use:** download the `_x64.zip` package.
- The remaining files contain source code, licensing information and verification records.

### Application attribution and licenses

Portable and installed packages must include COPYING, LICENSE.txt, NOTICE.txt,
AGPL-3.0.txt and DS5-BRIDGE-NOTICE.txt at their root. About displays both full
license texts and the DS5 Bridge modification notice offline. The information
ZIP additionally includes COPYING, NOTICE.txt, AGPL-3.0.txt and
DS5-BRIDGE-NOTICE.txt; its historical LICENSE.txt backend entry is retained.
Both promotion and rebuild copy the application notices from the tested
publish tree. Publication checks require all four new entries whenever any
is recorded; historical receipts retain their original notice membership.
Matching source archives include these notices and build scripts.
