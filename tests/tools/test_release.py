import copy
import importlib.util
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
from zipfile import ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'scripts'))
import release_support as support
spec = importlib.util.spec_from_file_location('release_portal', ROOT / 'scripts/release-portal.py')
release = importlib.util.module_from_spec(spec); spec.loader.exec_module(release)
REVISION = 'a' * 40
VERSION = '1.2.3-RC1'


def ci():
    return dict(id=123, run_attempt=1, html_url='https://github.com/example/portal/actions/runs/123',
                head_sha=REVISION, head_branch='main', event='push', path='.github/workflows/ci.yml', status='completed', conclusion='success')


def images():
    value = dict(source_commit=REVISION, version=VERSION, tag='v' + VERSION, images={})
    for role, digit in [('web', 'b'), ('functions', 'c')]:
        image = 'registry.example/ac-wotlk-portal-' + role + ':v' + VERSION
        digest = 'sha256:' + digit * 64
        value['images'][role] = dict(image=image, digest=digest, image_id='sha256:' + 'd' * 64,
                                    immutable=image.rsplit(':', 1)[0] + '@' + digest)
    return value


def archive(path, extra=None):
    prefix = 'RealmPortal-' + VERSION + '/'
    files = {'VERSION': VERSION, 'package.json': json.dumps({'version': VERSION}), 'package-lock.json': json.dumps({'version': VERSION, 'packages': {'': {'version': VERSION}}}),
             'README.md': '# Portal', 'README.hu.md': '# Portál', 'SUPPORT.md': '# Support', 'docs/RELEASING.md': '# Releases', 'LICENSE': 'MIT'}
    files.update(extra or {})
    with ZipFile(path, 'w') as stream:
        stream.comment = REVISION.encode()
        for name, body in files.items():
            info = ZipInfo(); info.filename = prefix + name
            stream.writestr(info, body)


def bundle(directory):
    lock = images()
    source_name, proof_name = f'RealmPortal-{VERSION}-source.zip', f'RealmPortal-{VERSION}-verification.json'
    archive(directory / source_name)
    support.write_json(directory / 'portal.images.lock.json', lock)
    observed = {role: dict(immutable=x['immutable'], image_id=x['image_id'], checked_document_files=90,
                          source_revision=REVISION, version=VERSION) for role, x in lock['images'].items()}
    support.write_json(directory / proof_name, dict(source_commit=REVISION, version=VERSION, ci=ci(), images=observed))
    assets = {name: support.sha256(directory / name) for name in (source_name, proof_name, 'portal.images.lock.json')}
    manifest = dict(schema=1, repository='example/portal', source_commit=REVISION, **support.version_info(VERSION),
                    ci=ci(), images={role: x['immutable'] for role, x in lock['images'].items()}, assets=assets)
    support.write_json(directory / 'manifest.json', manifest)
    checksums(directory, manifest)
    return manifest


def checksums(directory, manifest):
    sums = manifest['assets'] | {'manifest.json': support.sha256(directory / 'manifest.json')}
    (directory / 'SHA256SUMS').write_text(''.join(f'{v}  {k}\n' for k, v in sorted(sums.items())))


