"""Require the fixture's resources to preserve the names used by vitaGL FFP."""
import json
import sys

expected = [
    dict(Nposition=(0, 0, 4, 1, 0), Otexcoord0=(0, 4, 4, 1, 0),
         Jwvp=(1, 0, 4, 4, 14), Ktexmat=(1, 16, 4, 4, 14),
         Mpoint_size=(1, 32, 1, 1, 14)),
    dict(LtintColor=(1, 0, 4, 1, 14), tex=(2, 0, 4, 1, 0)),
]
keys = ('category', 'resource_index', 'component_count', 'array_size', 'container_index')
for filename, resources in zip(sys.argv[1:], expected, strict=True):
    with open(filename, encoding='utf-8') as f:
        actual = {p['name']: tuple(p[k] for k in keys) for p in json.load(f)['parameters']}
    assert actual == resources, (actual, resources)
print('Both startup GXPs retain the expected vitaGL names, shapes, resource indices and containers.')
