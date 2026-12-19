// CakePatch prepares verified first installs and applies existing data overlays.
package main

import (
	"archive/zip"
	"bufio"
	"bytes"
	"crypto/sha256"
	"encoding/hex"
	"errors"
	"flag"
	"fmt"
	"io"
	"io/fs"
	"os"
	"path/filepath"
	"sort"
	"strings"
)

const (
	marker      = "Content/pack.id"
	list        = "files.sha256"
	maxMetadata = 4 << 20
	maxFiles    = 16384
	maxPayload  = 8 << 30
	maxPack     = 16 << 30
)

type pack struct {
	files      map[string]string
	list, mark []byte
}

func isHex(s string) bool {
	b, err := hex.DecodeString(s)
	return err == nil && len(b) == sha256.Size && strings.ToLower(s) == s
}

func filename(name string) bool {
	if len(name) > 240 || !fs.ValidPath(name) || name == "." {
		return false
	}
	if name == marker || name == list {
		return true
	}
	if !strings.HasPrefix(name, "Content/") && !strings.HasPrefix(name, "Runtime/") && !strings.HasPrefix(name, "licenses/") {
		return false
	}
	for _, segment := range strings.Split(name, "/") {
		if len(segment) > 100 || strings.HasSuffix(segment, ".") {
			return false
		}
		for _, c := range segment {
			if !(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || strings.ContainsRune("._+-", c)) {
				return false
			}
		}
		if reservedWindowsName(segment) {
			return false
		}
	}
	return true
}

func reservedWindowsName(name string) bool {
	stem, _, _ := strings.Cut(strings.ToUpper(name), ".")
	switch strings.TrimRight(stem, " ") {
	case "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "CLOCK$",
		"COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
		"LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³":
		return true
	}
	return false
}

func outputName(name string) bool {
	if name == "" || strings.HasSuffix(name, ".") || strings.HasSuffix(name, " ") || reservedWindowsName(name) {
		return false
	}
	for _, c := range name {
		if c < 32 || strings.ContainsRune(`<>:"/\|?*`, c) {
			return false
		}
	}
	return true
}

// Register each prefix too: "Content/A/x" and "Content/a/y" conflict on Vita
// and Windows, even when their full path names never match.
type spelling struct {
	exact string
	leaf  bool
}

func addName(seen map[string]spelling, name string) error {
	parts := strings.Split(name, "/")
	for i := 1; i <= len(parts); i++ {
		exact := strings.Join(parts[:i], "/")
		key := strings.ToLower(exact)
		leaf := i == len(parts)
		if prior, ok := seen[key]; ok && (prior.exact != exact || prior.leaf || leaf) {
			return fmt.Errorf("conflicting pack path %q", name)
		}
		seen[key] = spelling{exact, leaf}
	}
	return nil
}

func parsePack(manifest, mark []byte, expected string) (*pack, error) {
	version, id, valid := strings.Cut(strings.TrimSuffix(string(mark), "\n"), " ")
	if !valid || version == "" || len(version) > 32 || !strings.HasSuffix(string(mark), "\n") || !isHex(id) {
		return nil, errors.New("invalid pack.id")
	}
	for _, c := range version {
		if !(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '-' || c == '_') {
			return nil, errors.New("invalid pack version")
		}
	}
	if id != expected {
		return nil, fmt.Errorf("wrong pack ID: got %s, expected %s", id, expected)
	}
	if fmt.Sprintf("%x", sha256.Sum256(manifest)) != id {
		return nil, errors.New("manifest SHA-256 disagrees with pack.id")
	}
	if !bytes.HasSuffix(manifest, []byte("\n")) {
		return nil, errors.New("invalid manifest terminator")
	}
	files := map[string]string{}
	seen := map[string]spelling{}
	_ = addName(seen, list)
	_ = addName(seen, marker)
	in := bufio.NewScanner(bytes.NewReader(manifest))
	for in.Scan() {
		hash, name, ok := strings.Cut(in.Text(), "  ")
		if !ok || !isHex(hash) || !filename(name) || len(files) >= maxFiles {
			return nil, fmt.Errorf("invalid manifest entry %d", len(files)+1)
		}
		if err := addName(seen, name); err != nil {
			return nil, err
		}
		files[name] = hash
	}
	if err := in.Err(); err != nil {
		return nil, err
	}
	if len(files) == 0 {
		return nil, errors.New("manifest is empty")
	}
	return &pack{files, manifest, mark}, nil
}

type opener func(string) (io.ReadCloser, error)

