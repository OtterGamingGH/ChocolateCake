"""Inventory Unity texture metadata and observed links without decoding pixels."""
import argparse
import collections
import hashlib
import re
import struct
import json
from pathlib import Path
import UnityPy
from cakeaudio_sources import pointer


def ptr_key(ref):
    return (ref["asset_file"], ref["path_id"]) if ref and ref["asset_file"] else None


TEXTURE_TYPES = {"Texture2D", "Texture2DArray", "Cubemap", "CubemapArray",
                 "Texture3D", "RenderTexture", "CustomRenderTexture", "SparseTexture"}
ATLAS_IDS = (85183,85204,85266,110774,115090,123446,85211)
DATA_SLOTS = re.compile(r"mask|normal|bump|height|depth|lookup|lut|flowmap", re.I)


def texture_row(file, path_id, texture, kind="Texture2D"):
    def nt(key):
        return getattr(texture,key,None)
    tex=nt("m_TextureSettings")
    stream=nt("m_StreamData")
    depth=nt("m_Depth") or nt("m_VolumeDepth")
    return {"asset_file":file,"path_id":path_id,"name":texture.m_Name,"kind":kind,
            "dimensions":[texture.m_Width,texture.m_Height], "depth_or_slices":depth,
            "image_count":nt("m_ImageCount"), "cubemap_faces":6 if kind in {"Cubemap","CubemapArray"} else None,
            "unity_texture_format":nt("m_TextureFormat"), "graphics_format":nt("m_Format"),
            "render_target_color_format":nt("m_ColorFormat"),
            "unity_color_space":nt("m_ColorSpace"),"render_target_srgb_flag":nt("m_SRGB"),
            "mip_count":nt("m_MipCount"), "streamed_mipmaps":nt("m_StreamingMipmaps"),
            "alpha_optional_flag":nt("m_IsAlphaChannelOptional"),
            "filter":getattr(tex,"m_FilterMode",None),
            "wrap_uvw":[getattr(tex,"m_Wrap"+axis,None) for axis in "UVW"],
            "legacy_wrap":getattr(tex,"m_WrapMode",None),
            "anisotropy":getattr(tex,"m_Aniso",None),"mip_bias":getattr(tex,"m_MipBias",None),
            "serialized_bytes":nt("m_CompleteImageSize"),
            "streamed_bytes":getattr(stream,"size",0),
            "policy":"keep_source", "verified_semantic_usage":"unknown", "roles":[]}


def pinned_ngui_atlases(root, assets, observed_slots):
    shared=root/"sharedassets0.assets"
    with shared.open("rb") as f:
        digest=hashlib.file_digest(f,"sha256").hexdigest()
    pin_file=Path(__file__).resolve().parents[1]/"evidence/input-sha256.txt"
    pins=dict((p,d) for d,p in (line.split(None,1) for line in pin_file.read_text().splitlines()))
    if digest!=pins.get(shared.name):
        return [],"skipped hardcoded atlas layout because original asset hash differs"
    rows=[]
    for ident in ATLAS_IDS:
        obj=assets.get(ident)
        if not obj or obj.type.name!="MonoBehaviour" or obj.read(check_read=False).m_Script.deref().peek_name()!="UIAtlas":
            raise ValueError(f"pinned atlas {ident} does not resolve as a UIAtlas")
        data=obj.get_raw_data()
        file_id,mat_id,count=struct.unpack_from("<iqi",data,32)
        if file_id!=0 or not 0<count<=10000:
            raise ValueError(f"unsupported UIAtlas material binding: {ident}")
        key=(shared.name,mat_id,"_MainTex")
        if key not in observed_slots:
            raise ValueError(f"unresolved UIAtlas material texture: {ident}")
        rows.append({"asset_file":shared.name,"atlas_path_id":ident,"material_path_id":mat_id,
                     "regions":count,"texture":observed_slots[key]})
    return rows,"matching source pin; linked the seven atlas IDs read by ui_archive.py"

