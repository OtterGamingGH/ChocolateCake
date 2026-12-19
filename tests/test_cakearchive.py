"""CLI tests using synthetic assets. No game installation needed."""
import json
import math
from pathlib import Path
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
import unittest
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import cakearchive as ca

TOOL = Path(ca.__file__).resolve()


def make_zip(path, *, audio=False, texture=True):
    with ZipFile(path, "w", ZIP_DEFLATED, compresslevel=4) as z:
        z.comment = b"ZIP metadata must also survive exactly"
        z.writestr(ca.PREFIX + "pack.id", b"fixture")
        if texture:
            # Slow-changing channels give XZ a useful lossless candidate.
            rows = (bytes((x % 101, y % 127, 17, 253)) for y in range(512) for x in range(512))
            rgba = b"".join(rows)
            z.writestr(ca.PREFIX + "frontend/icons.rgba", rgba)
            z.writestr(ca.PREFIX + "frontend/special.rgba", rgba, compresslevel=9)
            # Even hostile path/symlink records cannot cause extraction.
            symlink = ZipInfo("../never-written")
            symlink.create_system = 3
            symlink.external_attr = (stat.S_IFLNK | 0o777) << 16
            z.writestr(symlink, b"example-target")
        if audio:
            pcm = bytearray()
            for i in range(48000):
                wave = int(26513 * math.sin(i / 100))
                pcm.extend(struct.pack("<hh", wave, -wave))
            z.writestr(ca.PREFIX + "media/fixture.pcm", pcm)


class CakeArchive(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.work = Path(self.temp.name)
        self.src, self.packed, self.dst = (self.work / n for n in ("source.zip", "transfer", "restored.zip"))

    def run_cli(self, command, source, output, success=True):
        result = subprocess.run([sys.executable, str(TOOL), command, str(source), str(output)],
                                capture_output=True, text=True, timeout=30)
        if success:
            self.assertEqual(result.returncode, 0, result.stderr)
            return json.loads(result.stdout)
        self.assertEqual(result.returncode, 2, result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        return result.stderr

    def test_lossless_xz_and_literal_restore_exact_original_zip(self):
        make_zip(self.src)
        pack = self.run_cli("pack", self.src, self.packed)
        self.assertEqual(pack["xz_entries"], 1)
        self.assertEqual(pack["flac_entries"], 0)
        self.assertLess(pack["archive_bytes"], pack["original_zip_bytes"])
        unpack = self.run_cli("unpack", self.packed, self.dst)
        self.assertEqual(unpack["restored_zip_sha256"], pack["original_zip_sha256"])
        self.assertEqual(self.dst.read_bytes(), self.src.read_bytes())
        self.assertEqual(sorted(self.work.iterdir()), sorted((self.src, self.packed, self.dst)))

    @unittest.skipUnless(shutil.which("ffmpeg"), "FFmpeg needed for FLAC round trip")
    def test_lossless_flac_restores_exact_original_zip(self):
        make_zip(self.src, audio=True, texture=False)
        pack = self.run_cli("pack", self.src, self.packed)
        self.assertEqual(pack["flac_entries"], 1)
        self.run_cli("unpack", self.packed, self.dst)
        self.assertEqual(self.dst.read_bytes(), self.src.read_bytes())

    def test_fails_closed_for_truncation_mutation_trailing_data_or_zip_overflow(self):
        make_zip(self.src)
        self.run_cli("pack", self.src, self.packed)
        blob = self.packed.read_bytes()
        huge_zip = (ca.HEADER.pack(ca.MAGIC, ca.MAX_ZIP + 1, bytes(32)) + blob[ca.HEADER.size:])
        wrong_first_record = bytearray(blob)
        wrong_first_record[ca.HEADER.size] = 9
        changed_zip_digest = bytearray(blob)
        changed_zip_digest[ca.HEADER.size - 1] ^= 1
        for edit in (blob[:-1], blob + b"extra", huge_zip, wrong_first_record, changed_zip_digest):
            with self.subTest(length=len(edit)):
                self.packed.write_bytes(edit)
                self.run_cli("unpack", self.packed, self.dst, success=False)
                self.assertFalse(self.dst.exists())
                self.assertEqual(list(self.work.glob(".cakearchive-*")), [])

    def test_rejects_mismatched_reconstructed_deflate(self):
        make_zip(self.src)
        self.run_cli("pack", self.src, self.packed)
        blob = bytearray(self.packed.read_bytes())
        pos = ca.HEADER.size
        while True:
            kind, stored, _ = ca.RECORD.unpack_from(blob, pos)
            pos += ca.RECORD.size
            if kind == ca.XZ:
                blob[pos + ca.ASSET.size - 1] ^= 1
                break
            self.assertEqual(kind, ca.LITERAL)
            pos += stored
        self.packed.write_bytes(blob)
        error = self.run_cli("unpack", self.packed, self.dst, success=False)
        self.assertIn("ZIP payload mismatch", error)
        self.assertFalse(self.dst.exists())

    def test_no_overwrite_output_or_source(self):
        make_zip(self.src)
        before = self.src.read_bytes()
        self.run_cli("pack", self.src, self.src, success=False)
        self.assertEqual(before, self.src.read_bytes())
        self.run_cli("pack", self.src, self.packed)
        self.dst.symlink_to(self.work / "missing")
        self.run_cli("unpack", self.packed, self.dst, success=False)
        self.assertTrue(self.dst.is_symlink())
        self.assertFalse((self.work / "missing").exists())

    def test_does_not_publish_when_no_smaller_or_not_runtime_pack(self):
        make_zip(self.src, texture=False)
        self.assertIn("no net savings", self.run_cli("pack", self.src, self.packed, success=False))
        self.assertFalse(self.packed.exists())
        with ZipFile(self.src, "w") as z:
            z.writestr("not-a-game.txt", b"fixture")
        self.assertIn("expected a ChocolateCake", self.run_cli("pack", self.src, self.packed, success=False))
        self.assertFalse(self.packed.exists())

    def test_xz_rejects_trailing_streams_and_excess_output(self):
        valid = ca.lzma.compress(b"a" * 100)
        self.assertRaises(ValueError, ca.decode, ca.XZ, valid, 99, "")
        self.assertRaises(ValueError, ca.decode, ca.XZ, valid + valid, 100, "")


if __name__ == "__main__":
    unittest.main()
