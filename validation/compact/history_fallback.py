"""Read an indexed historical activePath independently of the evolving working tree.
The immutable Git bootstrap freeze is content addressed; load it only on a mismatch.
No content is substituted without matching the historical byte count and SHA-256.
"""
import hashlib, pathlib, tarfile

class HistoricalActiveFiles:
    def __init__(self, root):
        self.root = pathlib.Path(root).resolve()
        self.blobs = None
        self.active = {}
    def _freeze(self):
        if self.blobs is None:
            self.blobs = {}
            archive = self.root / 'history/git-baseline.tar.xz'
            if not archive.is_file():
                return self.blobs
            with tarfile.open(archive, 'r|xz') as t:
                for member in t:
                    if not member.isfile() or member.name in self.blobs:
                        raise RuntimeError('Invalid Git history freeze member')
                    data = t.extractfile(member).read()
                    if hashlib.sha256(data).hexdigest() != member.name:
                        raise RuntimeError('Git history freeze hash mismatch: ' + member.name)
                    self.blobs[member.name] = data
        return self.blobs
    def read(self, row):
        name = row['activePath']; p = (self.root / name).resolve()
        if not p.is_relative_to(self.root) or pathlib.PurePosixPath(name).is_absolute():
            raise RuntimeError('Unsafe historical activePath: ' + name)
        if p not in self.active:
            data = p.read_bytes() if p.is_file() else None
            self.active[p] = (data, hashlib.sha256(data).hexdigest() if data is not None else None)
        data, digest = self.active[p]
        if digest != row['sha256'] or len(data) != row['bytes']:
            data = self._freeze().get(row['sha256'])
        if data is None or len(data) != row['bytes'] or hashlib.sha256(data).hexdigest() != row['sha256']:
            raise RuntimeError('Historical active content unavailable: ' + name)
        return data
