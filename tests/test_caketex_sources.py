"""Contract tests for the original metadata inventory without game assets."""
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from caketex_sources import inventory,ptr_key,texture_row


class TextureMetadataTests(unittest.TestCase):
    def test_format_sampling_mips_and_alpha_are_only_declared_metadata(self):
        sampling=SimpleNamespace(m_FilterMode=2,m_WrapU=1,m_WrapV=0,m_WrapW=2,
                                 m_WrapMode=None,m_Aniso=4,m_MipBias=1.5)
        texture=SimpleNamespace(m_TextureSettings=sampling,m_StreamData=SimpleNamespace(size=1000),
            m_Name="example",m_Width=512,m_Height=256,m_TextureFormat=12,m_ColorSpace=1,
            m_MipCount=4,m_StreamingMipmaps=True,m_IsAlphaChannelOptional=False,m_CompleteImageSize=1200)
        row=texture_row("local.assets",123,texture)
        self.assertEqual(row["dimensions"],[512,256])
        self.assertEqual(row["wrap_uvw"],[1,0,2])
        self.assertEqual(row["mip_count"],4)
        self.assertEqual(row["policy"],"keep_source")
        self.assertEqual(row["verified_semantic_usage"],"unknown")
        self.assertIsNone(row.get("has_alpha"))

    def test_null_or_unresolved_is_not_a_valid_texture_identity(self):
        self.assertIsNone(ptr_key(None))
        self.assertIsNone(ptr_key({"asset_file":None,"path_id":12}))
        self.assertEqual(ptr_key({"asset_file":"local.assets","path_id":12}),("local.assets",12))

    def test_missing_input_does_not_report_empty_success(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaises(ValueError):
                inventory(Path(work))


if __name__=="__main__":
    unittest.main()
