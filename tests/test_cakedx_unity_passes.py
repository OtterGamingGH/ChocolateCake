import sys
import unittest
from pathlib import Path
from types import SimpleNamespace as Node

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'tools'))
from cakedx_unity_passes import BLEND, DEPTH, STENCIL, stage, states, value, variant


class UnityPassTest(unittest.TestCase):
    def test_shader_float_keeps_material_override(self):
        self.assertEqual(value(Node(name='<noninit>', val=1.0)),
                         {'value': 1.0, 'material_property': None})
        self.assertEqual(value(Node(name=Node(name='_ZTest'), val=4.0)),
                         {'value': 4.0, 'material_property': '_ZTest'})

    def test_raw_keyword_indices_and_empty_player_slots(self):
        entry = Node(m_KeywordIndices=[0, 4], m_BlobIndex=20, m_GpuProgramType=15,
                     m_ShaderRequirements=33)
        converted = stage(Node(m_SubPrograms=[], m_PlayerSubPrograms=[[], [entry]]), ['UNITY_UI'])
        self.assertEqual(converted['legacy'], [])
        self.assertEqual(converted['player'][0]['serialized_group'], 1)
        self.assertEqual(converted['player'][0]['blob_index'], 20)
        self.assertEqual(converted['player'][0]['keyword_indices'], [0, 4])
        self.assertEqual(converted['player'][0]['keyword_names'], ['UNITY_UI', None])
        self.assertIsNone(variant(Node(m_BlobIndex=0, m_GpuProgramType=17), [], None)['keyword_names'])

    def test_separate_targets_store_color_mask_and_named_stencil_ref(self):
        def constant(n): return Node(name='', val=n)
        fields = {k: constant(1.0) for k in DEPTH}
        fields.update(stencilRef=Node(name='_StencilRef', val=0),
                      stencilReadMask=constant(255), stencilWriteMask=constant(255))
        stencil = Node(**{k: constant(1.0) for k in STENCIL})
        fields.update(stencilOp=stencil, stencilOpFront=stencil, stencilOpBack=stencil,
                      m_Name='Forward', rtSeparateBlend=True)
        for i in range(8):
            fields[f'rtBlend{i}'] = Node(**{k: constant(i) for k in BLEND})
        result = states(Node(**fields))
        self.assertEqual(result['stencil']['stencilRef'], dict(value=0, material_property='_StencilRef'))
        self.assertEqual(result['blend'][7]['colMask']['value'], 7)
        fields['rtSeparateBlend'] = False
        self.assertEqual(len(states(Node(**fields))['blend']), 1)


if __name__ == '__main__':
    unittest.main()
