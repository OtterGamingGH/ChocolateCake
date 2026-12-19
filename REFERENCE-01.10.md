# Original player comparison

## What the reference establishes

The supplied Windows UnityPlayer.dll is Unity 6000.3.21f1, build c02631ffc030. The read-only inspector in tools/unity_player_audit.py checks the file hash before reading the native registration tables. Run it with Python and pefile, passing the path to UnityPlayer.dll. The optional --decompile flag uses angr. See evidence/01.10/unity-bindings.txt for the 11 native entry points. The activeInHierarchy entry jumps to the body at RVA 0x2fa340.

This was a bounded decompilation of individual methods. Pseudocode types, indirect calls and field meanings are inferences. The two screen getters access separate dimensions. The local active flag differs from the cached hierarchy result. The latter can consult parent state. ChocolateCake walks scene parents. Legacy input has distinct held and edge queries. The port retains the Radical frame latch. The time getters reference independent clock fields. The port now accumulates scaled time separately with a default one-third-second delta ceiling. It does not implement every Unity time setting or the Unity player loop.

The original GameSetupScreen in sharedassets0.assets (GameObject 5869) serializes four CGSScreen subpages in order. The managed setup classes identify the five gene categories per plague, gene IDs, localization keys, difficulty selection and naming rules. Classic and special setup now follow those steps. The new keyboard uses uppercase Latin letters, digits and basic punctuation. It lacks arbitrary Unicode input. Unlocks use a local profile and approximate the StandardGame category and tech-level reward rule. Existing Steam progression is not imported. Official scenarios use their declared default name and genes where available. Other modes have separate flows.

## Why there is no pixel comparison

On this machine the original Wine launch aborted with `free(): invalid pointer`. Debian Wine's temporary-directory patch assigns secure_getenv("TMPDIR") to root_dir and later frees it. When TMPDIR is absent the fallback allocates a string. Removing TMPDIR for this launch eliminated the abort. The Wine server then reported `socket: Operation not permitted`. A standalone local Unix stream socket creation failed with the same error. The included wine-reference.sh applies the workaround in a child process and diagnoses that restriction. It has not been validated through an original Windows title frame.

A separate scratch copy using the matching Linux Unity player initialized OpenGL but reported unsupported Windows shaders and a missing ReadOnlySpan method before crashing. The original installation was kept separate. There is no valid original frame for pixel or animation timing comparisons. The supplied images are from ChocolateCake alone.

## Runtime checks

* The clean Linux package opened the title, Single Player, plague selection, genes, difficulty and naming, randomized the name, started in Algeria, visited evolution and restored day 9. A separate touch trace restored day 21.
* The controller trace used a temporary ATP Boost unlock, inserted it, backed through setup, edited PAX-12 to PAX-12A, started a campaign, collected bonuses and evolved Nausea. The test recorded 803 menu and game presentations.
* Seven standard and four special plague simulations reached day 15 on Normal and reloaded the chosen name and Xerophile gene in new sessions. This verifies initial simulation and persistence. Individual special abilities and late-game behavior still need testing.
* The automated Bacteria campaign lost on day 517. Fake News ran 150 turns. Save fallback checks passed. The audio test covered 101 generated buffers. Speaker quality is unverified.
* One time-limited Vita3K session reached the logged first title presentation. That check does not validate input, playability, frame pacing or hardware compatibility.

The title and Single Player use the imported NGUI prefab. Setup, evolution, pause, help, settings and other secondary screens still use port-specific layouts. Map effects, audio fidelity, trophy integration, Cure, scenario coverage and end-to-end victories remain open comparison work.
