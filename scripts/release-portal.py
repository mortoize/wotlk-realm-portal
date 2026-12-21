#!/usr/bin/env python3
"""Prepare, publish, and verify immutable RealmPortal releases. Requires Python3.11+, git, gh, Docker."""
import argparse
import json
import subprocess
import tempfile
from pathlib import Path
from release_support import (ROOT, clean_source, checked_main, version_info, validate_images,
                             verify_archive, verify_files, sha256, json_file, write_json, run)


def image_evidence(lock, revision, version, pull=True):
    evidence = {}
    tracked = run(['git', 'ls-tree', '-r', '--name-only', revision]).splitlines()
    roots = {'README.md', 'README.hu.md', 'LICENSE', 'CHANGELOG.md', 'THIRD-PARTY-NOTICES.md',
             'CONTRIBUTING.md', 'SECURITY.md', 'SUPPORT.md', 'VERSION', 'global.json', 'DESIGN.md', 'PRODUCT.md',
             'tools/client-media/README.md', 'tools/client-media/LICENSE'}
    files = [p for p in tracked if p in roots or p.startswith(('docs/', 'examples/', 'deploy/'))]
    for role, item in lock['images'].items():
        image = item['immutable']
        if pull:
            subprocess.run(['docker', 'pull', image], check=True)
        config = json.loads(run(['docker', 'image', 'inspect', image]))[0]
        labels = config['Config']['Labels']
        if (config['Id'] != item['image_id'] or labels.get('org.opencontainers.image.revision') != revision
                or labels.get('org.opencontainers.image.version') != version
                or labels.get('org.opencontainers.image.source') != 'https://github.com/mortoize/wotlk-realm-portal'
                or config.get('Os') != 'linux' or config.get('Architecture') != 'amd64'):
            raise ValueError('Published image source/version/config/platform mismatch: ' + role)
        container = run(['docker', 'create', '--network', 'none', '--entrypoint', '/bin/true', image])
        try:
            with tempfile.TemporaryDirectory(prefix='portal-image-docs-') as temp:
                target = Path(temp) / 'docs'
                subprocess.run(['docker', 'cp', container + ':/usr/share/doc/realmportal', str(target)], check=True)
                for name in files + ['IMAGE.md']:
                    source = 'docker/README.' + role + '.md' if name == 'IMAGE.md' else name
                    expected = subprocess.check_output(['git', 'show', revision + ':' + source], cwd=ROOT)
                    if (target / name).read_bytes() != expected:
                        raise ValueError('Embedded documentation differs: ' + role + '/' + name)
                evidence[role] = {'immutable': image, 'image_id': config['Id'], 'checked_document_files': len(files) + 1,
                                  'source_revision': revision, 'version': version}
        finally:
            subprocess.run(['docker', 'rm', container], check=True, stdout=subprocess.DEVNULL)
    return evidence


def verify_legacy(directory):
    """Read-only compatibility for the last published four-asset format. Never produces new legacy bundles."""
    version = '0.6.0-RC2'
    names = {f'RealmPortal-{version}-source.zip', f'RealmPortal-{version}-verification.json', 'portal.images.lock.json', 'SHA256SUMS.txt'}
    if {p.name for p in directory.iterdir()} != names:
        raise ValueError('Unsupported legacy release layout; expected the published RC2 asset inventory.')
    sums = {}
    for line in (directory / 'SHA256SUMS.txt').read_text(encoding='utf-8').splitlines():
        digest, name = line.split('  ', 1)
        if name in sums: raise ValueError('Duplicate legacy checksum entry.')
        sums[name] = digest
    if set(sums) != names - {'SHA256SUMS.txt'}: raise ValueError('Incomplete legacy checksum inventory.')
    verify_files(directory, sums)
    proof = json_file(directory / f'RealmPortal-{version}-verification.json')
    revision = proof['sourceCommit']
    policy = version_info(version)
    if (proof['version'] != version or proof['tag'] != policy['tag'] or proof['channel'] != policy['channel']
            or proof['prerelease'] is not True or proof['verification']['source'] != revision
            or proof['verification']['success'] is not True or proof['package']['source'] != revision
            or proof['package']['archiveSha256'] != sums[f'RealmPortal-{version}-source.zip']):
        raise ValueError('Legacy release identity mismatch.')
    lock = json_file(directory / 'portal.images.lock.json')
    validate_images(lock, revision, version)
    if proof['images'] != lock: raise ValueError('Legacy image lock mismatch.')
    verify_archive(directory / f'RealmPortal-{version}-source.zip', revision, version, legacy=True)
    return {'repository': 'mortoize/wotlk-realm-portal', 'source_commit': revision, **policy}


