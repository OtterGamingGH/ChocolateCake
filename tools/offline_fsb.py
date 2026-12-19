"""Decode the supplied local Unity audio without opening a playback device."""
import fmod_toolkit
import pyfmodex
from pyfmodex.enums import OUTPUTTYPE
from pyfmodex.flags import INIT_FLAGS, MODE
from pyfmodex.structure_declarations import CREATESOUNDEXINFO


def first_subsound_wav(encoded, name, channels, rate):
    system = pyfmodex.System()
    try:
        # Audio decoding reads the same subsound regardless of the driver, but
        # default FMOD initialization otherwise fails on headless Linux/WSL.
        system.output = OUTPUTTYPE.NOSOUND
        system.init(channels, INIT_FLAGS.NORMAL, None)
        sound = system.create_sound(
            encoded, MODE.OPENMEMORY,
            exinfo=CREATESOUNDEXINFO(length=len(encoded), numchannels=channels, defaultfrequency=rate),
        )
        try:
            sounds = fmod_toolkit.sound_to_wav(sound, name)
            if not sounds:
                raise ValueError(f"No decoded audio in {name}")
            return next(iter(sounds.values()))
        finally:
            sound.release()
    finally:
        system.release()
