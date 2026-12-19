import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from cakedx_spirv import containers


def one_program(kind=1):
    tokens = struct.pack("<III", (kind << 16) | 0x50, 3, 0)
    chunk = struct.pack("<4sI", b"SHDR", len(tokens)) + tokens
    return b"DXBC" + bytes(16) + struct.pack("<IIII", 1, 36 + len(chunk), 1, 36) + chunk


class DxbcBoundaryTests(unittest.TestCase):
    def test_selects_complete_container_from_larger_block(self):
        src = one_program()
        self.assertEqual(list(containers(b"ignored" + src + b"padding")), [("vertex", src)])
        self.assertEqual(list(containers(one_program(0)))[0][0], "fragment")

    def test_skips_truncation_and_unsupported_stage(self):
        self.assertEqual(list(containers(one_program()[:-1])), [])
        self.assertEqual(list(containers(one_program(99))), [])

    def test_rejects_offset_before_end_of_header(self):
        src = bytearray(one_program())
        struct.pack_into("<I", src, 32, 32)
        self.assertEqual(list(containers(src)), [])

    def test_does_not_count_signatures_without_program_tokens(self):
        src = one_program().replace(b"SHDR", b"ISGN")
        self.assertEqual(list(containers(src)), [])


if __name__ == "__main__":
    unittest.main()
