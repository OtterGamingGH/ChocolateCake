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

    def test_swap_counts_and_picker_scene(self):
        time = ' window_us=2000000'
        active = SAMPLE + time + ' present_count=60 present_samples=59 present_dropped=0 present_p95_us=42000'
        idle = SAMPLE + time + ' present_count=0 present_samples=0 present_dropped=0 present_p95_us=0'
        rows = list(prof.read_windows(['Picker Plague 0 Bacteria', active,
                                      'Picker Plague 1 Virus', 'Picker Plague 0 Bacteria', idle]))
        self.assertEqual(rows[1]['scene'], 'Picker Plague')
        joined = [dict(r, run='rc', scene='Picker Plague') for r in rows]
        row, = prof.summarize(joined)
        self.assertEqual((row['frames'], row['present_count'], row['mean_app_presents_per_second']), (120, 60, 15))
        self.assertEqual(row['median_window_present_p95_us'], 42000)

    def test_invalid_swap_counts(self):
        for v in (' window_us=0',
                  ' window_us=1 present_count=3 present_samples=0 present_dropped=0 present_p95_us=0',
                  ' window_us=1 present_count=1 present_samples=0 present_dropped=0 present_p95_us=100'):
            with self.assertRaises(ValueError):
                list(prof.read_windows([SAMPLE + v]))

    def test_summary_labels_percentiles_correctly(self):
        base = dict(run='before', scene='Screen Map')
        cases = [base|row for row in prof.read_windows([SAMPLE, SAMPLE.replace('p95_us=35000', 'p95_us=41000')])]
        row, = prof.summarize(cases)
        self.assertEqual((row['frames'], row['frames_over_33ms']), (120, 8))
        self.assertEqual(row['median_window_p95_us'], 38000)
        self.assertNotIn('p95_us', row)


if __name__ == '__main__':
    unittest.main()
