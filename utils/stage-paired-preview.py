"""Stage the pinned VIIPER in an isolated portable preview build checkout only."""
import hashlib
import json
import os
from pathlib import Path
import subprocess

VERSION = '0.1.25'
EXPECTED = 'D9BC4E2CBDD2B60FA135CC25CF7C8E9EE601E39D89493759027B53F9471DA3EA'
ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / '.paired-viiper'
EXTRAS = ROOT / 'extras'
PREFIX = f'VIIPER-{VERSION}'


def main():
    if (os.environ.get('GITHUB_EVENT_NAME') != 'workflow_dispatch'
            or os.environ.get('GITHUB_REPOSITORY') != 'Pav-Osmolski/DS4Windows'
            or os.environ.get('GITHUB_REF') != 'refs/heads/diagnostics/issue-164-paired'
            or os.environ.get('PAIRED_PREVIEW', '').lower() != 'true'):
        raise SystemExit('Only the manual paired portable preview may stage this backend.')

    def run(*args):
        return subprocess.run(args, cwd=SOURCE, check=True, text=True, stdout=subprocess.PIPE).stdout.strip()

    commit = run('git', 'rev-parse', 'HEAD')
    if commit != os.environ['PAIRED_COMMIT'] or run('git', 'status', '--porcelain'):
        raise SystemExit('The companion checkout must match the pinned commit exactly.')

    binary = EXTRAS / f'{PREFIX}-x64.exe'
    old_hash = hashlib.sha256(binary.read_bytes()).hexdigest().upper()
    manager = ROOT / 'DS4Windows/DS4Control/Viiper/ViiperSetupManager.cs'
    code = manager.read_bytes()
    old_commit = json.loads((EXTRAS / f'{PREFIX}-BUILD-INFO.json').read_text(encoding='utf-8-sig'))['SourceCommit']
    for old, new in [(old_commit, commit), (old_hash, EXPECTED)]:
        if code.count(old.encode()) != 1:
            raise SystemExit('The existing bundled backend does not match the application pins.')
        code = code.replace(old.encode(), new.encode())

    run('go', 'build', '-trimpath', '-mod=readonly', '-buildvcs=true',
        '-ldflags', f'-s -w -X main.Version=v{VERSION}', '-o', str(binary), './cmd/viiper')
    actual = hashlib.sha256(binary.read_bytes()).hexdigest().upper()
    if actual != EXPECTED:
        raise SystemExit(f'Unexpected VIIPER build digest {actual}')
    manager.write_bytes(code)
    binary.with_suffix('.exe.sha256').write_text(f'{actual} *{binary.name}\n', encoding='ascii')

    # These diagnostics do not change the dependencies or their notices.
    # Replace the release source archive and all release provenance in this build.
    run('git', 'archive', '--format=zip', '--prefix=VIIPER/', '-o',
        str(EXTRAS / f'{PREFIX}-SOURCE.zip'), commit)
    record = dict(Preview=True, SourceCommit=commit, Version=f'v{VERSION}',
                  DS4WindowsCommit=os.environ['GITHUB_SHA'], Go=run('go', 'version'),
                  Binary=dict(Name='viiper.exe', Size=binary.stat().st_size, Sha256=actual))
    (EXTRAS / f'{PREFIX}-BUILD-INFO.json').write_text(json.dumps(record, indent=2) + '\n', encoding='utf-8')
    note = (f'VIIPER {VERSION} diagnostic preview for DS4Windows PR #248\n'
            f'Source https://github.com/Pav-Osmolski/VIIPER/tree/{commit}\n'
            f'DS4Windows {record["DS4WindowsCommit"]}\n'
            f'Build {record["Go"]}, CGO_ENABLED=0\nSHA-256 {actual}\n')
    for suffix in ['BUILD-NOTES.txt', 'PROVENANCE.txt']:
        (EXTRAS / f'{PREFIX}-{suffix}').write_text(note, encoding='utf-8')
    print(note)


if __name__ == '__main__':
    main()
