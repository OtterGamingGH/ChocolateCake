#!/usr/bin/env python3
"""Compare bounded offline codec round trips with staged ChocolateCake assets.

Only reads the local stage. Encoded/decoded candidates live in a temporary
directory and are discarded. Reports do not authorize a runtime format switch.
"""
import argparse
import gzip
import hashlib
import io
import json
from pathlib import Path
import resource
import subprocess
import tempfile
import zlib

import numpy as np
from PIL import Image

from cakeaudio import read_pcm
from caketex import analyze

# Exact dimensions and roles are taken from the local Vita readers/exporters.
TEXTURES = (
    ("sce_sys/media/ocean.rgba", (512, 512), "map-art", "repeat"),
    ("sce_sys/media/sky.rgba", (512, 512), "map-art", "repeat"),
    ("sce_sys/media/cloud.rgba", (256, 256), "effect", "repeat"),
    ("sce_sys/frontend/title-logo.rgba", (384, 144), "ui", "clamp"),
    ("countries.id", (920, 365), "country-id", "clamp"),
)
AUDIO = ("menu_music.pcm", "standard_music.pcm", "cure_music.pcm",
         "dna.pcm", "infect.pcm", "evolve.pcm")
MAX_PCM_BYTES = 64 * 1024 * 1024
AUDIO_LIMITS = {"min_snr_db": 40.0, "max_peak_error": 1024,
                "max_window_peak_delta": 512, "max_seam_delta": 128}
# fixed encoder recipes; higher qualify only if the decoded PCM passes the gate.
CODECS = (
    ("flac", ("-c:a", "flac", "-compression_level", "5"), "flac"),
    ("vorbis-q6", ("-c:a", "libvorbis", "-q:a", "6"), "ogg"),
    ("vorbis-q10", ("-c:a", "libvorbis", "-q:a", "10"), "ogg"),
)


def zip_payload_bytes(raw):
    # The current data ZIP uses deflate level 4. Count compressed payload, not
    # local/central ZIP headers, to avoid promising raw install savings twice.
    encoder = zlib.compressobj(4, zlib.DEFLATED, -15)
    return sum(len(encoder.compress(raw[i:i+1048576]))
               for i in range(0,len(raw),1048576)) + len(encoder.flush())


def score_audio(source, decoded, *, strict=False):
    if source.ndim != 2 or not len(source) or source.shape[1] not in (1, 2):
        raise ValueError("expected nonempty mono/stereo PCM")
    if source.shape != decoded.shape:
        return {"passes": False, "failures": ["sample count or channel count differs"],
                "source_frames": len(source), "decoded_frames": len(decoded)}
    channels = source.shape[1]
    src_power = np.zeros(channels, dtype=np.float64)
    err_power = np.zeros(channels, dtype=np.float64)
    peak_error = np.zeros(channels, dtype=np.int32)
    peak_delta = np.zeros(channels, dtype=np.int32)
    # 1024-frame windows match the current mixer block length; lengths do not
    # interpolate or conceal codec delay. Work in bounded memory for music.
    window = 1024
    for start in range(0, len(source), 256 * window):
        a = source[start:start+256*window].astype(np.int32)
        b = decoded[start:start+256*window].astype(np.int32)
        err = a - b
        src_power += np.sum(a * a, axis=0, dtype=np.float64)
        err_power += np.sum(err.astype(np.float64) ** 2, axis=0)
        np.maximum(peak_error, np.abs(err).max(axis=0), out=peak_error)
        starts = np.arange(0, len(a), window)
        pa = np.maximum.reduceat(np.abs(a), starts, axis=0)
        pb = np.maximum.reduceat(np.abs(b), starts, axis=0)
        np.maximum(peak_delta, np.abs(pa-pb).max(axis=0), out=peak_delta)
    # Compare the signed step; an inverted seam is not equivalent to the original.
    sa = source[0].astype(np.int32)-source[-1].astype(np.int32)
    sb = decoded[0].astype(np.int32)-decoded[-1].astype(np.int32)
    seam_delta = np.abs(sa-sb)
    snr = [None if err == 0 else (10 * np.log10(sig/err) if sig else -300.0)
           for sig, err in zip(src_power, err_power)]
    added_clip = np.count_nonzero(((decoded == -32768) | (decoded == 32767))
                                  & (decoded != source), axis=0)
    failures = []
    exact = not np.any(peak_error)
    if strict and not exact:
        failures.append("exact PCM required")
    if any(v is not None and v < AUDIO_LIMITS["min_snr_db"] for v in snr):
        failures.append("channel SNR")
    for arr, limit in ((peak_error,"max_peak_error"),(peak_delta,"max_window_peak_delta"),
                       (seam_delta,"max_seam_delta")):
        if np.any(arr > AUDIO_LIMITS[limit]):
            failures.append(limit)
    if np.any(added_clip):
        failures.append("new full-scale samples")
    return {"passes": not failures, "exact": exact, "failures": failures,
            "source_frames": len(source), "decoded_frames": len(decoded),
            "snr_db": [None if v is None else round(float(v), 4) for v in snr],
            "rms_error": np.sqrt(err_power / len(source)).round(4).tolist(),
            "peak_error": peak_error.tolist(), "max_window_peak_delta": peak_delta.tolist(),
            "original_seam_step": sa.tolist(), "decoded_seam_step": sb.tolist(),
            "seam_delta": seam_delta.tolist(), "added_full_scale_samples": added_clip.tolist()}


