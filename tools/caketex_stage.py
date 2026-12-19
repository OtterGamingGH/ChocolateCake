"""Read-only validation of known cooked ChocolateCake texture payloads."""
import argparse
import gzip
import hashlib
import json
from pathlib import Path
import struct

MAX_PIXEL_BYTES = 16*1024*1024
MAX_CONTAINER_BYTES = 64*1024*1024
PROTECTED = {"country-id","font-ui","ui","ui-atlas","mask","lookup"}
RAW = {
    "rear.rgba": (64,64,4,"rgba8888","font-ui","clamp"),
    "countries.id": (920,365,1,"u8-id","country-id","nearest"),
    "sce_sys/frontend/title-logo.rgba": (384,144,1,"rgba8888","ui","clamp"),
    "sce_sys/frontend/scope0.rgba": (960,544,1,"rgba8888","ui","clamp"),
    "sce_sys/frontend/scope1.rgba": (960,544,1,"rgba8888","ui","clamp"),
    "sce_sys/frontend/lens0.rgba": (256,256,1,"rgba8888","mask","clamp"),
    "sce_sys/frontend/lens1.rgba": (256,256,1,"rgba8888","mask","clamp"),
    "sce_sys/media/ocean.rgba": (512,512,1,"rgba8888","map-art","repeat"),
    "sce_sys/media/sky.rgba": (512,512,1,"rgba8888","map-art","repeat"),
    "sce_sys/media/cloud.rgba": (256,256,1,"rgba8888","effect-atlas","repeat"),
    "sce_sys/media/hubs.rgba": (128,32,1,"rgba8888","ui-atlas","clamp"),
}

def path_in(stage, name):
    path=stage/name
    if not path.is_file() or path.resolve(strict=True)!=path or path.stat().st_size>MAX_CONTAINER_BYTES:
        raise ValueError(f"{name}: must be a regular, bounded file in the stage")
    return path

def exact(f,n):
    if not 0<=n<=MAX_PIXEL_BYTES:
        raise ValueError("cooked item exceeds bounded read")
    data=f.read(n)
    if len(data)!=n:
        raise ValueError("truncated cooked texture payload")
    return data

def shape(w,h,count,fmt):
    bpp={"rgba8888":4,"rgba4444":2,"u8-id":1}[fmt]
    if not (0<w<=2048 and 0<h<=2048 and 0<count<=10000):
        raise ValueError("unsupported cooked texture dimensions or count")
    n=w*h*count*bpp
    if n>MAX_PIXEL_BYTES:
        raise ValueError("cooked texture payload too large")
    return n

def row(name,data,w,h,count,fmt,role,sampling,provenance=None):
    if len(data)!=shape(w,h,count,fmt):
        raise ValueError(f"{name}: cooked texture length mismatch")
    return {"name":name,"dimensions":[w,h],"image_count":count,"encoding":fmt,
            "role":role,"sampling":sampling,"bytes":len(data),"sha256":hashlib.sha256(data).hexdigest(),
            "policy":"lossless_only" if role in PROTECTED else "keep_source_await_quality_review",
            "source_relationship":provenance}

def raw_row(stage,name,w,h,count,fmt,role,wrap,provenance=None):
    path=path_in(stage,name)
    expected=shape(w,h,count,fmt)
    if path.stat().st_size!=expected:
        raise ValueError(f"{name}: cooked texture length mismatch")
    with path.open("rb") as f:
        return row(name,exact(f,expected),w,h,count,fmt,role,wrap,provenance)

def atlas_rects(f,w,h):
    n,=struct.unpack("<I",exact(f,4))
    if n>10000:
        raise ValueError("too many cooked atlas regions")
    for _ in range(n):
        size,=struct.unpack("<I",exact(f,4))
        if not 0<size<=4096:
            raise ValueError("invalid atlas identifier size")
        exact(f,size)
        x,y,rw,rh,*_=struct.unpack("<12i",exact(f,48))
        if min(x,y)<0 or min(rw,rh)<1 or x+rw>w or y+rh>h:
            raise ValueError("cooked atlas region lies outside texture")
    return n

def embedded_atlases(stage,name,signature,pages,provenance):
    with path_in(stage,name).open("rb") as f:
        if exact(f,4)!=signature:
            raise ValueError(f"{name}: unexpected atlas container version")
        report=[]
        for i in range(pages):
            w,h=struct.unpack("<2i",exact(f,8))
            pixels=exact(f,shape(w,h,1,"rgba8888"))
            item=row(f"{name}/page-{i}",pixels,w,h,1,"rgba8888","ui-atlas","clamp",provenance)
            item["regions"]=atlas_rects(f,w,h)
            report.append(item)
        return report

