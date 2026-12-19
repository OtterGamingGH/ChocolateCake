"""Contract tests for bounded cooked image parsing with synthetic pixels."""
import gzip
from pathlib import Path
import struct
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from caketex_stage import embedded_atlases, raw_row, world_textures


class CookedTextureTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.stage=Path(self.temp.name).resolve()

    def test_atlas_pixel_prefix_and_rectangles(self):
        target=self.stage/"test.bin"
        prefix=b"HNG1"+struct.pack("<2i",2,3)+bytes(24)+struct.pack("<2I",1,3)+b"key"
        rectangle=struct.pack("<12i",0,1,2,2,*([0]*8))
        target.write_bytes(prefix+rectangle+b"non-pixel stage data")
        page,=embedded_atlases(self.stage,target.name,b"HNG1",1,"synthetic")
        self.assertEqual(page["dimensions"],[2,3])
        self.assertEqual(page["regions"],1)
        self.assertEqual(page["policy"],"lossless_only")
        target.write_bytes(prefix+struct.pack("<12i",1,1,2,2,*([0]*8)))
        with self.assertRaisesRegex(ValueError,"outside"):
            embedded_atlases(self.stage,target.name,b"HNG1",1,None)
        target.write_bytes(prefix+rectangle[:-1])
        with self.assertRaisesRegex(ValueError,"truncated"):
            embedded_atlases(self.stage,target.name,b"HNG1",1,None)

    def test_world_textures_check_declared_image_bounds_not_mesh(self):
        target=self.stage/"world.gz"
        prefix=struct.pack("<4sIIII",b"CCM1",1,1,2,3)
        target.write_bytes(gzip.compress(prefix+bytes(24)+b"mesh trailer",mtime=0))
        world,=world_textures(self.stage,target.name)
        self.assertEqual(world["dimensions"],[2,3])
        self.assertEqual(world["bytes"],24)
        target.write_bytes(gzip.compress(prefix+bytes(23),mtime=0))
        with self.assertRaisesRegex(ValueError,"truncated"):
            world_textures(self.stage,target.name)

    def test_country_id_requires_exact_byte_count_and_keeps_lossless(self):
        target=self.stage/"test.id"
        target.write_bytes(bytes(range(6)))
        ids=raw_row(self.stage,target.name,2,3,1,"u8-id","country-id","nearest")
        self.assertEqual(ids["policy"],"lossless_only")
        self.assertEqual(ids["sampling"],"nearest")
        target.write_bytes(bytes(range(7)))
        with self.assertRaisesRegex(ValueError,"length mismatch"):
            raw_row(self.stage,target.name,2,3,1,"u8-id","country-id","nearest")


if __name__=="__main__":
    unittest.main()
