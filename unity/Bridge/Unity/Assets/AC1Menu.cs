using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// ImDrawVert (position, UV, RGBA) followed by the command's clip rectangle.
// Keep the native focus model and draw the same triangles at display resolution.
sealed class AC1Menu : IDisposable
{
    readonly string dir=Environment.GetEnvironmentVariable("AC1_UI_DIR");
    readonly string draw, fps;
    public readonly AC1Performance Performance;
    float nextRead;
    long lastStamp;
    int windowW, windowH;
    GUIStyle counterStyle;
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
        string diagnostics=Environment.GetEnvironmentVariable("PSX_RUNTIME_PERF_DIAG");
        if (!string.IsNullOrEmpty(diagnostics) && diagnostics[0]!='0')
            Performance=new AC1Performance();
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
    public bool Visible => draw!=null && File.Exists(draw);
    // The native FPS overlay requires a full frame readback. Keep geometry
    // streaming while the counter is visible, including during scale changes.
    public void DrawCounter() {
        if (fps==null || Event.current.type!=EventType.Repaint) return;
        if (Time.unscaledTime>=nextRead) {
            nextRead=Time.unscaledTime+.15f;
            try {
                if (!File.Exists(fps)) { counter.text=null; lastStamp=0; return; }
                long stamp=File.GetLastWriteTimeUtc(fps).Ticks;
                if (stamp!=lastStamp || windowW!=Screen.width || windowH!=Screen.height) {
                    windowW=Screen.width; windowH=Screen.height;
                    string status=File.ReadAllText(fps);
                    string output="  |  Output "+windowW+"x"+windowH;
                    int line=status.IndexOf('\n');
                    counter.text=status.Insert(line<0?status.Length:line,output)+Performance?.Summary;
                    lastStamp=stamp;
                    counterStyle=new GUIStyle(GUI.skin.label) {
                        fontSize=Mathf.Clamp(windowH/58,13,32),
                        alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold
                    };
                    counterStyle.normal.textColor=Color.white;
                    while(counterStyle.fontSize>9 && counterStyle.CalcSize(counter).x>windowW-32)
                        --counterStyle.fontSize;
                }
            } catch(IOException) { return; }
        }
        if (string.IsNullOrEmpty(counter.text) || Visible) return;
        Vector2 size=counterStyle.CalcSize(counter);
        Rect box=new Rect(Screen.width-Mathf.Ceil(size.x)-24,8,Mathf.Ceil(size.x)+16,Mathf.Ceil(size.y)+6);
        var old=GUI.color;
        GUI.color=new Color(0,0,0,.82f);
        GUI.DrawTexture(box,Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.Label(box,counter,counterStyle);
        Performance?.DrawGraph(new Rect(box.x,box.yMax,box.width,48));
        GUI.color=old;
    }
    public void Draw() {
        if (draw==null || Event.current.type!=EventType.Repaint || !File.Exists(draw)) return;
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
            foreach(string name in new[]{"draw","next","atlas","fps","fps.new"}) File.Delete(Path.Combine(dir,name));
            Directory.Delete(dir);
        } catch(IOException) { }
    }
}
