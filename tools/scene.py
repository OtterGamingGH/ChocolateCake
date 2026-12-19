"""Bake level0 GameObjects and their ordered transform hierarchy."""
import struct
import sys
from pathlib import Path
import UnityPy

def bake(data, dst):
    level = UnityPy.load(str(data/"level0"))
    objects = {o.path_id:o for o in level.objects}
    nodes = []
    controller = None
    for go in objects.values():
        if go.type.name != "GameObject":
            continue
        g = go.read()
        tr = objects[g.m_Component[0].component.m_PathID]
        assert tr.type.name in ("Transform","RectTransform")
        t = tr.read()
        nodes.append((go.path_id,tr.path_id,g,t))
        if g.m_Name=="SteamControllerManager":
            for pair in g.m_Component:
                comp = objects[pair.component.m_PathID]
                if comp.type.name=="MonoBehaviour":
                    script = comp.read(check_read=False).m_Script.deref().read()
                    if script.m_ClassName=="CSteamControllerManager":
                        controller = (go.path_id,comp.path_id)
    if controller is None:
        raise ValueError("Controller behaviour missing from level0")
    with dst.open("wb") as f:
        f.write(struct.pack("<4siii",b"CCS1",len(nodes),*controller))
        for gid,tid,g,t in nodes:
            name = g.m_Name.encode()
            f.write(struct.pack("<iiii?",gid,tid,t.m_Father.m_PathID,len(name),g.m_IsActive))
            f.write(name)
            f.write(struct.pack("<10f",*[getattr(v,k) for v,keys in [(t.m_LocalPosition,"xyz"),(t.m_LocalRotation,"xyzw"),(t.m_LocalScale,"xyz")] for k in keys]))
            f.write(struct.pack("<i",len(t.m_Children)))
            for child in t.m_Children:
                f.write(struct.pack("<i",child.m_PathID))

if __name__ == "__main__":
    bake(Path(sys.argv[1]), Path(sys.argv[2]))
