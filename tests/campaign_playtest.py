#!/usr/bin/env python3
"""Exercise sustained Classic and Cure gameplay through the built Linux player."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time

# Same title/menu/campaign controls as menu_probe.py; let the simulation run
# between presses and collect/dismiss at the existing cursor where applicable.
SAVE_RELOAD = 'PDDCDCUCDCDC'
TRACES = {
    'Classic': ('CCCXCCE......CC' + '....C' * 25 + 'BBBXERCB' + '....C' * 45 + 'BBB' + SAVE_RELOAD, 100),
    'Cure': ('CDDCCXCCE' + '....C' * 24 + 'BBB' + SAVE_RELOAD, 25),
}


def verify(log, mode, minimum):
    if re.search(r'Unhandled Exception|Campaign setup failed|Trace captures=\d+ result=[1-9]', log):
        raise ValueError('game reported an error')
    required = ['Campaign began in Algeria', 'IGame.StartGame() - type:' + mode]
    if mode == 'Classic':
        required += ['Original bonus clicked: INFECT', 'Original bonus clicked: DNA', '\nEvolved ']
    for marker in required:
        if marker not in log:
            raise ValueError(f'missing observed gameplay marker {marker!r}')
    days = re.findall(r'^Saved on day (\d+)$', log, re.M)
    restored = list(re.finditer(r'^Restored \w+ campaign on day (\d+)$', log, re.M))
    if len(days) != 1 or len(restored) != 1:
        raise ValueError('expected one actual save and one actual restoration')
    day = int(days[0])
    if day != int(restored[0][1]) or day < minimum:
        raise ValueError(f'day mismatch or short route: saved {day}, restored {restored[0][1]}, minimum {minimum}')
    # The current game logs some restore labels as Classic even for Cure.
    # Require the subsequent real menu mode and map rather than trusting it.
    if not re.search(r'Menu transition from=Load .* to=Map .* mode=' + mode + r'\b', log[restored[0].end():]):
        raise ValueError(f'did not return to the {mode} map after reload')
    infected = re.findall(r'---totalInf:(\d+)', log[:restored[0].start()])
    if len(infected) < 2 or int(infected[-1]) <= 100:
        raise ValueError('restored simulation did not show sustained spread')
    return dict(mode=mode, saved_day=day, restored_day=day, infected_at_reload=int(infected[-1]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('launcher', type=Path, help='built Linux package run.sh')
    parser.add_argument('--backend', choices=('aot', 'mono'), default='aot')
    parser.add_argument('--mode', action='append', choices=tuple(TRACES), help='default: both')
    parser.add_argument('--out', type=Path, required=True, help='new report directory')
    args = parser.parse_args()
    launcher = args.launcher.resolve(strict=True)
    args.out.mkdir()
    results = []
    failures = 0
    for mode in dict.fromkeys(args.mode or TRACES):
        trace, minimum = TRACES[mode]
        work = (args.out/mode).resolve()
        work.mkdir()
        log_path = work/'playtest.log'
        env = dict(os.environ, CC_PROFILE_NO_CAPTURES='1', CC_TRACE_GENES='', CC_TRACE_WINS='')
        env.pop('CC_TRACE_WAIT', None)
        started = time.monotonic()
        try:
            with log_path.open('w', encoding='utf-8') as output:
                run = subprocess.run([str(launcher), '--'+args.backend, '--trace', trace],
                                     cwd=work, env=env, stdout=output, stderr=subprocess.STDOUT, timeout=180)
            if run.returncode:
                raise ValueError(f'launcher returned {run.returncode}')
            result = verify(log_path.read_text(encoding='utf-8', errors='replace'), mode, minimum)
            result['status'] = 'passed'
        except (OSError, ValueError, subprocess.TimeoutExpired) as error:
            result = dict(mode=mode, status='failed', reason=str(error))
            failures += 1
        result.update(backend=args.backend, wall_seconds=round(time.monotonic()-started, 2))
        results.append(result)
        print(json.dumps(result), flush=True)
    (args.out/'report.json').write_text(json.dumps(results, indent=2)+'\n', encoding='utf-8')
    return int(bool(failures))


if __name__ == '__main__':
    sys.exit(main())
