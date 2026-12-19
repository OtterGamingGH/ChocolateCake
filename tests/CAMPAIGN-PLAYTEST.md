# Campaign playtest

All twelve playable pathogen selections were exercised in native Linux
AOT through campaign start, progression, and save/reload. The table
records separate full campaigns driven through the original game
session on Linux Mono. The driver used ordinary purchases, abilities
and spawned bonuses, with no grants of DNA, edits to disease data,
forced wins, or cheat modes. These are reproducible campaign outcomes,
not optimality claims or full AOT or physical Vita wins.

| Pathogen | Completed result |
| --- | --- |
| Bacteria | Normal win, day 661 |
| Virus | Normal win, day 598 |
| Fungus | Normal win, day 977 |
| Parasite | Normal win, day 960 |
| Prion | Normal win, day 1147 |
| Neurax Worm | Win, day 383 |
| Nano-Virus | Win, day 683 |
| Bio-Weapon | Win, day 448 |
| Simian Flu | Casual win, day 664 |
| Necroa Virus | Normal game ending (defeat) after the arrival fix |
| Shadow Plague | Normal game ending (defeat) after the fort fix |
| Xenolith | Defeat at 99.68% terrain on the recorded run |

The last three results are defeats, not reports that the game is
unwinnable. Achievements earned on the Simian, Shadow, and Xenolith
Linux routes survived reopening the profile. That does not verify
physical Vita trophy popups.

## Regressions

- A Shadow Plague Templar drone crashed when a live fort had no
  position. The paired test exercises a live attack and advances beyond
  it after restoring an older-style save with missing positions.
  See `tests/shadow-crash-run.sh`.
- A directed Necroa horde reached the original arrival callback, which
  dereferenced the missing Unity label pool. The fixed callback shows
  the arrival count in the port HUD and leaves simulation intact.
  The paired test issues a real horde by day 341, sees the day 347
  destination feedback, and reaches day 650. Its prior-runtime
  negative control crashes at the same arrival.
- The [Vita simulation payload](ARM-SIMULATION-LAYOUT.md) fixes
  mismatched native field offsets. It does not change infection,
  bonus, or difficulty rules. Vita gameplay must be checked separately.
