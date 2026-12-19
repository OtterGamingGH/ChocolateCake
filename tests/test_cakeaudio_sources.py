"""Contract tests for the serialized metadata audit, with no game content."""
from pathlib import Path
import sys
import tempfile
from types import SimpleNamespace
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from cakeaudio_sources import clip_row,inventory,pointer,source_row


class AudioSourceMetadataTests(unittest.TestCase):
    def test_explicit_and_unresolved_references_stay_distinct(self):
        def p(file_id, path_id):
            return SimpleNamespace(m_FileID=file_id,m_PathID=path_id)
        self.assertIsNone(pointer(p(1,0),"local.assets",{1:"global.assets"}))
        self.assertEqual(pointer(p(0,42),"local.assets",{})["asset_file"],"local.assets")
        self.assertIsNone(pointer(p(8,42),"local.assets",{})["asset_file"])
        mock=SimpleNamespace(m_audioClip=p(1,10), OutputAudioMixerGroup=p(2,20),
            m_GameObject=p(0,30), Loop=True, m_PlayOnAwake=False, m_Enabled=True,
            Priority=100, m_Volume=.8, m_Pitch=1, Pan2D=0, Spatialize=False)
        row=source_row("local.assets",50,mock,{1:"original.assets",2:"mixer.assets"})
        self.assertTrue(row["loop"])
        self.assertEqual(row["clip"]["asset_file"],"original.assets")
        self.assertEqual(row["mixer_group"]["asset_file"],"mixer.assets")
        self.assertNotIn("loop_points",row)

    def test_clip_duration_does_not_create_loop_points(self):
        clip=SimpleNamespace(m_Name="fixture",m_Channels=2,m_Frequency=48000,
            m_BitsPerSample=16,m_Length=1.5,m_LoadType=2,m_LoadInBackground=True,
            m_PreloadAudioData=False,m_CompressionFormat=1,m_SubsoundIndex=0)
        row=clip_row("sample.assets",11,clip)
        self.assertEqual(row["duration_seconds"],1.5)
        self.assertEqual(row["sample_rate"],48000)
        self.assertIsNone(row["loop_points"])

    def test_missing_install_does_not_report_empty_success(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaises(ValueError):
                inventory(Path(work))


if __name__=="__main__":
    unittest.main()
