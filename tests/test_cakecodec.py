import gzip
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"tools"))
from cakecodec import audio_report, score_audio, spectral_stereo, staged_audio_inventory, texture_report
from caketex import grade


class CakeCodecTest(unittest.TestCase):
    def test_exact_audio_and_padding(self):
        a=np.array([[-32768,32767],[32767,-32768]],dtype=np.int16)
        exact=score_audio(a,a.copy(),strict=True)
        self.assertTrue(exact["passes"])
        self.assertEqual(exact["seam_delta"],[0,0])
        self.assertFalse(score_audio(a,a[:-1])["passes"])

    def test_transient_and_seam_are_independent(self):
        a=np.zeros((2048,2),dtype=np.int16)
        a[1300,0]=8000
        b=a.copy()
        b[1300,0]=7000
        b[-1,1]=200
        report=score_audio(a,b)
        self.assertEqual(report["max_window_peak_delta"],[1000,200])
        self.assertEqual(report["seam_delta"],[0,200])
        self.assertIn("max_window_peak_delta",report["failures"])
        self.assertIn("max_seam_delta",report["failures"])

    def test_spectral_band_and_stereo_diagnostics(self):
        time=np.arange(4096)/48000
        low=(10000*np.sin(2*np.pi*250*time)).astype(np.int16)
        high=(10000*np.sin(2*np.pi*9000*time)).astype(np.int16)
        src=np.stack((low, low//2),axis=1)
        dst=np.stack((high, -high//2),axis=1)
        result=spectral_stereo(src,dst)
        self.assertAlmostEqual(result["rms_delta_db"],0,places=1)
        self.assertLess(result["spectrum_band_delta_db"][2],-20)
        self.assertGreater(result["spectrum_band_delta_db"][7],20)
        self.assertGreater(result["stereo_width_change_db"],10)
        exact=spectral_stereo(src,src)
        self.assertEqual(exact["stereo_width_change_db"],0)
        self.assertEqual(exact["rms_delta_db"],0)

    def test_runtime_contract_distinguishes_cue_music_and_unmapped(self):
        with tempfile.TemporaryDirectory() as work:
            media=Path(work)
            for name in ("menu.pcm","menu_music.pcm","extra.pcm"):
                (media/name).write_bytes(b"\x00"*16)
            inv=staged_audio_inventory(media)
            self.assertEqual(inv["unmapped"],["extra.pcm"])
            self.assertIn("cure_music.pcm",inv["missing"])
            rows={p["name"]:p for p in inv["entries"]}
            self.assertEqual(rows["menu_music.pcm"]["loop_frames"],[0,4])
            self.assertEqual(rows["menu_music.pcm"]["load"],"read_worker")
            self.assertIsNone(rows["menu.pcm"]["loop_frames"])
            self.assertEqual(rows["menu.pcm"]["load"],"preloaded")
            (media/"broken.pcm").write_bytes(b"\x00"*15)
            with self.assertRaises(ValueError):
                staged_audio_inventory(media)

    def test_protected_country_and_ui_are_exact(self):
        with tempfile.TemporaryDirectory() as work:
            for usage, depth in (("country-id",1),("ui",4)):
                p=Path(work)/"source.raw"
                raw=bytes(range(depth*16))
                p.write_bytes(raw)
                report=texture_report(p,(4,4),usage,"clamp")
                self.assertEqual(p.read_bytes(),raw)
                self.assertEqual(report["lossy_gpu_candidate"],"keep_source")
                self.assertEqual(report["exact_storage_candidate"]["bytes"],
                                 len(gzip.compress(raw,compresslevel=6,mtime=0)))
                self.assertTrue(report["exact_storage_candidate"]["same_decoded_bytes"])
                p.write_bytes(raw+b"x")
                with self.assertRaises(ValueError):
                    texture_report(p,(4,4),usage,"clamp")

    def test_repeat_seam_metric_flags_new_discontinuity(self):
        a=np.zeros((8,8,4),dtype=np.uint8)
        a[...,3]=255
        b=a.copy()
        b[-1,:,0]=128
        repeat=grade(a,b,"linear",None,"nearest",wrap="repeat")
        clamp=grade(a,b,"linear",None,"nearest")
        self.assertTrue(all(s["wrap_edge_max"]>.5 for s in repeat))
        self.assertTrue(all(s["wrap_edge_max"]==0 for s in clamp))

    @unittest.skipUnless(shutil.which("ffmpeg"),"FFmpeg unavailable")
    def test_bounded_real_encoder_flac(self):
        with tempfile.TemporaryDirectory() as work:
            p=Path(work)/"fixture.pcm"
            t=np.arange(4096,dtype=np.int32)
            x=((t%48)-24)*400
            y=-x
            np.stack((x,y),axis=1).astype("<i2").tofile(p)
            prior=p.read_bytes()
            r=audio_report(p,shutil.which("ffmpeg"))
            self.assertEqual(r["runtime_selection"],"pcm16")
            flac=next(c for c in r["codec_candidates"] if c["codec"]=="flac")
            self.assertTrue(flac["passes"] and flac["exact"])
            self.assertEqual(flac["decoded_frames"],4096)
            self.assertEqual(p.read_bytes(),prior)
            ima=next(c for c in r["codec_candidates"] if c["codec"]=="ima-adpcm")
            self.assertFalse(ima["passes"])
            self.assertGreater(ima["frame_delta"],0)
            self.assertLess(ima["frame_delta"],1017)
            self.assertIn("trimmed_diagnostic",ima)
            self.assertFalse(ima["trimmed_diagnostic"]["exact"])



if __name__=="__main__":
    unittest.main()
