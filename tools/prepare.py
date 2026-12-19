"""Bake only the input profile and console glyphs needed by the Vita probe."""
import argparse
import csv
import struct
from pathlib import Path
import UnityPy
from vdf import parse

BUTTONS = ["button_a","button_b","button_x","button_y","left_bumper","right_bumper",
           "left_trigger","right_trigger","left_click","right_click","button_menu","button_escape",
           "dpad_north","dpad_south","dpad_west","dpad_east"]

def prepare_profile(path, out):
    tree = parse(path.read_text())
    groups = {dict(v)["id"]: dict(v) for k,v in tree if k=="group"}
    with out.open("w") as f:
        for key, value in tree:
            if key != "preset":
                continue
            preset = dict(value)
            for gid, assignment in preset["group_source_bindings"]:
                source, enabled = assignment.split()
                if enabled != "active":
                    continue
                for action_set, action in groups[gid].get("gameactions", []):
                    stick = {"joystick":"left_stick","right_joystick":"right_stick"}[source]
                    print(action_set,action,stick,sep="\t",file=f)
                for button, detail in groups[gid].get("inputs", []):
                    if button == "edge":
                        button = source
                    if button == "click":
                        button = {"joystick":"left_click","right_joystick":"right_click"}[source]
                    for kind, settings in dict(detail).get("activators", []):
                        if kind != "Full_Press":
                            continue
                        for _, binding in dict(settings).get("bindings", []):
                            words = binding.split(",")[0].split()
                            if len(words)==3 and words[0]=="game_action":
                                assert words[1]==preset["name"]
                                print(words[1],words[2],BUTTONS.index(button),sep="\t",file=f)

def prepare_atlas(data, out):
    env = UnityPy.load(str(data/"sharedassets0.assets"))
    objects = {o.path_id:o for o in env.objects}
    for obj in objects.values():
        if obj.type.name != "MonoBehaviour":
            continue
        buf = obj.get_raw_data()
        if b"PS4_Button_Cross" not in buf or b"Switch_ButtonA" not in buf:
            continue
        # NGUI UIAtlas with an empty component name and a local material PPtr.
        mat_id, count = struct.unpack_from("<qi",buf,36)
        if not 0 < count < 10000 or mat_id not in objects:
            continue
        material = objects[mat_id].read()
        tex = dict(material.m_SavedProperties.m_TexEnvs)["_MainTex"].m_Texture.deref().read()
        img = tex.image.convert("RGBA")
        pos = 48
        with (out/"glyphs.tsv").open("w") as table:
            for i in range(count):
                length, = struct.unpack_from("<I",buf,pos)
                name = buf[pos+4:pos+4+length].decode()
                pos = (pos+4+length+3)&~3
                x,y,w,h = struct.unpack_from("<4i",buf,pos)
                pos += 48
                if not name.lower().startswith(("ps4_","switch_")):
                    continue
                assert 0 <= x < x+w <= img.width and 0 <= y < y+h <= img.height
                crop = img.crop((x,y,x+w,y+h))
                assert crop.getbbox(), name
                crop.save(out/(name+".png"))
                print(name,x,y,w,h,obj.path_id,mat_id,tex.m_Name,sep="\t",file=table)
        # Compact images for the four controls without Vita hardware buttons.
        with (out/"rear.rgba").open("wb") as f:
            from PIL import Image
            for name in ["PS4_L2","PS4_R2","PS4_L3","PS4_R3"]:
                with Image.open(out/(name+".png")) as glyph:
                    glyph.thumbnail((64,64))
                    tile = Image.new("RGBA",(64,64))
                    tile.paste(glyph,((64-glyph.width)//2,(64-glyph.height)//2))
                    f.write(tile.tobytes())
        return
    raise ValueError("Console atlas not found in supplied build")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("data",type=Path)
    p.add_argument("output",type=Path)
    a = p.parse_args()
    a.output.mkdir(parents=True,exist_ok=True)
    prepare_profile(a.data/"StreamingAssets/SteamInput/config_246620_controller.vdf",a.output/"bindings.tsv")
    prepare_atlas(a.data,a.output)