def limited_ffmpeg(binary, args, expected_cap):
    # Both output paths are temporary regular files. RLIMIT_FSIZE enforces the
    # bound even if the decoder disagrees with the source frame count.
    def limits():
        resource.setrlimit(resource.RLIMIT_FSIZE, (expected_cap, expected_cap))
    subprocess.run([binary, "-hide_banner", "-loglevel", "error", "-nostdin",
                    "-protocol_whitelist", "file,pipe", *args],
                   stdout=subprocess.DEVNULL, stderr=subprocess.PIPE,
                   timeout=45, check=True, preexec_fn=limits)


def audio_report(path, ffmpeg):
    if not path.is_file() or path.stat().st_size > MAX_PCM_BYTES:
        raise ValueError(f"{path.name}: missing or too large")
    raw, src = read_pcm(path, 2)
    result = {"source": path.name, "source_sha256": hashlib.sha256(raw).hexdigest(),
              "channels": 2, "sample_rate": 48000, "source_bytes": len(raw),
              "source_zip_deflate_payload": zip_payload_bytes(raw),
              "runtime_selection": "pcm16", "codec_candidates": [],
              "loop_scope": "file boundary step only; no listening or mixer output asserted"}
    with tempfile.TemporaryDirectory() as work:
        for name, recipe, container in CODECS:
            if name=="vorbis-q10" and not path.stem.endswith("_music"):
                continue
            encoded = Path(work)/f"{name}.{container}"
            decoded = Path(work)/f"{name}.pcm"
            candidate = {"codec": name}
            result["codec_candidates"].append(candidate)
            try:
                limited_ffmpeg(ffmpeg, ["-f","s16le","-ar","48000","-ac","2",
                    "-i",str(path),"-vn",*recipe,"-f",container,str(encoded)], len(raw)+512*1024)
                candidate["encoded_bytes"] = encoded.stat().st_size
                # Allow at most one extra mixer block to diagnose padding;
                # it still fails the exact-frame gate.
                limited_ffmpeg(ffmpeg, ["-f",container,"-i",str(encoded),
                    "-vn","-f","s16le","-c:a","pcm_s16le","-ar","48000","-ac","2",str(decoded)],
                    len(raw)+4096)
                _, dst = read_pcm(decoded, 2)
                candidate.update(score_audio(src,dst,strict=(name=="flac" or not path.stem.endswith("_music"))))
            except (OSError, ValueError, subprocess.SubprocessError) as exc:
                candidate.update({"passes": False, "failures": [f"bounded codec round trip failed ({type(exc).__name__})"]})
    options = [(len(raw),"pcm16")]
    options.extend((c["encoded_bytes"],c["codec"]) for c in result["codec_candidates"] if c["passes"])
    n,name = min(options)
    result.update({"offline_candidate": name, "candidate_bytes": n,
                   "saved_extracted_bytes": len(raw)-n})
    return result


def texture_report(path, size, usage, wrap):
    depth = 1 if usage=="country-id" else 4
    count = size[0] * size[1] * depth
    if not path.is_file() or path.stat().st_size != count:
        raise ValueError(f"{path.name}: unexpected staged dimensions")
    pixels = path.read_bytes()
    blob = gzip.compress(pixels, compresslevel=6, mtime=0)
    with gzip.GzipFile(fileobj=io.BytesIO(blob)) as stream:
        if stream.read(count+1) != pixels:
            raise ValueError("lossless candidate failed byte-for-byte comparison")
    result = {"source": path.name, "usage": usage, "size": list(size), "source_bytes": count,
              "source_sha256": hashlib.sha256(pixels).hexdigest(), "runtime_selection": "keep_source",
              "source_zip_deflate_payload": zip_payload_bytes(pixels),
              "exact_storage_candidate": {"codec": "gzip-6", "bytes": len(blob), "same_decoded_bytes": True,
                                          "smaller_than_source": len(blob) < count}}
    if usage in ("ui","country-id"):
        result.update({"lossy_gpu_candidate":"keep_source","restriction":"preserve UI and selection data exactly"})
        return result
    stream = io.BytesIO()
    Image.frombytes("RGBA",size,pixels).save(stream,format="PNG")
    quality = analyze(stream.getvalue(),usage=usage,color_space="srgb",wrap=wrap,
                      render_size=(size[0]//2,size[1]//2))
    result["lossy_gpu_candidate"] = quality["offline_recommendation"]
    result["gpu_candidates"] = quality["candidates"]
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage", type=Path)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    audio_mode=parser.add_mutually_exclusive_group()
    audio_mode.add_argument("--skip-audio", action="store_true")
    audio_mode.add_argument("--all-audio", action="store_true",
                            help="compare every staged PCM instead of the six representative assets")
    args = parser.parse_args()
    stage = args.stage.resolve()
    try:
        version = None if args.skip_audio else subprocess.check_output(
            [args.ffmpeg, "-version"], text=True, timeout=5).splitlines()[0]
        media=stage/"sce_sys/media"
        inputs=sorted(media.glob("*.pcm")) if args.all_audio else [media/name for name in AUDIO]
        if args.all_audio and not inputs:
            raise ValueError("no staged PCM found")
        report = {"schema": 1, "scope": "offline experiments only; runtime and original assets unchanged",
                  "ffmpeg": version,"audio_limits": AUDIO_LIMITS,
                  "textures": [texture_report(stage/name,size,usage,wrap) for name,size,usage,wrap in TEXTURES],
                  "audio": [] if args.skip_audio else [audio_report(path,args.ffmpeg) for path in inputs]}
        print(json.dumps(report,indent=2,sort_keys=True,allow_nan=False))
    except (OSError,ValueError,subprocess.SubprocessError) as exc:
        parser.exit(2,f"CakeCodec: {exc}\n")


if __name__=="__main__":
    main()
