#!/usr/bin/env python3
"""Offline base-level texture triage; does not write or modify game data."""
import argparse
import hashlib
import io
import json
from pathlib import Path

import numpy as np
from PIL import Image, __version__ as pillow_version

PROTECTED = {"country-id", "data-mask", "font-atlas", "unknown"}
USAGES = ("photo", "map-art", "ui", "effect", *sorted(PROTECTED))
MAX_PIXELS = 4096 * 2048
DEFAULT_LIMITS = {
    "rmse_max": 0.015,
    "pixel_max": 0.095,
    "edge_rmse_max": 0.012,
    "alpha_max": 0.035,
    "wrap_edge_max": 0.06,
    "tile_ssim_min": 0.965,
}


def rgba4444(pixels):
    # Logical big-endian R:G:B:A nibble order, not a sceGxm layout.
    nibbles = (pixels.astype(np.uint16) + 8) // 17
    words = (nibbles[..., 0] << 12) | (nibbles[..., 1] << 8) | (nibbles[..., 2] << 4) | nibbles[..., 3]
    payload = words.astype(">u2").tobytes()
    words = np.frombuffer(payload, dtype=">u2").reshape(pixels.shape[:2])
    decoded = np.stack([(words >> shift) & 15 for shift in (12, 8, 4, 0)], axis=-1)
    return payload, (decoded * 17).astype(np.uint8)


def bc3(image):
    if image.width % 4 or image.height % 4:
        raise ValueError("pilot requires complete 4x4 blocks")
    stream = io.BytesIO()
    image.save(stream, format="DDS", pixel_format="DXT5")
    data = stream.getvalue()
    size = image.width // 4 * (image.height // 4) * 16
    if data[:4] != b"DDS " or data[84:88] != b"DXT5" or len(data) != 128 + size:
        raise ValueError("expected a single DXT5 base level")
    with Image.open(io.BytesIO(data)) as decoded:
        if decoded.size != image.size:
            raise ValueError("decoded base-level dimensions differ")
        return data[128:], np.asarray(decoded.convert("RGBA"))


