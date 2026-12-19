package main

import (
	"bytes"
	"encoding/json"
	"errors"
	"flag"
	"fmt"
	"io"
	"io/fs"
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"strings"
)

type plannedEntry struct {
	Name   string `json:"name"`
	Source string `json:"source"`
}

type installPlan struct {
	Schema   int            `json:"schema"`
	Manifest string         `json:"manifest"`
	Marker   string         `json:"marker"`
	Entries  []plannedEntry `json:"entries"`
}

func planSource(name string) (string, bool) {
	switch {
	case name == "Content/frontend/prefabs.bin":
		return "vita-compact/sce_sys/frontend/prefabs.bin", true
	case strings.HasPrefix(name, "Content/PlagueIncEvolved_Data/"):
		switch name {
		case "Content/PlagueIncEvolved_Data/sharedassets0.assets", "Content/PlagueIncEvolved_Data/sharedassets0.assets.resS":
			return "vita-compact/data/" + strings.TrimPrefix(name, "Content/"), true
		}
	case strings.HasPrefix(name, "Content/frontend/"), strings.HasPrefix(name, "Content/media/"):
		return "sce_sys/" + strings.TrimPrefix(name, "Content/"), true
	case strings.HasPrefix(name, "Runtime/Managed/"), strings.HasPrefix(name, "Runtime/lib/"), strings.HasPrefix(name, "Runtime/etc/"):
		return strings.TrimPrefix(name, "Runtime/"), true
	case strings.HasPrefix(name, "licenses/"):
		return name, true
	default:
		switch name {
		case "Content/bindings.tsv", "Content/countries.id", "Content/countries.txt", "Content/level0.bin", "Content/rear.rgba", "Content/texts.bin", "Content/texts.tsv":
			return strings.TrimPrefix(name, "Content/"), true
		}
	}
	return "", false
}

// These are the canonical packager's minimum runtime inputs plus all
// individually cooked core files. A syntactically valid one-file manifest is
// not a complete first-install data pack.
var requiredInstall = []string{
	"Content/bindings.tsv", "Content/countries.id", "Content/countries.txt",
	"Content/level0.bin", "Content/rear.rgba", "Content/texts.bin", "Content/texts.tsv",
	"Content/PlagueIncEvolved_Data/sharedassets0.assets",
	"Content/PlagueIncEvolved_Data/sharedassets0.assets.resS",
	"Content/frontend/controllers.bin", "Content/frontend/prefabs.bin", "Content/frontend/ngui.bin",
	"Content/media/flow.bin", "Content/media/cloud.rgba", "Content/media/ocean.rgba",
	"Content/media/world.gz", "Content/media/routes.bin", "Content/media/intro.mp4",
	"Content/media/standard_music.pcm", "Content/media/neurax_music.pcm",
	"Content/media/necroa_music.pcm", "Content/media/vampire_music.pcm",
	"Content/media/cure_music.pcm", "Content/media/xenolith_music.pcm",
	"Content/media/simian_music.pcm", "Content/media/menu_music.pcm",
	"Runtime/Managed/Flow.dll", "Runtime/Managed/Player.exe",
	"Runtime/Managed/ChocolateCake.dll", "Runtime/Managed/Assembly-CSharp.dll",
	"Runtime/lib/mono/4.5/mscorlib.dll", "Runtime/etc/mono/config",
	"licenses/Mono-LICENSE", "licenses/vitaGL-COPYING",
}

func loadPlan(file, requiredID string) (*pack, []plannedEntry, string, error) {
	f, err := os.Open(file)
	if err != nil {
		return nil, nil, "", err
	}
	defer f.Close()
	if info, e := f.Stat(); e != nil || !info.Mode().IsRegular() {
		return nil, nil, "", errors.New("install plan must be a regular file")
	}
	const planLimit = 3 * maxMetadata
	b, err := io.ReadAll(io.LimitReader(f, planLimit+1))
	if err != nil || len(b) > planLimit {
		return nil, nil, "", errors.New("install plan is unreadable or oversized")
	}
	dec := json.NewDecoder(bytes.NewReader(b))
	dec.DisallowUnknownFields()
	var plan installPlan
	if err = dec.Decode(&plan); err != nil {
		return nil, nil, "", fmt.Errorf("read install plan: %w", err)
	}
	if dec.Decode(new(any)) != io.EOF || plan.Schema != 1 || len(plan.Manifest) > maxMetadata || len(plan.Entries) > maxFiles {
		return nil, nil, "", errors.New("invalid or unsupported install plan")
	}
	_, id, _ := strings.Cut(strings.TrimSuffix(plan.Marker, "\n"), " ")
	if requiredID != "" && id != requiredID {
		return nil, nil, "", fmt.Errorf("generated data pack ID %s does not match the requested launcher %s", id, requiredID)
	}
	target, err := parsePack([]byte(plan.Manifest), []byte(plan.Marker), id)
	if err != nil {
		return nil, nil, "", err
	}
	for _, name := range requiredInstall {
		if target.files[name] == "" {
			return nil, nil, "", fmt.Errorf("incomplete install plan: missing %q", name)
		}
	}
	if len(plan.Entries) != len(target.files) {
		return nil, nil, "", errors.New("incomplete install plan")
	}
	seen := map[string]bool{}
	for _, ent := range plan.Entries {
		path, ok := planSource(ent.Name)
		if _, found := target.files[ent.Name]; !ok || !found || seen[ent.Name] || ent.Source != path {
			return nil, nil, "", fmt.Errorf("invalid install mapping for %q", ent.Name)
		}
		seen[ent.Name] = true
	}
	return target, plan.Entries, id, nil
}

