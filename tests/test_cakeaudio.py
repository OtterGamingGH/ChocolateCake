import sys
import tempfile
import unittest
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from cakeaudio import audit, read_pcm


class TestCakeAudio(unittest.TestCase):
    def test_exact_and_extreme_loop(self):
        with tempfile.TemporaryDirectory() as tmp:
            src = Path(tmp) / "fixture.pcm"
            np.array([[-32768, 0], [100, 4], [32767, 1]], dtype="<i2").tofile(src)
            report = audit(src, candidate=src)
            self.assertEqual(report["pcm"]["whole_file_loop_step_by_channel"], [65535, 1])
            self.assertEqual(report["pcm"]["clipped_samples_by_channel"], [2, 0])
            self.assertEqual(report["roundtrip"]["aligned_peak_error_by_channel"], [0, 0])

    def test_length_mismatch_is_not_scored(self):
        with tempfile.TemporaryDirectory() as tmp:
            src, dec = (Path(tmp) / name for name in ("source.pcm", "decoded.pcm"))
            src.write_bytes(b"\0" * 8)
            dec.write_bytes(b"\0" * 4)
            r = audit(src, candidate=dec)["roundtrip"]
            self.assertFalse(r["sample_count_match"])
            self.assertNotIn("aligned_rms_error_by_channel", r)

    def test_rejects_partial_frame(self):
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp) / "truncated.pcm"
            p.write_bytes(b"\1" * 5)
            with self.assertRaises(ValueError):
                read_pcm(p, 2)


if __name__ == "__main__":
    unittest.main()
