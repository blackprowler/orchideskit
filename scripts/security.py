"""Run repository security checks from the root, without a CI service."""

import argparse
import os
from pathlib import Path
import subprocess
import sys


def checks_for(paths, full=False):
    checks = {'secrets'} if paths else set()
    for path in paths:
        name = path.lower()
        if name.startswith(('scripts/', '.semgrep', '.githooks/', '.gitleaks', '.zizmor')):
            full = True
        if name.startswith(('.github/workflows/', '.github/actions/')):
            checks.add('workflow')
        if name.endswith(('.csproj', '.props', '.targets', '.slnx', 'packages.lock.json',
                          'nuget.config', 'global.json', 'setup.sh', 'setup.ps1')):
            checks.update(('dependencies', 'code'))
        if name.endswith(('.cs', '.axaml', '.editorconfig', '.globalconfig', 'sonarlint.xml')):
            checks.add('code')
    if full:
        return {'secrets', 'history', 'dependencies', 'workflow', 'code'}
    return checks


def git_paths(*args):
    output = subprocess.check_output(['git', *args])
    return [os.fsdecode(p) for p in output.split(b'\0') if p]


def run(*args):
    subprocess.run(args, check=True)


def consume_build_receipt():
    run = os.environ.pop('ORCHIDESKIT_VERIFY_RUN', None)
    if not run or run != os.environ.get('ArtifactsPath'):
        return False
    directory = Path(run)
    if directory.parent != Path.cwd() / 'artifacts' or not directory.name.startswith('run.'):
        return False
    marker = directory / '.verified-build'
    try:
        # Reject links and junctions anywhere below the checkout.
        if marker.resolve(strict=True) != marker:
            return False
        marker.rmdir()
    except (OSError, RuntimeError):
        return False
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--base', help='compare working tree to this revision')
    parser.add_argument('--full', action='store_true', help='run every check, including Git history')
    args = parser.parse_args()
    # Consume before launching children, including when a scan must build anyway.
    verified = consume_build_receipt() and args.base is None
    base = 'HEAD' if args.base is None else args.base
    # Optional isolated installs. Never search the working directory itself.
    tools = Path('artifacts/security-tools').resolve()
    venv = tools / 'venv' / ('Scripts' if os.name == 'nt' else 'bin')
    for directory in (tools, venv):
        if directory.is_dir():
            os.environ['PATH'] += os.pathsep + str(directory)
    changed = git_paths('diff', '--name-only', '--no-renames', '-z', '--end-of-options', base, '--')
    changed += git_paths('ls-files', '-z', '--others', '--exclude-standard')
    checks = checks_for(changed, args.full)
    print('Security checks:', ', '.join(sorted(checks)) or 'no changes', flush=True)
    dotnet = './.dotnet/dotnet'
    if 'secrets' in checks:
        run('gitleaks', 'git', '--pre-commit', '--staged', '--redact')
        for path in changed:
            if Path(path).is_file() and not Path(path).is_symlink():
                run('gitleaks', 'dir', '--no-banner', '--log-level', 'warn', '--redact', '--', path)
    if 'history' in checks:
        run('gitleaks', 'git', '--redact', '--log-opts=--all')
    if 'workflow' in checks:
        run('zizmor', '--offline', '.github')
    if 'dependencies' in checks:
        run(dotnet, 'restore', '--locked-mode', '--force', '-warnaserror:NU1900,NU1905')
        locks = git_paths('ls-files', '-z', '--cached', '--others', '--exclude-standard',
                          '--', '*/packages.lock.json')
        if not locks:
            sys.exit('No NuGet lock files found.')
        run('osv-scanner', 'scan', 'source', *(f'--lockfile={p}' for p in locks))
    if 'code' in checks:
        if not verified or 'dependencies' in checks:
            run(dotnet, 'build', '--no-restore', '-warnaserror')
        run('semgrep', 'scan', '--config', '.semgrep', '--no-git-ignore', '--metrics=off',
            '--disable-version-check', '--error', '--strict', '--disable-nosem', 'src', 'tests')


if __name__ == '__main__':
    try:
        main()
    except (OSError, subprocess.CalledProcessError) as error:
        sys.exit(f'Security checks failed: {error}')