def verify_bundle(directory):
    if not (directory / 'manifest.json').exists():
        return verify_legacy(directory)
    manifest = json_file(directory / 'manifest.json')
    if manifest.get('schema') != 1:
        raise ValueError('Unsupported release manifest schema.')
    revision, version = manifest['source_commit'], manifest['version']
    policy = version_info(version)
    if manifest['tag'] != policy['tag'] or manifest['channel'] != policy['channel'] or manifest['prerelease'] != policy['prerelease']:
        raise ValueError('Release tag/channel mismatch.')
    names = {f'RealmPortal-{version}-source.zip', f'RealmPortal-{version}-verification.json', 'portal.images.lock.json'}
    if set(manifest['assets']) != names:
        raise ValueError('Unexpected release asset set.')
    verify_files(directory, manifest['assets'])
    expected_sums = manifest['assets'] | {'manifest.json': sha256(directory / 'manifest.json')}
    sums = {}
    for line in (directory / 'SHA256SUMS').read_text(encoding='utf-8').splitlines():
        digest, name = line.split('  ', 1)
        if name in sums:
            raise ValueError('Duplicate checksum entry.')
        sums[name] = digest
    if sums != expected_sums:
        raise ValueError('Checksum inventory differs from manifest.')
    verify_files(directory, sums)
    lock = json_file(directory / 'portal.images.lock.json')
    validate_images(lock, revision, version)
    if manifest['images'] != {k: v['immutable'] for k, v in lock['images'].items()}:
        raise ValueError('Manifest/image lock mismatch.')
    proof = json_file(directory / f'RealmPortal-{version}-verification.json')
    if proof.get('source_commit') != revision or proof.get('version') != version or proof.get('ci') != manifest['ci']:
        raise ValueError('Verification identity mismatch.')
    from release_support import validate_ci
    validate_ci(proof['ci'], revision)
    for role, item in lock['images'].items():
        observed = proof['images'][role]
        if (observed['immutable'] != item['immutable'] or observed['image_id'] != item['image_id']
                or observed['source_revision'] != revision or observed['version'] != version
                or observed['checked_document_files'] < 1):
            raise ValueError('Image documentation evidence mismatch.')
    verify_archive(directory / f'RealmPortal-{version}-source.zip', revision, version)
    expected = names | {'manifest.json', 'SHA256SUMS'}
    if {p.name for p in directory.iterdir()} != expected:
        raise ValueError('Bundle contains unexpected files.')
    return manifest


def prepare(args):
    revision, version = clean_source()
    ci = checked_main(args.repository, revision)
    info = version_info(version)
    lock = json_file(args.images)
    validate_images(lock, revision, version)
    # Check actual registry content and documentation before creating a release bundle.
    images = image_evidence(lock, revision, version)
    directory = args.directory.resolve()
    if directory.exists() and any(directory.iterdir()):
        raise ValueError('Use a new empty output directory; existing bundles are not replaced.')
    directory.mkdir(parents=True, exist_ok=True)
    archive = directory / f'RealmPortal-{version}-source.zip'
    subprocess.run(['git', 'archive', '--format=zip', '--prefix=RealmPortal-' + version + '/', '-o', str(archive), revision], cwd=ROOT, check=True)
    verify_archive(archive, revision, version)
    write_json(directory / 'portal.images.lock.json', lock)
    proof_name = f'RealmPortal-{version}-verification.json'
    write_json(directory / proof_name, {'schema': 1, 'source_commit': revision, 'version': version,
                                      'ci': ci, 'images': images, 'scope': 'Exact-commit CI, source ZIP and published image documentation; not live native/provider acceptance.'})
    assets = {name: sha256(directory / name) for name in (archive.name, proof_name, 'portal.images.lock.json')}
    write_json(directory / 'manifest.json', {'schema': 1, 'repository': args.repository, 'source_commit': revision,
                                           **info, 'ci': ci, 'images': {k: v['immutable'] for k, v in lock['images'].items()}, 'assets': assets})
    sums = assets | {'manifest.json': sha256(directory / 'manifest.json')}
    (directory / 'SHA256SUMS').write_text(''.join(f'{digest}  {name}\n' for name, digest in sorted(sums.items())), encoding='utf-8')
    verify_bundle(directory)
    print('Prepared and verified:', directory)


