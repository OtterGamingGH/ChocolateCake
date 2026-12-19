#!/usr/bin/env python3
"""Texture triage fixtures, independent of the original game data or GPU."""
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import caketex as tex


def png(image):
    if not isinstance(image, Image.Image):
        image = Image.fromarray(image)
    buf = io.BytesIO()
    image.save(buf, format="PNG")
    return buf.getvalue()


def candidate(report, name):
    return next(c for c in report["candidates"] if c["format"] == name)


class CakeTexTest(unittest.TestCase):
    def test_exact_packed_rgba4444_round_trip(self):
        inp = np.array([[[255, 0, 170, 17], [9, 8, 24, 25]]], dtype=np.uint8)
        out, dec = tex.rgba4444(inp)
        self.assertEqual(out.hex(), "f0a11011")
        self.assertEqual(dec.tolist(), [[[255, 0, 170, 17], [17, 0, 17, 17]]])

    def test_flat_art_selects_smallest_supported_candidate(self):
        original = Image.new("RGBA", (16, 16), (255, 0, 0, 255))
        report = tex.analyze(png(original), usage="map-art", color_space="srgb", render_size=(8, 8))
        bc = candidate(report, "bc3")
        expected = "rgba4444" if bc["status"] == "unavailable" else "bc3"
        self.assertEqual(report["offline_recommendation"], expected)
        self.assertEqual(report["selection"], "keep_source")
        if expected == "bc3":
            self.assertEqual(bc["payload_bytes"], 256)
            self.assertEqual(len(bc["scores"]), 4)
            self.assertTrue(all(s["rmse"] == 0 for s in bc["scores"]))
        self.assertEqual(candidate(report, "pvrtc")["status"], "unavailable")

    def test_contour_and_alpha_errors_retain_original(self):
        # A soft alpha edge over light or dark backgrounds exposes precision loss.
        a = np.zeros((16, 16, 4), dtype=np.uint8)
        a[:, :8, :3] = 220
        a[:, :8, 3] = np.repeat([37, 91, 147, 195], 2)
        a[:, 8:, :3] = [230, 120, 25]
        a[:, 8:, 3] = np.repeat([8, 24, 42, 75], 2)
        report = tex.analyze(png(a), usage="ui", color_space="srgb")
        self.assertEqual(report["offline_recommendation"], "rgba8888")
        c = candidate(report, "rgba4444")
        self.assertEqual(c["status"], "rejected")
        self.assertTrue(any("edge_rmse_max" in s for s in c["failures"]))
        self.assertEqual({s["background"] for s in c["scores"]}, {"black", "white"})

    def test_hidden_rgb_is_not_visible_but_alpha_change_is(self):
        a = np.zeros((4, 4, 4), dtype=np.uint8)
        b = a.copy()
        b[..., :3] = 255
        invisible = tex.grade(a, b, "srgb", (2, 2), "linear")
        self.assertTrue(all(s["rmse"] == 0 and s["tile_ssim"] == 1 for s in invisible))
        b[1, 1, 3] = 128
        visible = tex.grade(a, b, "srgb", None, "nearest")
        self.assertTrue(any(s["edge_rmse"] > 0 for s in visible))
        self.assertTrue(any("alpha_max" in f for f in tex.failures(visible, tex.DEFAULT_LIMITS)))

    def test_exact_map_policy_preserves_original_indices(self):
        # Two IDs have identical displayed RGB. RGBA transcoding alone would
        # collapse those index semantics even though visual error is zero.
        image = Image.new("P", (4, 4))
        image.putpalette([255, 0, 0] * 256)
        image.putdata([0, 1] * 8)
        payload = png(image)
        for usage in tex.PROTECTED:
            report = tex.analyze(payload, usage=usage, color_space="linear")
            self.assertEqual(report["selection"], "keep_source")
            self.assertEqual(report["source"]["mode"], "P")
            self.assertEqual(report["source"]["sha256"], tex.hashlib.sha256(payload).hexdigest())
            self.assertFalse(report["candidates"])

    def test_mips_deliberately_unrated(self):
        image = Image.new("RGBA", (4, 4), (0, 255, 0, 255))
        report = tex.analyze(png(image), usage="photo", color_space="srgb", mipped=True)
        self.assertFalse(report["candidates"])
        self.assertIn("mip levels", report["reason"])
        report = tex.analyze(png(image), usage="photo", color_space="srgb", override="keep_source")
        self.assertFalse(report["candidates"])
        self.assertIn("override", report["reason"])

    def test_incomplete_bc3_blocks_rejected_deliberately(self):
        report = tex.analyze(png(Image.new("RGBA", (5, 6))), usage="effect", color_space="srgb")
        self.assertEqual(candidate(report, "bc3")["status"], "unavailable")
        self.assertEqual(candidate(report, "bc3")["reason"], "pilot requires complete 4x4 blocks")

    def test_cli_report_is_byte_deterministic(self):
        with tempfile.TemporaryDirectory() as work:
            source = Path(work) / "asset.png"
            source.write_bytes(png(Image.new("RGBA", (8, 8), (255, 0, 0, 255))))
            cmd = [sys.executable, str(ROOT / "tools/caketex.py"), str(source), "--usage", "effect",
                   "--color-space", "srgb", "--render-size", "4x4"]
            a, b = subprocess.check_output(cmd), subprocess.check_output(cmd)
            self.assertEqual(a, b)
            self.assertIn("offline_recommendation", json.loads(a))
            result = subprocess.run(cmd[:-1] + ["0x4"], capture_output=True)
            self.assertEqual(result.returncode, 2)
            self.assertIn(b"invalid render size", result.stderr)


if __name__ == "__main__":
    unittest.main()
