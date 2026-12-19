from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

TOOL = Path(__file__).resolve().parents[1] / "tools/dn2cpp_status.py"
METRICS = {
    "schemaVersion": 1, "runStatus": "completed", "successfulBodyCount": 100,
    "recordedGapCount": 0, "discoveryStatus": "no-reported-failure",
    "bodyPassStatus": "finished", "symbolAuditStatus": "executed",
}
GAP = "compile\tSteamworks\tExample\tError\tUnmapped\texample\temission\n"


class MeasureStatusTests(unittest.TestCase):
    def check(self, code, metrics=METRICS, gaps="", legacy=None):
        with tempfile.TemporaryDirectory() as directory:
            p = Path(directory)
            if metrics is not None:
                (p / "s0-measure.tsv").write_text(
                    "".join(f"{key}\t{value}\n" for key, value in metrics.items()))
            (p / "s0-gaps-detail.tsv").write_text(gaps)
            if legacy is not None:
                (p / "s0-gaps.tsv").write_text(legacy)
            result = subprocess.run([sys.executable, TOOL, directory], capture_output=True, text=True)
            self.assertEqual(result.returncode, code, result.stdout + result.stderr)
            return result

    def test_complete_zero_is_diagnostic(self):
        self.assertIn("native linking", self.check(0).stdout)

    def test_real_gaps_fail_and_group(self):
        report = self.check(3, dict(METRICS, recordedGapCount=1), GAP, GAP)
        self.assertIn("Steamworks: 1", report.stdout)

    def test_missing_and_invalid_reports_fail_closed(self):
        self.check(4, None)
        self.check(4, dict(METRICS, bodyPassStatus="truncated"))
        self.check(4, dict(METRICS, successfulBodyCount=0))
        self.check(4, dict(METRICS, recordedGapCount=4), GAP)
        self.check(4, dict(METRICS, recordedGapCount=1), GAP, "")


if __name__ == "__main__":
    unittest.main()
