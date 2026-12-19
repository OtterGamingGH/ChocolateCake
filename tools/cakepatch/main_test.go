package main

import (
	"archive/zip"
	"bytes"
	"crypto/sha256"
	"fmt"
	"os"
	"path/filepath"
	"reflect"
	"sort"
	"strings"
	"testing"
)

func hashStr(s string) string { return fmt.Sprintf("%x", sha256.Sum256([]byte(s))) }

func release(files map[string]string) (manifest, id, mark string) {
	keys := []string{}
	for name := range files {
		keys = append(keys, name)
	}
	sort.Strings(keys)
	for _, name := range keys {
		manifest += hashStr(files[name]) + "  " + name + "\n"
	}
	id = hashStr(manifest)
	return manifest, id, "01.25 " + id + "\n"
}

func write(t *testing.T, name, data string) {
	t.Helper()
	if e := os.MkdirAll(filepath.Dir(name), 0755); e != nil {
		t.Fatal(e)
	}
	if e := os.WriteFile(name, []byte(data), 0644); e != nil {
		t.Fatal(e)
	}
}

type entry struct {
	name, data string
	mode       os.FileMode
}

func overlayFile(t *testing.T, name string, entries []entry) {
	t.Helper()
	f, e := os.Create(name)
	if e != nil {
		t.Fatal(e)
	}
	z := zip.NewWriter(f)
	for _, entry := range entries {
		h := &zip.FileHeader{Name: entry.name, Method: zip.Deflate}
		h.SetMode(entry.mode)
		w, e := z.CreateHeader(h)
		if e != nil {
			t.Fatal(e)
		}
		if _, e = w.Write([]byte(entry.data)); e != nil {
			t.Fatal(e)
		}
	}
	if e := z.Close(); e != nil {
		t.Fatal(e)
	}
	if e := f.Close(); e != nil {
		t.Fatal(e)
	}
}

func filesIn(t *testing.T, root string) map[string]string {
	t.Helper()
	files := map[string]string{}
	err := filepath.WalkDir(root, func(p string, d os.DirEntry, e error) error {
		if e != nil {
			return e
		}
		if d.IsDir() {
			return nil
		}
		b, e := os.ReadFile(p)
		if e != nil {
			return e
		}
		rel, e := filepath.Rel(root, p)
		if e != nil {
			return e
		}
		files[filepath.ToSlash(rel)] = string(b)
		return nil
	})
	if err != nil {
		t.Fatal(err)
	}
	return files
}

