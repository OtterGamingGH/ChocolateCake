"""Pack the game's NGUI regions and original slice borders for the small-screen renderer."""
import sys,struct,re
from pathlib import Path
from PIL import Image
import UnityPy
from prefabs import text
def bake(data,ui):
    o=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    wanted=set('''Menu_Window Header_Window Button_Main_Large_Normal Button_Main_Large_Hover Button_Table_Normal Button_Table_Selected Genetic_Modification_Table_Normal Genetic_Modification_Table_Selected Dec_Underline Header_Underline Back_Continue_Button_Normal Back_Continue_Button_Hover Next_Icon Input_Field Input_Field_Active Savegame_Inner_Window Tab_Middle_Normal Tab_Middle_Tabbed Frame_01 Frame_02 Frame_Inner Frame_Inner_Empty Dec_Lines_09 Dec_Side_01 Gene_Small_Base_Locked Gene_Small_Base_Normal Gene_Small_Base_Selected Gene_Small_Base_Unselected Symbol_Empty_Slot Locked_Small Rating_Copper Rating_Silver Rating_Gold Rating_Mega Icon_Help_Biohazard Icon_Help_Flask Icon_Help_News Icon_Help_WorldMap Icon_Help_WorldMap_Partial_Disease Bullet_Point_Symbol Header_Divider_Light_Red Speedrun_Small Slider_Empty Slider_Fill Xenolith_type Difficulty_Casual Difficulty_Normal Difficulty_Brutal Difficulty_Mega_Brutal'''.split())
    wanted.update("Plague_Base_Normal Plague_Base_Selected Plague_Base_Background_Cure scenario_frozen_virus_small Header_Divider_White Dec_Circle Plague_Selector_Background_Opaque_2 Scrollbar_Frame Scroller_Red_Normal_01 Button_Up_Square_Normal Button_Down_Red_Normal Neurax_Base_Normal Neurax_Base_Selected Necroa_Selected Simian_Base_Normal Simian_Base_Pressed Vampire_Base_Normal Vampire_Base_Clicked Xenolith_Base_Normal Xenolith_Base_Clicked Bacteria Virus Fungus Parasite Prion Nano_virus Bio_weapon Neurax Necroa Simian_flu Vampire DiseaseX".split())
    wanted.update("Progress_Bar_Unlock_Back Progress_Bar_Unlock_Front Bar_Frame Bar_Infectivitiy Plague_Selected_Text_BG Scrollbar_Dec_Flat Slider_Zoom_Normal Button_Confirm_01_Normal Dec_Divide_03 popup_disease Frame_01_Empty Locked_Icon".split())
    wanted.update("Frontend_Social_Normal Discord Mobile icon_soundtrack Frontend_Social_Banner_Normal_Cure Frontend_Social_Banner_Normal_Xenolith DLC_CureInc Xenolith_Crystal after_inc_logo rebel_inc_logo board_game_logo Arrow_Previous_Cure Arrow_Next_Side_Cure Dot_Cure".split())
    wanted.add("Necroa Unselected")
    wanted.update(k+'_Cure' for k in list(wanted))
    sprites={}
    for atlas in (85183,85204,85266,110774):
        raw=o[atlas].get_raw_data()
        mat,count=struct.unpack_from('<qi',raw,36)
        tex=dict(o[mat].read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
        at=48
        for i in range(count):
            key,at=text(raw,at)
            x,y,w,h,l,r,t,b=struct.unpack_from('<8i',raw,at)
            at+=48
            if key in sprites or (key not in wanted and not re.fullmatch(r'\d+_.+_0',key)):continue
            if w*h>110000:continue
            tile=tex.crop((x,y,x+w,y+h))
            if mat in (219,221,223):
                tile=Image.frombytes("RGBa",tile.size,tile.tobytes()).convert("RGBA")
            sprites[key]=(w,h,l,r,t,b,tile.tobytes())
    with (ui/'skin.bin').open('wb') as f:
        for k,(*box,pixels) in sprites.items():
            name=k.encode()
            f.write(struct.pack('<H',len(name))+name+struct.pack('<6i',*box)+pixels)
    print(len(sprites),'regions')
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
