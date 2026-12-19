package main

import (
	"bytes"
	"crypto/sha256"
	"encoding/hex"
	"encoding/json"
	"os"
	"path/filepath"
	"sort"
	"strings"
	"testing"
)

func fakePlan(t *testing.T, dir string, replacement func(*installPlan), missing string) string {
	t.Helper()
	names := append([]string{}, requiredInstall...)
	sort.Strings(names)
	p := installPlan{Schema: 1}
	for _, name := range names {
		if name == missing {
			continue
		}
		source, ok := planSource(name)
		if !ok {
			t.Fatalf("no mapping for %s", name)
		}
		path := filepath.Join(dir, filepath.FromSlash(source))
		if err := os.MkdirAll(filepath.Dir(path), 0755); err != nil {
			t.Fatal(err)
		}
		payload := []byte("synthetic: " + name)
		if err := os.WriteFile(path, payload, 0644); err != nil {
			t.Fatal(err)
		}
		h := sha256.Sum256(payload)
		p.Manifest += hex.EncodeToString(h[:]) + "  " + name + "\n"
		p.Entries = append(p.Entries, plannedEntry{Name: name, Source: source})
	}
	id := sha256.Sum256([]byte(p.Manifest))
	p.Marker = "fixture " + hex.EncodeToString(id[:]) + "\n"
	if replacement != nil {
		replacement(&p)
	}
	b, err := json.Marshal(p)
	if err != nil {
		t.Fatal(err)
	}
	f := filepath.Join(filepath.Dir(dir), "plan.json")
	if err = os.WriteFile(f, b, 0644); err != nil {
		t.Fatal(err)
	}
	return f
}

func TestFirstInstallPackStage(t *testing.T) {
	parent := t.TempDir()
	stage := filepath.Join(parent, "Stage with spaces")
	plan := fakePlan(t, stage, nil, "")
	output := filepath.Join(parent, "Fresh pack")
	var out, errOut bytes.Buffer
	if code := run([]string{"pack-stage", "--stage", stage, "--plan", plan, "--out", output}, &out, &errOut); code != 0 {
		t.Fatal(code, errOut.String())
	}
	file := filepath.Join(output, "Evolved", "Content", "countries.id")
	content, err := os.ReadFile(file)
	if err != nil || string(content) != "synthetic: Content/countries.id" {
		t.Fatal(err, string(content))
	}
	if _, err := os.Stat(stage); err != nil {
		t.Fatal("source stage vanished", err)
	}
	if code := run([]string{"pack-stage", "--stage", stage, "--plan", plan, "--out", output}, &out, &errOut); code != 1 {
		t.Fatal("existing output accepted", code)
	}
}

func TestRejectMalformedInstallPlans(t *testing.T) {
	for _, which := range []string{"missing required", "wrong pin", "path redirection", "incomplete array", "tampered file"} {
		t.Run(which, func(t *testing.T) {
			parent := t.TempDir()
			stage := filepath.Join(parent, "stage")
			missing := ""
			if which == "missing required" {
				missing = "Content/media/intro.mp4"
			}
			plan := fakePlan(t, stage, func(p *installPlan) {
				if which == "path redirection" {
					p.Entries[0].Source = "../arbitrary.doc"
				}
				if which == "incomplete array" {
					p.Entries = p.Entries[:len(p.Entries)-1]
				}
			}, missing)
			to := ""
			if which == "wrong pin" {
				to = strings.Repeat("a", 64)
			}
			if which == "tampered file" {
				path := filepath.Join(stage, "texts.bin")
				if err := os.WriteFile(path, []byte("tampered"), 0644); err != nil {
					t.Fatal(err)
				}
			}
			output := filepath.Join(parent, "result")
			if _, _, err := packStage(output, stage, plan, to, false); err == nil {
				t.Fatal("invalid install accepted")
			}
			if _, err := os.Stat(output); !os.IsNotExist(err) {
				t.Fatal("partial output left", err)
			}
		})
	}
}
