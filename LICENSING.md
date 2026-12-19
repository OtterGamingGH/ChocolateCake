# License and attribution

ChocolateCake's original, project-owned source code is licensed by
**OtterGamingGH** under the **GNU General Public License, version 3 only**
(SPDX: `GPL-3.0-only`). See [LICENSE](LICENSE) for the full text.

This grant covers only the code for which the project can grant permission.
It does not replace existing copyright notices, change the licenses of
third-party components, or grant rights to contributions the project
does not own. When a file carries a separate license or notice, retain it
and follow its terms. The root license is not an asset or trademark license.

## Dependencies and separately licensed files

| Component | Terms and scope |
| --- | --- |
| vitaGL | The pinned build carries LGPL version 3. Keep its GNU GPL and LGPL texts and any applicable notices with distributions of that dependency. |
| Radical and the dn2cpp PAL shim | MIT for the covered code. Keep [Radical's license](hybrid/LICENSE), [its third-party notices](hybrid/THIRD_PARTY_NOTICES), and [the PAL notice](vita/dn2cpp-PAL-LICENSE). |
| Mbed TLS | The [component notice](vita/mbedtls-LICENSE) offers Apache-2.0 or GPL-2.0-or-later. |
| Open intro decoder | The replaceable module uses FFmpeg LGPL-2.1-or-later in the documented build. Keep its notices and corresponding source; see [Opening movie on Vita](OPEN-INTRO.md). |
| Other vendored code and data | Separate terms apply, including [curl](vita/curl-COPYING), [Zstandard](vita/zstd-LICENSE), the [certificate bundle](vita/certifi-LICENSE), and the license in the [stb header](vita/vendor/stb_truetype.h). Audit the exact dependencies and options for each binary. |

GPLv3 matches the pinned vitaGL's LGPLv3 version and supports Apache-2.0
components under the [FSF's GPLv3 compatibility guidance](https://www.gnu.org/licenses/quick-guide-gplv3.html).
This choice is not a blanket compatibility or redistribution finding for
every optional toolchain, build input, or assembled binary.

## Game files and artwork

Plague Inc: Evolved, its binaries, managed assemblies, game assets,
extracted assets, and generated outputs that contain original game material
are not covered by this grant. Neither are artwork, icons, trophies,
logos, or trademarks unless an applicable separate grant says otherwise.
Use your own matching PC installation. The license does not authorize
redistribution of proprietary content or platform modules. Before sharing
a binary, check the rights in its actual contents and comply with the
corresponding-source and notice obligations for the code included.

ChocolateCake was created by [OtterGamingGH](https://github.com/OtterGamingGH/ChocolateCake).
Keep attribution and third-party notices with the work. Attribution
is not a substitute for permission.
