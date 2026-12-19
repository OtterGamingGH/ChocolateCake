# ChocolateCake Repository Audit

> **Status: In progress — structural, targeted source and tooling passes.**
>
> This is a static review record, not a claim that every line has been reviewed or that the project builds. Findings distinguish observed behavior from possible impact and recommended validation.

## Audit target and freshness

- Documentation branch: [`docs/beginner-baseline`](https://github.com/Wonka15/chocolatecake/tree/docs/beginner-baseline)
- Documentation changes are maintained on the `docs/beginner-baseline` branch.
- Upstream source inspected for the latest targeted passes: [OtterGamingGH/ChocolateCake](https://github.com/OtterGamingGH/ChocolateCake), `main` at `79a4972b3117760d78a14b3d6560b5da06842424`
- The PR branch contains the documentation commits described here. It is **2 upstream commits behind** current upstream `main`: the two commits after the merge base concern startup display/intro ordering and restored map germ/transport visuals. The documentation branch has not been rebased or merged with those changes in this pass. Recheck branch freshness before merging.
- The source findings below refer to the latest upstream files inspected, not to a claim that the two newer upstream commits are present in the documentation branch.

## 1. Inventory and repository structure

The initial recursive tree inventory recorded 541 entries (487 files and 54 directories) in the earlier audited snapshot, including 82 C# files, 39 C files, 12 C++ files, 44 header files, 106 Python files, 57 shell scripts and 14 include fragments. It counted 165 files under `tests/`, including source, scripts, fixtures and documentation—not 165 executable tests.

The latest upstream tree was rechecked for CI and formatting configuration:

- No `.github/workflows/` workflow was found.
- No root `.editorconfig`, `.clang-format`, `.clang-tidy`, `pyproject.toml`, `pytest.ini`, pre-commit configuration or shared requirements file was found.
- Relevant subsystems include `vita/`, `runtime/`, `player/`, `hybrid/`, `plugin/`, `tools/`, `linux/` and `tests/`.

These are inventory observations, not a full line-by-line audit of every file.

## 2. Findings

### AUD-001 — Logging levels and output format do not yet match the proposed convention

**Priority:** High  
**Files:** `hybrid/core/log.h`, `hybrid/core/log.cpp`, `runtime/Logging.cs`, `DEBUGGING.md`, `CODE-QUALITY.md`

The native logger declares `Info`, `Warn` and `Error`. Its formatter emits compact I/W/E prefixes and the supplied tag; it does not emit the documented `[LEVEL][#TAG]` format, and the inspected native logger contains no ANSI color implementation. The managed logging bridge forwards a plain level string and message through `Platform.Status`.

**Impact:** the documentation describes five levels and a hashtag convention while the implementation exposes a three-level API and a different output format. Host probes or log parsers may depend on the current format.

**Recommendation:** map call sites and consumers before changing the API. Design a backward-compatible formatter or versioned migration. Add color only at a terminal presentation boundary; keep log files and machine-readable output plain text. Preserve the logger's existing asynchronous writer and emergency-path guarantees.

**Validation:** dedicated native logger tests, host parser tests, redirected plain-text output, terminal color output, emergency/crash path tests and Vita build/smoke checks.

### AUD-002 — Agent instruction files are duplicated and partly stale

**Priority:** High  
**Files:** `AGENTS.md`, root agent entry points and tool-specific instruction files under `.github/`, `.cursor/`, `.amazonq/`, `.clinerules/`, `.continue/`, `.junie/`, `.kiro/`, `.roo/` and `.windsurf/`

The documentation branch updated 16 agent instruction entry points to point to the shared quality standard. This is **addressed at the documentation level**, pending verification that each supported tool discovers its file and applies the shared instructions.

**Recommendation:** keep tool-specific files short and avoid duplicating common rules. Retain only instructions genuinely specific to that tool. Verify discovery paths before deleting or renaming any entry point.

### AUD-003 — Source formatting and readability are inconsistent in sampled files

**Priority:** High  
**Files sampled:** `vita/main.c`, `runtime/Scene.cs`, `runtime/Behaviours.cs`, `runtime/Transforms.cs`, `runtime/Logging.cs`, `runtime/ClassicSession.cs`, `player/CampaignView.cs`, `plugin/lift.py`

The earlier sample found compressed declarations and control flow, inconsistent spacing and long lines. Recorded counts over 120 characters included 15 in `runtime/Scene.cs`, 42 in `runtime/ClassicSession.cs`, 33 in `player/CampaignView.cs`, 5 in `vita/main.c`, and 6 in `plugin/lift.py` (one 295 characters). These are readability indicators, not proof of functional defects.

**Recommendation:** format incrementally by subsystem, preserving ABI, serialization and platform behavior. Add comments for ownership, lifetime, units, ordering and non-obvious compatibility decisions. Avoid mass formatting until style rules and expected diff impact are agreed.

### AUD-004 — No repository CI workflow was found

**Priority:** High  
**Files:** `.github/`

The latest upstream tree inspection found no `.github/workflows/` directory.

**Impact:** there is no repository-native workflow visible for asset-free unit tests, shell syntax, whitespace or documentation checks.

**Recommendation:** introduce CI in stages. Begin with checks that do not need proprietary game files or VitaSDK. Keep VitaSDK, game-data-dependent, Vita3K and physical-device checks separate and clearly labeled. Never describe host CI as proof of Vita compatibility.

**Validation:** run workflows on a clean hosted runner and confirm they do not require proprietary inputs.

### AUD-005 — Root project license and reuse terms need an explicit owner decision

**Priority:** High  
**Files:** repository root, `README.md`, `hybrid/LICENSE`, `hybrid/THIRD_PARTY_NOTICES`

The current upstream README explicitly says the source snapshot does not assign a new project-wide license. No root `LICENSE`, `LICENSE.txt` or `COPYING` file was found, and repository metadata does not identify a project license. The `hybrid/LICENSE` file is an MIT license for Radical's own code as described by the adjacent third-party notice; it does not license the entire repository.

**Impact:** adding a generic root MIT/GPL file without authority could falsely imply permission to relicense upstream code, contributions or third-party components.

**Recommendation:** preserve OtterGamingGH attribution and all component notices. Ask the original project owner to confirm the intended project-wide license and exact attribution terms. Add a root license only after ownership, contributor rights, exclusions and third-party compatibility are confirmed. See [LICENSING.md](LICENSING.md).

### AUD-006 — Ignore rules are minimal and should be checked against local build inputs

**Priority:** Medium  
**File:** `.gitignore`

Existing rules cover selected evidence, VPK/ELF/log files and Python caches. The build workflow handles proprietary game data and generated artifacts.

**Impact:** contributors could accidentally stage game data, local binaries, temporary build products or logs if they create them inside the checkout.

**Recommendation:** keep stage, SDK, saves, emulator modules and build outputs outside the source tree. Add narrow ignore rules only after confirming actual output paths; avoid broad patterns that hide legitimate fixtures or source.

### AUD-007 — No shared language-format configuration was found

**Priority:** Medium  
**Files:** repository root and language-specific source directories

The latest tree inventory found no root `.editorconfig`, `.clang-format`, `.clang-tidy`, Python formatter/linter configuration, pre-commit configuration or shared requirements file.

**Impact:** contributors and agents have no machine-readable style baseline.

**Recommendation:** agree language-specific conventions first, then add conservative configuration and pin tool versions. Avoid rewriting vendor or generated files.

### AUD-008 — The native logger has test hooks but no dedicated logger test was found

**Priority:** High  
**Files:** `hybrid/core/log.cpp`, `hybrid/core/log.h`, `tests/`

The logger exposes test hooks for device writes, writer startup failure, condition-variable notifications, queue contention and emergency-path state. The inspected test inventory did not show a dedicated logger test source, and the inspected host harness did not call these hooks.

**Impact:** concurrency and emergency behavior are important to crash diagnostics but do not have an obvious dedicated regression suite.

**Recommendation:** add deterministic tests for partial/failed writes, queue saturation, NOWAIT drops, writer-start failure, flush/close ordering, emergency entry, concurrent callers and plain-text output. Do not rewrite the logger before tests define its expected behavior.

### AUD-009 — The runtime scene reader needs bounded-input validation

**Priority:** Medium  
**Files:** `runtime/Scene.cs:43–54`, `tools/scene.py:30–38`

The CCS1 reader checks the node count but reads name lengths and child counts directly from the file and allocates arrays from those values. It does not visibly enforce bounds for those fields, guarantee exact name reads, validate all parent/child references before use, or reject trailing bytes. The paired writer emits the expected layout but does not document explicit maximum values for these fields. No dedicated scene parser test file was found in the inspected test tree.

**Impact:** malformed or truncated staged data can cause low-level exceptions or excessive allocations instead of a bounded validation error. The package manifest reduces accidental corruption risk but does not replace parser validation.

**Recommendation:** document the CCS1 layout and limits. Add a validation pass for node count, name byte length, child count, exact reads, ID/reference consistency and end-of-file. Add synthetic malformed fixtures before changing the format.

**Validation:** valid fixture, truncated header/name/vector/child arrays, negative and oversized lengths/counts, duplicate IDs, invalid references and a normal stage from matching local game data.

### AUD-010 — TextStore index entries are trusted without validating the binary payload bounds

**Priority:** Medium  
**Files:** `runtime/TextStore.cs:14–39`, `tools/resources.py:7–27`

`TextStore.Load` reads `texts.tsv`, splits tab-delimited rows and parses IDs, offsets and sizes without visibly checking the expected field count, numeric ranges, file length, overlapping ranges or whether each offset-plus-size fits within `texts.bin`. `Bytes` seeks to the recorded offset and detects a short read, but the validation occurs only when the asset is requested. The generator writes offsets and sizes from extracted TextAssets but does not perform a complete output/index consistency check. No dedicated TextStore test file was found in the inspected test tree.

**Impact:** a damaged or mismatched text index can fail later during gameplay with parsing, seek or allocation exceptions. A mismatch between the index and payload may be harder to diagnose than a clear startup validation error.

**Recommendation:** validate TSV column counts and integer ranges during load; verify every range is non-negative and within the packed file length; reject duplicates/overlaps if the format requires sequential unique entries; and verify the generator wrote exactly the declared number of bytes. Add synthetic good/bad index fixtures.

**Validation:** missing fields, extra fields, malformed integers, negative offsets/sizes, overflow, out-of-file ranges, truncated payload, duplicate IDs and a normal generated resource pack.

### AUD-011 — Asset extraction tools rely on assertions for some input validation

**Priority:** Medium  
**Files:** `tools/resources.py:7–27`, `tools/scene.py:17–18, 30–38`

The resource and scene generators use Python `assert` statements to check expected Unity object types and resource classes. Assertions can be disabled when Python runs with optimization enabled, and they do not provide the same deliberate, contextual error messages as explicit validation. The resource string reader also relies on low-level `struct.unpack_from` and slicing behavior for bounds failures.

**Impact:** unexpected or mismatched game input may produce opaque exceptions or, under optimized Python, skip checks intended to stop extraction. The build guide expects matching game inputs, so this is a robustness concern rather than evidence of malicious input handling.

**Recommendation:** replace input-validation assertions with explicit exceptions that identify the file, object and expected type. Add bounds checks for length-prefixed strings and raw TextAsset payloads. Keep assertions only for internal invariants that should never depend on external data.

**Validation:** malformed/truncated Unity metadata fixtures and normal extraction from the exact pinned game baseline.

### AUD-012 — The translated plugin uses a fixed emulated stack without visible bounds instrumentation

**Priority:** Medium  
**Files:** `plugin/wrappers.py:22`, `plugin/abi.h:1–7`, `plugin/machine.h:7–9`, `plugin/lift.py:64–72`

The generated ARM wrappers allocate a 4 KiB byte array for the translated x86-64 guest stack and initialize the emulated stack pointer near its upper end. The ABI helper advances the emulated RSP for returns, while the generic address helper maps known image addresses and otherwise returns the supplied address as a host pointer. The translator checks that static RAM varnodes fall inside its expected image region, but the inspected path does not visibly enforce lower/upper bounds for guest stack accesses or record stack high-water usage.

**Impact:** if the fixed translated plugin ever uses more stack than the wrapper reserves, guest stack operations could write outside the local stack array and corrupt the host process. This is a bounded-input/runtime-hardening question for a fixed known plugin image, not evidence that the current game build actually exceeds the stack allocation.

**Recommendation:** establish the maximum stack depth for every translated entry point and callback path from the exact pinned plugin. Add debug-only stack canaries or guarded bounds checks around the emulated stack, verify the x86-64 callback stack alignment/argument layout, and fail with a clear diagnostic instead of allowing an out-of-range access. Keep any instrumentation out of release performance paths unless required.

**Validation:** exercise every exported entry point and callback with the pinned plugin, collect stack high-water marks, test a deliberately overflowing synthetic translated function, and run host sanitizers where possible.

## 3. Areas reviewed in the later passes

### Native startup, audio and graphics

Inspected `vita/main.c`, `vita/audio.c`, `vita/audio_device.inc`, `vita/audio_stream.inc`, `vita/graphics.c` and related headers. The audio path uses bounded buffers, separate streaming/mixing/output work, atomic counters and platform-specific thread/semaphore handling. The inspected code includes recovery and diagnostics paths. No specific functional defect is asserted from this sample; lifecycle and timing behavior still require execution on the intended host and hardware.

The test tree includes focused audio checks such as `tests/audio.sh`, `tests/audio_device.sh` and `tests/audio_mix.sh`. Their presence is not a claim that they were run during this audit.

### Archive and packaging tools

Inspected `tools/cakearchive.py`, `tools/vita_package.py`, `tools/stage.sh`, and `tests/test_cakearchive.py` plus the synthetic Vita spread packaging test. The archive code has explicit size/record limits, exact-read helpers, hashes and no-overwrite publication behavior. The archive test fixture covers truncation, mutation, trailing bytes, oversized payloads, symlink output and exact round trips. Packaging validates several staged paths and payload manifests. This is a targeted static review, not a complete proof of archive safety or a runtime test result.

### Scenario installation

Inspected `runtime/ScenarioArchive.cs`. The installer uses a temporary directory, limits entry count and extracted bytes, rejects absolute/traversal paths, detects duplicate kept filenames case-insensitively and moves the completed directory into place only after checking scenario metadata. No defect is asserted from this sample.

### Scene and text resource readers

Inspected `runtime/Scene.cs`, `tools/scene.py`, `runtime/TextStore.cs` and `tools/resources.py`. Findings AUD-009 through AUD-011 record missing explicit validation and test gaps as hardening targets, not demonstrated exploits.

## 4. Safety and compatibility rules

1. Do not mass-reformat or rename large groups of source files in one unreviewed change.
2. Do not alter title ID, save paths, serialized IDs, binary layouts, native ABI, Unity binding signatures or package manifests without targeted evidence and tests.
3. Do not run proprietary game binaries as part of static inspection.
4. Do not add proprietary game data, private saves, credentials or generated packages to Git.
5. Keep source-quality cleanup separate from functional fixes where practical.
6. Give each finding a file reference, impact, confidence and validation plan.
7. Mark checks **not run** when the required environment or hardware is unavailable.
8. Preserve OtterGamingGH attribution and all applicable third-party notices.

## 5. Completion criteria

The audit is complete only when:

- Every tracked source and script file has been reviewed, or explicitly classified as generated/vendor/binary and excluded with a reason.
- Findings are triaged and linked to precise files and lines.
- The logger and agent instructions use one consistent, documented contract.
- CI covers checks that can run without proprietary inputs.
- Formatting and comment improvements are made in small subsystem commits.
- Relevant tests and build checks have recorded results.
- Remaining Vita3K and physical-hardware checks are clearly listed and not represented as passed.

## 6. Audit log

| Pass | Scope | Result |
| --- | --- | --- |
| 1 | Recursive tree inventory, branch/upstream comparison, README, contributor guidance and representative source files | Initial structural findings recorded. |
| 2 | Agent instruction files and README navigation | Updated 16 agent instruction entry points to reference shared standards. |
| 3 | Logger API/output, source readability, test inventory, CI and license inventory | Confirmed logger contract mismatch, readability hotspots, no workflow and no root license. |
| 4 | Formatting configuration and logger test-hook coverage | No shared formatter/linter configuration or dedicated logger test source found. |
| 5 | CCS1 scene reader and paired writer | Recorded AUD-009 as a parser hardening target. |
| 6 | Native startup, audio, graphics, archive/package tools and scenario installer | Targeted static review completed; no new confirmed functional defect asserted in these sampled paths. |
| 7 | TextStore index/payload and Unity resource/scene generators | Added AUD-010 and AUD-011 for explicit input validation and synthetic test coverage. |
| 8 | Upstream license and branch freshness | Confirmed no project-wide license is specified upstream; documentation branch is two commits behind current upstream main. |
| 9 | Plugin translation, guest ABI wrappers and emulated stack | Recorded AUD-012 as a stack-boundary verification target; no current overflow was demonstrated. |

## 7. Validation status

The inspection described here was static and remote. No C/C++ or C# compilation, Python test suite, shell test suite, VitaSDK build, Vita3K run or physical-device test was executed during these passes. Those results remain **not run**, not passed.

The native logger and audio code contain non-trivial concurrency/lifecycle work. Preserve existing behavior until focused tests and target-specific validation are available.
