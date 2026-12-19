"""Inventory Unity texture metadata and observed links without decoding pixels."""
import argparse
import collections
import json
from pathlib import Path
import UnityPy
from cakeaudio_sources import pointer


def ptr_key(ref):
    return (ref["asset_file"], ref["path_id"]) if ref and ref["asset_file"] else None


def texture_row(file, path_id, texture):
    tex=texture.m_TextureSettings
    stream=texture.m_StreamData
    return {"asset_file":file,"path_id":path_id,"name":texture.m_Name,
            "dimensions":[texture.m_Width,texture.m_Height],
            "unity_texture_format":texture.m_TextureFormat,"unity_color_space":texture.m_ColorSpace,
            "mip_count":texture.m_MipCount, "streamed_mipmaps":texture.m_StreamingMipmaps,
            "alpha_optional_flag":texture.m_IsAlphaChannelOptional,
            "filter":tex.m_FilterMode,"wrap_uvw":[tex.m_WrapU,tex.m_WrapV,tex.m_WrapW],
            "legacy_wrap":tex.m_WrapMode,"anisotropy":tex.m_Aniso,"mip_bias":tex.m_MipBias,
            "serialized_bytes":texture.m_CompleteImageSize,
            "streamed_bytes":stream.size if stream else 0,
            "policy":"keep_source", "verified_semantic_usage":"unknown"}


def inventory(data):
    scene=data/"level0"
    assets=sorted(p for p in data.glob("*.assets") if not p.is_symlink() and p.is_file())
    if not scene.is_file() or scene.is_symlink() or (data/"sharedassets0.assets") not in assets:
        raise ValueError("expected the matching PlagueIncEvolved_Data folder")
    textures, sprites, material_links, atlas_keys = {}, [], [], []
    for path in [*assets,scene]:
        env=UnityPy.load(str(path))
        for obj in env.objects:
            kind=obj.type.name
            if kind not in {"Texture2D","Material","Sprite","SpriteAtlas"}:
                continue
            node=obj.read()
            if kind=="Texture2D":
                row=texture_row(path.name,obj.path_id,node)
                textures[(path.name,obj.path_id)]=row
                continue
            ext={i:item.path.replace("\\","/").rsplit("/",1)[-1]
                 for i,item in enumerate(obj.assets_file.externals,1)}
            if kind=="Material":
                for slot,val in node.m_SavedProperties.m_TexEnvs:
                    ref=pointer(val.m_Texture,path.name,ext)
                    if ref:
                        material_links.append({"asset_file":path.name,"path_id":obj.path_id,
                                               "slot":slot,"texture":ref})
            elif kind=="Sprite":
                sprites.append({"asset_file":path.name,"path_id":obj.path_id,
                                "texture":pointer(node.m_RD.texture,path.name,ext),
                                "sprite_atlas":pointer(node.m_SpriteAtlas,path.name,ext)})
            else:
                atlas_keys.append({"asset_file":path.name,"path_id":obj.path_id})
    if not textures:
        raise ValueError("no original Texture2D records found")
    sprite_users=collections.defaultdict(list)
    mat_users=collections.defaultdict(list)
    for row in sprites:
        key=ptr_key(row["texture"])
        row["texture_resolves_in_scan"]=key in textures
        if key in textures:
            sprite_users[key].append(row)
    for row in material_links:
        key=ptr_key(row["texture"])
        row["texture_resolves_in_scan"]=key in textures
        if key in textures:
            mat_users[key].append(row)
    texture_rows=[]
    for key,row in sorted(textures.items()):
        row.update(sprite_references=sprite_users[key],material_slot_references=mat_users[key])
        texture_rows.append(row)
    return {"schema":1,"scope":"original serialized metadata; no pixel decode, encode or GPU claims",
            "assets":[p.name for p in [*assets,scene]],"textures":texture_rows,
            "sprite_atlases":atlas_keys,"sprites":sprites,"material_links":material_links,
            "limits":["Unity alpha-optional flag is not an alpha-pixel audit.",
                      "Sprite and material references are serialized links, not proven rendered usage.",
                      "NGUI uses a separate custom atlas format; links require dedicated parsing.",
                      "Unknown semantic usage keeps source data by default."]}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("data",type=Path)
    args=parser.parse_args()
    try:
        print(json.dumps(inventory(args.data),indent=2,sort_keys=True,allow_nan=False))
    except (OSError,ValueError) as exc:
        parser.exit(2,f"CakeTex: {exc}\n")


if __name__=="__main__":
    main()
