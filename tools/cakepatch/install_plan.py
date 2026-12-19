"""Generate CakePatch's local plan from the canonical Vita packager."""
import json
from pathlib import Path
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import vita_package


def build_plan(stage, destination):
    stage = stage.resolve(strict=True)
    files = vita_package.content(stage)
    manifest = vita_package.manifest(files)
    entries = []
    for name, source in files.items():
        relative = source.relative_to(stage)
        if source.resolve(strict=True) != source:
            raise ValueError(f"stage contains a symbolic/redirected path: {relative}")
        entries.append({"name": name, "source": relative.as_posix()})
    payload = {
        "schema": 1,
        "manifest": manifest.decode("utf-8"),
        "marker": vita_package.pack_id(manifest).decode("ascii"),
        "entries": entries,
    }
    with destination.open("x", encoding="utf-8") as f:
        json.dump(payload, f, ensure_ascii=True, separators=(",", ":"))
        f.write("\n")


if __name__ == "__main__":
    build_plan(*map(Path, sys.argv[1:]))
