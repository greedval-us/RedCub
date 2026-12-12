using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RedCub.Editor
{
    // Text/values are deliberately not extracted. Reusable materials and contours follow the supplied sheets.
    public static partial class EndlessArt
    {
        public const string Root="Assets/_RedCub/Art/Endless";
        private static readonly List<string> manifest=new List<string>();
        public static void Prepare()
        {
            Directory.CreateDirectory(Root);manifest.Clear();
            PrepareBoardSurfaces();
            Cream("panel",256,128,25);
            foreach(string icon in new[]{"gear","trophy","sound","pause","book","info","back"})Icon(icon);
            Save("spectrum-ribbon",64,256,(x,y)=>
            {
                float d=Sdf(x,y,64,256,5,14),a=Mathf.Clamp01(.5f-d);
                if(a==0)return new Color(.55f,.35f,1,Mathf.Clamp01(1-d/5)*.18f);
                Color c=x<32?Color.Lerp(new Color32(0,166,255,255),new Color32(255,223,74,255),Mathf.Clamp01((x-14)/18)):Color.Lerp(new Color32(255,223,74,255),new Color32(166,66,244,255),Mathf.Clamp01((x-32)/18));
                if(d>-3)c=new Color32(255,251,229,255);else if(d>-6)c=new Color32(94,77,142,255);
                c.a=a;return c;
            },new Vector4(24,20,24,20));
            // Rebuilt in Unity for clean, unnumbered faces, dynamic values and stretchable primary controls.
            Gloss("primary",512,156,new Color32(4,190,255,255),new Color32(0,117,255,255),new Color32(0,50,159,255));
            Gloss("chip",256,110,new Color32(223,247,255,255),new Color32(177,220,253,255),new Color32(103,178,229,255));
            Save("white",128,128,(x,y)=>new Color(1,1,1,Mathf.Clamp01(-Sdf(x,y,128,128,12,24))),new Vector4(32,32,32,32));
            Save("cue-0",64,64,(x,y)=>new Color(1,1,1,Mathf.Clamp01(24-Mathf.Sqrt((x-32)*(x-32)+(y-32)*(y-32)))),Vector4.zero);
            Save("cue-1",64,64,(x,y)=>new Color(1,1,1,Mathf.Clamp01(Mathf.Min(y-9,48-y-Mathf.Abs(x-32)*1.7f))),Vector4.zero);
            Save("cue-2",64,64,(x,y)=>new Color(1,1,1,Mathf.Clamp01(28-Mathf.Abs(x-32)-Mathf.Abs(y-32))),Vector4.zero);
            Save("background",256,512,(x,y)=>
            {
                float u=x/256,v=y/512;float wave=.5f+.5f*Mathf.Sin(v*20+Mathf.Sin(u*4)*1.4f);
                Color color=Color.Lerp(new Color32(255,248,230,255),new Color32(250,233,198,255),wave*.34f+u*.05f);
                return color;
            },Vector4.zero);
            Save("play",96,96,(x,y)=>{float dy=Mathf.Abs(y-48);return new Color(1,1,1,Mathf.Clamp01(Mathf.Min(x-24,Mathf.Min(72-x,24-(dy+(x-24)*.50f)))));},Vector4.zero);
            Save("star",128,128,(x,y)=>
            {float dx=x-64,dy=y-64,a=Mathf.Atan2(dy,dx)-Mathf.PI/2;float radius=38+12*Mathf.Cos(a*5);float alpha=Mathf.Clamp01(radius-Mathf.Sqrt(dx*dx+dy*dy));return new Color(1,.78f+.18f*y/128,.03f,alpha);},Vector4.zero);
            var plants=new Texture2D(2,2,TextureFormat.RGBA32,false);plants.LoadImage(File.ReadAllBytes("Tools/Art/EndlessSources/10.png"));
            var plantPixels=plants.GetPixels(0,0,216,230);
            for(int i=0;i<plantPixels.Length;i++){var c=plantPixels[i];c.a=Mathf.Clamp01((c.g-c.r)*90);plantPixels[i]=c;}
            SavePixels("leaf",216,230,plantPixels,Vector4.zero);UnityEngine.Object.DestroyImmediate(plants);
            manifest.Add("{\"id\":\"leaf\",\"sheet\":\"10.png\",\"cropBottomLeft\":[0,0,216,230],\"alpha\":\"green foreground chroma separation\"}");
            AssetDatabase.Refresh();
            File.WriteAllText(Root+"/art-manifest.json","{\"source\":\"Tools/Art/EndlessSources\",\"entries\":["+string.Join(",",manifest)+"]}");
        }
        private static float Segment(float x,float y,float ax,float ay,float bx,float by)
        {var p=new Vector2(x-ax,y-ay);var v=new Vector2(bx-ax,by-ay);return (p-v*Mathf.Clamp01(Vector2.Dot(p,v)/v.sqrMagnitude)).magnitude;}
        private static float RectDistance(float x,float y,float cx,float cy,float w,float h,float r)
        {return Sdf(x-cx+w/2,y-cy+h/2,w,h,0,r);}
        private static void Icon(string name)
        {
            Save(name,128,128,(x,y)=>
            {
                float d=1000,rad=new Vector2(x-64,y-64).magnitude;Color color=new Color32(49,77,111,255);
                if(name=="back")d=Mathf.Min(Segment(x,y,77,94,47,64),Segment(x,y,47,64,77,34))-6;
                if(name=="pause")d=Mathf.Min(RectDistance(x,y,46,64,18,64,5),RectDistance(x,y,82,64,18,64,5));
                if(name=="gear"){float angle=Mathf.Atan2(y-64,x-64);float outer=36+7*Mathf.Pow(Mathf.Abs(Mathf.Cos(angle*4)),8);d=Mathf.Max(rad-outer,18-rad);}
                if(name=="info")d=Mathf.Min(Mathf.Abs(rad-40)-4,Mathf.Min(RectDistance(x,y,64,55,9,34,3),new Vector2(x-64,y-83).magnitude-6));
                if(name=="book")d=Mathf.Min(Mathf.Min(Mathf.Abs(RectDistance(x,y,44,64,36,64,5))-3,Mathf.Abs(RectDistance(x,y,84,64,36,64,5))-3),Segment(x,y,64,28,64,96)-3);
                if(name=="sound")
                {
                    float body=Mathf.Max(Mathf.Abs(y-64)-(x-26)*.7f,Mathf.Max(26-x,x-66));
                    float arc=Mathf.Max(Mathf.Abs(new Vector2(x-60,y-64).magnitude-37)-4,76-x);
                    d=Mathf.Min(body,Mathf.Min(RectDistance(x,y,31,64,18,27,3),arc));
                }
                if(name=="trophy")
                {
                    float cup=Mathf.Max(new Vector2(x-64,(y-81)*1.05f).magnitude-29,y-81);
                    cup=Mathf.Min(cup,RectDistance(x,y,64,83,58,12,3));
                    float handles=Mathf.Max(Mathf.Abs(new Vector2((x-64)*.78f,y-77).magnitude-31)-4,Mathf.Max(29-Mathf.Abs(x-64),Mathf.Max(60-y,y-86)));
                    d=Mathf.Min(cup,Mathf.Min(handles,Mathf.Min(RectDistance(x,y,64,41,9,31,2),RectDistance(x,y,64,25,45,9,3))));color=new Color32(221,151,26,255);
                }
                color.a=Mathf.Clamp01(.5f-d);return color;
            },Vector4.zero);
        }
        private static float Sdf(float x,float y,float w,float h,float inset,float radius)
        {float qx=Mathf.Abs(x-w/2)-(w/2-inset-radius),qy=Mathf.Abs(y-h/2)-(h/2-inset-radius);return Mathf.Sqrt(Mathf.Max(qx,0)*Mathf.Max(qx,0)+Mathf.Max(qy,0)*Mathf.Max(qy,0))+Mathf.Min(Mathf.Max(qx,qy),0)-radius;}
        private static void Cream(string name,int w,int h,float radius)
        {
            Save(name,w,h,(x,y)=>
            {
                float d=Sdf(x,y,w,h,8,radius);
                if(d>0){float shadow=Sdf(x,y+4,w,h,8,radius);return new Color(.57f,.40f,.18f,Mathf.Clamp01(1-shadow/7)*.24f);}
                Color c=new Color32(255,247,228,255);
                if(d>-3)c=Color.Lerp(new Color32(208,181,137,255),Color.white,y/h);
                else if(d>-5)c=Color.Lerp(c,Color.white,.55f);
                c.a=Mathf.Clamp01(-d+.5f);return c;
            },new Vector4(radius+10,radius+10,radius+10,radius+10));
        }
        private static void Gloss(string name,int w,int h,Color top,Color bottom,Color rim)
        {
            float unit=h/256f,margin=10*unit,radius=48*unit;
            Save(name,w,h,(x,y)=>
            {
                float d=Sdf(x,y,w,h,margin,radius),alpha=Mathf.Clamp01(.5f-d);
                if(alpha==0){float shadow=Sdf(x,y+5*unit,w,h,margin,radius);return new Color(.16f,.14f,.12f,Mathf.Clamp01(1-shadow/(8*unit))*.16f);}
                float edge=-d;Color c=name=="primary"?Color.Lerp(bottom,top,.35f):Color.Lerp(bottom,top,Mathf.Clamp01(y/h));
                if(edge<7*unit)c=Color.Lerp(rim,Color.Lerp(top,Color.white,.65f),Mathf.Clamp01((y/h-.30f)*1.8f));
                else if(edge<13*unit)c=Color.Lerp(c,Color.white,Mathf.Clamp01((y/h-.35f)*.78f));
                float gloss=Mathf.Exp(-Mathf.Pow((y/h-.82f)/.085f,2))*Mathf.Clamp01(1-Mathf.Abs(x/w-.45f)*1.4f)*.32f;
                c=Color.Lerp(c,Color.white,name=="primary"?0:gloss);
                float shine=Mathf.Exp(-((x/w-.19f)*(x/w-.19f)*200+(y/h-.82f)*(y/h-.82f)*320));
                c=Color.Lerp(c,Color.white,shine*(name=="primary"?0:.88f));c.a=alpha;return c;
            },name=="primary"?new Vector4(62,62,62,62):name=="chip"?new Vector4(44,44,44,44):Vector4.zero);
        }
        private static void Extract(string name,string sheet,RectInt rect,Vector4 border,bool round)
        {
            var source=new Texture2D(2,2,TextureFormat.RGBA32,false);source.LoadImage(File.ReadAllBytes("Tools/Art/EndlessSources/"+sheet+".png"));
            var pixels=source.GetPixels(rect.x,source.height-rect.y-rect.height,rect.width,rect.height);
            // Remove detached alpha debris, retaining all substantive disconnected icon parts.
            var visited=new bool[pixels.Length];var retained=new bool[pixels.Length];var queue=new Queue<int>();
            for(int start=0;start<pixels.Length;start++)
            {
                if(visited[start]||pixels[start].a<.20f)continue;var component=new List<int>();visited[start]=true;queue.Enqueue(start);
                while(queue.Count>0){int n=queue.Dequeue();component.Add(n);int px=n%rect.width,py=n/rect.width;foreach(int delta in new[]{-1,1,-rect.width,rect.width}){int m=n+delta;if(m<0||m>=pixels.Length||Mathf.Abs(m%rect.width-px)+Mathf.Abs(m/rect.width-py)!=1||visited[m]||pixels[m].a<.20f)continue;visited[m]=true;queue.Enqueue(m);}}
                if(component.Count>=60)foreach(int n in component)retained[n]=true;
            }
            var clean=(Color[])pixels.Clone();
            for(int y=0;y<rect.height;y++)for(int x=0;x<rect.width;x++)
            {
                int n=y*rect.width+x;bool keep=retained[n];
                if(!keep)for(int dy=-1;dy<=1&&!keep;dy++)for(int dx=-1;dx<=1;dx++){int xx=x+dx,yy=y+dy;if(xx>=0&&xx<rect.width&&yy>=0&&yy<rect.height&&retained[yy*rect.width+xx]){keep=true;break;}}
                if(!keep)clean[n]=Color.clear;
                else if(round){var c=clean[n];c.a*=Mathf.Clamp01(.5f-Sdf(x,y,rect.width,rect.height,2,Mathf.Min(rect.width,rect.height)*.17f));clean[n]=c;}
            }
            SavePixels(name,rect.width,rect.height,clean,border);
            manifest.Add("{\"id\":\""+name+"\",\"sheet\":\""+sheet+".png\",\"cropTopLeft\":["+rect.x+","+rect.y+","+rect.width+","+rect.height+"],\"alpha\":\"connected components plus one-pixel fringe; optional rounded contour\"}");
            UnityEngine.Object.DestroyImmediate(source);
        }
        private static void Save(string name,int w,int h,Func<float,float,Color> paint,Vector4 border,string sourceEntry=null)
        {var pixels=new Color[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++)pixels[y*w+x]=paint(x+.5f,y+.5f);SavePixels(name,w,h,pixels,border);manifest.Add(sourceEntry??"{\"id\":\""+name+"\",\"source\":\"Unity procedural material/shape matching supplied reference; no baked text\"}");}
        private static void SavePixels(string name,int w,int h,Color[] pixels,Vector4 border)
        {
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false);texture.SetPixels(pixels);texture.Apply();string path=Root+"/"+name+".png";File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=100;importer.spriteBorder=border;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.isReadable=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
            var android=importer.GetPlatformTextureSettings("Android");android.overridden=true;android.format=TextureImporterFormat.ASTC_4x4;android.maxTextureSize=1024;importer.SetPlatformTextureSettings(android);importer.SaveAndReimport();
        }
    }
}
