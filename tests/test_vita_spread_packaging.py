"""Synthetic fixture for an optional app-local spread asset and stable data."""
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest import TestCase
from unittest.mock import patch
import struct
import sys
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
import vita_package as package


def sprite_bytes(magic=b'CCD2', scale=1, ratio=3):
    return package.SPREAD_DOTS_HEAD.pack(magic, scale, 0.1, 0.5,
                                        0, *([13]*255)) + bytes(128*64*4) + (
        bytes(12) + struct.pack('<3I',ratio,0,0) + bytes(8))*6


def file_rows_bytes(magic=b'CFS1', width=1024, height=2, count=1):
    return magic + bytes(5*15*4) + struct.pack('<2I',width,height) + bytes(1024*2*4) + struct.pack('<I',count) + b'fixture'

class SpreadPackaging(TestCase):
    def setUp(self):
        self.temp = TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.stage = self.root / 'stage'
        self.asset = self.stage / 'sce_sys' / package.SPREAD_DOTS
        self.asset.parent.mkdir(parents=True)

    def test_validate_optional_and_corrupt(self):
        self.assertEqual(package.optional_launch_media(self.stage), {})
        self.asset.write_bytes(sprite_bytes())
        self.assertEqual(package.optional_launch_media(self.stage),
                         {package.SPREAD_DOTS: self.asset})
        for payload in [sprite_bytes()[:-1], sprite_bytes(b'NOPE'),
                        sprite_bytes(scale=float('nan')), sprite_bytes(scale=-1),
                        sprite_bytes(ratio=0), sprite_bytes(ratio=1001)]:
            self.asset.write_bytes(payload)
            with self.assertRaises(ValueError):
                package.optional_launch_media(self.stage)
        self.asset.unlink()
        self.asset.symlink_to(self.asset.with_name('missing.bin'))
        with self.assertRaises(ValueError):
            package.optional_launch_media(self.stage)

    def test_invalid_file_row_companions_are_rejected(self):
        rows=self.stage/'sce_sys'/package.FILE_ROWS
        rows.parent.mkdir()
        for malformed in (file_rows_bytes()[:303], file_rows_bytes(b'NOPE'),
                          file_rows_bytes(width=512), file_rows_bytes(height=3),
                          file_rows_bytes(count=0), file_rows_bytes(count=17)):
            rows.write_bytes(malformed)
            with self.assertRaises(ValueError):
                package.optional_launch_media(self.stage)
        rows.unlink()
        rows.symlink_to(rows.with_name('missing.bin'))
        with self.assertRaises(ValueError):
            package.optional_launch_media(self.stage)

    def test_asset_is_vpk_only_and_does_not_change_pack_id(self):
        def write(name, data=b'fixture'):
            path=self.stage/name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        for key in (*package.COOKED, *package.VITA_FILES):
            write(key)
        compact='vita-compact/data/PlagueIncEvolved_Data/'
        write(compact+'sharedassets0.assets')
        write(compact+'sharedassets0.assets.resS')
        write('sce_sys/frontend/prefabs.bin')
        write('vita-compact/sce_sys/frontend/prefabs.bin',
              struct.pack('<4sqq', b'CPF1', 7, 7))
        for key in ('controllers.bin','ngui.bin'):
            write('sce_sys/frontend/'+key)
        for key in ('cloud.rgba','ocean.rgba','intro.mp4','flow.bin','world.gz','routes.bin',
                    *(x+'_music.pcm' for x in ('standard','neurax','necroa','vampire','cure','xenolith','simian','menu'))):
            write('sce_sys/media/'+key)
        for key in ('Managed/Flow.dll','Managed/Player.exe','Managed/ChocolateCake.dll',
                    'Managed/Assembly-CSharp.dll','lib/mono/4.5/mscorlib.dll','etc/mono/config',
                    'licenses/Mono-LICENSE','licenses/vitaGL-COPYING'):
            write(key)
        base=package.content(self.stage)
        manifest=package.manifest(base)
        header=package.header(base,manifest)
        self.asset.write_bytes(sprite_bytes())
        portrait=self.stage/'sce_sys'/package.WORLD_PORTRAIT
        portrait.write_bytes(bytes(80*80*4))
        rows=self.stage/'sce_sys'/package.FILE_ROWS
        rows.write_bytes(file_rows_bytes())
        self.assertEqual(package.content(self.stage),base)
        self.assertEqual(package.manifest(package.content(self.stage)),manifest)
        (self.root/'cc_data_list.h').write_text(header)
        vpk,data=self.root/'test.vpk',self.root/'test.zip'
        with patch.object(package,'check_sfo'):
            package.package(self.stage,self.root,vpk,data)
        with zipfile.ZipFile(vpk) as archive:
            self.assertEqual(archive.read(package.SPREAD_DOTS), self.asset.read_bytes())
            self.assertEqual(archive.read(package.WORLD_PORTRAIT), portrait.read_bytes())
            self.assertEqual(archive.read(package.FILE_ROWS), rows.read_bytes())
        with zipfile.ZipFile(data) as archive:
            self.assertEqual(archive.read('Evolved/files.sha256'),manifest)
            self.assertEqual(archive.read('Evolved/Content/pack.id'),package.pack_id(manifest))
            self.assertNotIn('Evolved/Content/'+package.SPREAD_DOTS,archive.namelist())
            self.assertNotIn('Evolved/Content/'+package.WORLD_PORTRAIT,archive.namelist())
            self.assertNotIn('Evolved/Content/'+package.FILE_ROWS,archive.namelist())

    def test_open_decoder_requires_separate_app_local_notices(self):
        module=self.stage/package.OPEN_CODEC
        module.parent.mkdir()
        module.write_bytes(b'SCE\0fixture')
        with self.assertRaises(ValueError):
            package.launcher_entries(self.stage)
        for notice in package.OPEN_CODEC_NOTICES:
            (self.stage/notice).write_bytes(b'test notice')
        self.assertEqual(package.launcher_entries(self.stage)[package.OPEN_CODEC], module)
        module.write_bytes(b'invalid')
        with self.assertRaises(ValueError):
            package.launcher_entries(self.stage)
