"""Measure staged PCM and optionally compare an offline codec round trip.

ChocolateCake's current mixer uses 48 kHz stereo little-endian PCM. This
tool never changes inputs or claims that a codec is supported on Vita.
"""
import argparse
import hashlib
import json
from pathlib import Path
import numpy as np


def read_pcm(path, channels):
    data = path.read_bytes()
    if not data or len(data) % (channels * 2):
        raise ValueError(f"{path.name}: incomplete PCM frame")
    return data, np.frombuffer(data, dtype="<i2").reshape(-1, channels)


def metrics(samples):
    wide = samples.astype(np.int32)
    return {
        "frames": len(wide),
        "peak_by_channel": np.max(np.abs(wide), axis=0).tolist(),
        "clipped_samples_by_channel": np.count_nonzero((wide == -32768) | (wide == 32767), axis=0).tolist(),
        "rms_by_channel": np.sqrt(np.mean(np.square(wide, dtype=np.float64), axis=0)).round(3).tolist(),
        "whole_file_loop_step_by_channel": np.abs(wide[-1] - wide[0]).tolist(),
    }


def audit(path, channels=2, rate=48000, candidate=None):
    raw, src = read_pcm(path, channels)
    result = {"schema": 1, "scope": "offline PCM; no device/mixer/codec validation",
              "source": path.name, "sha256": hashlib.sha256(raw).hexdigest(),
              "channels": channels, "sample_rate": rate, "seconds": len(src) / rate,
              "loop_scope": "file boundary only; not original loop metadata", "pcm": metrics(src)}
    if candidate is not None:
        cand_raw, dec = read_pcm(candidate, channels)
        roundtrip = {"file": candidate.name, "sha256": hashlib.sha256(cand_raw).hexdigest(),
                     "pcm": metrics(dec), "sample_count_match": len(src) == len(dec)}
        if len(src) == len(dec):
            err = src.astype(np.int32) - dec
            roundtrip["aligned_peak_error_by_channel"] = np.max(np.abs(err), axis=0).tolist()
            roundtrip["aligned_rms_error_by_channel"] = np.sqrt(
                np.mean(np.square(err, dtype=np.float64), axis=0)).round(3).tolist()
        result["roundtrip"] = roundtrip
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pcm", type=Path)
    parser.add_argument("--roundtrip-pcm", type=Path)
    parser.add_argument("--rate", type=int, default=48000)
    parser.add_argument("--channels", type=int, choices=(1, 2), default=2)
    args = parser.parse_args()
    if args.rate <= 0:
        parser.error("--rate must be positive")
    try:
        result = audit(args.pcm, args.channels, args.rate, args.roundtrip_pcm)
    except (OSError, ValueError) as e:
        parser.exit(2, f"{e}\n")
    print(json.dumps(result, indent=2, sort_keys=True))


if __name__ == "__main__":
    main()
