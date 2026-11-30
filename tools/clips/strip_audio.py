"""Takes every audio clip out of a Smoker bundle (the sounds ship in the DLL: tools/audio). strip_audio.py IN OUT"""
import sys

import UnityPy


def strip(env):
    """Removes the AudioClips, their container and preload entries and their sample data. How many were removed."""
    gone = 0
    for f in list(env.file.files.values()):
        if not hasattr(f, "objects"):
            continue
        ids = [i for i, o in f.objects.items() if o.type.name == "AudioClip"]
        if not ids:
            continue
        for o in list(f.objects.values()):
            if o.type.name != "AssetBundle":
                continue
            t = o.read_typetree()
            entries = []
            preload = []
            for name, info in t["m_Container"]:
                if info["asset"]["m_PathID"] in ids and info["asset"]["m_FileID"] == 0:
                    continue
                a, n = info["preloadIndex"], info["preloadSize"]
                kept = [p for p in t["m_PreloadTable"][a:a + n] if not (p["m_FileID"] == 0 and p["m_PathID"] in ids)]
                info["preloadIndex"], info["preloadSize"] = len(preload), len(kept)
                preload += kept
                entries.append((name, info))
            t["m_Container"], t["m_PreloadTable"] = entries, preload
            o.save_typetree(t)
        for i in ids:
            del f.objects[i]
            gone += 1
        f.mark_changed()
    if gone:
        for name in [n for n in env.file.files if n.endswith(".resource")]:
            del env.file.files[name]
        env.file.mark_changed()
    return gone


if __name__ == "__main__":
    env = UnityPy.load(sys.argv[1])
    print("removed", strip(env), "clip(s)")
    with open(sys.argv[2], "wb") as fh:
        fh.write(env.file.save(packer="lz4"))
