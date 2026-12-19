#!/usr/bin/env python3
"""Embed locally built launch SPIR-V, rejecting unfamiliar profiles and output.

Usage: open-launch-assets.py launch.vert.spv launch.frag.spv output.inc
"""
import hashlib
import struct
import sys
from pathlib import Path


# Bound to open-shacccg 26da8eb and the shader sources in shaders/open-launch.
# Only these locally built, reviewed GXP bytes are accepted from the writable cache.
PROFILES = (
    ("vert", 344, "c557e5903f53b2cdca3f3d30ae06dd89709dc588e03fe10b84925d67a600bf55", "54b088dc5590d962158c00406eebfefab011d479a21ce384f7505074aa3db320"),
    ("frag", 260, "1bb914b058c1cd6f1f6640a593b2f7fca771db3f68573c867c406ec049f8244f", "33b8f21cce319fb9178d08360a6c5f8d09cbfddf8f8a5bdf13cff880bfd7d2c4"),
)


def main():
    if len(sys.argv) != 4:
        raise SystemExit(__doc__)
    lines = ["// Generated; see tools/open-launch-assets.py."]
    for (stage, size, source, output), path in zip(PROFILES, sys.argv[1:3]):
        data = Path(path).read_bytes()
        if hashlib.sha256(data).hexdigest() != source:
            raise SystemExit(f"unexpected {stage} SPIR-V; use the documented compiler pins")
        words = struct.unpack(f"<{len(data)//4}I", data)
        lines.append(f"static const uint32_t {stage}_spv[] = {{")
        lines.extend("    " + ", ".join(f"0x{w:08x}" for w in words[j:j+8]) + "," for j in range(0, len(words), 8))
        lines += ["};", f"static const char {stage}_key[] = \"{output}\";", f"static constexpr size_t {stage}_size = {size};"]
        byte_list = ", ".join(f"0x{b:02x}" for b in bytes.fromhex(output))
        lines.append(f"static const unsigned char {stage}_sha[] = {{{byte_list}}};")
    Path(sys.argv[3]).write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    main()
