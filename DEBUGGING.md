# Debugging Guide and Tag Conventions

The goal is to make problems easy to search, compare and reproduce. Use short hashtags in source comments, log messages, test names and bug reports.

## 1. Standard tags

Use the same tag spelling everywhere:

| Tag | Area | Use it for |
| --- | --- | --- |
| `#BOOT` | Startup | Launch, initialization, shutdown and LiveArea |
| `#DATA` | Game data | Staging, file access, pack IDs, hashes and missing assets |
| `#MONO` | Managed runtime | Mono startup, C# exceptions, assemblies and garbage collection |
| `#UNITY` | Compatibility layer | Unity API behavior, scenes, objects, transforms and components |
| `#RENDER` | Graphics | OpenGL, shaders, textures, materials, UI drawing and map rendering |
| `#INPUT` | Controls | Buttons, touch, focus, navigation and controller state |
| `#AUDIO` | Sound | Music, effects, mixing, output and audio timing |
| `#SAVE` | Save system | Save, load, serialization and profile data |
| `#NETWORK` | Network | Requests, scenario downloads, TLS and service errors |
| `#PERF` | Performance | Frame time, CPU, memory, draw calls and profiling |
| `#VITA3K` | Emulator | Vita3K-only behavior and compatibility |
| `#HARDWARE` | Physical console | Device-only behavior, firmware and hardware limits |
| `#TEST` | Tests | Automated checks, fixtures and manual test procedures |
| `#PACKAGING` | Build output | VPK, data ZIP, metadata and release packaging |

Add a second tag when a problem crosses areas. Example: `#AUDIO #PERF`.

## 2. Log format

Use this consistent structure for new log messages:

```text
[LEVEL][#TAG] Short description key=value
```

Examples:

```text
[INFO][#BOOT] Vita runtime initialized
[WARN][#DATA] Optional asset missing path=...
[ERROR][#MONO] Assembly load failed name=...
[DEBUG][#INPUT] Touch event x=480 y=272
[PERF][#RENDER] Frame timing draw_calls=... elapsed_us=...
```

Use these levels:

- `ERROR` — the operation failed or the application cannot safely continue.
- `WARN` — something unexpected happened, but the application can continue.
- `INFO` — useful milestones such as startup, loading and save completion.
- `DEBUG` — detailed information for diagnosing a specific issue.
- `PERF` — measurements such as elapsed time, memory and draw counts.

**Color convention for terminals and future log viewers:** ERROR = red, WARN = yellow, INFO = cyan, DEBUG = gray, PERF = magenta. Keep the text tags even when colors are enabled; color should never be the only way to identify a message. Do not add terminal color codes to files intended for GitHub issue reports.

This is the convention for new and updated messages. It does not claim that every existing logger currently supports colored output.

## 3. Source comment tags

Use a tag when a comment explains a subsystem boundary, tricky behavior or known limitation. Keep comments useful and short.

C example:

```c
// [#RENDER] Keep the texture alive until the cached menu is invalidated.
```

C# example:

```csharp
// [#SAVE] Write the new generation before replacing the previous save.
```

Avoid adding a hashtag to every line or every function. Tags are for finding related reasoning, not decoration.

## 4. What to include in a bug report

Include:

1. ChocolateCake source snapshot or commit.
2. Test environment: Linux/host, Vita3K or physical PS Vita.
3. Area tag, such as `#RENDER` or `#SAVE`.
4. Steps to reproduce, in order.
5. What you expected to happen.
6. What actually happened.
7. The relevant log excerpt, including the first error and the lines immediately before it.
8. Whether the issue happens every time.
9. Device model and relevant software versions for emulator or hardware problems.

Do not attach the original game files, proprietary assets, save files containing personal data, passwords, tokens or private account information.

## 5. Debugging order

1. Reproduce the issue with the smallest possible test.
2. Check the first error, not just the last crash message.
3. Identify which subsystem owns the failing operation.
4. Add a focused log message or regression test.
5. Change one thing at a time.
6. Run the relevant host test.
7. Repeat the same test in Vita3K.
8. Confirm on physical hardware before calling it fixed for Vita.

For build setup and test commands, follow [AGENTS.md](AGENTS.md). For the code map, see [DEVELOPER-GUIDE.md](DEVELOPER-GUIDE.md).
