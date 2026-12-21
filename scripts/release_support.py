"""Shared, fail-closed maintainer checks. No application or registry credentials are stored."""
import hashlib
import json
import re
import subprocess
from pathlib import Path, PurePosixPath
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
VERSION_RE = re.compile(r'(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-(RC|beta)([1-9]\d*))?')
SHA_RE = re.compile(r'[0-9a-f]{40}')
DIGEST_RE = re.compile(r'sha256:[0-9a-f]{64}')


def run(args, cwd=ROOT):
    return subprocess.check_output(args, cwd=cwd, text=True, encoding='utf-8').strip()


def version_info(version):
    match = VERSION_RE.fullmatch(version)
    if not match:
        raise ValueError('VERSION must be SemVer, optionally followed by -RCn or -betan.')
    return {'version': version, 'tag': 'v' + version,
            'channel': match[4] or 'stable', 'prerelease': bool(match[4])}


def publication_policy(version, tag, latest=False):
    info = version_info(version)
    if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,127}', tag):
        raise ValueError('Invalid Docker tag.')
    official = tag.startswith('v')
    if official and tag != info['tag']:
        raise ValueError('Official image tag must equal vVERSION.')
    if not official and not re.fullmatch(r'git-[0-9a-f]{12}', tag):
        raise ValueError('Candidate image tags must be git-SHA12; mutable aliases are not candidates.')
    if latest and (not official or info['prerelease']):
        raise ValueError('Only an official stable release may update latest.')
    return info | {'official': official}


def sha256(path):
    with Path(path).open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def json_file(path):
    return json.loads(Path(path).read_text(encoding='utf-8'))


def write_json(path, value):
    Path(path).write_text(json.dumps(value, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')


def clean_source(root=ROOT):
    if run(['git', 'status', '--porcelain'], root):
        raise ValueError('Commit the verified candidate first; working tree must be clean.')
    revision = run(['git', 'rev-parse', 'HEAD'], root)
    version = (root / 'VERSION').read_text(encoding='utf-8').strip()
    version_info(version)
    if json_file(root / 'package.json')['version'] != version or json_file(root / 'package-lock.json')['version'] != version or json_file(root / 'package-lock.json')['packages']['']['version'] != version:
        raise ValueError('VERSION and Node package versions disagree.')
    return revision, version


def validate_ci(value, revision):
    if (value.get('head_sha') != revision or value.get('head_branch') != 'main'
            or value.get('event') != 'push' or value.get('path') != '.github/workflows/ci.yml'
            or value.get('status') != 'completed' or value.get('conclusion') != 'success'):
        raise ValueError('A successful exact-commit main push CI run is required.')
    return {key: value[key] for key in ('id', 'run_attempt', 'html_url', 'head_sha', 'head_branch', 'event', 'path', 'status', 'conclusion')}


def checked_main(repository, revision, root=ROOT):
    """Fetch live evidence; a supplied local receipt cannot bypass this gate."""
    origin = run(['git', 'remote', 'get-url', 'origin'], root)
    origin_repo = re.sub(r'\.git$', '', re.sub(r'^(https://github.com/|git@github.com:)', '', origin))
    if repository != origin_repo:
        raise ValueError('Publish only to this checkout origin repository.')
    compare = json.loads(run(['gh', 'api', f'repos/{repository}/compare/{revision}...main'], root))
    if compare.get('status') not in ('identical', 'ahead') or compare.get('merge_base_commit', {}).get('sha') != revision:
        raise ValueError('Source commit is not integrated into origin main.')
    values = json.loads(run(['gh', 'api', '--method', 'GET', f'repos/{repository}/actions/workflows/ci.yml/runs', '-f', 'head_sha=' + revision, '-f', 'event=push', '-f', 'branch=main', '-f', 'per_page=100'], root))['workflow_runs']
    if not values:
        raise ValueError('No exact-commit main CI run found.')
    # A newer failed/in-progress attempt cannot be hidden behind an older success.
    newest = max(values, key=lambda x: (x['id'], x.get('run_attempt', 1)))
    return validate_ci(newest, revision)


def validate_images(lock, revision, version):
    if not SHA_RE.fullmatch(revision):
        raise ValueError('Image source must be a full Git SHA.')
    if lock.get('source_commit') != revision or lock.get('version') != version or lock.get('tag') != 'v' + version:
        raise ValueError('Image lock must identify this official source/version/tag.')
    if set(lock.get('images', {})) != {'web', 'functions'}:
        raise ValueError('Both image roles are required.')
    for role, item in lock['images'].items():
        digest, image_id = item.get('digest', ''), item.get('image_id', '')
        image = item.get('image', '')
        if (not DIGEST_RE.fullmatch(digest) or not DIGEST_RE.fullmatch(image_id)
                or not image.endswith('/ac-wotlk-portal-' + role + ':v' + version)
                or item.get('immutable') != image.rsplit(':', 1)[0] + '@' + digest):
            raise ValueError('Malformed or mismatched immutable image reference.')


def verify_archive(path, revision, version, legacy=False):
    prefix = 'RealmPortal-' + version + '/'
    with ZipFile(path) as archive:
        if archive.testzip() is not None or archive.comment.decode('ascii') != revision:
            raise ValueError('Source ZIP CRC or embedded git revision mismatch.')
        # ZipInfo.filename normalizes backslashes on Windows; inspect the original wire name.
        names = [entry.orig_filename for entry in archive.infolist()]
        if len(set(names)) != len(names):
            raise ValueError('Duplicate ZIP member.')
        for name in names:
            parts = PurePosixPath(name).parts
            if (not name.startswith(prefix) or '..' in parts or '\\' in name
                    or any(p in ('.git', 'artifacts', 'node_modules', 'bin', 'obj') for p in parts)
                    or name.startswith(prefix + 'media/client/')
                    or any(p in ('.env', 'security.key', 'owner-token') for p in parts)
                    or name.endswith(('.sql.gz', '.bak'))):
                raise ValueError('Unsafe/private source ZIP member: ' + name)
        if archive.read(prefix + 'VERSION').decode().strip() != version:
            raise ValueError('ZIP VERSION mismatch.')
        for name in ('package.json', 'package-lock.json'):
            package = json.loads(archive.read(prefix + name))
            if package['version'] != version or name == 'package-lock.json' and package['packages']['']['version'] != version:
                raise ValueError('ZIP package version mismatch.')
        required = ('README.md', 'README.hu.md', 'LICENSE') if legacy else ('README.md', 'README.hu.md', 'SUPPORT.md', 'docs/RELEASING.md', 'LICENSE')
        for name in required:
            if prefix + name not in names:
                raise ValueError('Missing source documentation: ' + name)


def verify_files(directory, hashes):
    for name, digest in hashes.items():
        if Path(name).name != name or not re.fullmatch(r'[0-9a-f]{64}', digest):
            raise ValueError('Unsafe asset name/hash.')
        if sha256(directory / name) != digest:
            raise ValueError('Asset SHA256 mismatch: ' + name)
