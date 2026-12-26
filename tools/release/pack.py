"""Packs a Smoker release zip from the built files, optionally with finished cigarette variants from export folders.

    python -I tools/release/pack.py --out Smoker-2.1.0.zip [--variants EXPORT_DIR ...]   (default: cigarettes/)

Build first: dotnet build Smoker.sln -c Release -p:SptRoot=<SPT> -p:DeployToSpt=false

Only runtime files go in, and the zip is checked before it is written:
  BepInEx/plugins/Smoker/Smoker.Client.dll, smoker.bundle, smoker_cigars.bundle, art/<variant>.*.png
  SPT_Runtime/user/mods/Smoker/Smoker.Server.dll, variants/<variant>.json
An export folder may hold only those two kinds of variant files; anything else in it (project files, tools, tests,
sources) stops the pack. A variant built for testing (its test offer on, or not exported 'for release') stops it
too, as does an art file no variant uses or a variant naming art that isn't there. No README or other documents, ever.
"""
import argparse
import json
import sys
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
CIGARETTES = REPO / "cigarettes"      # the custom cigarettes that ship: release exports, SPT layout
CLIENT = "BepInEx/plugins/Smoker"
SERVER = "SPT_Runtime/user/mods/Smoker"
VARIANTS = SERVER + "/variants"
ART = CLIENT + "/art"
BUILT = {
    CLIENT + "/Smoker.Client.dll": REPO / "src/Smoker.Client/bin/Release/netstandard2.1/Smoker.Client.dll",
    CLIENT + "/smoker.bundle": REPO / "unity/Build/smoker.bundle",
    CLIENT + "/smoker_cigars.bundle": REPO / "unity/Build/smoker_cigars.bundle",
    SERVER + "/Smoker.Server.dll": REPO / "src/Smoker.Server/bin/Release/net10.0/Smoker.Server.dll",
}
TOOLPARTS = b"Smoker.toolparts.bin"
ART_FIELDS = ("packTexture", "packNormal", "paperTexture", "filterTexture", "filterEndTexture", "tobaccoTexture",
              "cigarLeafTexture", "cigarTrimTexture", "cigarTrimNormal", "cigarBoxTexture", "cigarBoxNormal")


def fail(msg):
    sys.exit("Not packed: " + msg)


def variant_files(export: Path):
    """The export's files as {zip path: file}, refusing anything that isn't a variant file or its art."""
    files = {}
    for f in sorted(p for p in export.rglob("*") if p.is_file()):
        rel = f.relative_to(export).as_posix()
        top = rel.rsplit("/", 1)[0]
        name = f.name
        if top == VARIANTS and name.endswith(".json"):
            files[rel] = f
        elif top == ART and name.lower().endswith((".png", ".jpg", ".jpeg")):
            files[rel] = f
        else:
            fail(f"{export} holds {rel}, which is not a variant file or variant art (only {VARIANTS}/*.json and {ART}/*.png "
                 "belong in a release)")
    return files


def check_variants(files):
    art = {Path(p).name for p in files if p.startswith(ART + "/")}
    used = set()
    ids, items = set(), set()
    for rel, f in files.items():
        if not rel.startswith(VARIANTS + "/"):
            continue
        try:
            v = json.loads(f.read_text(encoding="utf-8"))
        except ValueError as e:
            fail(f"{rel} is not valid JSON ({e})")
        vid = v.get("id")
        if vid in ids:
            fail(f"variant id '{vid}' appears twice")
        ids.add(vid)
        for item in (v.get("itemId"),):
            if item and item.lower() in items:
                fail(f"item id {item} is used twice")
            if item:
                items.add(item.lower())
        if (v.get("dev") or {}).get("testOffer"):
            fail(f"{rel} has its test offer on: export it 'for release'")
        mode = (v.get("creator") or {}).get("mode")
        if mode is not None and mode != "release":
            fail(f"{rel} was exported for {mode}: export it 'for release'")
        for field in ART_FIELDS:
            name = (v.get("look") or {}).get(field)
            if name:
                if name not in art:
                    fail(f"{rel} names look.{field} '{name}', which isn't in the export")
                used.add(name)
    unused = art - used
    if unused:
        fail("art no variant uses: " + ", ".join(sorted(unused)))
    return len(ids)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--variants", nargs="*", default=None,
                    help="variant export folders (SPT layout); default: the repo's cigarettes/ (the custom cigarettes that ship)")
    a = ap.parse_args()

    entries = {}
    for rel, f in BUILT.items():
        if not f.is_file():
            fail(f"{f} is missing: build Smoker in Release first")
        entries[rel] = f
    # a client built without src/Smoker.Client/Generated/toolparts.bin (a worktree, a fresh clone) has no game parts: no pack in the
    # hands in game (CLAUDE.md). Its embedded resource's name is in the DLL's metadata.
    if TOOLPARTS not in BUILT[CLIENT + "/Smoker.Client.dll"].read_bytes():
        fail("the client DLL has no game tool parts (src/Smoker.Client/Generated/toolparts.bin was missing when it was built): "
             "build them with tools/art/gameart.py, then build the client again")
    if a.variants is None:
        a.variants = [str(CIGARETTES)] if CIGARETTES.is_dir() else []
    for export in a.variants:
        export = Path(export)
        if not export.is_dir():
            fail(f"{export} is not a folder")
        for rel, f in variant_files(export).items():
            if rel in entries:
                fail(f"{rel} comes from two places")
            entries[rel] = f
    count = check_variants(entries)

    allowed = set(BUILT)
    for rel in entries:
        ok = rel in allowed or (rel.startswith(VARIANTS + "/") and rel.endswith(".json")) or rel.startswith(ART + "/")
        doc = Path(rel).suffix.lower() in (".md", ".txt", ".pdb", ".exe") or "readme" in rel.lower()
        if not ok or doc:
            fail(f"{rel} is not a runtime file")

    out = Path(a.out)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        for rel in sorted(entries):
            z.write(entries[rel], rel)
    with zipfile.ZipFile(out) as z:
        names = z.namelist()
    print(f"{out}: {len(names)} files, {count} variant(s)")
    for n in names:
        print("  " + n)


if __name__ == "__main__":
    main()
