"""Read-only source identification. No binary numeric interpretation."""
import argparse, hashlib, json, mmap, re
from pathlib import Path

def inspect(directory):
    files = []
    for name in ("ArchiPHYSIK 26.4DD", "ArchiPHYSIK 26.4DIndx"):
        p = directory / name
        with p.open("rb") as f:
            digest = hashlib.file_digest(f, "sha256").hexdigest()
            f.seek(0)
            header = f.read(128)
            files.append(dict(name=name, bytes=p.stat().st_size, sha256=digest,
                              header_identity_candidate=header[20:36].hex()))
    markers = []
    with (directory / files[0]["name"]).open("rb") as f, mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as m:
        for label in ("ON H 5056-1:2025-10-15", "Validierung", "Heizwärmebedarf"):
            offsets = [x.start() for x in re.finditer(re.escape(label.encode("utf-16le")), m)]
            markers.append(dict(text=label, count=len(offsets), offsets=offsets))
    return dict(files=files, utf16le_markers=markers, admitted_numeric_records=0,
                status="SOURCE_IDENTIFIED_NUMERICAL_DECODING_OPEN")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    print(json.dumps(inspect(args.directory), ensure_ascii=False, indent=2))
