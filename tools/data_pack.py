"""Build the Evolved folder to extract directly under ux0:data/."""
import argparse
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

COOKED = ("bindings.tsv", "countries.id", "countries.txt", "level0.bin",
          "rear.rgba", "texts.bin", "texts.tsv")

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("stage", type=Path)
    p.add_argument("original_data", type=Path)
    p.add_argument("output", type=Path)
    p.add_argument("texture_output", type=Path)
    args = p.parse_args()
    if not (args.original_data / "globalgamemanagers").is_file():
        p.error("Expected the extracted PlagueIncEvolved_Data folder")
    options = dict(compression=ZIP_DEFLATED, compresslevel=4)
    with ZipFile(args.output, "w", **options) as pack, ZipFile(args.texture_output, "w", **options) as textures:
        for name in COOKED:
            pack.write(args.stage / name, "Evolved/" + name)
        for source in sorted(args.original_data.rglob("*")):
            if source.is_file():
                target = textures if source.relative_to(args.original_data).as_posix() == "sharedassets0.assets.resS" else pack
                target.write(source, "Evolved/PlagueIncEvolved_Data/" +
                           source.relative_to(args.original_data).as_posix())
