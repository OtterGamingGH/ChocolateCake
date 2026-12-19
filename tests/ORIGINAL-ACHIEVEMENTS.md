# Original Achievements widgets

The matching-data cooker exports the original achievement row and its
serialized window links to the app-local `frontend/achievements.bin` (CAW1).
The existing 58-tree `Content/frontend/controllers.bin` and external
fingerprint remain unchanged. The only required crop absent from that
archive is the original 8 × 8 alternating-stripe pixel region. Keep
the generated companion separate from source.

The screen uses the original Complete and Incomplete tabs, clipped
rows, inline descriptions, arrows, thumb and Back button. The bounded
row pool invokes the original `CAchievementObject.Setup` against the
unchanged local achievement catalog. The controller adapter supplies
local state and scroll directions; it does not call Steam or alter
achievement or campaign saves. The Vita track uses the existing touch
input and scrolls in rows. If no companion is installed, the previous
Achievements interface is retained as a fallback.

After cooking and building an external-data Linux Mono package with
both optional frontend companions, run:

```sh
python3 tests/original_achievements.py /path/to/linux-package
```

This checks original title Load, Achievements, both tabs, controller
and touch scroll, identical pixels after switching back to Complete,
the original Back route, and title Load again in the same process. It
does not establish PC pixel parity, Vita AOT, or physical Vita behavior.