func TestCLI(t *testing.T) {
	for _, test := range []struct {
		name   string
		mutate func(*testing.T, string, string, []entry) []entry
		err    string
	}{
		{name: "success"},
		{name: "wrong base pack ID", err: "wrong pack ID"},
		{name: "wrong target pack ID", err: "wrong pack ID"},
		{name: "changed base bytes still verified", err: "SHA-256 mismatch", mutate: func(t *testing.T, base, _ string, e []entry) []entry {
			write(t, filepath.Join(base, "Runtime", "patch.dll"), "same-size bad")
			return e
		}},
		{name: "bad overlay data", err: "SHA-256 mismatch", mutate: func(t *testing.T, _, _ string, e []entry) []entry { e[0].data = "bad"; return e }},
		{name: "bad unchanged file", err: "SHA-256 mismatch", mutate: func(t *testing.T, b, _ string, e []entry) []entry {
			write(t, filepath.Join(b, "Content", "unchanged"), "invalid")
			return e
		}},
		{name: "bad overlay manifest", err: "manifest SHA-256", mutate: func(t *testing.T, _, _ string, e []entry) []entry { e[len(e)-2].data += "\n"; return e }},
		{name: "missing changed file", err: "missing changed file", mutate: func(t *testing.T, _, _ string, e []entry) []entry { return e[1:] }},
		{name: "duplicate", err: "conflicting pack path", mutate: func(t *testing.T, _, _ string, e []entry) []entry { return append(e, e[0]) }},
		{name: "case alias", err: "conflicting pack path", mutate: func(t *testing.T, _, _ string, e []entry) []entry {
			return append(e, entry{"Evolved/Runtime/PATCH.dll", "blob", 0644})
		}},
		{name: "zip traversal", err: "invalid overlay member", mutate: func(t *testing.T, _, _ string, e []entry) []entry {
			return append(e, entry{"Evolved/Runtime/../../save", "blob", 0644})
		}},
		{name: "zip symlink", err: "invalid overlay member", mutate: func(t *testing.T, _, _ string, e []entry) []entry {
			return append(e, entry{"Evolved/Runtime/link", "blob", os.ModeSymlink | 0777})
		}},
		{name: "save path in zip", err: "invalid overlay member", mutate: func(t *testing.T, _, _ string, e []entry) []entry {
			return append(e, entry{"Evolved/Saves/profile", "blob", 0644})
		}},
		{name: "unlisted save-like file in zip", err: "unlisted file", mutate: func(t *testing.T, _, _ string, e []entry) []entry {
			return append(e, entry{"Evolved/Content/save.bin", "blob", 0644})
		}},
		{name: "will not overwrite", err: "output already exists", mutate: func(t *testing.T, _, out string, e []entry) []entry {
			write(t, filepath.Join(out, "keep"), "existing")
			return e
		}},
		{name: "no output inside base", err: "outside the base pack"},
	} {
		t.Run(test.name, func(t *testing.T) {
			tmp := t.TempDir()
			base, out, delta := filepath.Join(tmp, "Base Pack", "Evolved"), filepath.Join(tmp, "Updated Pack"), filepath.Join(tmp, "update.zip")
			old := map[string]string{"Content/unchanged": "shared", "Runtime/patch.dll": "old"}
			md, from, m := release(old)
			for k, v := range old {
				write(t, filepath.Join(base, filepath.FromSlash(k)), v)
			}
			write(t, filepath.Join(base, "Content", "pack.id"), m)
			write(t, filepath.Join(base, list), md)
			write(t, filepath.Join(base, "Saves", "profile"), "save data")
			write(t, filepath.Join(base, "Content", "save.bin"), "unlisted data")
			next := map[string]string{"Content/unchanged": "shared", "Runtime/patch.dll": "new", "Content/added": "addition"}
			md, to, m := release(next)
			es := []entry{{"Evolved/Runtime/patch.dll", "new", 0644}, {"Evolved/Content/added", "addition", 0644}, {"Evolved/" + list, md, 0644}, {"Evolved/" + marker, m, 0644}}
			if test.mutate != nil {
				es = test.mutate(t, base, out, es)
			}
			overlayFile(t, delta, es)
			prior := filesIn(t, base)
			if test.name == "wrong base pack ID" {
				from = hashStr("wrong")
			}
			if test.name == "wrong target pack ID" {
				to = hashStr("wrong")
			}
			if test.name == "no output inside base" {
				out = filepath.Join(base, "changed")
			}
			var stdout, stderr bytes.Buffer
			rc := run([]string{"--base", base, "--overlay", delta, "--out", out, "--from", from, "--to", to}, &stdout, &stderr)
			if test.err != "" {
				if rc != 1 || !strings.Contains(stderr.String(), test.err) {
					t.Fatalf("expected failure %q; got rc=%d %s %s", test.err, rc, &stdout, &stderr)
				}
				if test.name != "will not overwrite" {
					if _, e := os.Lstat(out); !os.IsNotExist(e) {
						t.Fatal("failed update left output", e)
					}
				} else if !reflect.DeepEqual(filesIn(t, out), map[string]string{"keep": "existing"}) {
					t.Fatal("existing output changed")
				}
			} else {
				if rc != 0 || !strings.Contains(stdout.String(), "Verified 3 files.") {
					t.Fatalf("rc=%d %s %s", rc, &stdout, &stderr)
				}
				next[list] = md
				next[marker] = m
				if got := filesIn(t, filepath.Join(out, "Evolved")); !reflect.DeepEqual(got, next) {
					t.Fatalf("output mismatch: %v", got)
				}
			}
			if !reflect.DeepEqual(filesIn(t, base), prior) {
				t.Fatal("read-only base changed")
			}
			if leftovers, e := filepath.Glob(filepath.Join(tmp, ".cakepatch-*")); e != nil || len(leftovers) != 0 {
				t.Fatal("staging files left behind", leftovers, e)
			}
		})
	}
}

func TestUnsafeNames(t *testing.T) {
	for _, name := range []string{"Evolved/Content/A", "Content/../../saves", "Content/a:b", "Content/AUX.bin", "Runtime/dir.", "Runtime/a\\b", "licenses/hello\x00", "Content/file name", "Content/sub//data", "Content/dir/CON"} {
		if filename(name) {
			t.Errorf("accepted %q", name)
		}
	}
	for _, names := range [][]string{{"Content/x/y", "Content/X/z"}, {"Content/x", "Content/x/y"}, {"Content/x/y", "Content/x"}, {"Content/Pack.id"}} {
		files := map[string]string{}
		for _, name := range names {
			files[name] = "dummy"
		}
		m, id, v := release(files)
		if _, e := parsePack([]byte(m), []byte(v), id); e == nil {
			t.Errorf("accepted name conflict %q", names)
		}
	}
}

func TestReadOnlyBaseRejectsSymlink(t *testing.T) {
	tmp := t.TempDir()
	if e := os.Mkdir(filepath.Join(tmp, "Content"), 0755); e != nil {
		t.Fatal(e)
	}
	write(t, filepath.Join(tmp, "secret"), "never-opened")
	if e := os.Symlink(filepath.Join(tmp, "secret"), filepath.Join(tmp, "Content", "file")); e != nil {
		t.Skip("cannot create symlink:", e)
	}
	root, e := os.OpenRoot(tmp)
	if e != nil {
		t.Fatal(e)
	}
	defer root.Close()
	if f, e := openBase(root)("Content/file"); e == nil {
		f.Close()
		t.Fatal("opened symbolic link")
	}
}
