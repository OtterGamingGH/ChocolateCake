import importlib.util
import pathlib
import unittest

TOOL = pathlib.Path(__file__).resolve().parents[1] / 'tools' / 'cakeprof.py'
spec = importlib.util.spec_from_file_location('cakeprof', TOOL)
prof = importlib.util.module_from_spec(spec)
spec.loader.exec_module(prof)

SAMPLE = 'PROFILE frames=60 avg_us=23100 median_us=19000 p95_us=35000 worst_us=48000 over_33ms=4 ram_free=-1'


class ReportTest(unittest.TestCase):
    def test_vita_and_linux(self):
        rows = list(prof.read_windows([
            '[      387 ms f=0 tid=40000005] Cake info Screen Title\n',
            '[     1184 ms f=60 tid=40000005] Cake info '+SAMPLE+'\r\n',
            SAMPLE+'\n',
        ]))
        self.assertEqual(len(rows), 2)
        self.assertEqual((rows[0]['timestamp_ms'], rows[0]['frame']), (1184, 60))
        self.assertEqual((rows[0]['scene'], rows[0]['end_scene']), ('Mixed', 'Screen Title'))
        self.assertEqual((rows[1]['timestamp_ms'], rows[1]['scene']), (None, 'Screen Title'))
        self.assertEqual(rows[1]['ram_free'], -1)

    def test_transition_back_counts_as_mixed(self):
        rows = list(prof.read_windows(['Screen Map\n', SAMPLE, 'Overlay Pause\n', 'Overlay Map\n', SAMPLE]))
        self.assertEqual(rows[1]['scene'], 'Mixed')
        self.assertEqual(rows[1]['end_scene'], 'Screen Map')

    def test_invalid_windows(self):
        for text in [SAMPLE.replace('frames=60', 'frames=0'), SAMPLE+' frame=4',
                     SAMPLE.replace('p95_us=35000', 'p95_us=30'), SAMPLE+' frames=5',
                     SAMPLE.replace('over_33ms=4', 'over_33ms=61'), SAMPLE+' malformed']:
            with self.subTest(text=text):
                with self.assertRaises(ValueError):
                    list(prof.read_windows([text]))
        self.assertEqual(list(prof.read_windows(['Cake frame window frames=60'])), [])

    def test_summary_labels_percentiles_correctly(self):
        base = dict(run='before', scene='Screen Map')
        cases = [base|row for row in prof.read_windows([SAMPLE, SAMPLE.replace('p95_us=35000', 'p95_us=41000')])]
        row, = prof.summarize(cases)
        self.assertEqual((row['frames'], row['frames_over_33ms']), (120, 8))
        self.assertEqual(row['median_window_p95_us'], 38000)
        self.assertNotIn('p95_us', row)


if __name__ == '__main__':
    unittest.main()
