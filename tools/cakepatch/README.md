# CakePatch: verified ChocolateCake data updates

CakePatch is a standalone command-line data updater for Windows x86-64 and
Linux x86-64. It does not need Python, Go, Wine, or an internet connection to
run on its intended OS. It applies the existing ChocolateCake overlay ZIP
format to an **already extracted external `Evolved` folder**, not a Steam
installation, VPK, or complete data ZIP.

## Apply an update

1. Keep the original data pack and saves as backups. Get the overlay and its
   **before** and **after** SHA-256 pack IDs from the matching release notes,
   not from inside the overlay. Use the launcher corresponding to the new
   data pack; CakePatch does not install or modify any launcher or VPK.
2. Run one of these commands, replacing the ZIP, paths and SHA-256 placeholders
   with the real values. The output folder must not exist and its parent must
   already exist. Have room for one full copy of the pack.

   Linux:
   ```sh
   chmod +x ./CakePatch-linux-x86_64
   ./CakePatch-linux-x86_64 --base "/path/to/Evolved" --overlay "update.zip" --out "Updated Pack" --from BASE_SHA256 --to TARGET_SHA256
   ```

   Windows PowerShell:
   ```powershell
   .\CakePatch-windows-x86_64.exe --base "D:\Existing Pack\Evolved" --overlay "update.zip" --out "Updated Pack" --from BASE_SHA256 --to TARGET_SHA256
   ```

3. After verification succeeds, use `Updated Pack/Evolved` as the external
   data folder for the matching release (under `ux0:data/` on Vita, beside
   `run.sh` on Linux). Keep your existing saves where they are. Apply
   successive overlays in the order documented by the releases.

CakePatch reads the source but doesn't edit it, and refuses an existing output
folder. It checks every base and target payload file against its manifest,
pins both manifests to the separately supplied IDs, and copies only verified
pack entries. Unlisted files such as saves, logs, and extras do not carry
forward. Normal failures remove staging and leave no partial `Evolved` output;
an interrupted process may leave a hidden `.cakepatch-*` staging directory
that can be removed once the process has stopped. SHA-256 pins detect mismatch
and corruption; they do not prove who published a release. Get the release,
IDs, and executable from a source you trust.

This tool does not generate first-time data from a PC install, distribute any
game assets, select between runtime variants, or validate whether a particular
VPK reaches gameplay. The existing overlay format supports replacing and
adding manifest entries, not deleting them. Use a matching full data pack
if a release cannot be installed by overlay.

## Build and test from source

Use Go 1.25 or newer. No external modules are needed. From the repository root:

```sh
cd tools/cakepatch
go test ./...
go vet ./...
CGO_ENABLED=0 GOOS=linux GOARCH=amd64 go build -trimpath -buildvcs=false -ldflags="-s -w" -o CakePatch-linux-x86_64 .
CGO_ENABLED=0 GOOS=windows GOARCH=amd64 go build -trimpath -buildvcs=false -ldflags="-s -w" -o CakePatch-windows-x86_64.exe .
```

Keep Go's `LICENSE` notice with redistributed executables. The existing
`tools/data_update.py` is still the maintainer's overlay creation tool.