def linear_table(color_space):
    x = np.arange(256, dtype=np.float32) / 255
    if color_space == "linear":
        return x
    return np.where(x < 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def resize_float(pixels, size, sampling):
    if size == pixels.shape[:2][::-1]:
        return pixels
    def channel(p):
        return np.asarray(Image.fromarray(p).resize(size, sampling))
    return channel(pixels) if pixels.ndim == 2 else np.stack(
        [channel(pixels[..., i]) for i in range(pixels.shape[2])], axis=-1
    )


def edge_mask(reference, alpha):
    mask = np.zeros(alpha.shape, dtype=bool)
    threshold = 2 / 255
    x = (np.max(np.abs(reference[:, 1:] - reference[:, :-1]), axis=-1) > 0.05) | (
        np.abs(alpha[:, 1:] - alpha[:, :-1]) > threshold
    )
    y = (np.max(np.abs(reference[1:] - reference[:-1]), axis=-1) > 0.05) | (
        np.abs(alpha[1:] - alpha[:-1]) > threshold
    )
    mask[:, :-1] |= x
    mask[:, 1:] |= x
    mask[:-1] |= y
    mask[1:] |= y
    return mask


def min_tile_ssim(reference, candidate):
    # Nonoverlapping 8x8 local SSIM tiles in linear color, scored per channel.
    h, w, c = reference.shape
    padding = ((0, (-h) % 8), (0, (-w) % 8), (0, 0))
    def tiles(x):
        return np.pad(x, padding, mode="edge").reshape((h + 7) // 8, 8, (w + 7) // 8, 8, c)
    a, b = tiles(reference), tiles(candidate)
    ma, mb = a.mean(axis=(1, 3)), b.mean(axis=(1, 3))
    va = np.maximum(0, (a * a).mean(axis=(1, 3)) - ma * ma)
    vb = np.maximum(0, (b * b).mean(axis=(1, 3)) - mb * mb)
    cov = (a * b).mean(axis=(1, 3)) - ma * mb
    ssim = ((2 * ma * mb + 0.0001) * (2 * cov + 0.0009)) / (
        (ma * ma + mb * mb + 0.0001) * (va + vb + 0.0009)
    )
    return float(np.clip(ssim.min(), -1, 1))


def grade(reference, candidate, color_space, render_size, filtering, *, wrap="clamp"):
    lut = linear_table(color_space)
    a, b = reference[..., 3].astype(np.float32) / 255, candidate[..., 3].astype(np.float32) / 255
    rgb_a = lut[reference[..., :3]] * a[..., None]
    rgb_b = lut[candidate[..., :3]] * b[..., None]
    base = reference.shape[:2][::-1]
    sizes = [base] + ([render_size] if render_size and render_size != base else [])
    filter_mode = Image.Resampling.NEAREST if filtering == "nearest" else Image.Resampling.BILINEAR
    scores = []
    for size in sizes:
        ar = resize_float(a, size, filter_mode)
        br = resize_float(b, size, filter_mode)
        for bg in (0, 1):
            left = resize_float(rgb_a + (1 - a[..., None]) * bg, size, filter_mode)
            right = resize_float(rgb_b + (1 - b[..., None]) * bg, size, filter_mode)
            edges = edge_mask(left, ar) | edge_mask(right, br)
            delta = left - right
            # Pixels on a transparent contour are counted even if RGB matches.
            edge_delta = delta[edges]
            # Change in the signed color jump on periodic boundaries. This
            # tests the seam, not a reconstruction of actual GPU filtering.
            wrap_delta = max(float(np.abs(delta[-1] - delta[0]).max()),
                             float(np.abs(delta[:, -1] - delta[:, 0]).max())) if wrap == "repeat" else 0
            scores.append({
                "size": list(size),
                "background": "white" if bg else "black",
                "rmse": float(np.sqrt(np.mean(delta ** 2))),
                "pixel_max": float(np.abs(delta).max()),
                "edge_rmse": float(np.sqrt(np.mean(edge_delta ** 2))) if edge_delta.size else 0,
                "alpha_max": float(np.abs(ar - br).max()),
                "wrap_edge_max": wrap_delta,
                "tile_ssim": min_tile_ssim(left, right),
            })
    return scores


def failures(scores, limits):
    for score in scores:
        for metric, threshold in limits.items():
            field, bound = metric.rsplit("_", 1)
            if bound == "max" and score[field if field in score else metric] > threshold:
                yield f"{score['background']} {score['size'][0]}x{score['size'][1]} {metric}"
            if bound == "min" and score[field] < threshold:
                yield f"{score['background']} {score['size'][0]}x{score['size'][1]} {metric}"


def analyze(data, *, usage, color_space, filtering="linear", wrap="clamp", mipped=False,
            render_size=None, override=None, atlas=None):
    if usage not in USAGES or color_space not in ("srgb", "linear"):
        raise ValueError("invalid semantic usage or color space")
    if filtering not in ("nearest", "linear") or wrap not in ("clamp", "repeat", "mirror"):
        raise ValueError("invalid sampling metadata")
    if override not in (None, "keep_source"):
        raise ValueError("only a keep_source override is supported")
    if render_size is not None and (len(render_size) != 2 or min(render_size) < 1
                                    or render_size[0] * render_size[1] > MAX_PIXELS):
        raise ValueError("invalid render size for bounded pilot")
    with Image.open(io.BytesIO(data)) as source:
        if source.width * source.height > MAX_PIXELS or getattr(source, "n_frames", 1) != 1:
            raise ValueError("pilot requires a single image of at most 8388608 pixels")
        report = {
            "schema": 1,
            "source": {
                "sha256": hashlib.sha256(data).hexdigest(),
                "container": source.format,
                "mode": source.mode,
                "width": source.width,
                "height": source.height,
            },
            "metadata": {
                "usage": usage, "color_space": color_space, "filter": filtering,
                "wrap": wrap, "mipped": mipped, "atlas": atlas,
                "render_size": render_size, "override": override,
            },
            "implementation": {"pillow": pillow_version, "numpy": np.__version__},
            "limits": DEFAULT_LIMITS,
            "scope": "offline base level only; no Vita swizzle, wrap simulation, upload or runtime selection",
            "selection": "keep_source",
            "candidates": [],
        }
        exclusions = []
        if usage in PROTECTED:
            exclusions.append("protected semantic usage; retain source bytes and channel/index semantics")
        if mipped:
            exclusions.append("mip levels and sampling not evaluated by the pilot")
        if override:
            exclusions.append("explicit keep_source override")
        if exclusions:
            source.verify()
            report["reason"] = "; ".join(exclusions)
            return report
        image = source.convert("RGBA")

    pixels = np.asarray(image)
    report["source"]["rgba8888_sha256"] = hashlib.sha256(pixels.tobytes()).hexdigest()
    report["source"]["has_transparency"] = bool(np.any(pixels[..., 3] != 255))
    raw = pixels.tobytes()
    report["candidates"].append({"format": "rgba8888", "status": "exact",
                                 "payload_bytes": len(raw), "payload_sha256": hashlib.sha256(raw).hexdigest()})
    for name in ("rgba4444", "bc3"):
        try:
            payload, decoded = rgba4444(pixels) if name == "rgba4444" else bc3(image)
        except (OSError, ValueError, NotImplementedError, TypeError) as error:
            report["candidates"].append({"format": name, "status": "unavailable", "reason": str(error)})
            continue
        scores = grade(pixels, decoded, color_space, render_size, filtering, wrap=wrap)
        reasons = list(failures(scores, DEFAULT_LIMITS))
        report["candidates"].append({
            "format": name,
            "status": "rejected" if reasons else "passes_offline",
            "payload_bytes": len(payload),
            "payload_sha256": hashlib.sha256(payload).hexdigest(),
            "scores": scores,
            "failures": reasons,
        })
    report["candidates"].append({"format": "pvrtc", "status": "unavailable",
                                 "reason": "no encoder/decoder and target layout verified by this pilot"})
    best = min((c for c in report["candidates"] if c["status"] in ("exact", "passes_offline")),
               key=lambda c: (c["payload_bytes"], c["format"]))
    report["offline_recommendation"] = best["format"]
    report["reason"] = "smallest passing logical payload; source stays in use pending target validation"
    return report


def render_dimensions(s):
    try:
        w, h = map(int, s.lower().split("x"))
    except ValueError as exc:
        raise argparse.ArgumentTypeError("expected WIDTHxHEIGHT") from exc
    return (w, h)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("image", type=Path)
    parser.add_argument("--usage", required=True, choices=USAGES)
    parser.add_argument("--color-space", required=True, choices=("srgb", "linear"))
    parser.add_argument("--filter", choices=("nearest", "linear"), default="linear")
    parser.add_argument("--wrap", choices=("clamp", "repeat", "mirror"), default="clamp")
    parser.add_argument("--mipped", action="store_true")
    parser.add_argument("--render-size", type=render_dimensions)
    parser.add_argument("--atlas", help="optional identifying name for an atlas")
    parser.add_argument("--override", choices=("keep_source",))
    args = parser.parse_args()
    try:
        report = analyze(args.image.read_bytes(), usage=args.usage, color_space=args.color_space,
                         filtering=args.filter, wrap=args.wrap, mipped=args.mipped,
                         render_size=args.render_size, override=args.override, atlas=args.atlas)
    except (OSError, ValueError, Image.DecompressionBombError) as exc:
        parser.exit(2, f"CakeTex: {exc}\n")
    print(json.dumps(report, indent=2, sort_keys=True, allow_nan=False))


if __name__ == "__main__":
    main()
