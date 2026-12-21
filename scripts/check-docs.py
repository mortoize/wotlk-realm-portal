#!/usr/bin/env python3
"""Offline checks for shipping documentation, versions and original branding."""
import html
import json
import re
import struct
import subprocess
import unicodedata
from pathlib import Path
from urllib.parse import unquote, urlsplit

ROOT = Path(__file__).resolve().parents[1]


def prose(text):
    text = re.sub(r'^(`{3,}|~{3,}).*?^\1[^\n]*$', '', text, flags=re.M | re.S)
    return re.sub(r'`[^`\n]*`', '', text)


def anchors(text):
    seen, result = {}, set(re.findall(r'(?:id|name)=["\']([^"\']+)["\']', text))
    for heading in re.findall(r'^#{1,6}\s+(.+?)\s*#*\s*$', text, flags=re.M):
        heading = re.sub(r'\[([^]]+)\]\([^)]*\)', r'\1', heading)
        heading = html.unescape(re.sub(r'<[^>]+>', '', heading)).lower()
        slug = ''.join(c for c in heading if c in ' _-' or unicodedata.category(c)[0] in 'LN').replace(' ', '-')
        count = seen.get(slug, 0); seen[slug] = count + 1
        result.add(slug + ('-' + str(count) if count else ''))
    return result


def png_chunks(path):
    value = path.read_bytes()
    if value[:8] != b'\x89PNG\r\n\x1a\n': raise ValueError('Not a PNG: ' + str(path))
    offset = 8
    while offset < len(value):
        size = struct.unpack('>I', value[offset:offset + 4])[0]
        yield value[offset + 4:offset + 8], value[offset + 8:offset + 8 + size]
        offset += size + 12


def main():
    names = subprocess.check_output(['git', 'ls-files', '-z', '--cached', '--others', '--exclude-standard'], cwd=ROOT).decode().split('\0')
    files = sorted({ROOT / p for p in names if p.endswith('.md') and not p.startswith('.impeccable/')})
    problems, count = [], 0
    for path in files:
        body = prose(path.read_text(encoding='utf-8-sig'))
        urls = re.findall(r'\]\((<[^>]+>|[^)\s]+)(?:\s+"[^"]*")?\)', body)
        urls += re.findall(r'(?:href|src|srcset)=["\']([^"\']+)["\']', body)
        for raw in urls:
            url = urlsplit(html.unescape(raw.strip('<>')))
            if url.scheme or url.netloc: continue
            count += 1
            target = (path.parent / unquote(url.path)).resolve() if url.path else path
            if not target.is_relative_to(ROOT.resolve()) or not target.exists():
                problems.append(f'{path.relative_to(ROOT)}: missing relative target {raw}')
            elif url.fragment and target.suffix == '.md' and unquote(url.fragment) not in anchors(prose(target.read_text(encoding='utf-8-sig'))):
                problems.append(f'{path.relative_to(ROOT)}: missing anchor {raw}')
    version = (ROOT / 'VERSION').read_text().strip()
    package, lock = (json.loads((ROOT / p).read_text()) for p in ('package.json', 'package-lock.json'))
    if {version, package['version'], lock['version'], lock['packages']['']['version']} != {version}:
        problems.append('VERSION/package version mismatch')
    for theme in ('light', 'dark'):
        chunks = list(png_chunks(ROOT / f'docs/branding/logo-{theme}.png'))
        if struct.unpack('>II', chunks[0][1][:8]) != (1200, 300): problems.append('Wordmark must be 1200x300')
        if not any(t in (b'tEXt', b'iTXt') and b'RealmPortal' in v for t, v in chunks): problems.append('Missing PNG provenance: ' + theme)
        svg = (ROOT / f'docs/branding/logo-{theme}.svg').read_text()
        if '<text' in svg or '<image' in svg or '<path' not in svg: problems.append('Wordmark must be self-contained vector outlines')
    for name in ('README.md', 'README.hu.md'):
        body = (ROOT / name).read_text(encoding='utf-8')
        if '<picture>' not in body or 'prefers-color-scheme: dark' not in body or 'prefers-color-scheme: light' not in body:
            problems.append(name + ': missing theme-aware picture')
        for target in ('docs/INSTALLATION.md', 'docs/COMPATIBILITY.md', 'docs/TESTING.md', 'docs/RELEASING.md', 'SUPPORT.md', 'LICENSE'):
            if '](' + target + ')' not in body: problems.append(name + ': missing shared navigation ' + target)
    if problems:
        raise SystemExit('\n'.join(problems))
    print(f'Documentation OK: {len(files)} Markdown files, {count} relative links/anchors, versions and both branding exports.')


if __name__ == '__main__': main()