def inventory(data):
    scene=data/"level0"
    assets=sorted(p for p in data.glob("*.assets") if not p.is_symlink() and p.is_file())
    if not scene.is_file() or scene.is_symlink() or (data/"sharedassets0.assets") not in assets:
        raise ValueError("expected the matching PlagueIncEvolved_Data folder")
    extra = sorted(p for p in data.iterdir() if (p.name=="globalgamemanagers" or re.fullmatch(r"level[0-9]+",p.name))
                   and p.is_file() and not p.is_symlink())
    textures, sprites, material_links, atlas_keys, font_links = {}, [], [], [], []
    scan=[*assets,*extra]
    shared_objects=None
    for path in scan:
        env=UnityPy.load(str(path))
        if path.name=="sharedassets0.assets":
            shared_objects=env.assets[0].objects
        for obj in env.objects:
            kind=obj.type.name
            if kind not in TEXTURE_TYPES and kind not in {"Material","Sprite","SpriteAtlas","Font"}:
                continue
            node=obj.read()
            if kind in TEXTURE_TYPES:
                row=texture_row(path.name,obj.path_id,node,kind)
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
            elif kind=="Font":
                font_links.append({"asset_file":path.name,"path_id":obj.path_id,
                                   "texture":pointer(getattr(node,"m_Texture",None),path.name,ext)})
            else:
                atlas_keys.append({"asset_file":path.name,"path_id":obj.path_id})
    if not textures:
        raise ValueError("no original serialized texture records found")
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
    slot_map={(r["asset_file"],r["path_id"],r["slot"]):r["texture"] for r in material_links}
    ngui,atlas_scope=pinned_ngui_atlases(data,shared_objects,slot_map)
    ngui_users=collections.defaultdict(list)
    font_users=collections.defaultdict(list)
    for row in ngui:
        ngui_users[ptr_key(row["texture"])].append(row)
    for row in font_links:
        font_users[ptr_key(row["texture"])].append(row)
    texture_rows=[]
    for key,row in sorted(textures.items()):
        roles=[]
        if font_users[key]:
            roles.append("font-atlas")
        if ngui_users[key]:
            roles.append("ngui-atlas")
        if sprite_users[key]:
            roles.append("sprite-backing")
        if any(DATA_SLOTS.search(r["slot"]) for r in mat_users[key]):
            roles.append("possible-data-map")
        if row["kind"] in {"RenderTexture","CustomRenderTexture"}:
            roles.append("render-target")
        elif row["kind"]!="Texture2D":
            roles.append("non-2d-texture")
        row["offline_review_priority"] = ("protect" if roles or (row["mip_count"] or 0)>1
                                          else "unknown-keep-source")
        row.update(sprite_references=sprite_users[key],material_slot_references=mat_users[key],
                   ngui_references=ngui_users[key],font_references=font_users[key],roles=roles)
        texture_rows.append(row)
    return {"schema":1,"scope":"original serialized metadata; no pixel decode, encode or GPU claims",
            "assets":[p.name for p in scan],"textures":texture_rows,
            "sprite_atlases":atlas_keys,"sprites":sprites,"material_links":material_links,
            "font_links":font_links,"ngui_atlases":ngui,"ngui_atlas_scope":atlas_scope,
            "limits":["Unity alpha-optional flag is not an alpha-pixel audit.",
                      "Sprite and material references are serialized links, not proven rendered usage.",
                      "Only the seven checked-in UIArchive atlas IDs are linked; no arbitrary custom script inference.",
                      "No scenes or bundles outside these top-level Unity serialization files are read.",
                      "Unknown semantic usage keeps source data by default."]}


def reconcile(source, cooked):
    keys={(r["asset_file"],r["path_id"]) for r in source["textures"]}
    atlas_keys=sorted({ptr_key(a["texture"]) for a in source["ngui_atlases"]} & keys)
    for row in cooked["assets"]:
        provenance=row["source_relationship"]
        if isinstance(provenance,dict):
            key=(provenance["file"],provenance["path_id"])
            row["source_status"]=("source-id-observed" if key in keys else "source-id-not-observed")
        elif row["name"].startswith("sce_sys/frontend/controllers.bin/page-") and atlas_keys:
            row["source_status"]="repacked-atlas-group-not-page-equivalence"
            row["source_group"]=[{"asset_file":file,"path_id":ident} for file,ident in atlas_keys]
        else:
            row["source_status"]="no-exact-source-mapping-asserted"
    return cooked


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("data",type=Path)
    parser.add_argument("--stage",type=Path,help="also check known cooked layouts and bounded source links")
    args=parser.parse_args()
    try:
        source=inventory(args.data)
        if args.stage:
            from caketex_stage import stage_inventory
            source["cooked"]=reconcile(source,stage_inventory(args.stage))
        print(json.dumps(source,indent=2,sort_keys=True,allow_nan=False))
    except (OSError,ValueError,struct.error) as exc:
        parser.exit(2,f"CakeTex: {exc}\n")


if __name__=="__main__":
    main()
