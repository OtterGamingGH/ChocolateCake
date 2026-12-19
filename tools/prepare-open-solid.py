"""Generate disposable C input for the pinned, verified open solid shader."""
import argparse
from hashlib import sha256
from pathlib import Path

STAGES = (
    ("v", "vertex", 364, "4e6dd67f0d3fe92d91a9dda883c42f00224061e799f0f653722ffd9b392f8717"),
    ("f", "fragment", 232, "e4155230ec8093576dfadb11bca6eaf37ca33badfaefda096dcd4625327ecc3a"),
)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("gxp", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    rows = []
    for ext, stage, size, digest in STAGES:
        data = (args.gxp / f"solid.{ext}.gxp").read_bytes()
        if len(data) != size or sha256(data).hexdigest() != digest:
            parser.error(f"unexpected {stage} GXP; compile the documented exact variant first")
        rows.append(f"static const unsigned char solid_{stage}[] __attribute__((aligned(16)))={{")
        rows.extend(",".join(str(x) for x in data[i:i+16]) + "," for i in range(0, len(data), 16))
        rows.append("};")
    with args.output.open("x") as out:
        out.write("\n".join(rows) + "\n")

if __name__ == "__main__":
    main()
