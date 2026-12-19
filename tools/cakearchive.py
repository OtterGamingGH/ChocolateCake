#!/usr/bin/env python3
"""Lossless transfer wrapper for a local ChocolateCake data ZIP (desktop only)."""
import argparse
from contextlib import contextmanager
import hashlib
import json
import lzma
import os
from pathlib import Path
import struct
import subprocess
import tempfile
import zipfile
import zlib

# Header: magic, exact ZIP byte count and SHA-256. Each following record:
# kind, source bytes, reconstructed ZIP bytes. FLAC/XZ records additionally
# carry the decoded asset byte count and hash of the reconstructed DEFLATE.
HEADER = struct.Struct("<8sQ32s")
RECORD = struct.Struct("<BQQ")
ASSET = struct.Struct("<Q32s")
MAGIC = b"CAKEARC1"
LITERAL, FLAC, XZ = range(3)
CHUNK = 1024 * 1024
MAX_ASSET = 64 * CHUNK
MAX_ZIP = 2 * 1024 * CHUNK
MAX_RECORDS = 8192
LEVEL = 4  # vita_package.py data ZIP
PREFIX = "Evolved/Content/"


def read_exact(reader, n):
    data = reader.read(n)
    if len(data) != n:
        raise ValueError("truncated archive or ZIP")
    return data


def transfer(reader, writer, n, hasher=None):
    while n:
        data = read_exact(reader, min(CHUNK, n))
        if writer is not None:
            writer.write(data)
        if hasher is not None:
            hasher.update(data)
        n -= len(data)


@contextmanager
def publish(path):
    # No partial result on failure, and never replace an existing ZIP/archive,
    # including via a symlink or name created during compression.
    if os.path.lexists(path):
        raise FileExistsError(path)
    with tempfile.NamedTemporaryFile(dir=path.parent, prefix=".cakearchive-", delete=False) as out:
        tmp = Path(out.name)
        try:
            yield out
            out.close()
            os.link(tmp, path)
        finally:
            tmp.unlink(missing_ok=True)


def raw_deflate(data):
    enc = zlib.compressobj(LEVEL, zlib.DEFLATED, -15)
    return enc.compress(data) + enc.flush()


def ffmpeg(binary, src, dst, limit, args):
    # Linux desktop only: bound the actual output file independently of metadata.
    import resource

    def cap_output():
        resource.setrlimit(resource.RLIMIT_FSIZE, (limit, limit))

    subprocess.run([binary, "-hide_banner", "-loglevel", "error", "-nostdin",
                    "-protocol_whitelist", "file,pipe", "-threads", "1",
                    *args[0], "-i", str(src), "-map", "0:a:0", "-map_metadata", "-1",
                    "-vn", *args[1], str(dst)], stdout=subprocess.DEVNULL,
                   stderr=subprocess.PIPE, timeout=60, check=True, preexec_fn=cap_output)


def flac(data, binary, decoded_size=None):
    pcm = ("-f", "s16le", "-ar", "48000", "-ac", "2")
    with tempfile.TemporaryDirectory() as work:
        source, target = Path(work) / "input", Path(work) / "output"
        source.write_bytes(data)
        if decoded_size is None:
            ffmpeg(binary, source, target, min(MAX_ASSET, len(data) + CHUNK),
                   (pcm, ("-c:a", "flac", "-compression_level", "5", "-f", "flac")))
        else:
            ffmpeg(binary, source, target, decoded_size,
                   (("-f", "flac", "-err_detect", "explode"), (*pcm, "-c:a", "pcm_s16le")))
        return target.read_bytes()


def decode(kind, payload, decoded_size, binary):
    if not 0 < decoded_size <= MAX_ASSET:
        raise ValueError("invalid decoded asset size")
    if kind == FLAC:
        if decoded_size % 4:
            raise ValueError("invalid stereo PCM byte count")
        data = flac(payload, binary, decoded_size)
    else:
        dec = lzma.LZMADecompressor(format=lzma.FORMAT_XZ, memlimit=32 * CHUNK)
        data = dec.decompress(payload, max_length=decoded_size + 1)
        if not dec.eof or dec.unused_data:
            raise ValueError("invalid or oversized XZ asset")
    if len(data) != decoded_size:
        raise ValueError("wrong decoded asset size")
    return data


def candidate_kind(info):
    name = info.filename
    if (not name.startswith(PREFIX) or info.compress_type != zipfile.ZIP_DEFLATED
            or info.flag_bits != 0 or not 0 < info.file_size <= MAX_ASSET
            or not ASSET.size < info.compress_size <= MAX_ASSET):
        return None
    if name.startswith(PREFIX + "media/") and name.endswith(".pcm") and info.file_size % 4 == 0:
        return FLAC
    if name.endswith((".rgba", ".id")) and not name.endswith("/pack.id"):
        return XZ
    return None


