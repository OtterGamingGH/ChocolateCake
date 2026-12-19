# Beginner Developer Guide

## 1. What are we trying to build?

The goal is to run **Plague Inc: Evolved** on a real PlayStation Vita.

We use three testing environments:

1. **Linux/host tests** help us find bugs quickly.
2. **Vita3K** helps us check whether the Vita application starts and behaves in an emulator.
3. **A physical PS Vita** tells us whether the controls, graphics, sound, memory use and performance work on the actual console.

A pass in one environment does not automatically mean the others will pass.

## 2. How does ChocolateCake work?

A normal Unity game is usually built for its target platform using Unity's editor and platform support package. ChocolateCake takes a different route.

The project uses the original game's managed C# code with an embedded Mono runtime. It implements the Unity behavior that this game needs and adapts platform-specific features for the Vita. It also translates the game's native simulation plugin so it can run on the Vita's ARM processor.

In simple terms:

- The original game files provide the game content and managed game logic.
- The Mono runtime executes the C# code.
- The compatibility layer provides the Unity-style features used by the game.
- Native Vita code handles console services such as graphics, sound, input and startup.
- The packaging tools prepare the VPK and the separate game-data pack.

This is an experimental compatibility project, not a complete implementation of Unity.

## 3. Where should I look?

| If you want to work on... | Start here |
| --- | --- |
| Startup, Vita controls or system services | `vita/main.c`, `vita/intro.c`, `vita/audio.c` |
| Graphics and drawing | `vita/graphics.c`, `vita/ngui_draw.c`, `runtime/Materials.cs`, `runtime/NguiMenu.cs` |
| Input handling | `hybrid/input/`, `runtime/Controls.cs`, `runtime/HudInput.cs` |
| Menus and navigation | `player/Menu.cs`, `runtime/TitleRoutes.cs`, `runtime/OriginalUi.cs` |
| Campaign behavior | `runtime/ClassicSession.cs`, `player/CampaignView.cs` |
| Unity-compatible behavior | `runtime/Scene.cs`, `runtime/Behaviours.cs`, `runtime/Transforms.cs` |
| Native simulation plugin | `plugin/`, `tools/dn2cpp.sh` |
| Building and packaging | `tools/stage.sh`, `vita/build.sh`, `tools/vita_package.py` |
| Automated checks | `tests/` |

These are starting points, not isolated modules. Before changing a feature, follow its calls into the other folders and check the relevant test notes.

## 4. Important terms

- **VPK:** the installable PS Vita application package.
- **VitaSDK:** the tools used to build native PS Vita software.
- **Mono:** a runtime that executes managed .NET/C# code.
- **Managed code:** code executed by a runtime such as Mono.
- **Native code:** code compiled for the console's processor and system libraries.
- **Unity API:** functions and types that Unity games use, such as transforms, scenes, materials and input.
- **Staging:** preparing a clean copy of the game files and assets for the build.
- **Regression test:** a test that checks an existing feature still works after a change.
- **Baseline:** the exact game, engine and tool versions used as the reference for development.
- **Vita3K:** a PS Vita emulator. It is useful, but it is not a replacement for testing on the console.

## 5. Safe rules for making changes

1. Read [AGENTS.md](AGENTS.md) before building or editing.
2. Work on a separate branch. Keep `main` as the clean integration branch.
3. Make one focused change at a time.
4. Do not modify the original PC game installation. Stage a copy.
5. Do not add proprietary game files, saves, private logs or generated packages to Git.
6. Run the smallest relevant test first, then broader tests.
7. Keep a checkpoint before a major change.
8. Record whether a result came from Linux, Vita3K or a physical Vita.
9. Do not describe a feature as working on Vita until it has been tested on the console.
10. Explain unfamiliar terms in comments or documentation when they are needed to understand a change.

## 6. A good first contribution

A safe first task is to improve a small piece of documentation or add a focused regression test. Before changing rendering, simulation or save behavior, identify:

- The original game method or serialized asset involved.
- The ChocolateCake code that handles it.
- The expected behavior.
- The test that can confirm the change.
- Any physical Vita check that is still required.

For version details, see [BASELINES.md](BASELINES.md). For log and comment tags, see [DEBUGGING.md](DEBUGGING.md).