func newOutput(path string, protected ...string) (string, error) {
	abs, err := filepath.Abs(path)
	if err != nil {
		return "", err
	}
	if !outputName(filepath.Base(abs)) {
		return "", errors.New("choose a new ordinary output folder name")
	}
	parent, err := resolvedDir(filepath.Dir(abs))
	if err != nil {
		return "", fmt.Errorf("output parent must exist: %w", err)
	}
	output := filepath.Join(parent, filepath.Base(abs))
	for _, p := range protected {
		if insideDir(p, output) {
			return "", errors.New("output must be outside every input directory")
		}
	}
	if _, err = os.Lstat(output); !errors.Is(err, fs.ErrNotExist) {
		if err != nil {
			return "", err
		}
		return "", errors.New("output already exists; choose a fresh folder")
	}
	return output, nil
}

func packStage(output, stage, planPath, requiredID string, keep bool) (int, string, error) {
	target, entries, id, err := loadPlan(planPath, requiredID)
	if err != nil {
		return 0, "", err
	}
	base, err := os.OpenRoot(stage)
	if err != nil {
		return 0, "", err
	}
	defer base.Close()
	source := openBase(base)
	work, err := os.MkdirTemp(filepath.Dir(output), ".cakepatch-install-")
	if err != nil {
		return 0, "", err
	}
	defer os.RemoveAll(work)
	build := filepath.Join(work, "Evolved")
	if err = os.Mkdir(build, 0755); err != nil {
		return 0, "", err
	}
	var total int64
	for _, ent := range entries {
		open := func(string) (io.ReadCloser, error) { return source(ent.Source) }
		if err = cloneFile(build, ent.Name, target.files[ent.Name], open, &total); err != nil {
			return 0, "", err
		}
	}
	for _, ent := range []struct {
		name string
		data []byte
	}{{list, target.list}, {marker, target.mark}} {
		if err = os.WriteFile(filepath.Join(build, filepath.FromSlash(ent.name)), ent.data, 0644); err != nil {
			return 0, "", err
		}
	}
	if err = base.Close(); err != nil {
		return 0, "", err
	}
	if err = os.Mkdir(output, 0700); err != nil {
		return 0, "", err
	}
	if err = os.Rename(build, filepath.Join(output, "Evolved")); err != nil {
		return 0, "", errors.Join(err, os.Remove(output))
	}
	if keep {
		if err = os.Rename(stage, filepath.Join(output, "BuildStage")); err != nil {
			return 0, "", errors.Join(err, os.RemoveAll(filepath.Join(output, "Evolved")), os.Remove(output))
		}
	}
	return len(entries), id, nil
}

func existingFile(path string) (string, error) {
	path, err := filepath.Abs(path)
	if err != nil {
		return "", err
	}
	resolved, err := filepath.EvalSymlinks(path)
	if err != nil {
		return "", err
	}
	info, err := os.Stat(resolved)
	if err != nil {
		return "", err
	}
	if !info.Mode().IsRegular() {
		return "", fmt.Errorf("not a file: %q", path)
	}
	return resolved, nil
}

func cook(paths []string, distro string, log io.Writer) error {
	// All values are arguments; do not interpolate untrusted paths into a command.
	command, args := "bash", paths
	if runtime.GOOS == "windows" {
		command = "wsl.exe"
		base := []string{}
		if distro != "" {
			base = append(base, "--distribution", distro)
		}
		base = append(base, "--exec")
		args = append(append([]string{}, base...), "bash")
		for _, path := range paths {
			convert := append(append([]string{}, base...), "wslpath", "-u", "-a", path)
			raw, err := exec.Command(command, convert...).Output()
			if err != nil {
				return fmt.Errorf("translate Windows path in WSL: %w", err)
			}
			linux := strings.TrimSpace(string(raw))
			if !strings.HasPrefix(linux, "/") || strings.ContainsAny(linux, "\n\r\x00") {
				return errors.New("WSL returned an invalid filesystem path")
			}
			args = append(args, linux)
		}
	}
	cmd := exec.Command(command, args...)
	cmd.Stdout, cmd.Stderr = log, log
	if err := cmd.Run(); err != nil {
		return fmt.Errorf("local cooker: %w (check build dependencies and input version above)", err)
	}
	return nil
}

