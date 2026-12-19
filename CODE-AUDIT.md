# ChocolateCake Repository Audit

> **Status: In progress — first-pass inventory and structural review.**
>
> This is an audit record, not a claim that every line has been reviewed or that the project builds. Findings are separated from recommendations, and each item must be verified before code changes are made.

## Audit target

- Repository: [Wonka15/chocolatecake](https://github.com/Wonka15/chocolatecake)
- Branch: `docs/beginner-baseline`
- Audited tree: commit `dcd0bedf1768629ea0e2adee3dae5d445594d469`
- Upstream: [OtterGamingGH/ChocolateCake](https://github.com/OtterGamingGH/ChocolateCake)
- Relationship at the time of inspection: fork branch was 8 commits ahead and 0 commits behind upstream `main`; the comparison listed documentation-only changes. The implementation source therefore remains the upstream snapshot at this audit point.

## 1. Inventory

The recursive Git tree reported:

- 541 entries: 487 files and 54 directories.
- 82 C# files, 39 C files, 12 C++ files, 44 header files, 106 Python files, 57 shell scripts and 14 include fragments.
- 165 files under `tests/`, including source, scripts and documentation.
- Major areas: `vita/`, `runtime/`, `player/`, `hybrid/`, `plugin/`, `tools/`, `linux/` and `tests/`.
- Nine tool-specific instruction locations plus root-level agent instruction files.
- No `.github/workflows/` files were present in the inspected tree.

Counts are file inventory counts, not counts of executable tests or proof of coverage.

## 2. Confirmed first-pass findings

### AUD-001 — Logging levels and output format do not yet match the new convention

**Priority:** High  
**Files:** `hybrid/core/log.h`, `hybrid/core/log.cpp`, `runtime/Logging.cs`, `DEBUGGING.md`, `CODE-QUALITY.md`

The native logger currently declares only `Info`, `Warn` and `Error`. Its formatter emits compact `I`, `W` or `E` prefixes followed by the supplied tag. It does not emit the documented `[LEVEL][#TAG]` format and the inspected native logger source contains no ANSI color implementation. The managed Unity logging bridge forwards a plain level string and message through `Platform.Status`.

**Why it matters:** the documentation now describes a five-level, hashtag-based convention, while the implementation has a three-level API and a different output format. Existing host probes may parse current output, so changing it without checking consumers could break tests and diagnostics.

**Recommended approach:** map existing levels and call sites first; inspect every parser and log consumer; then design a backward-compatible formatter or a versioned migration. Add terminal color only at the console presentation boundary, never to the log file or machine-readable results. Decide whether `DEBUG` and `PERF` should be distinct native levels or tags/structured event types.

**Validation required:** native logger unit tests, host output/parser tests, Vita build, plain-text redirected output, terminal color output, and emergency/crash logging tests.

### AUD-002 — Agent instruction files are duplicated and partly stale

**Priority:** High  
**Files:** `AGENTS.md`, `CLAUDE.md`, `CODEX.md`, `CONVENTIONS.md`, `CURSOR.md`, `GEMINI.md`, `OPENCODE.md`, `QWEN.md`, `.amazonq/rules/evolved.md`, `.clinerules/evolved.md`, `.continue/rules/evolved.md`, `.cursor/rules/evolved.mdc`, `.github/copilot-instructions.md`, `.junie/guidelines.md`, `.kiro/steering/evolved.md`, `.roo/rules/evolved.md`, `.windsurf/rules/evolved.md`

The shared `AGENTS.md` points to `CODE-QUALITY.md`. At the start of the audit, the other instruction files repeated older guidance. In Pass 2, the root-level and tool-specific agent instruction files were updated to point to the shared quality standard. This finding is **addressed at the documentation level**, pending verification that each tool discovers its file as expected.

**Why it matters:** different coding agents may receive inconsistent instructions, causing uneven formatting, comments, tests and hand-offs.

**Recommended approach:** make each tool-specific file a short pointer to the shared `AGENTS.md` and `CODE-QUALITY.md`, retaining only syntax or setup details that are genuinely tool-specific. Check each tool's expected instruction filename and discovery behavior before removing or renaming anything.

**Validation required:** inspect all instruction files after consolidation and confirm each supported agent has a valid entry point.

### AUD-003 — Source formatting is inconsistent in representative native and managed files

**Priority:** High  
**Files sampled:** `vita/main.c`, `runtime/Scene.cs`, `runtime/Behaviours.cs`, `runtime/Transforms.cs`, `runtime/Logging.cs`

The sampled files contain compressed declarations and control flow, inconsistent spacing, and long lines. Representative measurements from the inspected snapshot: `runtime/Scene.cs` has 15 lines over 120 characters; `runtime/ClassicSession.cs` has 42; `player/CampaignView.cs` has 33; `vita/main.c` has 5; `plugin/lift.py` has 6, including one 295-character line. Several C# files combine attributes, declarations and method bodies on single lines. The small `runtime/Logging.cs` bridge has no explanatory comments and compresses its method signature and call. These are readability indicators, not proof of functional defects.

**Why it matters:** code is harder to scan, debug, review and safely modify, particularly for contributors who do not already know the runtime.

**Recommended approach:** format incrementally by subsystem, preserving behavior and established ABI/serialization details. Add comments for ownership, lifetime, coordinate systems, ordering, compatibility workarounds and non-obvious assumptions—not comments that merely restate code. Do not run a repository-wide formatter until language-specific baselines and diff impact are known.

**Validation required:** compare behavior before and after each cleanup; run focused tests and compile the affected target.

### AUD-004 — No repository CI workflow was found

**Priority:** High  
**Files:** `.github/`

The inspected tree contains Copilot instructions but no GitHub Actions workflow under `.github/workflows/`.

**Why it matters:** contributors and coding agents have no visible repository-native automated gate for syntax checks, unit tests, whitespace checks or documentation validation.

**Recommended approach:** introduce CI in stages. Start with checks that can run without proprietary game data or VitaSDK (Python unit tests, shell syntax checks, whitespace and documentation/link checks). Keep VitaSDK, game-data-dependent and hardware tests as clearly labeled optional or separately provisioned jobs. Do not make a workflow claim hardware compatibility.

**Validation required:** run the workflow on a clean GitHub Actions runner and verify that it does not require or expose proprietary game files.

### AUD-005 — Root project license and reuse terms need an explicit decision

**Priority:** High  
**Files:** repository root, `hybrid/LICENSE`, `hybrid/THIRD_PARTY_NOTICES`, `README.md`

The tree contains a license and third-party notices under `hybrid/`, but no root-level project license was present in the inventory. The README correctly warns that the absence of a top-level license is not permission to reuse all code.

**Why it matters:** Otter's attribution request and the project's legal reuse terms are separate matters. A credit request does not create or replace a license, and a fork should not accidentally imply broader permissions than upstream grants.

**Recommended approach:** ask the original project owner to confirm the intended project license and attribution wording before adding a root license. Keep component-specific licenses and notices intact. Do not modify or relocate third-party notices as part of a formatting pass.

### AUD-007 — No shared language-format configuration was found

**Priority:** Medium  
**Files:** repository root and language-specific source directories

The tracked tree does not contain a root `.editorconfig`, `.clang-format`, `.clang-tidy`, Python formatter/linter configuration, pre-commit configuration or shared requirements file. The only CMake files are local test/fixture build definitions.

**Why it matters:** the quality guide asks contributors to follow the established style, but there is no machine-readable baseline for editors or automated checks. This leaves style enforcement to each contributor and agent.

**Recommended approach:** establish language-specific conventions first, then add a conservative `.editorconfig` and narrowly scoped formatter/linter configuration. Keep C/C++ and C# formatting changes separate, pin tool versions and avoid reformatting vendor or generated files. Do not introduce a formatter that rewrites compatibility-sensitive source without reviewing the diff.

**Validation required:** run format/lint checks on a small representative sample, review the output and confirm no generated or third-party files are included.

### AUD-008 — The native logger has test hooks but no dedicated logger test was found

**Priority:** High  
**Files:** `hybrid/core/log.cpp`, `hybrid/core/log.h`, `tests/`

The native logger exposes test hooks for device writes, writer startup failure, condition-variable notifications, queue contention and emergency-path state. The inspected test tree contains no dedicated logger test source, and the inspected host test harness does not call these hooks.

**Why it matters:** the logger has complex concurrency and emergency behavior. Its guarantees are important to crash diagnostics, but the key failure modes are not visibly covered by a dedicated test in the repository inventory.

**Recommended approach:** add a standalone native logger test target that exercises partial writes, failed writes, queue saturation, NOWAIT drops, writer-start failure, flush/close ordering, emergency entry, concurrent callers and plain-text output. Keep tests deterministic with the existing hooks. Do not change the logger implementation as part of adding the tests unless a test demonstrates a specific defect.

**Validation required:** run the logger tests repeatedly under host sanitizers where supported, then run the native Vita build and a focused Vita smoke test.

### AUD-006 — Ignore rules are minimal and should be checked against accidental local inputs

**Priority:** Medium  
**File:** `.gitignore`

Current rules cover the evidence directory except its hash manifest, VPK/ELF/log files and Python cache directories. The contributor guide says staged game data and build outputs should stay outside the source checkout.

**Why it matters:** the repository works with proprietary game inputs and generated artifacts. A contributor could accidentally add staged data, local binaries, temporary build products or logs if they create them inside the checkout.

**Recommended approach:** document the external build-directory requirement prominently and add narrowly scoped ignore rules only after checking the actual build output paths. Avoid broad patterns that could hide legitimate source or test fixtures.

### AUD-009 — The runtime scene reader needs a bounded-input review

**Priority:** Medium  
**Files:** `runtime/Scene.cs`, `tools/scene.py`

The `CCS1` reader checks the node count, but the inspected constructor reads name lengths and child counts directly from the file and allocates arrays from those values. It does not visibly validate negative/oversized lengths, short reads for the name field, parent/child references, duplicate or invalid IDs beyond dictionary insertion behavior, or trailing bytes. The paired Python writer emits the expected layout but does not itself document explicit maximum sizes for these fields.

**Why it matters:** malformed or truncated staged scene data could cause confusing exceptions or excessive allocation rather than a clear, bounded validation failure. The normal package manifest reduces accidental corruption risk, but a parser should still fail predictably.

**Recommended approach:** document the `CCS1` binary layout and its bounds. Add a versioned parser validation pass for node count, name byte length, child count, exact reads, ID/reference consistency and end-of-file. Add synthetic malformed-file tests before changing the format or parser behavior.

**Validation required:** valid scene round-trip fixtures, truncated header/name/vector/child-array tests, negative and oversized length/count tests, duplicate ID and invalid reference tests, plus a normal game-data staging test.

## 3. Areas inventoried but not yet fully reviewed

The following areas require file-by-file review before the audit can be marked complete:

- Native Vita lifecycle, memory allocation, thread use, file I/O, graphics state and audio paths.
- C# Unity compatibility bindings, object lifetime, scene loading, coroutine behavior, serialization and exception paths.
- Player menus, campaign state, save/load and navigation.
- Plugin lifting, generated wrappers, ARM ABI assumptions and translated native code.
- Python archive, asset, shader, packaging and staging tools.
- Shell build, packaging, probe and test scripts.
- Test assertions, test isolation, fixture quality and whether tests cover the failure modes they claim to cover.
- Shader sources, binary assets, licenses, certificates and generated files.
- Historical documentation consistency, broken links, version claims and outdated commands.

## 4. Safety and compatibility rules for the audit

1. Do not reformat or rename large groups of source files in one unreviewed change.
2. Do not alter title ID, save paths, serialized IDs, binary layouts, native ABI, Unity binding signatures or packaging manifests without targeted evidence and tests.
3. Do not run proprietary game binaries as part of static inspection.
4. Do not add proprietary game data, private saves, credentials or generated packages to Git.
5. Keep source-quality cleanup separate from functional fixes whenever practical.
6. Every reported issue must include a file/line reference, impact, confidence and a validation plan.
7. Mark checks as **not run** when the required build environment or hardware is unavailable.
8. Preserve OtterGamingGH's original attribution and all applicable third-party notices.

## 5. Completion criteria

The audit is complete only when:

- Every tracked source and script file has been inventoried and reviewed, or explicitly classified as generated/vendor/binary and excluded with a reason.
- Findings have been triaged by severity and linked to exact files and lines.
- The logger and all agent instructions use one consistent, documented contract.
- CI covers the checks that can run without proprietary inputs.
- Formatting and comment improvements are made in small subsystem commits.
- Relevant tests and build checks have recorded results.
- Remaining Vita3K and physical-hardware checks are clearly listed and not represented as passed.

## 6. Audit log

| Pass | Scope | Result |
| --- | --- | --- |
| 1 | Recursive tree inventory, branch/upstream comparison, README and contributor guidance, representative native/C#/Python/build/logger files | Initial findings AUD-001 through AUD-006 recorded; audit remains in progress. |
| 2 | Agent instruction files and README navigation | Updated 16 agent instruction entry points to reference the shared quality standard; added this audit report to README navigation. No source code changed. |
| 3 | Logger API/output, representative C/C++/C#/Python/plugin/build files, test-tree inventory, CI and license inventory | Confirmed the logging contract mismatch, representative readability hotspots, 165 test-directory files, no GitHub Actions workflow and no root license. Agent instruction cleanup is recorded. No compilation or test execution was performed. |
| 4 | Formatting/lint configuration inventory and logger test-hook coverage | No shared formatter/linter configuration was found. Logger test hooks exist, but no dedicated logger test source or use of those hooks was found in the inspected test harness. Findings AUD-007 and AUD-008 added. |
| 5 | Runtime scene binary reader and paired scene writer | Identified missing visible bounds checks for several untrusted binary fields; recorded AUD-009 as a hardening review target, not a demonstrated exploit. |


## 7. Current implementation note

The native logger is not a blank slate: `hybrid/core/log.cpp` contains a substantial asynchronous writer, emergency path and test hooks, and `hybrid/core/log.h` documents important concurrency guarantees. Preserve this work. The quality audit should improve the public logging contract and presentation without weakening the emergency-path guarantees or making crash logging depend on ANSI output.

The first-pass source inspection was static and remote. No C/C++ or C# compilation, Python test suite, shell test suite, VitaSDK build, Vita3K run or physical-device test was executed during this pass. Those results remain **not run**, not passed.