func read(open opener, name string) ([]byte, error) {
	r, err := open(name)
	if err != nil {
		return nil, fmt.Errorf("read %q: %w", name, err)
	}
	defer r.Close()
	b, err := io.ReadAll(io.LimitReader(r, maxMetadata+1))
	if err != nil {
		return nil, fmt.Errorf("read %q: %w", name, err)
	}
	if len(b) > maxMetadata {
		return nil, fmt.Errorf("metadata %q is too large", name)
	}
	return b, nil
}

func metadata(open opener, expected string) (*pack, error) {
	mark, err := read(open, marker)
	if err != nil {
		return nil, err
	}
	manifest, err := read(open, list)
	if err != nil {
		return nil, err
	}
	return parsePack(manifest, mark, expected)
}

func openBase(base *os.Root) opener {
	return func(name string) (io.ReadCloser, error) {
		p := strings.Split(name, "/")
		for i := 1; i <= len(p); i++ {
			info, err := base.Lstat(strings.Join(p[:i], "/"))
			if err != nil {
				return nil, err
			}
			if i != len(p) && !info.IsDir() || i == len(p) && !info.Mode().IsRegular() {
				return nil, fmt.Errorf("not a regular pack path: %q", name)
			}
		}
		return base.Open(name)
	}
}

func indexPatch(z *zip.Reader) (map[string]*zip.File, error) {
	if len(z.File) > maxFiles+2 {
		return nil, errors.New("too many overlay members")
	}
	members := map[string]*zip.File{}
	seen := map[string]spelling{}
	for _, f := range z.File {
		name, ok := strings.CutPrefix(f.Name, "Evolved/")
		if !ok || !filename(name) || !f.Mode().IsRegular() || f.UncompressedSize64 > maxPayload {
			return nil, fmt.Errorf("invalid overlay member %q", f.Name)
		}
		if err := addName(seen, name); err != nil {
			return nil, err
		}
		members[name] = f
	}
	return members, nil
}

func openPatch(members map[string]*zip.File) opener {
	return func(name string) (io.ReadCloser, error) {
		f := members[name]
		if f == nil {
			return nil, fs.ErrNotExist
		}
		return f.Open()
	}
}

func copyChecked(open opener, name, hash string, dst io.Writer, total *int64) error {
	r, err := open(name)
	if err != nil {
		return fmt.Errorf("open %q: %w", name, err)
	}
	defer r.Close()
	h := sha256.New()
	limit := min(maxPayload, maxPack-*total)
	n, err := io.Copy(io.MultiWriter(dst, h), io.LimitReader(r, limit+1))
	if err != nil {
		return fmt.Errorf("read/copy %q: %w", name, err)
	}
	if n > limit {
		return fmt.Errorf("size limit exceeded at %q", name)
	}
	if hex.EncodeToString(h.Sum(nil)) != hash {
		return fmt.Errorf("SHA-256 mismatch: %q", name)
	}
	*total += n
	return nil
}

func cloneFile(dir, name, hash string, open opener, total *int64) error {
	dest := filepath.Join(dir, filepath.FromSlash(name))
	if err := os.MkdirAll(filepath.Dir(dest), 0755); err != nil {
		return err
	}
	f, err := os.OpenFile(dest, os.O_CREATE|os.O_EXCL|os.O_WRONLY, 0644)
	if err != nil {
		return err
	}
	check := copyChecked(open, name, hash, f, total)
	closeErr := f.Close()
	return errors.Join(check, closeErr)
}

func insideDir(root, child string) bool {
	rel, err := filepath.Rel(root, child)
	return err == nil && rel != ".." && !strings.HasPrefix(rel, ".."+string(os.PathSeparator))
}

func resolvedDir(path string) (string, error) {
	abs, err := filepath.Abs(path)
	if err != nil {
		return "", err
	}
	resolved, err := filepath.EvalSymlinks(abs)
	if err != nil {
		return "", err
	}
	info, err := os.Stat(resolved)
	if err != nil {
		return "", err
	}
	if !info.IsDir() {
		return "", fmt.Errorf("not a directory: %q", path)
	}
	return resolved, nil
}

