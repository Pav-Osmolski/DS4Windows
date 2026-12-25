# Repository instructions

## Releases

Before preparing, editing or publishing a release, read and follow
[the release process](docs/release-process.md).
When DS4Windows ships a new VIIPER build, publish the matching release in
Pav-Osmolski/VIIPER before publishing DS4Windows.

Verify issue authors and relevant follow-up commenters. Thank the requester or
reporter beside each related change in both the release notes and changelog.
Credit a follow-up suggestion again in the release that implements it; a credit
in an earlier release does not cover a later change. Check the actual draft body
before publishing.

In GitHub release notes, use plain `@username` mentions so GitHub can recognize
contributors. In `CHANGELOG.md`, link credits to the respective GitHub profiles,
for example `[@username](https://github.com/username)`. These formats are
intentionally different.

Before publishing each DS4Windows release, verify a completed VirusTotal scan
of the exact official x64 installer. Follow the [security and verification
checklist](docs/release-process.md#security-and-verification). Include the
matching report, SHA-256 checksums, tagged source and build verification records
in every release note. Never reuse another version's report.