def world_textures(stage,name="sce_sys/media/world.gz"):
    report=[]
    with gzip.open(path_in(stage,name),"rb") as f:
        tag,n,m=struct.unpack("<4sII",exact(f,12))
        if tag!=b"CCM1" or not 1<=n<=32 or not 1<=m<=2048:
            raise ValueError("unexpected world bundle header")
        for i in range(n):
            w,h=struct.unpack("<II",exact(f,8))
            report.append(row(f"{name}/texture-{i}",exact(f,shape(w,h,1,"rgba8888")),
                              w,h,1,"rgba8888","map-art","repeat",
                              "world.py derives these from original material slots; not a 1:1 file mapping"))
        # This verifies the image prefix only; mesh integrity belongs to
        # the canonical world loader and the full pack manifest.
    return report

def stage_inventory(stage):
    stage=stage.resolve(strict=True)
    records=[raw_row(stage,name,*args,
              {"file":"sharedassets0.assets","path_id":917,"transform":"resize/flip"}
              if name.endswith("/sky.rgba") else None) for name,args in RAW.items()]
    entries=path_in(stage,"countries.txt").read_text(encoding="utf-8").splitlines()
    for i in range(4):
        records.append(raw_row(stage,f"sce_sys/frontend/country-hud-{i}.rgba",80,80,len(entries),
                               "rgba8888","ui","clamp",
                               "hud_art.py: resized CountryState portrait bank"))
    icon_entries=path_in(stage,"sce_sys/frontend/icons.txt").read_text(encoding="utf-8").splitlines()
    records.append(raw_row(stage,"sce_sys/frontend/icons.rgba",64,64,len(icon_entries),
                           "rgba8888","ui-atlas","clamp","parity_art.py and trophy_art.py"))
    for name in ("title","launch"):
        filename=f"sce_sys/media/{name}.gz"
        with gzip.open(path_in(stage,filename),"rb") as f:
            data=exact(f,shape(960,544,1,"rgba8888"))
            if f.read(1):
                raise ValueError(f"{filename}: excess cooked pixels")
        records.append(row(filename,data,960,544,1,"rgba8888","ui","clamp"))
    for name,tag,skip,w,h,encoding in (("marks.rgba",b"CCB2",202*5*4,512,256,"rgba8888"),
                                    ("spread.bin",b"CCP1",29*4,1024,1024,"rgba4444")):
        filename=f"sce_sys/media/{name}"
        with path_in(stage,filename).open("rb") as f:
            if exact(f,4)!=tag:
                raise ValueError(f"{filename}: unexpected particle/sprite-bank header")
            exact(f,skip)
            data=exact(f,shape(w,h,1,encoding))
            if f.read(1):
                raise ValueError(f"{filename}: excess cooked pixels")
        records.append(row(filename,data,w,h,1,encoding,"effect-atlas","clamp"))
    records+=embedded_atlases(stage,"sce_sys/frontend/controllers.bin",b"NG18",3,
                              "ui_archive.py repacks selected regions; see pinned NGUI atlas source links")
    records+=embedded_atlases(stage,"sce_sys/frontend/hud.rgba",b"HNG1",1,
                              "hud_art.py repacks original regions and guard pixels")
    records+=world_textures(stage)
    unmatched=sorted(p.relative_to(stage).as_posix() for p in (stage/"sce_sys/frontend").iterdir()
                    if p.name in {"prefabs.bin","skin.bin","ngui.bin"} or p.name.startswith("preview") or p.suffix==".gz")
    return {"scope":"known standalone and embedded cooked image layouts; no native GPU packing",
            "assets":records,"checked_texture_bytes":sum(x["bytes"] for x in records),
            "unparsed_texture_bearing_containers":unmatched,
            "limits":["Image-layout checks do not validate non-pixel trailers or prescribe a transcode.",
                      "No default format, sampling, or file is changed."]}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage",type=Path)
    args=parser.parse_args()
    try:
        print(json.dumps(stage_inventory(args.stage),indent=2,sort_keys=True,allow_nan=False))
    except (OSError,ValueError,struct.error) as exc:
        parser.exit(2,f"CakeTex: {exc}\n")

if __name__=="__main__":
    main()
