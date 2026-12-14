#!/usr/bin/env python3
"""WP23 R4 Batch B preimage-verified source patch applier.
Usage: python apply_patch.py --source <exact_batch_A_unzipped_dir> --patch <patch.zip>
All preimages are verified before any files are replaced; this is not a build tool.
"""
import argparse,hashlib,json,os,pathlib,tempfile,zipfile

def sha(b):return hashlib.sha256(b).hexdigest()
def safe(root,name):
    path=pathlib.PurePosixPath(name)
    if path.is_absolute() or '..' in path.parts or name.startswith('/') or '\\' in name:
        raise ValueError('unsafe path '+name)
    dest=root.joinpath(*path.parts)
    if not dest.resolve().is_relative_to(root.resolve()):raise ValueError('path escapes tree')
    return dest

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--source',required=True);parser.add_argument('--patch',required=True);a=parser.parse_args()
    root=pathlib.Path(a.source).resolve();assert root.is_dir(),root
    with zipfile.ZipFile(a.patch) as archive:
        manifest=json.loads(archive.read('manifest.json'));changes=manifest['modified']
        assert manifest['status']=='STATIC_SOURCE_CANDIDATE'
        seen=set();payload=[]
        for c in changes:
            name=c['path'];assert name not in seen,name;seen.add(name)
            dest=safe(root,name)
            if c['action']=='ADD':
                if dest.exists():raise RuntimeError('refuse overwrite of ADD '+name)
            elif c['action']=='REPLACE':
                if not dest.is_file():raise RuntimeError('missing baseline '+name)
                if sha(dest.read_bytes())!=c['base_sha256']:raise RuntimeError('baseline SHA mismatch '+name)
            else:raise RuntimeError('unrecognized patch operation')
            new=archive.read('payload/'+name)
            if sha(new)!=c['new_sha256']:raise RuntimeError('postimage SHA mismatch '+name)
            payload.append((dest,new,name))
    # All preimages and payloads are verified before the first write.
    for dest,new,name in payload:
        dest.parent.mkdir(parents=True,exist_ok=True)
        fd,tmp=tempfile.mkstemp(prefix='.wp23r4b-',dir=dest.parent)
        try:
            with os.fdopen(fd,'wb') as fp:fp.write(new)
            os.replace(tmp,dest)
        finally:
            if os.path.exists(tmp):os.unlink(tmp)
        if sha(dest.read_bytes())!=sha(new):raise RuntimeError('write verification mismatch '+name)
    print('WP-23 R4 Batch B PATCH PASS:',len(payload),'verified files updated')
if __name__=='__main__':main()
