"""Pack NGUI hierarchies and their serialized object links for the on-device loader."""
import sys, struct
from pathlib import Path
from PIL import Image
import UnityPy
from prefabs import text

def bake(data, dest):
    objects=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    raw=lambda i:objects[i].get_raw_data()
    def ref(blob,at):return struct.unpack_from('<q',blob,at)[0]
    def owner(i):return objects[i].read(check_read=False).m_GameObject.m_PathID
    screen=raw(88562)
    keys=set("Bacteria Virus Fungus Parasite Prion Nano_virus Bio_weapon Neurax Necroa Simian_flu Vampire DiseaseX Xenolith_type Rating_Copper Rating_Silver Rating_Gold Rating_Mega popup_disease".split())
    trees={}
    def collect(i,parent,nodes):
        # Skip inactive popups and generated list entries. The game supplies
        # their replacement data at runtime, including the Workshop records.
        if i in (16658,32929,16580,16588,16572,16578,16493,16577,16579,16544,16587,16556,16586,13869,9320,27310,33037,33010,33035,34759,26498,9062,16574,16576,32994,22431,11997,19577,9293,11549):return
        go=objects[i].read()
        cs=[c.component.deref() for c in go.m_Component]
        t=cs[0].read()
        # The Vita layout uses the pointer buttons, without Steam input glyphs.
        if go.m_Name.startswith(('Glyph','Controller_Glyph','Button_Controller_Action_','Tooltip_Blocker','Alpha_Sprite')) or i in (11148,6730,7618,22967):return
        widgets=[]
        for c in cs[1:]:
            if c.type.name!='MonoBehaviour':continue
            kind=c.read(check_read=False).m_Script.deref().peek_name()
            if kind not in ('UISprite','UILabel'):continue
            blob=c.get_raw_data()
            if kind=='UISprite':
                name,_=text(blob,80)
                keys.add(name)
            widgets.append((c.path_id,kind=='UILabel',blob))
        nodes.append((i,parent,go,t,widgets))
        for child in t.m_Children:
            collect(child.deref().read().m_GameObject.m_PathID,i,nodes)
    for k,index in enumerate((0,2,1,3,4,5)):
        button=ref(screen,252+index*12)
        links=[ref(raw(button),p) for p in (36,48,60,72,84,96,108,164,216)]
        # UIButtonColor targets are GO references, not widget IDs.
        for c in objects[owner(button)].read().m_Component:
            ob=c.component.deref()
            if ob.type.name=='MonoBehaviour' and ob.read(check_read=False).m_Script.deref().peek_name()=='UIButtonColor':
                links.append(ob.path_id)
        trees[k]=(owner(button),links,[])
    trees[6]=(owner(87746),[ref(raw(87746),p) for p in (60,72,84)],[])
    for k,i in enumerate((6672,7611,4087,6589,7955,7285,6491),7):
        trees[k]=(i,[],[])
    # The current runner has no cheats overlay. Skip its button and inactive status.
    trees[14]=(4291,[ref(raw(88812),off) for off in (172,188,200,212,276)],[])
    at=288;difficulty=[]
    for _ in range(4):
        name,at=text(raw(88812),at);keys.add(name);difficulty.append(name)
    for i,_,nodes in trees.values():collect(i,0,nodes)
    main=set(keys)
    def image_target(go):
        for c in objects[go].read().m_Component:
            ob=c.component.deref()
            if ob.type.name=='MonoBehaviour' and ob.read(check_read=False).m_Script.deref().peek_name()=='UIImageButton':
                return ref(ob.get_raw_data(),112)
        raise ValueError(go)
    for k,i in enumerate((3700,6420,4024,11833,5524,6067),15):
        trees[k]=(i,[],[])
        collect(i,0,trees[k][2])
    for k,i,cid in ((21,5790,88140),(22,38181,130790)):
        trees[k]=(i,[ref(raw(cid),p) for p in range(60,169,12)],[])
        collect(i,0,trees[k][2])
    trees[23]=(7650,[],[])
    collect(7650,0,trees[23][2])
    keys.update(("GeneModification_DiseaseScreen"+suffix) for suffix in ("","_Ape","_Human","_Cure","_Vampire","_Necroa"))
    genes=raw(89795)
    for j in range(5):
        for k,pos in ((15,196),(17,324)):
            b=ref(genes,pos+j*12)
            trees[k][1].extend([owner(b),*(ref(raw(b),p) for p in (40,52,64))])
            if k==15:
                item=ref(genes,260+j*12)
                trees[k][1].extend([image_target(owner(b)),owner(item),ref(raw(item),36),ref(raw(item),48),image_target(owner(item))])
    keys.update(("Genetic_Modification_Table_Selected","Button_Table_Selected"))
    graphics={line.split(':',1)[1].strip().replace("'","") for line in objects[1927].read().m_Script.splitlines()
              if line.strip().startswith('gene_graphic:')}
    graphics|={x+'_0' for x in graphics}
    # The Cure screen reuses the Classic hierarchy with its own theme, size
    # and label overrides. Extract those differences by node and component.
    variants={}
    for k,i in zip((7,8,9,14,15,16,17,18,19,20),(40624,40577,40525,40515,40522,40651,40526,40307,40482,40666)):
        other=[]
        collect(i,0,other)
        def signature(go,label,z):
            name,_=text(z,96 if label else 80)
            return (go.m_Name,label,'' if label or go.m_Name=='DNA' else name.removesuffix('_Cure'))
        by_name={}
        for _,_,go,t,widgets in other:
            for _,label,z in widgets:
                by_name.setdefault(signature(go,label,z),[]).append((t,z))
        for _,_,go,t,widgets in trees[k][2]:
            for cid,label,z in widgets:
                matches=by_name.get(signature(go,label,z),[])
                if not matches:continue
                t2,z2=matches.pop(0)
                offset=96 if label else 80
                previous=text(z,offset)[0];name=text(z2,offset)[0]
                if previous==name or label and cid not in (86857,95952,95891,89301,89765):continue
                if not label and (previous.startswith('Gene_') or not name):continue
                variants[cid]=(name,t2.m_LocalPosition,*struct.unpack_from('<ii',z2,52))
    keys.update(('Button_Table_Selected_Cure','Genetic_Modification_Table_Selected_Cure'))
    # Standard and Cure pause/confirm windows, option tabs and audio panels.
    old=set(keys)
    for k,i in enumerate((10453,33783,3808,39805,26726,26707,33404,33912),24):
        trees[k]=(i,[],[])
        collect(i,0,trees[k][2])
        if k>=28:
            # Include the parent Options transform without importing unused PC tabs.
            t=trees[k][2][0][3]
            t.m_LocalPosition.y+=t.m_Father.deref().read().m_LocalPosition.y
    keys.update(("Button_Main_Large_Hover","Button_Main_Large_Hover_Cure"))
    for k,i in enumerate((28833,9659,8733,15840,33699,33317,19818,17653,19790,26425,16536,28289,9558,26642,30815,35517,33023,12510,28214,30861,37101,32847,30743,39691,22953,12492),32):
        trees[k]=(i,[],[])
        collect(i,0,trees[k][2])
    keys.update(("Outbreak_Level_Red","Outbreak_Level_Orange","Outbreak_Level_Green"))
    for mode in ('Classic','Speedrun','Custom_Scenario','Scenario','Tutorial'):
        keys.update(mode+'_Mode_'+layer for layer in ('A','B'))
    keys.update(('Main_Button_Small_Hover','Button_Main_Large_Hover_Outbreak','Button_Table_Selected_Outbreak'))
    # MissionController.scenarioIcons and diseaseSpecificIcons, after TrimGraphic.
    mission=set("""cure_report earthquake event_ape_fist event_aperoar event_canister event_christmas event_gensyscage event_graffiti event_horizon event_horsegun event_lab event_labdestroyed event_morgue event_predatordrone event_sciencedenial event_syringe event_zoocage flood nuclear_explosion play_screen_load_game play_screen_new_game popup_city popup_cure popup_disease popup_generic_world_icon popup_hand popup_infected popup_news popup_soldier popup_soldier_red popup_world popup_worm_plane popup_zombies report report_cdc scenario_artificial_organs scenario_black_death scenario_cure scenario_flight_club scenario_frozen_virus scenario_global_cooling scenario_global_health scenario_global_warming scenario_greenland scenario_nipah_virus scenario_ocean_piracy scenario_shut_down scenario_smallpox scenario_swine_flu scenario_unknown_origin scenario_volcanic_ash scenario_where_is_everyone scenario_who_cares scenario_xenophobia tornado tsunami urban_protest vamp_feeding vamp_map_icon vamp_shadow_plague vamp_shadow_slave vamp_templar watch_list waterport_icon_big worm""".split())
    keys.update(("Outbreak_Level_Red_HexTexture","Outbreak_Level_Green_HexTexture"))
    windows=keys-old
    tiles={};events={}
    for atlas in (85183,85204,85266,110774,115090,123446,85211):
        buf=raw(atlas)
        material,count=struct.unpack_from('<qi',buf,36)
        pos=48
        sheet=None
        for _ in range(count):
            name,pos=text(buf,pos)
            x,y,w,h,*edges=struct.unpack_from('<12i',buf,pos)
            pos+=48
            if name.startswith('popup_'):keys.add(name);main.add(name)
            if name in graphics or name.startswith(('Gene_Small_','Gene_Mod_')):keys.add(name)
            event=name.startswith('event_') and atlas==85266
            if name in tiles or (not event and name not in keys and name not in mission):continue
            if sheet is None:
                props=objects[material].read().m_SavedProperties
                sheet=dict(props.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
            tile=sheet.crop((x,y,x+w,y+h))
            if material in (219,221,223,224):tile=Image.frombytes("RGBa",tile.size,tile.tobytes()).convert("RGBA")
            if event:
                events[name]=tile.resize((92,92),Image.Resampling.LANCZOS).tobytes()
                if name not in mission:continue
            if name in mission and name not in keys:
                tile.thumbnail((58,58),Image.Resampling.LANCZOS)
                tiles[name]=tile,edges
                continue
            if name.startswith('popup_') and name!='popup_disease':
                tile=tile.resize((92,92),Image.Resampling.LANCZOS)
            # Downsample only unsliced, additional artwork to panel resolution.
            if name not in main and not any(edges[:4]) and min(w,h)>24:
                tile=tile.resize(((w+1)//2,(h+1)//2),Image.Resampling.LANCZOS)
            if name=='Clipboard':tile=tile.resize((135,212),Image.Resampling.LANCZOS)
            tiles[name]=tile,edges
    # Superseded template names are assigned by SetDisease before first paint.
    keys.difference_update({'Simian','Vampire_Disease','GeneticModification_DiseaseScreen'})
    # Event textures stream separately. The button icon is bound by Setup.
    windows.discard('event_boardgame')
    keys.discard('event_boardgame')
    missing=keys-set(tiles)
    if missing:raise ValueError(sorted(missing))
    windows-=missing
    for n in ('Outbreak_Map','Outbreak_Selection_Picture','LevelSelect_Vignette','Outbreak_GameIcon'):
        tile,edges=tiles[n];tiles[n]=(tile.resize((160,round(tile.height*160/tile.width)),Image.Resampling.LANCZOS),[round(x*160/tile.width) for x in edges])
    # Keep the original atlas at native resolution. Resolve duplicated regions
    # against the first page without storing the same pixels twice.
    def pack(subset,small=False):
        tops=[1]*1024
        packed=[]
        for name,(tile,edges) in sorted(subset.items(),key=lambda v:(-v[1][0].height,-v[1][0].width,v[0])):
            w,h=tile.size
            y,x=min((max(tops[u:u+w+2]),u) for u in range(1,1024-w-1))
            packed.append((name,x,y,w,h,*edges))
            tops[x:x+w+2]=[y+h+2]*(w+2)
        height=max(tops)-1  # the final region only needs one trailing gutter pixel
        print("packed height",height)
        if height>1024:raise ValueError("NGUI atlas height %d"%height)
        atlas=Image.new('RGBA',(1024,128 if small and height<=128 else 256 if small and height<=256 else 512 if height<=512 else 1024))
        for name,x,y,*_ in packed:atlas.paste(tiles[name][0],(x,y))
        return atlas,packed
    for n in windows:
        tile,edges=tiles[n]
        if '_Mode_' in n and max(tile.size)>90 and not any(edges):
            tile.thumbnail((90,90),Image.Resampling.LANCZOS)
    # Put the two largest Cure graphics in the spare space on the main page.
    main.update(('Clipboard','Dec_Title_Line','Dec_Divide_02','Dec_Frame_White_01','Dec_Box_Frame'))
    pages=[pack({n:t for n,t in tiles.items() if n not in windows and (n in main)==first}) for first in (True,False)]
    pages.append(pack({n:tiles[n] for n in windows},True))
    with dest.open('wb') as f:
        def put(fmt,*v):f.write(struct.pack('<'+fmt,*v))
        def blob(val):put('I',len(val));f.write(val)
        f.write(b'NG18')
        for atlas,packed in pages:
            put('ii',*atlas.size);f.write(atlas.tobytes())
            put('i',len(packed))
            for name,*bounds in packed:blob(name.encode());put('12i',*bounds)
            print(len(packed),'regions',atlas.size)
        put('i',len(variants))
        for cid,(name,pos,w,h) in sorted(variants.items()):
            put('i',cid);blob(name.encode());put('3fii',pos.x,pos.y,pos.z,w,h)
        # Four serialized Color values on CDiseaseGraphSubScreen.
        f.write(raw(89213)[156:220])
        for id in (2478,2479,2480):blob(bytes(objects[id].read().m_FontData))
        # Read vertical table padding, panel clip range and softness from this game build.
        put('3f',*(struct.unpack_from('<f',raw(a),p)[0] for a,p in ((87532,60),(89435,132),(89435,140))))
        for name in difficulty:blob(name.encode())
        put('i',len(trees))
        for key,(id,links,nodes) in trees.items():
            refs=links[:9] if key<6 else links
            tint=links[9:] if key<6 else []
            put('ii',key,len(refs));put(str(len(refs))+'i',*refs)
            put('i',len(tint))
            for cid in tint:
                z=raw(cid)
                put('i',ref(z,44));f.write(z[68:88])
            put('i',len(nodes))
            for i,parent,go,t,widgets in nodes:
                put('ii?',i,parent,go.m_IsActive);blob(go.m_Name.encode())
                for v in [t.m_LocalPosition,t.m_LocalScale,t.m_LocalRotation]:
                    put('3f',v.x,v.y,v.z)
                put('f',t.m_LocalRotation.w)
                put('i',len(widgets))
                for cid,label,z in widgets:put('i?',cid,label);blob(z)
        # Keep the event artwork on disk, with one resident tile per popup.
        put('i',len(events))
        for key in sorted(events):blob(key.encode())
        for key in sorted(events):f.write(events[key])
    print(len(events),'event tiles')
    print(len(trees),'trees',sum(len(t[2]) for t in trees.values()),'nodes')
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