func apply(baseDir, overlay, output, from, to string) (int, error) {
	baseDir, err := resolvedDir(baseDir)
	if err != nil {
		return 0, fmt.Errorf("base directory: %w", err)
	}
	full, err := filepath.Abs(output)
	if err != nil {
		return 0, err
	}
	if !outputName(filepath.Base(full)) {
		return 0, errors.New("choose a new ordinary output folder name")
	}
	parent, err := resolvedDir(filepath.Dir(full))
	if err != nil {
		return 0, fmt.Errorf("output parent must exist: %w", err)
	}
	output = filepath.Join(parent, filepath.Base(full))
	if insideDir(baseDir, output) {
		return 0, errors.New("output must be outside the base pack")
	}
	if _, err := os.Lstat(output); !errors.Is(err, fs.ErrNotExist) {
		if err != nil {
			return 0, err
		}
		return 0, errors.New("output already exists; choose a fresh folder")
	}
	base, err := os.OpenRoot(baseDir)
	if err != nil {
		return 0, err
	}
	defer base.Close()
	source := openBase(base)
	old, err := metadata(source, from)
	if err != nil {
		return 0, fmt.Errorf("base pack: %w", err)
	}
	z, err := zip.OpenReader(overlay)
	if err != nil {
		return 0, fmt.Errorf("overlay ZIP: %w", err)
	}
	defer z.Close()
	members, err := indexPatch(&z.Reader)
	if err != nil {
		return 0, err
	}
	patch := openPatch(members)
	next, err := metadata(patch, to)
	if err != nil {
		return 0, fmt.Errorf("updated pack: %w", err)
	}
	for name := range members {
		if _, ok := next.files[name]; !ok && name != marker && name != list {
			return 0, fmt.Errorf("overlay includes an unlisted file: %q", name)
		}
	}
	for name := range old.files {
		if _, ok := next.files[name]; !ok {
			return 0, fmt.Errorf("overlay cannot remove original pack file %q", name)
		}
	}
	keys := make([]string, 0, len(next.files))
	for name, hash := range next.files {
		if members[name] == nil && old.files[name] != hash {
			return 0, fmt.Errorf("overlay is missing changed file %q", name)
		}
		keys = append(keys, name)
	}
	sort.Strings(keys)

	staging, err := os.MkdirTemp(parent, ".cakepatch-")
	if err != nil {
		return 0, err
	}
	defer os.RemoveAll(staging)
	dir := filepath.Join(staging, "Evolved")
	if err := os.Mkdir(dir, 0755); err != nil {
		return 0, err
	}
	var baseOnly, total int64
	for _, name := range keys {
		open := source
		if members[name] != nil {
			open = patch
			// Validate the base even where the overlay replaces its content.
			if hash, ok := old.files[name]; ok {
				if err := copyChecked(source, name, hash, io.Discard, &baseOnly); err != nil {
					return 0, fmt.Errorf("base pack: %w", err)
				}
			}
		}
		if err := cloneFile(dir, name, next.files[name], open, &total); err != nil {
			return 0, err
		}
	}
	for _, entry := range []struct {
		name string
		data []byte
	}{{list, next.list}, {marker, next.mark}} {
		if err := os.WriteFile(filepath.Join(dir, filepath.FromSlash(entry.name)), entry.data, 0644); err != nil {
			return 0, err
		}
	}

	// Mkdir reserves the output without OS-specific overwrite behavior.
	// Only the fully verified Evolved tree is moved into it, on the same volume.
	if err := os.Mkdir(output, 0700); err != nil {
		return 0, err
	}
	if err := os.Rename(dir, filepath.Join(output, "Evolved")); err != nil {
		return 0, errors.Join(err, os.Remove(output))
	}
	return len(keys), nil
}

func run(args []string, out, errOut io.Writer) int {
	if len(args) > 0 && (args[0] == "first-install" || args[0] == "pack-stage") {
		return runInstall(args[0], args[1:], out, errOut)
	}

	flags := flag.NewFlagSet("CakePatch", flag.ContinueOnError)
	flags.SetOutput(errOut)
	base := flags.String("base", "", "path to the existing extracted Evolved folder (read-only)")
	overlay := flags.String("overlay", "", "path to the release overlay ZIP (read-only)")
	output := flags.String("out", "", "new output folder, which will contain the updated Evolved folder")
	from := flags.String("from", "", "base pack SHA-256 from the release notes")
	to := flags.String("to", "", "target pack SHA-256 from the release notes")
	flags.Usage = func() {
		fmt.Fprintln(errOut, "CakePatch: apply a ChocolateCake data overlay to a fresh, verified copy.\n\nUsage: CakePatch --base Evolved --overlay update.zip --out updated --from SHA256 --to SHA256\n       CakePatch first-install --help\n       CakePatch pack-stage --help")
		flags.PrintDefaults()
	}
	if err := flags.Parse(args); err != nil {
		if errors.Is(err, flag.ErrHelp) {
			return 0
		}
		return 2
	}
	if flags.NArg() != 0 || *base == "" || *overlay == "" || *output == "" || !isHex(*from) || !isHex(*to) || *from == *to {
		flags.Usage()
		return 2
	}
	if n, err := apply(*base, *overlay, *output, *from, *to); err != nil {
		fmt.Fprintln(errOut, "CakePatch:", err)
		return 1
	} else {
		fmt.Fprintf(out, "Verified %d files. Updated Evolved folder: %s\nPack ID: %s\n", n, filepath.Join(*output, "Evolved"), *to)
	}
	return 0
}

func main() { os.Exit(run(os.Args[1:], os.Stdout, os.Stderr)) }