class PublicationGuards(unittest.TestCase):
    def test_stable_and_numbered_prereleases(self):
        for version, pre in [('1.2.3', False), ('0.6.0-RC2', True), ('1.0.0-beta12', True)]:
            self.assertEqual(pre, support.version_info(version)['prerelease'])

    def test_ambiguous_or_unnumbered_versions_rejected(self):
        for version in ['01.2.3', '1.2', '1.2.3-RC', '1.2.3-RC0', '1.2.3-RC01', '1.2.3-stable', '1.2.3-beta', '1.2.3+local']:
            with self.subTest(version=version), self.assertRaises(ValueError): support.version_info(version)

    def test_rc_beta_and_candidate_cannot_be_latest(self):
        for version, tag in [(VERSION, 'v' + VERSION), ('1.2.3-beta1', 'v1.2.3-beta1'), ('1.2.3', 'git-aaaaaaaaaaaa')]:
            with self.subTest(tag=tag), self.assertRaises(ValueError): support.publication_policy(version, tag, latest=True)
        self.assertTrue(support.publication_policy('1.2.3', 'v1.2.3', latest=True)['official'])

    def test_official_tag_must_match_version(self):
        with self.assertRaises(ValueError): support.publication_policy(VERSION, 'v0.2.0-RC1')

    def test_candidate_remains_explicit(self):
        self.assertFalse(support.publication_policy(VERSION, 'git-aaaaaaaaaaaa')['official'])

    def test_latest_cannot_be_smuggled_as_the_tag(self):
        for tag in ['latest', 'stable', 'RC1', 'foundations-aaaaaaaaaaaa']:
            with self.subTest(tag=tag), self.assertRaises(ValueError): support.publication_policy(VERSION, tag)

    def test_ci_is_exact_main_push_workflow_success(self):
        self.assertEqual(123, support.validate_ci(ci(), REVISION)['id'])
        for key, bad in [('head_sha', 'e' * 40), ('head_branch', 'feature/test'), ('event', 'pull_request'), ('path', 'other.yml'), ('status', 'in_progress'), ('conclusion', 'skipped')]:
            with self.subTest(key=key), self.assertRaises(ValueError): support.validate_ci(ci() | {key: bad}, REVISION)

    def test_new_failed_run_cannot_hide_behind_old_success(self):
        values = [ci(), ci() | {'id': 124, 'conclusion': 'failure'}]
        compare = {'status': 'ahead', 'merge_base_commit': {'sha': REVISION}}
        with patch.object(support, 'run', side_effect=['https://github.com/example/portal.git', json.dumps(compare), json.dumps({'workflow_runs': values})]):
            with self.assertRaises(ValueError): support.checked_main('example/portal', REVISION)

    def test_unintegrated_commit_and_wrong_origin_refused(self):
        with patch.object(support, 'run', return_value='https://github.com/other/portal.git'):
            with self.assertRaises(ValueError): support.checked_main('example/portal', REVISION)
        with patch.object(support, 'run', side_effect=['https://github.com/example/portal.git', json.dumps({'status': 'diverged'})]):
            with self.assertRaises(ValueError): support.checked_main('example/portal', REVISION)

    def test_both_images_and_exact_source_are_mandatory(self):
        support.validate_images(images(), REVISION, VERSION)
        bad = images(); del bad['images']['functions']
        with self.assertRaises(ValueError): support.validate_images(bad, REVISION, VERSION)
        with self.assertRaises(ValueError): support.validate_images(images(), 'e' * 40, VERSION)

    def test_image_digest_cannot_be_swapped(self):
        bad = images(); bad['images']['web']['immutable'] += '0'
        with self.assertRaises(ValueError): support.validate_images(bad, REVISION, VERSION)


class PackageVerification(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(); self.addCleanup(self.temp.cleanup)
        self.directory = Path(self.temp.name)
        self.manifest = bundle(self.directory)

    def test_valid_five_asset_bundle(self):
        self.assertEqual(REVISION, release.verify_bundle(self.directory)['source_commit'])

    def test_download_tampering_is_rejected(self):
        (self.directory / 'portal.images.lock.json').write_text('{}')
        with self.assertRaisesRegex(ValueError, 'SHA256'): release.verify_bundle(self.directory)

    def test_incomplete_or_duplicate_checksum_inventory_is_rejected(self):
        path = self.directory / 'SHA256SUMS'
        path.write_text(path.read_text() + path.read_text().splitlines()[0] + '\n')
        with self.assertRaisesRegex(ValueError, 'Duplicate'): release.verify_bundle(self.directory)

    def test_extra_asset_cannot_be_silently_published(self):
        (self.directory / 'secret.txt').write_text('fixture')
        with self.assertRaisesRegex(ValueError, 'unexpected'): release.verify_bundle(self.directory)

    def test_traversal_hash_path_rejected(self):
        with self.assertRaisesRegex(ValueError, 'Unsafe'): support.verify_files(self.directory, {'../outside': 'a' * 64})

    def test_checksum_repair_does_not_hide_wrong_channel(self):
        self.manifest['prerelease'] = False
        support.write_json(self.directory / 'manifest.json', self.manifest)
        checksums(self.directory, self.manifest)
        with self.assertRaisesRegex(ValueError, 'channel'): release.verify_bundle(self.directory)

    def test_private_or_unsafe_archive_paths_rejected(self):
        for name in ['../outside.txt', '.env', 'media/client/icon.png', 'artifacts/private.json', 'config\\secret']:
            with self.subTest(name=name):
                path = self.directory / 'probe.zip'; archive(path, {name: 'fixture'})
                with self.assertRaisesRegex(ValueError, 'Unsafe'): support.verify_archive(path, REVISION, VERSION)

    def test_source_commit_comment_is_required(self):
        path = self.directory / f'RealmPortal-{VERSION}-source.zip'
        with ZipFile(path, 'a') as stream: stream.comment = ('e' * 40).encode()
        with self.assertRaisesRegex(ValueError, 'revision'): support.verify_archive(path, REVISION, VERSION)

    def test_source_version_is_required(self):
        path = self.directory / 'probe.zip'; archive(path, {'VERSION': '9.9.9'})
        with self.assertRaisesRegex(ValueError, 'VERSION'): support.verify_archive(path, REVISION, VERSION)

    def test_nested_lock_version_is_checked(self):
        path = self.directory / 'probe.zip'
        archive(path, {'package-lock.json': json.dumps({'version': VERSION, 'packages': {'': {'version': '9.9.9'}}})})
        with self.assertRaisesRegex(ValueError, 'package version'): support.verify_archive(path, REVISION, VERSION)


if __name__ == '__main__': unittest.main()
