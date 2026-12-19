"""Drive the original Achievements frontend in a matching cooked Linux Mono package."""
from pathlib import Path
import os
import re
import subprocess
import sys
from tempfile import TemporaryDirectory

from PIL import Image, ImageChops

PACKAGE = Path(sys.argv[1]).resolve(strict=True)
TRACE = "DCBDCDDC...@...DD...@...@...@...@BUCB"
TAPS = "371,101 762,441 762,250 254,101 256,479"
PANEL = (173, 90, 770, 450)


def run(work, seeded):
    work.mkdir()
    (work / "app0:").symlink_to(PACKAGE, target_is_directory=True)
    profile = work / "ux0:data/Evolved"
    awards = profile / "trophies"
    awards.mkdir(parents=True)
    for name in ("Content", "Runtime"):
        (profile / name).symlink_to(PACKAGE / "Evolved" / name, target_is_directory=True)
    if seeded:
        for i in (27, 154):
            (awards / f"{i}.award").touch()
    env = dict(os.environ, LD_LIBRARY_PATH=str(PACKAGE / "lib"),
               MONO_PATH=str(PACKAGE / "lib/mono/4.5"), MONO_CFG_DIR=str(PACKAGE / "etc"),
               SDL_VIDEODRIVER="offscreen", SDL_AUDIODRIVER="dummy", LIBGL_ALWAYS_SOFTWARE="1",
               CC_TRACE_TAPS=TAPS, CC_TRACE_AWARDS="1")
    env.pop("CC_PROFILE_NO_CAPTURES", None)
    cmd = [PACKAGE / "player", PACKAGE / "lib", PACKAGE / "etc",
           "ux0:data/Evolved/Runtime/Managed/Player.exe", "--trace", TRACE]
    result = subprocess.run(cmd, env=env, cwd=work, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True, timeout=100)
    output = result.stdout
    assert result.returncode == 0, output[-5000:]
    file_ready = output.index("NGUI original Save/Load prefab slots ready")
    award_ready = output.index("NGUI app-local original achievement companion ready")
    assert output.count("Screen Load") == 2 and file_ready < award_ready < output.rindex("Screen Load")
    assert output.count("Screen Stats") == 2 and "Screen Trophies" in output, output[-5000:]
    num = 2 if seeded else 0
    assert output.count(f"filter=0 start=0 visible={num} total={num} pool=9") == 2
    for start in (0, 1, 2, 3, 81):
        assert f"filter=1 start={start} visible=9 total={234-num} pool=9" in output
    seen = sorted(re.findall(r"^Local award (\d+)$", output, re.M))
    assert seen == (["154", "27"] if seeded else []), seen
    assert sorted(p.name for p in awards.glob("*.award")) == (["154.award", "27.award"] if seeded else [])
    images = []
    for frame in (8, 12, 25, 29):
        with Image.open(work / f"menu-{frame:03}.ppm") as image:
            images.append(image.convert("RGB").crop(PANEL))
    complete, incomplete, scrolled, complete_return = images
    assert ImageChops.difference(complete, complete_return).getbbox() is None
    assert ImageChops.difference(incomplete, scrolled).getbbox() is not None
    return complete, scrolled


with TemporaryDirectory() as work:
    earned, _ = run(Path(work) / "earned", True)
    empty, _ = run(Path(work) / "empty", False)
    assert ImageChops.difference(earned, empty).getbbox() is not None
print("PASS original title Load before and after original Achievements, filters, earned/locked rows, controller/arrow/track scroll, return pixels and Back")