def publish(args):
    if not (args.directory / 'manifest.json').is_file():
        raise ValueError('Legacy bundles are read-only and cannot be published.')
    manifest = verify_bundle(args.directory)
    revision, version = clean_source()
    if manifest['source_commit'] != revision or manifest['version'] != version or manifest['repository'] != args.repository:
        raise ValueError('Publish checkout/repository differs from prepared bundle.')
    checked_main(args.repository, revision)
    notes = args.notes.read_text(encoding='utf-8')
    if len(notes.strip()) < 80:
        raise ValueError('Supply reviewed release notes based on .github/release-template.md.')
    # Any existing tag is rejected. An interrupted publication needs operator inspection, not overwrite.
    if run(['git', 'ls-remote', '--tags', 'origin', 'refs/tags/' + manifest['tag']]):
        raise ValueError('Tag already exists; inspect it. Never move a published tag or replace assets.')
    command = ['gh', 'release', 'create', manifest['tag'], '--repo', args.repository, '--target', revision,
               '--title', 'RealmPortal ' + version, '--notes-file', str(args.notes.resolve()),
               '--latest=false' if manifest['prerelease'] else '--latest']
    if manifest['prerelease']:
        command.append('--prerelease')
    command.extend(str(p.resolve()) for p in sorted(args.directory.iterdir()))
    subprocess.run(command, cwd=ROOT, check=True)
    verify_remote(args.repository, manifest['tag'])


def verify_remote(repository, tag):
    release = json.loads(run(['gh', 'api', f'repos/{repository}/releases/tags/{tag}']))
    assets = release['assets']
    with tempfile.TemporaryDirectory(prefix='portal-release-') as temp:
        directory = Path(temp)
        subprocess.run(['gh', 'release', 'download', tag, '--repo', repository, '--dir', temp], check=True)
        for item in assets:
            if Path(item['name']).name != item['name'] or item.get('digest') != 'sha256:' + sha256(directory / item['name']):
                raise ValueError('Downloaded asset differs from GitHub digest.')
        manifest = verify_bundle(directory)
        if (manifest['repository'] != repository or manifest['tag'] != tag
                or release['prerelease'] != manifest['prerelease'] or release['draft']):
            raise ValueError('Published release metadata mismatch.')
        refs = run(['git', 'ls-remote', '--tags', 'https://github.com/' + repository + '.git', 'refs/tags/' + tag, 'refs/tags/' + tag + '^{}']).splitlines()
        commits = {line.split()[1]: line.split()[0] for line in refs}
        resolved = commits.get('refs/tags/' + tag + '^{}', commits.get('refs/tags/' + tag))
        if resolved != manifest['source_commit']:
            raise ValueError('Public tag/source ZIP mismatch.')
        checked_main(repository, manifest['source_commit'])
    print('Verified actual public release assets and source:', tag)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', default='mortoize/wotlk-realm-portal')
    commands = parser.add_subparsers(dest='command', required=True)
    create = commands.add_parser('prepare')
    create.add_argument('--images', type=Path, default=ROOT / 'artifacts/portal.images.lock.json')
    create.add_argument('--directory', type=Path, required=True)
    pub = commands.add_parser('publish')
    pub.add_argument('--directory', type=Path, required=True)
    pub.add_argument('--notes', type=Path, required=True)
    verify = commands.add_parser('verify')
    verify.add_argument('--directory', type=Path)
    verify.add_argument('--tag')
    args = parser.parse_args()
    try:
        if args.command == 'prepare': prepare(args)
        elif args.command == 'publish': publish(args)
        elif bool(args.directory) == bool(args.tag): raise ValueError('Choose exactly one of --directory or --tag.')
        elif args.directory: verify_bundle(args.directory); print('Verified local bundle:', args.directory)
        else: verify_remote(args.repository, args.tag)
    except (ValueError, KeyError, OSError, subprocess.CalledProcessError) as error:
        raise SystemExit('Release check failed: ' + str(error))


if __name__ == '__main__':
    main()
