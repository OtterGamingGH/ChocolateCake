"""Read original Unity audio metadata offline; never decode or copy game media."""
import argparse
import json
from pathlib import Path
import UnityPy


def pointer(value, file, externals):
    if not value or not value.m_PathID:
        return None
    local = value.m_FileID == 0
    return {"file_id": value.m_FileID, "path_id": value.m_PathID,
            "asset_file": file if local else externals.get(value.m_FileID)}


def clip_row(asset_file, path_id, clip):
    return {"asset_file": asset_file, "path_id": path_id, "name": clip.m_Name,
            "channels": clip.m_Channels, "sample_rate": clip.m_Frequency,
            "bits_per_sample": clip.m_BitsPerSample, "duration_seconds": clip.m_Length,
            "load_type": clip.m_LoadType, "load_in_background": clip.m_LoadInBackground,
            "preload_audio": clip.m_PreloadAudioData,
            "compression_format": clip.m_CompressionFormat, "subsound": clip.m_SubsoundIndex,
            "loop_points": None}  # AudioClip has no explicit loop points in this pinned layout.


def source_row(asset_file, path_id, source, externals):
    return {"asset_file": asset_file, "path_id": path_id,
            "clip": pointer(source.m_audioClip, asset_file, externals),
            "mixer_group": pointer(source.OutputAudioMixerGroup, asset_file, externals),
            "owner": pointer(source.m_GameObject, asset_file, externals),
            "loop": source.Loop, "play_on_awake": source.m_PlayOnAwake,
            "enabled": source.m_Enabled, "priority": source.Priority,
            "volume": source.m_Volume, "pitch": source.m_Pitch,
            "pan_2d": source.Pan2D, "spatialize": source.Spatialize}


def inventory(data):
    scene = data/"level0"
    assets = sorted(p for p in data.glob("*.assets") if not p.is_symlink() and p.is_file())
    if not scene.is_file() or scene.is_symlink() or (data/"sharedassets0.assets") not in assets:
        raise ValueError("expected the matching PlagueIncEvolved_Data folder")
    clips, sources, mixers = [], [], []
    for path in [*assets, scene]:
        env=UnityPy.load(str(path))
        for obj in env.objects:
            name=obj.type.name
            if name=="AudioClip":
                clips.append(clip_row(path.name,obj.path_id,obj.read()))
            elif name=="AudioSource":
                ext={i:item.path.replace("\\","/").rsplit("/",1)[-1]
                     for i,item in enumerate(obj.assets_file.externals,1)}
                sources.append(source_row(path.name,obj.path_id,obj.read(),ext))
            elif name in {"AudioMixerController","AudioMixerGroupController","AudioMixerSnapshotController"}:
                mixers.append({"asset_file": path.name, "path_id": obj.path_id, "type": name,
                               "name": obj.peek_name()})
    if not clips:
        raise ValueError("no original audio clips found")
    key=lambda row: (row["asset_file"],row["path_id"])
    clip_ids={key(row) for row in clips}
    for source in sources:
        ref=source["clip"]
        source["clip_resolves_in_scan"]=bool(ref and key(ref) in clip_ids)
    return {"schema": 1, "assets": [p.name for p in [*assets,scene]],
            "scope": "raw serialized metadata; no decoding, dynamic routes or hardware claims",
            "limits": ["Scans top-level .assets and level0, not external runtime mods.",
                       "Null references stay null; game code can assign clips and groups at runtime.",
                       "AudioSource loop flags are not numeric loop points; do not infer them from clip duration."],
            "clips": sorted(clips,key=key), "sources": sorted(sources,key=key),
            "mixers": sorted(mixers,key=key)}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("data",type=Path)
    args=parser.parse_args()
    try:
        print(json.dumps(inventory(args.data),indent=2,sort_keys=True,allow_nan=False))
    except (OSError,ValueError) as exc:
        parser.exit(2,f"CakeAudio: {exc}\n")


if __name__=="__main__":
    main()
