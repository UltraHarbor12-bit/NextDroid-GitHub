"""Verify that every indexed audio cue decodes, using PyAV on a private copy."""
from pathlib import Path
import av, io, sys
index=Path(__file__).resolve().parents[1]/"android/audio.tsv"
seen=set()
with open(sys.argv[1],"rb") as cpk:
    for line in index.read_text().splitlines():
        path,start,length=line.split("\t")
        assert path not in seen and ".." not in path and not Path(path).is_absolute()
        cpk.seek(int(start))
        data=cpk.read(int(length))
        assert len(data)==int(length) and data.startswith(b"HCA")
        with av.open(io.BytesIO(data),format="hca") as source:
            assert sum(frame.samples for frame in source.decode(audio=0))>0,path
        seen.add(path)
assert len(seen)==4364
print(len(seen),"OK")
