"""Contract tests for the original metadata inventory without game assets."""
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from caketex_sources import inventory,pinned_ngui_atlases,ptr_key,reconcile,texture_row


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

    def test_non_2d_and_render_target_fields_do_not_fake_alpha_or_mips(self):
        node=SimpleNamespace(m_Name="sample",m_Width=256,m_Height=128,m_Depth=3,
                             m_Format=35708,m_SRGB=True,m_ColorFormat=4)
        cube=texture_row("local.assets",1,node,"Cubemap")
        self.assertEqual(cube["cubemap_faces"],6)
        self.assertIsNone(cube["mip_count"])
        array=texture_row("local.assets",2,node,"Texture2DArray")
        self.assertEqual(array["depth_or_slices"],3)
        self.assertEqual(array["graphics_format"],35708)
        rt=texture_row("local.assets",3,node,"RenderTexture")
        self.assertEqual(rt["render_target_color_format"],4)
        self.assertIs(rt["render_target_srgb_flag"],True)
        self.assertEqual(rt["policy"],"keep_source")

    def test_unknown_atlas_layout_is_not_read(self):
        with tempfile.TemporaryDirectory() as work:
            folder=Path(work)
            (folder/"sharedassets0.assets").write_bytes(b"synthetic-not-pinned")
            rows, note=pinned_ngui_atlases(folder,None,None)
            self.assertEqual(rows,[])
            self.assertIn("hash differs",note)

    def test_reconciler_distinguishes_group_and_exact_source_id(self):
        key={"asset_file":"sharedassets0.assets","path_id":917}
        original={"textures":[key],"ngui_atlases":[{"texture":key}]}
        stage={"assets":[
            {"name":"map/sky.rgba","source_relationship":{"file":key["asset_file"],"path_id":917}},
            {"name":"sce_sys/frontend/controllers.bin/page-0","source_relationship":"repacked"},
            {"name":"countries.id","source_relationship":None}]}
        sky,page,ids=reconcile(original,stage)["assets"]
        self.assertEqual(sky["source_status"],"source-id-observed")
        self.assertEqual(page["source_status"],"repacked-atlas-group-not-page-equivalence")
        self.assertEqual(page["source_group"],[key])
        self.assertEqual(ids["source_status"],"no-exact-source-mapping-asserted")

    def test_missing_input_does_not_report_empty_success(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaises(ValueError):
                inventory(Path(work))


if __name__=="__main__":
    unittest.main()
