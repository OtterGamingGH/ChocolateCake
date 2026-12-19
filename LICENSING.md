# Licensing and Attribution Status

> **Status checked: 2026-12-19.** This page records the repository's visible license files and the limits of what they cover. It is not legal advice.

## Project-wide license status

The upstream repository, [OtterGamingGH/ChocolateCake](https://github.com/OtterGamingGH/ChocolateCake), currently has no root-level `LICENSE`, `LICENSE.txt` or `COPYING` file. Its repository metadata does not identify a project-wide license. The upstream README explicitly says that the source snapshot does not assign a new project-wide license.

**Do not treat the whole ChocolateCake codebase as MIT, GPL, public domain or otherwise open-source licensed based only on the component notices below.** A public GitHub repository, a fork relationship and an attribution request are not substitutes for a license grant.

This fork preserves the upstream licensing position. No root-level license has been added because doing so could falsely imply that the fork owner has authority to license all upstream code and contributions.

## Known component notices

| Location | What the notice says | Scope caution |
| --- | --- | --- |
| `hybrid/LICENSE` | MIT License; copyright notice identifies xob0t, 2026. | The adjacent `hybrid/THIRD_PARTY_NOTICES` describes this as Radical's own code. Do not extend it to unrelated project directories. |
| `hybrid/THIRD_PARTY_NOTICES` | Lists third-party libraries and their terms, including stb (MIT or public domain at licensee's choice), LZ4 (BSD 2-Clause), bcdec (MIT or Unlicense at licensee's choice), xxHash (BSD 2-Clause) and Wuffs (Apache 2.0). | Retain the complete notice and the corresponding upstream license conditions for each component actually used or distributed. |
| `vita/certifi-LICENSE` | Mozilla Public License 2.0 notice for the modified Mozilla CA certificate bundle. | Applies to that certificate bundle, not the project as a whole. |
| `vita/dn2cpp-PAL-LICENSE` | MIT License; copyright notice identifies Takuma Komatsu, 2026. | Applies to that PAL component, not the project as a whole. |
| `vita/mbedtls-LICENSE` | Mbed TLS dual license: Apache-2.0 OR GPL-2.0-or-later. | Applies to Mbed TLS files covered by that notice; preserve the full text. |
| `vita/zstd-LICENSE` | BSD-style license with the three-clause non-endorsement condition (BSD 3-Clause). | Applies to Zstandard files covered by that notice, not the project as a whole. |

This table is an inventory of visible notice files, not a complete software bill of materials or a legal compatibility review. Before distributing a binary, verify which components are actually included in that build and include every notice required by their licenses.

## Game content and trademarks

Plague Inc: Evolved, its game data, executable files, managed assemblies, artwork and other original content belong to their respective rights holders. ChocolateCake's build process expects locally owned game inputs. Do not add proprietary game files, extracted assets, saves, account data or generated game packages to this public repository.

The presence of game-specific code or references does not grant rights to redistribute the game or its assets. Product names and trademarks remain with their respective owners.

## Attribution

The project history and README identify **OtterGamingGH** as the original ChocolateCake project creator and upstream source:

- Original upstream: https://github.com/OtterGamingGH/ChocolateCake
- This fork: https://github.com/Wonka15/chocolatecake

Keep the original attribution visible when forking, adapting or documenting this work. Also retain copyright notices and credit other contributors for their contributions. Attribution is separate from permission: giving credit does not replace the terms of an applicable license.

## What must happen before adding a root LICENSE

1. Ask OtterGamingGH to confirm the intended license for the project-owned code and the exact attribution wording.
2. Confirm who owns or can license each part of the codebase, including contributions from other authors.
3. Inventory vendored and bundled components and check license compatibility and notice obligations.
4. Define exclusions for Plague Inc: Evolved content, third-party code and other materials that the project cannot relicense.
5. Add a root license only after the project owner has authority to grant it and has approved its scope.

Until that decision is documented, the correct project-wide status is **no root license specified**. Do not add a generic MIT or GPL file merely to make GitHub display a license badge.