func runInstall(mode string, args []string, out, errOut io.Writer) int {
	flags := flag.NewFlagSet("CakePatch "+mode, flag.ContinueOnError)
	flags.SetOutput(errOut)
	output := flags.String("out", "", "new output folder (will contain Evolved)")
	to := flags.String("to", "", "optional exact manifest SHA-256 required by a known launcher")
	var stage, plan, repo, pc, tc, license, cecil, distro *string
	var keep *bool
	if mode == "first-install" {
		pc = flags.String("pc", "", "read-only PC install or its PlagueIncEvolved_Data directory")
		repo = flags.String("source", "", "trusted matching ChocolateCake source checkout")
		tc = flags.String("toolchain", "", "matching Vita toolchain directory with Mono runtime and notices")
		license = flags.String("vitashark-license", "", "license file for the matching vitaShaRK build")
		cecil = flags.String("cecil", "", "Mono.Cecil.dll (0.11.x) available to the cooker")
		distro = flags.String("wsl", "", "optional configured WSL distro name, Windows only")
		keep = flags.Bool("keep-stage", false, "keep BuildStage to build a launcher that matches regenerated data")
	} else {
		stage = flags.String("stage", "", "previously cooked local stage")
		plan = flags.String("plan", "", "local plan emitted by install_plan.py")
	}
	flags.Usage = func() { fmt.Fprintln(errOut, "CakePatch "+mode); flags.PrintDefaults() }
	if err := flags.Parse(args); err != nil {
		if errors.Is(err, flag.ErrHelp) {
			return 0
		}
		return 2
	}
	if flags.NArg() != 0 || *output == "" || *to != "" && !isHex(*to) ||
		mode == "first-install" && (*pc == "" || *repo == "" || *tc == "" || *license == "" || *cecil == "" || *distro != "" && runtime.GOOS != "windows") ||
		mode == "pack-stage" && (*stage == "" || *plan == "") {
		flags.Usage()
		return 2
	}
	fail := func(err error) int { fmt.Fprintln(errOut, "CakePatch:", err); return 1 }
	var dest, stagePath, planPath string
	kept := false
	if mode == "first-install" {
		input, err := resolvedDir(*pc)
		if err != nil {
			return fail(fmt.Errorf("PC input: %w", err))
		}
		data := input
		if !strings.EqualFold(filepath.Base(data), "PlagueIncEvolved_Data") {
			data, err = resolvedDir(filepath.Join(input, "PlagueIncEvolved_Data"))
			if err != nil {
				return fail(fmt.Errorf("select the PC installation containing PlagueIncEvolved_Data: %w", err))
			}
		}
		if _, err = existingFile(filepath.Join(data, "globalgamemanagers")); err != nil {
			return fail(fmt.Errorf("PC input is incomplete: %w", err))
		}
		source, err := resolvedDir(*repo)
		if err != nil {
			return fail(err)
		}
		toolchain, err := resolvedDir(*tc)
		if err != nil {
			return fail(err)
		}
		dest, err = newOutput(*output, input, data, source, toolchain)
		if err != nil {
			return fail(err)
		}
		script, err := existingFile(filepath.Join(source, "tools", "cakepatch", "cook.sh"))
		if err != nil {
			return fail(fmt.Errorf("matching first-install source: %w", err))
		}
		if !insideDir(source, script) {
			return fail(errors.New("cook script must be in the trusted source checkout"))
		}
		notice, err := existingFile(*license)
		if err != nil {
			return fail(err)
		}
		cecilDLL, err := existingFile(*cecil)
		if err != nil {
			return fail(err)
		}
		scratch, err := os.MkdirTemp(filepath.Dir(dest), ".cakepatch-cook-")
		if err != nil {
			return fail(err)
		}
		defer os.RemoveAll(scratch)
		stagePath = filepath.Join(scratch, "BuildStage")
		planPath = filepath.Join(scratch, "install.json")
		fmt.Fprintln(out, "Cooking local PC assets. This can take several minutes.")
		if err = cook([]string{script, data, toolchain, notice, stagePath, planPath, cecilDLL}, *distro, errOut); err != nil {
			return fail(err)
		}
		kept = *keep
	} else {
		var err error
		stagePath, err = resolvedDir(*stage)
		if err != nil {
			return fail(err)
		}
		planPath, err = existingFile(*plan)
		if err != nil {
			return fail(err)
		}
		dest, err = newOutput(*output, stagePath)
		if err != nil {
			return fail(err)
		}
	}
	n, id, err := packStage(dest, stagePath, planPath, *to, kept)
	if err != nil {
		return fail(err)
	}
	fmt.Fprintf(out, "Verified %d files. Full Evolved folder: %s\nPack ID: %s\n", n, filepath.Join(*output, "Evolved"), id)
	if kept {
		fmt.Fprintf(out, "Matching launcher build inputs: %s\n", filepath.Join(*output, "BuildStage"))
	}
	if *to == "" {
		fmt.Fprintln(out, "Use a launcher built for this exact pack ID; this does not patch an existing VPK.")
	}
	return 0
}
