"""Audit and translate locally owned DXBC shader containers to Vulkan SPIR-V.
This is a desktop intermediate stage only. SPIR-V is not a Vita GXP binary.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess

ASSETS = ("sharedassets0.assets", "globalgamemanagers.assets", "resources.assets", "level0")
KINDS = {0: "fragment", 1: "vertex", 2: "geometry", 3: "hull", 4: "domain", 5: "compute"}


def containers(segment):
    """Yield only bounded, non-overlapping chunks with parseable program tokens."""
    for match in re.finditer(b"DXBC", segment):
        p = match.start()
        if p + 32 > len(segment):
            continue
        version, length, count = struct.unpack_from("<III", segment, p + 20)
        table_end = 32 + 4 * count
        if version != 1 or not 1 <= count <= 64 or not table_end <= length <= len(segment) - p:
            continue
        ranges, program = [], None
        for offset in struct.unpack_from(f"<{count}I", segment, p + 32):
            if offset < table_end or offset & 3 or offset + 8 > length:
                break
            key, size = struct.unpack_from("<4sI", segment, p + offset)
            end = offset + 8 + size
            if end > length or any(offset < hi and lo < end for lo, hi in ranges):
                break
            ranges.append((offset, end))
            if key in (b"SHDR", b"SHEX"):
                if program is not None or size < 8 or size % 4:
                    break
                token, words = struct.unpack_from("<II", segment, p + offset + 8)
                if words * 4 != size:
                    break
                program = KINDS.get(token >> 16)
                if program is None:
                    break
        else:
            if program is not None:
                yield program, segment[p:p + length]


def inventory(data):
    import lz4.block
    import UnityPy
    for name in ASSETS:
        assets = UnityPy.load(str(data / name)).assets[0]
        for pid, row in assets.objects.items():
            if row.type.name != "Shader":
                continue
            shader = row.read()
            blob = bytes(shader.compressedBlob)
            for block, (offsets, sizes, raw_sizes) in enumerate(zip(
                    shader.offsets, shader.compressedLengths, shader.decompressedLengths)):
                for sub, (start, size, raw) in enumerate(zip(offsets, sizes, raw_sizes)):
                    if not size:
                        continue
                    if start < 0 or start + size > len(blob) or not 0 < raw <= 128 * 1024 * 1024:
                        raise ValueError(f"Unbounded serialized shader block: {name}:{pid}/{block}/{sub}")
                    payload = lz4.block.decompress(blob[start:start + size], uncompressed_size=raw)
                    if len(payload) != raw:
                        raise ValueError(f"Wrong decoded shader block size: {name}:{pid}/{block}/{sub}")
                    for kind, body in containers(payload):
                        yield shader.m_ParsedForm.m_Name, name, pid, block, sub, kind, body


def translate(data, output, pattern, compiler, validator):
    output.mkdir()
    programs = {}
    occurrences = []
    for shader, source, pid, block, sub, kind, body in inventory(data):
        if not pattern.search(shader):
            continue
        digest = hashlib.sha256(body).hexdigest()
        occurrences.append(dict(shader=shader, asset=source, id=pid, block=block, entry=sub,
                                stage=kind, dxbc_sha256=digest))
        programs[digest] = (kind, body)
    results = []
    for digest, (kind, body) in sorted(programs.items()):
        src = output / (digest + ".dxbc")
        out = output / (digest + ".spv")
        src.write_bytes(body)
        try:
            compile_result = subprocess.run(
                [compiler, "-x", "dxbc-tpf", "-b", "spirv-binary", "-o", str(out), str(src)],
                capture_output=True, text=True, timeout=30)
            ok = compile_result.returncode == 0 and out.is_file() and out.stat().st_size >= 20
            why = compile_result.stderr[-1800:] if not ok else ""
            if ok:
                result = subprocess.run([validator, "--target-env", "vulkan1.0", str(out)],
                                        capture_output=True, text=True, timeout=15)
                ok = result.returncode == 0
                why = result.stderr[-1800:] if not ok else ""
        except subprocess.TimeoutExpired:
            ok, why = False, "translation or validation timed out"
        if not ok and out.exists():
            out.rename(out.with_suffix(".rejected.spv"))
        results.append(dict(dxbc_sha256=digest, stage=kind, spirv_valid=ok, diagnostic=why,
                            spirv_sha256=hashlib.sha256(out.read_bytes()).hexdigest() if ok else None))
    (output / "report.json").write_text(json.dumps(dict(programs=results, occurrences=occurrences), indent=2))
    print(f"{len(occurrences)} matched {len(programs)} unique DXBC containers; "
          f"{sum(x['spirv_valid'] for x in results)} validated SPIR-V outputs. No GXP output.")
    return 0 if programs and all(x['spirv_valid'] for x in results) else 3


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("data", type=Path)
    cli.add_argument("output", type=Path)
    cli.add_argument("--shader", default=".", help="regular expression matching serialized shader names")
    cli.add_argument("--compiler", default="vkd3d-compiler")
    cli.add_argument("--validator", default="spirv-val")
    args = cli.parse_args()
    raise SystemExit(translate(args.data, args.output, re.compile(args.shader), args.compiler, args.validator))
