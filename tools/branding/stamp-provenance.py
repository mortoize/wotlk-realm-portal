"""Stamp original vector provenance into PNG metadata without changing pixel chunks."""
import struct
import zlib
from pathlib import Path
import sys

target = Path(sys.argv[1])
description = (target / 'provenance.txt').read_text(encoding='utf-8').strip().encode('utf-8')
for path in (target / 'logo-dark.png', target / 'logo-light.png'):
    data = path.read_bytes()
    if data[:8] != b'\x89PNG\r\n\x1a\n': raise SystemExit('Not a PNG: ' + str(path))
    output, offset = data[:8], 8
    payload = b'tEXt' + b'impeccable:prompt\0' + description
    metadata = struct.pack('>I', len(payload) - 4) + payload + struct.pack('>I', zlib.crc32(payload))
    while offset < len(data):
        size = struct.unpack('>I', data[offset:offset + 4])[0]
        chunk = data[offset:offset + size + 12]
        kind = chunk[4:8]
        if kind == b'IEND': output += metadata
        if not (kind == b'tEXt' and chunk[8:].startswith(b'impeccable:prompt\0')): output += chunk
        offset += size + 12
    path.write_bytes(output)
