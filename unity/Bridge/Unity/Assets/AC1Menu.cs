using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// ImDrawVert (position, UV, RGBA) followed by the command's clip rectangle.
// Keep the native focus model and draw the same triangles at display resolution.
sealed class AC1Menu : IDisposable
{
    readonly string dir=Environment.GetEnvironmentVariable("AC1_UI_DIR");
    readonly string draw, fps, cache;
    public AC1Performance Performance;
    float nextRead, nextCacheRead, cacheUntil;
    string cacheState;
    long lastStamp;
    int windowW, windowH;
    GUIStyle counterStyle, cacheTitle, cacheDetail;
    int visibleFrame=-1, cacheHeight;
    bool menuVisible;
    long cacheStamp;
    Rect counterBox;
    bool counterShown;
    readonly GUIContent counter=new GUIContent();
    readonly Mesh mesh=new Mesh { name="Pause menu" };
    readonly Material material=new Material(Resources.Load<Shader>("AC1Menu"));
    Texture2D atlas;
    byte[] bytes;
    int serial;
    const int Limit=120000, Stride=36;
    public AC1Menu() {
        if (string.IsNullOrEmpty(dir)) return;
        draw=Path.Combine(dir,"draw");
        fps=Path.Combine(dir,"fps");
        cache=Path.Combine(dir,"cache");
        mesh.MarkDynamic();
        mesh.SetVertexBufferParams(Limit,
            new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.UNorm8,4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4));
        var indices=new int[Limit];
        for(int i=0;i<Limit;i++) indices[i]=i;
        mesh.SetIndexBufferParams(Limit,IndexFormat.UInt32);
        mesh.SetIndexBufferData(indices,0,0,Limit);
        mesh.subMeshCount=1;
    }
    void LoadAtlas() {
        using(var reader=new BinaryReader(File.OpenRead(Path.Combine(dir,"atlas")))) {
            int w=reader.ReadInt32(), h=reader.ReadInt32();
            if(w<1 || h<1 || w>8192 || h>8192 || reader.BaseStream.Length!=8+w*h)
                throw new InvalidDataException();
            atlas=new Texture2D(w,h,TextureFormat.Alpha8,false);
            atlas.LoadRawTextureData(reader.ReadBytes(w*h));
            atlas.Apply(false,true);
            material.SetTexture("_Atlas",atlas);
        }
    }
    // Input, interpolation and the HUD share a single menu snapshot per frame.
    public bool Visible {
        get {
            int frame=Time.frameCount;
            if (visibleFrame!=frame) {
                menuVisible=draw!=null && File.Exists(draw);
                visibleFrame=frame;
            }
            return menuVisible;
        }
    }
    // The native FPS overlay requires a full frame readback. Keep geometry
    // streaming while the counter is visible, including during scale changes.
    public void DrawCounter() {
        if (fps==null || Event.current.type!=EventType.Repaint) return;
        if (Time.unscaledTime>=nextRead) {
            nextRead=Time.unscaledTime+.15f;
            try {
                if (!File.Exists(fps)) {
                    counter.text=null;
                    lastStamp=0;
                    counterShown=false;
                    if (Performance != null) { Performance.Dispose(); Performance=null; }
                    return;
                }
                if (Performance == null) Performance=new AC1Performance();
                long stamp=File.GetLastWriteTimeUtc(fps).Ticks;
                if (stamp!=lastStamp || windowW!=Screen.width || windowH!=Screen.height) {
                    windowW=Screen.width; windowH=Screen.height;
                    // Keep the output resolution before the entire Windows line break.
                    string status=File.ReadAllText(fps).Replace("\r\n","\n");
                    string output="  |  Output "+windowW+"x"+windowH;
                    int line=status.IndexOf('\n');
                    counter.text=status.Insert(line<0?status.Length:line,output)+Performance?.Summary;
                    lastStamp=stamp;
                    if (counterStyle==null) counterStyle=new GUIStyle(GUI.skin.label) {
                        alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold
                    };
                    counterStyle.normal.textColor=Color.white;
                    counterStyle.fontSize=Mathf.Clamp(windowH/58,13,32);
                    while(counterStyle.fontSize>9 && counterStyle.CalcSize(counter).x>windowW-32)
                        --counterStyle.fontSize;
                }
            } catch(IOException) { return; }
        }
        if (string.IsNullOrEmpty(counter.text) || Visible) { counterShown=false; return; }
        Vector2 size=counterStyle.CalcSize(counter);
        Rect box=new Rect(Screen.width-Mathf.Ceil(size.x)-24,8,Mathf.Ceil(size.x)+16,Mathf.Ceil(size.y)+6);
        counterBox=box;
        counterShown=true;
        var old=GUI.color;
        GUI.color=new Color(0,0,0,.82f);
        GUI.DrawTexture(box,Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.Label(box,counter,counterStyle);
        Performance?.DrawGraph(new Rect(box.x,box.yMax,box.width,48));
        GUI.color=old;
    }
    public void DrawCacheStatus() {
        if (cache==null || Event.current.type!=EventType.Repaint || Visible) return;
        if (Time.unscaledTime>=nextCacheRead) {
            nextCacheRead=Time.unscaledTime+.15f;
            try {
                // The native writer replaces this file only on state transitions.
                long stamp=File.GetLastWriteTimeUtc(cache).Ticks;
                if (stamp!=cacheStamp) {
                    cacheState=File.Exists(cache) ? File.ReadAllText(cache).Trim() : "";
                    cacheStamp=stamp;
                    cacheUntil=Time.unscaledTime+(cacheState=="failed" || cacheState=="unknown" ? 6f : 4f);
                }
            } catch(IOException) { }
        }
        bool building=cacheState=="building", failed=cacheState=="failed", unknown=cacheState=="unknown";
        if (!building && (Time.unscaledTime>=cacheUntil ||
            (!failed && !unknown && cacheState!="ready"))) return;
        string title=building ? "Building overlay cache" : failed ? "Overlay compile failed" : unknown ? "Overlay compile incomplete" : "Overlay cache ready";
        string detail=building ? "Compiling new overlays  |  up to 2 workers" :
            failed ? "See logs  |  Gameplay continues" : unknown ? "No compile result received  |  Gameplay continues" : "New overlays are active";
        const float width=390, height=70;
        float y=12;
        if (counterShown) y=Mathf.Max(y,counterBox.yMax+(Performance!=null ? 48f : 0f)+8f);
        y=Mathf.Min(y,Mathf.Max(12f,Screen.height-height-8f));
        Rect box=new Rect((Screen.width-width)*.5f,y,width,height);
        var old=GUI.color;
        GUI.color=new Color(0,0,0,.88f);
        GUI.DrawTexture(box,Texture2D.whiteTexture);
        GUI.color=failed ? new Color(1f,.35f,.2f) : building || unknown ? new Color(1f,.6f,.2f) : new Color(.2f,.9f,.55f);
        GUI.DrawTexture(new Rect(box.x,box.y,4,box.height),Texture2D.whiteTexture);
        GUI.color=Color.white;
        if (cacheTitle==null || cacheHeight!=Screen.height) {
            cacheHeight=Screen.height;
            cacheTitle=new GUIStyle(GUI.skin.label) {
                fontSize=Mathf.Clamp(cacheHeight/45,14,24),fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft
            };
            cacheDetail=new GUIStyle(GUI.skin.label) {
                fontSize=Mathf.Clamp(cacheHeight/60,11,18),alignment=TextAnchor.MiddleLeft
            };
        }
        GUI.Label(new Rect(box.x+16,box.y+7,box.width-32,25),title,cacheTitle);
        GUI.Label(new Rect(box.x+16,box.y+34,box.width-32,20),detail,cacheDetail);
        GUI.color=failed ? new Color(1f,.35f,.2f) : building || unknown ? new Color(1f,.6f,.2f) : new Color(.2f,.9f,.55f);
        float progress=building ? Mathf.PingPong(Time.unscaledTime*180,box.width-32) : box.width-32;
        GUI.DrawTexture(new Rect(box.x+16,box.yMax-9,progress,3),Texture2D.whiteTexture);
        GUI.color=old;
    }
    public void Draw() {
        if (draw==null || Event.current.type!=EventType.Repaint || !Visible) return;
        try {
            using(var reader=new BinaryReader(File.OpenRead(draw))) {
                var src=reader.BaseStream;
                long length=src.Length-12;
                if(length<=0 || length%108!=0 || length>Limit*Stride) return;
                int next=reader.ReadInt32();
                float w=reader.ReadSingle(),h=reader.ReadSingle();
                if(atlas==null) LoadAtlas();
                if(serial!=next) {
                    int size=(int)length;
                    if(bytes==null || bytes.Length<size) bytes=new byte[Limit*Stride];
                    for(int n=0;n<size;) {
                        int got=src.Read(bytes,n,size-n);
                        if(got==0) return;
                        n+=got;
                    }
                    mesh.SetVertexBufferData(bytes,0,0,size);
                    mesh.SetSubMesh(0,new SubMeshDescriptor(0,size/Stride){vertexCount=size/Stride},
                        MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
                    serial=next;
                }
                GL.PushMatrix();
                try {
                    GL.LoadPixelMatrix(0,w,h,0);
                    material.SetPass(0);
                    Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
                } finally { GL.PopMatrix(); }
            }
        } catch(IOException) { } // Closed during this frame.
    }
    public void Dispose() {
        Performance?.Dispose();
        UnityEngine.Object.Destroy(mesh);
        UnityEngine.Object.Destroy(atlas);
        UnityEngine.Object.Destroy(material);
        if(draw!=null) try {
            foreach(string name in new[]{"draw","next","atlas","fps","fps.new","cache","cache.new"}) File.Delete(Path.Combine(dir,name));
            Directory.Delete(dir);
        } catch(IOException) { }
    }
}
