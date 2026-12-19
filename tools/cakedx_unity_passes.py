"""Audit serialized Unity shader pass metadata without exporting shader bytes."""
import argparse
import json
from pathlib import Path
from cakedx_spirv import ASSETS

STAGES = ('Vertex', 'Fragment', 'Geometry', 'Hull', 'Domain', 'RayTracing')
DEPTH = ('zClip', 'zTest', 'zWrite', 'culling', 'offsetFactor', 'offsetUnits', 'alphaToMask')
BLEND = ('srcBlend', 'destBlend', 'srcBlendAlpha', 'destBlendAlpha', 'blendOp', 'blendOpAlpha', 'colMask')
STENCIL = ('comp', 'fail', 'pass_', 'zFail')


def value(serialized):
    name = serialized.name
    if not isinstance(name, str):
        name = getattr(name, 'name', None)
    if name in ('', '<noninit>'):
        name = None
    return dict(value=serialized.val, material_property=name)


def fields(node, names):
    return {name: value(getattr(node, name)) for name in names}


def states(shader_state):
    return dict(
        name=shader_state.m_Name,
        depth_and_raster=fields(shader_state, DEPTH),
        stencil={
            **fields(shader_state, ('stencilRef', 'stencilReadMask', 'stencilWriteMask')),
            **{name: fields(getattr(shader_state, name), STENCIL)
               for name in ('stencilOp', 'stencilOpFront', 'stencilOpBack')},
        },
        separate_target_blend=shader_state.rtSeparateBlend,
        blend=[fields(getattr(shader_state, f'rtBlend{i}'), BLEND)
               for i in range(8 if shader_state.rtSeparateBlend else 1)],
    )


def variant(row, keywords, slot):
    raw = getattr(row, 'm_KeywordIndices', None)
    item = dict(serialized_group=slot, blob_index=row.m_BlobIndex,
                gpu_program_type=row.m_GpuProgramType,
                shader_requirements=getattr(row, 'm_ShaderRequirements', None),
                hardware_tier=getattr(row, 'm_ShaderHardwareTier', None))
    # Null and an empty index list are different in some Unity revisions.
    item['keyword_indices'] = raw
    item['keyword_names'] = None if raw is None else [
        keywords[index] if 0 <= index < len(keywords) else None for index in raw]
    return item


def stage(program, keywords):
    groups = getattr(program, 'm_PlayerSubPrograms', None) or []
    return dict(legacy=[variant(entry, keywords, None) for entry in program.m_SubPrograms],
                player=[variant(entry, keywords, slot)
                        for slot, group in enumerate(groups) for entry in group])


def descriptor(shader, asset, path_id):
    shader_form = shader.m_ParsedForm
    keywords = getattr(shader_form, 'm_KeywordNames', None) or []
    passes = []
    for group_index, subshader in enumerate(shader_form.m_SubShaders):
        for pass_index, shader_pass in enumerate(subshader.m_Passes):
            tags = shader_pass.m_Tags.tags
            passes.append(dict(subshader=group_index, pass_index=pass_index,
                               subshader_lod=subshader.m_LOD, name=shader_pass.m_Name,
                               pass_type=shader_pass.m_Type, use_pass=shader_pass.m_UseName,
                               shader_program_mask=shader_pass.m_ProgramMask,
                               serialized_tags=tags, state=states(shader_pass.m_State),
                               programs={kind.lower(): stage(program, keywords) for kind in STAGES
                                         if (program := getattr(shader_pass, 'prog'+kind, None)) is not None}))
    return dict(asset=asset, path_id=path_id, name=shader_form.m_Name,
                fallback=shader_form.m_FallbackName, platforms=shader.platforms,
                passes=passes)


def inventory(root):
    import UnityPy
    out = []
    for name in ASSETS:
        asset = UnityPy.load(str(root/name)).assets[0]
        for path_id, token in asset.objects.items():
            if token.type.name == 'Shader':
                out.append(descriptor(token.read(), name, path_id))
    if not out:
        raise ValueError('no source shaders found')
    return dict(scope='serialized pass metadata only, not a Unity runtime state capture',
                limits=['Player groups and blob indices are raw serialized references, not mapped DXBC bytes.',
                        'Keyword indices are resolved to the shader keyword table where possible.',
                        'Material properties, selected runtime variants and actual output are not inferred.'],
                shaders=out)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('data', type=Path, help='local PlagueIncEvolved_Data')
    args = parser.parse_args()
    try:
        print(json.dumps(inventory(args.data), indent=2, allow_nan=False))
    except (OSError, ValueError, TypeError) as error:
        parser.exit(2, f'CakeDX: {error}\n')


if __name__ == '__main__':
    main()
