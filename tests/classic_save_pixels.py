#!/usr/bin/env python3
"""Check that both Classic Save panes retain the original dark artwork."""
import argparse
from collections import Counter
import json
from pathlib import Path
from PIL import Image

SIZE = (960, 544)
PANES = {'slot_list': (173, 174, 469, 404), 'slot_detail': (540, 247, 776, 430)}
MAX_ERROR = 4
MIN_FRACTION = .98


def pixels(image, rect):
    cropped = image.crop(rect).convert('RGB')
    return list(cropped.get_flattened_data() if hasattr(cropped, 'get_flattened_data') else cropped.getdata())


def check(reference, candidate):
    if reference.size != SIZE or candidate.size != SIZE:
        raise ValueError(f'expected two {SIZE[0]}×{SIZE[1]} captures')
    rows = []
    for label, rect in PANES.items():
        expected = pixels(reference, rect)
        actual = pixels(candidate, rect)
        (anchor, _), = Counter(expected).most_common(1)
        if not (anchor[0] - max(anchor[1:]) >= 15 and max(anchor) < 120):
            raise ValueError(f'{label}: reference is not the dark-red Classic Save pane')
        # Only use the stable, low-variation parts of the original panes.
        # Cursor, text, wallpaper animation and antialiasing can differ.
        paired = [(src, original) for src, original in zip(actual, expected)
                  if max(abs(x-y) for x,y in zip(original, anchor)) <= MAX_ERROR]
        if len(paired) < .85 * len(expected):
            raise ValueError(f'{label}: reference pane is obscured or not in the expected position')
        close = sum(all(abs(a-b) <= MAX_ERROR for a,b in zip(row, original))
                    for row, original in paired)
        rows.append(dict(pane=label, reference_rgb=anchor,
                         candidate_rgb=Counter(row for row,_ in paired).most_common(1)[0][0],
                         compared_pixels=len(paired), matching_pixels=close,
                         passed=close/len(paired) >= MIN_FRACTION))
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('linux_reference', type=Path)
    parser.add_argument('vita_capture', type=Path)
    args = parser.parse_args()
    try:
        with Image.open(args.linux_reference) as expected, Image.open(args.vita_capture) as actual:
            result = check(expected, actual)
    except (OSError, ValueError) as error:
        parser.error(str(error))
    print(json.dumps(result, indent=2))
    return 0 if all(row['passed'] for row in result) else 1


if __name__ == '__main__':
    raise SystemExit(main())
