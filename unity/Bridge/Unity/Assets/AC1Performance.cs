using System;
using UnityEngine;

// Wall-clock Unity update intervals, independent of the guest vblank counter.
sealed class AC1Performance : IDisposable
{
    const int Width=240, Height=48;
    readonly float[] history=new float[Width], sorted=new float[Width];
    readonly Color32[] pixels=new Color32[Width*Height];
    Texture2D graph;
    int cursor, count, frames, repeats;
    double start, last, nextGraph;
    double blendAge, blendPeak;
    int blendSamples;
    public void SampleBlend(double ms) {
        blendAge+=ms;
        blendPeak=Math.Max(blendPeak,ms);
        ++blendSamples;
    }

    public string Summary { get; private set; }

    public void Sample(AC1Session session,bool fresh) {
        double now=Time.realtimeSinceStartupAsDouble;
        if (last==0) {
            start=last=now;
            session.TakeOverwritten();
            return;
        }
        history[cursor]=(float)((now-last)*1000);
        cursor=(cursor+1)%Width;
        count=Math.Min(count+1,Width);
        last=now;
        ++frames;
        if (!fresh) ++repeats;
        double elapsed=now-start;
        if (elapsed<.5) return;

        Array.Copy(history,sorted,count);
        Array.Sort(sorted,0,count);
        int slow=(count+99)/100;
        double worst=0;
        for (int i=count-slow;i<count;i++) worst+=sorted[i];
        int skipped=session.TakeOverwritten();
        Summary=$"\nUnity {frames/elapsed:F1} FPS  |  1% low {1000*slow/worst:F1}  |  Max {sorted[count-1]:F1} ms"+
                $"\nNo new frame {repeats}  |  Overwritten {skipped}";
        string extra=blendSamples==0 ? "" :
            $"\nBlend age {blendAge/blendSamples:F2} ms avg | {blendPeak:F2} ms max";
        Debug.Log("AC1 timing"+Summary+extra);
        blendAge=blendPeak=0;
        blendSamples=0;
        frames=repeats=0;
        start=now;
    }

    public void DrawGraph(Rect box) {
        if (!graph || last>=nextGraph) {
            if (!graph) graph=new Texture2D(Width,Height,TextureFormat.RGBA32,false)
                { filterMode=FilterMode.Point };
            nextGraph=last+.2;
            for (int x=0;x<Width;x++) {
                float ms=history[(cursor+x)%Width];
                Color32 bar=ms>25 ? new Color32(255,130,70,255) : new Color32(93,218,196,255);
                for (int y=0;y<Height;y++)
                    pixels[y*Width+x]=y==16 ? new Color32(255,255,255,190) :
                        y<ms ? bar : new Color32(0,0,0,210);
            }
            graph.SetPixels32(pixels);
            graph.Apply(false);
        }
        GUI.DrawTexture(box,graph);
    }

    public void Dispose() => UnityEngine.Object.Destroy(graph);
}
