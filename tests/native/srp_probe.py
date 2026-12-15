"""Independent SRP6 client probe for a newly registered, disposable test account.

Checks actual authserver challenge/proof and realm listing, without entering a
world or copying client data. The test target has StrictVersionCheck=0; this
probe intentionally does not implement a game client's executable checksum.
"""
import hashlib
import hmac
import secrets
import socket
import struct


def game_auth_probe(account, password):
    def digest(*parts):
        return hashlib.sha1(b''.join(parts)).digest()

    def little(value):
        return int.from_bytes(value, 'little')

    with socket.create_connection(('172.20.6.4', 3724), timeout=8) as connection:
        def receive(length):
            data = b''
            while len(data) < length:
                part = connection.recv(length - len(data))
                if not part:
                    raise RuntimeError('Authserver closed the test connection')
                data += part
            return data

        user = account.upper().encode('ascii')
        challenge = struct.pack('<BBH4s3BH4s4s4sIIB', 0, 8, 30 + len(user), b'WoW\0', 3, 3, 5, 12340, b'68x\0', b'niW\0', b'SUne', 0, 0, len(user)) + user
        connection.sendall(challenge)
        if receive(3) != b'\x00\x00\x00':
            raise RuntimeError('Authserver rejected test account challenge')
        server_public = receive(32)
        generator = receive(receive(1)[0])
        modulus = receive(receive(1)[0])
        salt = receive(32)
        receive(16)  # executable-version challenge (strict checking disabled)
        if receive(1) != b'\0':
            raise RuntimeError('Probe test account unexpectedly requires a security token')
        n, g = little(modulus), little(generator)
        a = little(secrets.token_bytes(32))
        client_public = pow(g, a, n).to_bytes(32, 'little')
        x = little(digest(salt, digest(user + b':' + password.upper().encode('ascii'))))
        scrambling = little(digest(client_public, server_public))
        shared = pow((little(server_public) - 3 * pow(g, x, n)) % n, a + scrambling * x, n).to_bytes(32, 'little')
        offset = len(shared) - len(shared.lstrip(b'\0'))
        offset += offset & 1
        even, odd = digest(shared[offset::2]), digest(shared[offset + 1::2])
        key = bytes(v for pair in zip(even, odd) for v in pair)
        ng = bytes(a ^ b for a, b in zip(digest(modulus), digest(generator)))
        proof = digest(ng, digest(user), salt, client_public, server_public, key)
        connection.sendall(b'\x01' + client_public + proof + bytes(20) + b'\0\0')
        if receive(2) != b'\x01\x00':
            raise RuntimeError('Authserver rejected the portal-created SRP verifier')
        server_proof = receive(20)
        if not hmac.compare_digest(server_proof, digest(client_public, proof, key)):
            raise RuntimeError('Authserver session proof mismatch')
        receive(10)  # account flags, survey, login flags
        connection.sendall(b'\x10' + bytes(4))
        if receive(1) != b'\x10':
            raise RuntimeError('Missing realm list response')
        realm_list = receive(struct.unpack('<H', receive(2))[0])
        return {'authenticated': True, 'mutualProofVerified': True, 'realmCount': struct.unpack('<H', realm_list[4:6])[0], 'worldEntered': False}
