"""Verify original Auto Pause settings on a matching profiled Linux Mono package."""
from pathlib import Path
import os
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
from PIL import Image, ImageChops

PACKAGE = Path(sys.argv[1]).resolve(strict=True)
CLASSIC = "DDDCUC"
CURE = "CDDCCXCCEPDDDDCUC"


def run(work, trace, taps="", capture=False, companion=True):
    work.mkdir(exist_ok=True)
    profile = work / "ux0:data/Evolved"
    profile.mkdir(parents=True, exist_ok=True)
    for name in ("Content", "Runtime"):
        path = profile / name
        if not path.is_symlink():
            path.symlink_to(PACKAGE / "Evolved" / name, target_is_directory=True)
    mount = work / "app0:"
    if companion and not mount.is_symlink():
        mount.symlink_to(PACKAGE, target_is_directory=True)
    env = dict(os.environ, LD_LIBRARY_PATH=str(PACKAGE / "lib"),
               MONO_PATH=str(PACKAGE / "lib/mono/4.5"), MONO_CFG_DIR=str(PACKAGE / "etc"),
               SDL_VIDEODRIVER="offscreen", SDL_AUDIODRIVER="dummy", LIBGL_ALWAYS_SOFTWARE="1",
               CC_TRACE_TAPS=taps)
    if capture:
        env.pop("CC_PROFILE_NO_CAPTURES", None)
    else:
        env["CC_PROFILE_NO_CAPTURES"] = "1"
    result = subprocess.run([PACKAGE/"player", PACKAGE/"lib", PACKAGE/"etc",
                             "ux0:data/Evolved/Runtime/Managed/Player.exe", "--trace", trace],
                            env=env, cwd=work, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True, timeout=100)
    assert result.returncode == 0, result.stdout[-5000:]
    return result.stdout, profile/"auto-pause.cfg"


def values(log, theme):
    return re.findall(fr"^NGUI original AutoPause {theme} (On|Off)$", log, re.M)


def pixel_change(work, before, after, box):
    def crop(frame):
        with Image.open(work/f"menu-{frame:03}.ppm") as i:
            return i.convert("RGB").crop(box)
    assert ImageChops.difference(crop(before), crop(after)).getbbox() is not None


with TemporaryDirectory() as where:
    work = Path(where) / "original"
    log, cfg = run(work, CLASSIC+"...@...R...@...@B", "432,198 570,198 251,471", True)
    assert "NGUI app-local original AutoPause selectors ready" in log
    assert values(log,"Classic")==["Off","On","Off","On"]
    assert cfg.is_file() and log.rindex("Screen Title")>log.rindex("Screen Options")>log.rindex("Screen Settings")
    pixel_change(work,6,10,(455,186,549,210))

    log,cfg = run(work,CURE+"...L...@...@...@B","412,198 550,198 251,471",True)
    assert values(log,"Cure")==["On","Off","On","Off"]
    assert not cfg.exists() and log.rindex("Screen Map")>log.rindex("Screen Options")>log.rindex("Screen Settings")
    pixel_change(work,17,21,(437,186,530,210))

    log,cfg = run(work,CLASSIC+"."*125+"BB")
    assert values(log,"Classic")==["Off"] and not cfg.exists()
    windows=[(int(d),int(s)) for s,d in re.findall(r"^PROFILE frames=60 .*?swap_us=(\d+) draws=(\d+)",log,re.M)]
    assert len(windows)>=4 and windows[1:4]==[(0,0)]*3, windows

    log,cfg = run(Path(where)/"fallback",CLASSIC+"RBB",companion=False)
    assert "NGUI app-local original AutoPause selectors ready" not in log and cfg.is_file()

print("PASS Classic/Cure original Auto Pause widgets, touch/controller, Back, restart, disabled-companion fallback and 180 idle polls without draws")