def zip_data_start(stream, info, zip_size):
    stream.seek(info.header_offset)
    fixed = read_exact(stream, 30)
    if fixed[:4] != b"PK\x03\x04":
        raise ValueError("invalid ZIP local file header")
    namesize, extrasize = struct.unpack_from("<HH", fixed, 26)
    pos = info.header_offset + 30 + namesize + extrasize
    if pos + info.compress_size > zip_size:
        raise ValueError("ZIP entry extends past file")
    return pos


def literal(source, out, length):
    if length:
        out.write(RECORD.pack(LITERAL, length, length))
        transfer(source, out, length)


def pack(source, output, binary):
    with source.open("rb") as stream, zipfile.ZipFile(stream) as archive:
        size = os.fstat(stream.fileno()).st_size
        if not 0 < size <= MAX_ZIP:
            raise ValueError("unsupported data ZIP size")
        infos = sorted(archive.infolist(), key=lambda i: i.header_offset)
        if len(infos) > (MAX_RECORDS - 1) // 2 or not any(
                i.filename == PREFIX + "pack.id" for i in infos):
            raise ValueError("expected a ChocolateCake Evolved data ZIP")
        stream.seek(0)
        digest = hashlib.sha256()
        transfer(stream, None, size, digest)
        count = {"flac_entries": 0, "xz_entries": 0, "flac_saved_bytes": 0, "xz_saved_bytes": 0}
        cursor = 0
        with publish(output) as out:
            out.write(HEADER.pack(MAGIC, size, digest.digest()))
            for info in infos:
                kind = candidate_kind(info)
                if kind is None:
                    continue
                pos = zip_data_start(stream, info, size)
                if pos < cursor:
                    raise ValueError("overlapping ZIP payloads")
                stream.seek(pos)
                raw = read_exact(stream, info.compress_size)
                data = archive.read(info)
                # Reconstruct the original ZIP bitstream, not a new semantically
                # equivalent ZIP. Unknown deflate recipes stay literal.
                if raw_deflate(data) != raw:
                    continue
                payload = flac(data, binary) if kind == FLAC else lzma.compress(data, preset=6)
                if len(payload) + ASSET.size >= len(raw):
                    continue
                if decode(kind, payload, len(data), binary) != data:
                    raise ValueError("lossless candidate failed byte-for-byte asset check")
                stream.seek(cursor)
                literal(stream, out, pos - cursor)
                out.write(RECORD.pack(kind, len(payload), len(raw)))
                out.write(ASSET.pack(len(data), hashlib.sha256(raw).digest()))
                out.write(payload)
                name = "flac" if kind == FLAC else "xz"
                count[name + "_entries"] += 1
                count[name + "_saved_bytes"] += len(raw) - len(payload) - ASSET.size
                cursor = pos + len(raw)
            stream.seek(cursor)
            literal(stream, out, size - cursor)
            if out.tell() >= size:
                raise ValueError("no net savings; keep the original ZIP")
    return {"original_zip_bytes": size, "archive_bytes": output.stat().st_size,
            "original_zip_sha256": digest.hexdigest(), **count}


def unpack(source, output, binary):
    with source.open("rb") as stream:
        magic, size, want = HEADER.unpack(read_exact(stream, HEADER.size))
        if magic != MAGIC or not 0 < size <= MAX_ZIP:
            raise ValueError("invalid archive header or ZIP size")
        n = os.fstat(stream.fileno()).st_size
        if not HEADER.size < n < size:
            raise ValueError("invalid archive size")
        digest = hashlib.sha256()
        written = 0
        count = 0
        with publish(output) as out:
            while written < size:
                count += 1
                if count > MAX_RECORDS:
                    raise ValueError("too many archive records")
                kind, stored, restored = RECORD.unpack(read_exact(stream, RECORD.size))
                if not 0 < restored <= size - written or not 0 < stored <= n - stream.tell():
                    raise ValueError("invalid archive record length")
                if kind == LITERAL and stored == restored:
                    transfer(stream, out, stored, digest)
                elif kind in (FLAC, XZ) and stored + ASSET.size < restored <= MAX_ASSET:
                    decoded_size, deflate_hash = ASSET.unpack(read_exact(stream, ASSET.size))
                    data = decode(kind, read_exact(stream, stored), decoded_size, binary)
                    raw = raw_deflate(data)
                    if len(raw) != restored or hashlib.sha256(raw).digest() != deflate_hash:
                        raise ValueError("ZIP payload mismatch; use the packer's Linux zlib build")
                    out.write(raw)
                    digest.update(raw)
                else:
                    raise ValueError("invalid archive record type or length")
                written += restored
            if stream.read(1) or digest.digest() != want:
                raise ValueError("unexpected archive data or restored ZIP SHA-256 mismatch")
    return {"restored_zip_bytes": written, "restored_zip_sha256": digest.hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("pack", "unpack"))
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    args = parser.parse_args()
    try:
        action = pack if args.command == "pack" else unpack
        print(json.dumps(action(args.input, args.output, args.ffmpeg), sort_keys=True))
    except (OSError, ValueError, zipfile.BadZipFile, lzma.LZMAError,
            subprocess.SubprocessError, zlib.error) as exc:
        parser.exit(2, f"CakeArchive: {exc}\n")


if __name__ == "__main__":
    main()
