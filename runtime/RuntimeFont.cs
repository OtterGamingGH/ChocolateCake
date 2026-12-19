using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChocolateCake {
    // Convert glyphs requested by the live labels into NGUI's existing bitmap font interface.
    sealed class RuntimeFont {
        const int Dimension=256;
        readonly byte[] source;
        readonly byte[] rgba=new byte[Dimension*Dimension*4];
        readonly byte[] grayscale=new byte[96*96];
        readonly int[] metrics=new int[6];
        readonly HashSet<char> known=new HashSet<char>();
        readonly int size;
        readonly Scene.UiPixels texture;
        int x=1,y=1,rowHeight;
        internal readonly UIFont Font;

        // The native STB bridge accepts ascender-to-descender pixel height.
        // Unity font size refers to the em. Derive the conversion from each
        // original face so light, medium and bold share the same design scale.
        static int U16(byte[] b,int at){return b[at]*256+b[at+1];}
        static int Table(byte[] b,string tag){
            for(int j=0;j<U16(b,4);j++){
                int k=12+16*j;
                if(b[k]==tag[0]&&b[k+1]==tag[1]&&b[k+2]==tag[2]&&b[k+3]==tag[3])
                    return (U16(b,k+8)<<16)+U16(b,k+10);
            }
            return 0;
        }
        internal RuntimeFont(Scene scene,GameObject owner,byte[] source,int size) {
            this.source=source;
            int head=Table(source,"head"),hhea=Table(source,"hhea");
            this.size=size;
            if(head!=0 && hhea!=0){
                int em=U16(source,head+18);
                int height=(short)U16(source,hhea+4)-(short)U16(source,hhea+6);
                if(em>0 && height>0)this.size=Math.Min(96,(size*height+em/2)/em);
            }
            Font=new UIFont();
            scene.AttachComponent(Font,scene.NewId(),owner.GetInstanceID());
            Font.material=scene.UiMaterial(Dimension,Dimension,rgba,"Unlit/Dynamic Font");
            texture=scene.UiTexture(scene.UiMaterialTexture(Font.material));
            Font.uvRect=new Rect(0,0,1,1);
            Font.bmFont.charSize=size;
            Font.bmFont.texWidth=Font.bmFont.texHeight=Dimension;
        }

        internal string Request(string text) {
            foreach(char code in text) {
                if(char.IsControl(code) || !known.Add(code))continue;
                if(!Platform.RasterGlyph(source,size,code,metrics,grayscale)) {
                    continue;
                }
                var bitmap=Font.bmFont;
                int width=metrics[3],height=metrics[4];
                if(x+width+1>=Dimension) {
                    x=1;y+=rowHeight+1;rowHeight=0;
                }
                if(y+height+1>=Dimension)throw new InvalidOperationException("Menu glyph atlas is full");
                var glyph=bitmap.GetGlyph(code,true);
                glyph.x=x;glyph.y=y;glyph.width=width;glyph.height=height;
                glyph.advance=metrics[0];glyph.offsetX=metrics[1];glyph.offsetY=metrics[2]-(this.size-Font.bmFont.charSize)/2;
                bitmap.baseOffset=metrics[5]-(this.size-Font.bmFont.charSize)/2;
                for(int j=0;j<height;j++)
                    for(int i=0;i<width;i++) {
                        int p=((y+j)*Dimension+x+i)*4;
                        rgba[p]=rgba[p+1]=rgba[p+2]=255;
                        rgba[p+3]=grayscale[j*width+i];
                    }
                texture.Revision++;
                x+=width+2;
                rowHeight=Math.Max(rowHeight,height);
            }
            return text;
        }
    }
}
