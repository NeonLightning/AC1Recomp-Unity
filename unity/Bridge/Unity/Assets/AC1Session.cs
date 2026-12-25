using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

public sealed class AC1Session : IDisposable
{
    public const int Width = 960, Height = 540, Bytes = Width * Height * 4;
    [DllImport("libc")] static extern IntPtr shmat(int id, IntPtr address, int flags);
    [DllImport("libc")] static extern int shmdt(IntPtr address);
    IntPtr shared;
    int bank;
    bool sceneReady;
    bool active = true;
    public volatile string Transport;
    public volatile bool WantMesh;
    // Mirrors AC1Channel in offscreen.h. Both transports share the same layout.
    const int SceneBytes = 24 + 1024*512*2 + 49152*24*4;
    const int CombatOffset = 2*Bytes + 4 + 2*SceneBytes + 8 + 128*14;
    public int MovieFilter { get; private set; } = -1;
    public int FrameWidth { get; private set; } = Width;
    public int FrameHeight { get; private set; } = Height;

    // Read the scene header under the same bank lock as the pixel copy.
    void ReadFrameFormat()
    {
        MovieFilter=-1;
        FrameWidth=Width;
        FrameHeight=Height;
        if (!sceneReady || shared==IntPtr.Zero) return;
        var header=IntPtr.Add(shared,2*Bytes+4+bank*SceneBytes);
        if (Marshal.ReadInt32(header)!=-1) return;
        int width=Marshal.ReadInt32(header,12);
        int height=Marshal.ReadInt32(header,16);
        if (width<=0 || width>Width || height<=0 || height>Height) return;
        FrameWidth=width;
        FrameHeight=height;
        MovieFilter=Math.Max(0,Math.Min(3,Marshal.ReadInt32(header,4)));
    }

    public bool CombatActive {
        get {
            lock (gate) {
                return shared!=IntPtr.Zero &&
                       (Transport=="shared memory" || Transport=="Windows shared memory") &&
                       Marshal.ReadInt32(shared,CombatOffset)!=0;
            }
        }
    }
    readonly Process host;
    int child, channel=-1;
    [DllImport("libc")] static extern int close(int fd);
    [DllImport("libc")] static extern int shutdown(int fd,int how);
    [DllImport("libc")] static extern int waitpid(int pid,out int status,int flags);
    [DllImport("libc", SetLastError=true)] static extern IntPtr recv(int fd,IntPtr data,UIntPtr size,int flags);
    [DllImport("libc", SetLastError=true)] static extern IntPtr send(int fd,IntPtr data,UIntPtr size,int flags);

    int Transfer(byte[] data,bool write)
    {
        var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
        int offset=0;
        try {
            while (offset<data.Length) {
                var ptr=IntPtr.Add(pin.AddrOfPinnedObject(),offset);
                var size=(UIntPtr)(data.Length-offset);
                int n=(int)(write ? send(channel,ptr,size,0x4000) : recv(channel,ptr,size,0));
                if (n<0 && Marshal.GetLastWin32Error()==4) continue; // EINTR
                if (n<=0) return 0;
                offset+=n;
            }
            return offset;
        } finally { pin.Free(); }
    }

    bool Wait(int timeout)
    {
        if (host!=null) return host.WaitForExit(timeout) && host.ExitCode==0;
        var timer=Stopwatch.StartNew();
        while (child>0 && timer.ElapsedMilliseconds<timeout) {
            int result=waitpid(child,out int status,1);
            if (result!=0) { child=0; return result>0 && status==0; }
            Thread.Sleep(10);
        }
        return false;
    }
    readonly Thread worker;
    readonly object gate = new object();
    byte[] pending;
    bool ready;
    long readyAt;
    public double FrameArrival { get; private set; }
    public static double Clock => (double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;
    int overwritten;
    bool pace, waiting;
    // Count complete frames replaced before Unity consumed them. Timeouts and
    // explicit repeats from the host do not publish a bank.
    void PublishBank(bool direct, ref int next)
    {
        long arrived=Stopwatch.GetTimestamp();
        // At 60 Hz the worker can beat Update by a few milliseconds. Both
        // banks are complete here. Let Update finish with the old one before
        // recycling it, without ever blocking the game or Unity main thread.
        if (ready && direct && pace && !closing) {
            waiting=true;
            Monitor.Wait(gate,8);
            waiting=false;
        }
        if (ready) ++overwritten;
        sceneReady=direct;
        readyAt=arrived;
        bank=next;
        next^=1;
        ready = true;
    }

    public int TakeOverwritten()
    {
        lock (gate) {
            int count = overwritten;
            overwritten = 0;
            return count;
        }
    }
    volatile bool closing;
    public volatile bool Exited;
    ulong held, pressed;
    int pointerX, pointerY, clicks, heldMouse, scroll;
    int mouseDeltaX,mouseDeltaY;
    bool relativePointer;

    public void SetInput(ulong keys, int x, int y, int mouse, int wheel, bool focused = true,
                         bool relative = false,int dx = 0,int dy = 0)
    {
        lock (gate) {
            active = focused;
            if (!focused) { pressed = 0; clicks = 0; scroll = 0; }
            pressed |= keys & ~held;
            held = keys;
            pointerX = x;
            pointerY = y;
            relativePointer=focused && relative;
            if (relativePointer) {
                mouseDeltaX=Math.Clamp(mouseDeltaX+dx,-16384,16383);
                mouseDeltaY=Math.Clamp(mouseDeltaY+dy,-32768,32767);
            } else mouseDeltaX=mouseDeltaY=0;
            clicks |= mouse & ~heldMouse;
            heldMouse = mouse;
            scroll += wheel;
        }
    }

    // Little-endian key bits, pointer coordinates, mouse buttons and wheel.
    void Pack(byte[] packet)
    {
        lock (gate) {
            ulong keys = held | pressed;
            for (int i = 0; i < 8; i++) packet[i] = (byte)(keys >> (8*i));
            // Absolute coordinates fit in 10 bits. The high bit of X
            // identifies signed relative deltas without enlarging the packet.
            int x=relativePointer ? 0x8000|(mouseDeltaX&0x7fff) : pointerX;
            int y=relativePointer ? mouseDeltaY : pointerY;
            packet[8] = (byte)x;
            packet[9] = (byte)(x >> 8);
            packet[10] = (byte)y;
            packet[11] = (byte)(y >> 8);
            mouseDeltaX=mouseDeltaY=0;
            packet[12] = (byte)(heldMouse | clicks | (active ? 0 : 64));
            packet[13] = (byte)Math.Sign(scroll);
            scroll -= Math.Sign(scroll);
            clicks = 0;
            pressed = 0;
        }
    }
    public volatile string Error;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [DllImport("AC1Frontend", CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr ac_channel();
    [DllImport("AC1Frontend", CallingConvention=CallingConvention.Cdecl)]
    static extern int ac_exchange(byte[] input, int bank, int mesh);

    void PumpWindows()
    {
        try {
            shared = ac_channel();
            if (shared == IntPtr.Zero) throw new IOException("Windows frame mapping unavailable");
            Transport = "Windows shared memory";
            var packet = new byte[14];
            int next = 0;
            while (!closing) {
                Pack(packet);
                int result = ac_exchange(packet, next, WantMesh ? 1 : 0);
                if (result < 0) {
                    if (result == -1) Exited = true;
                    else Error = "Renderer stopped. Check logs/unity-game.log";
                    break;
                }
                if (result == 0) continue;
                lock (gate) PublishBank(true,ref next);
            }
        } catch (Exception ex) { Error = ex.Message; }
    }
#endif
    public AC1Session(string root)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        worker = new Thread(PumpWindows) { IsBackground = true };
#else
        var boot=Environment.GetEnvironmentVariable("AC1_BOOT_CHANNEL")?.Split(',');
        if (boot!=null && boot.Length==2 && int.TryParse(boot[0],out child) && child>0 &&
            int.TryParse(boot[1],out int fd) && fd>=3) {
            channel=fd;
            Environment.SetEnvironmentVariable("AC1_BOOT_CHANNEL",null);
        } else host = Process.Start(new ProcessStartInfo("/bin/bash", "Bridge/run.sh") {
            WorkingDirectory = root, UseShellExecute = false,
            RedirectStandardInput = true, RedirectStandardOutput = true
        });
        worker = new Thread(Pump) { IsBackground = true };
#endif
        worker.Start();
    }

    void Pump()
    {
        try {
            var input = host?.StandardInput.BaseStream;
            var output = host?.StandardOutput.BaseStream;
            bool primed=channel>=0;
            bool requestShared = Environment.GetEnvironmentVariable("AC1_PIPE") != "1";
            bool offscreen = requestShared && Environment.GetEnvironmentVariable("AC1_DISPLAY_CAPTURE") != "1";
            var header = new byte[4];
            byte[] frame = null;
            int next = 0;
            var request = new byte[14];
            var clock = Stopwatch.StartNew();
            while (!closing) {
                clock.Restart();
                if (!primed) {
                    Pack(request);
                    if (requestShared) request[12] |= (byte)(128 | next << 2 | (offscreen ? 8 : 0) | (WantMesh ? 16 : 0));
                    if (channel>=0) {
                        if (Transfer(request,true)==0 && !closing) throw new IOException("AC1 host disconnected. Check .local/game.log");
                    } else {
                        input.Write(request, 0, request.Length);
                        input.Flush();
                    }
                }
                primed=false;
                int id = -1;
                if (requestShared) {
                    if (!Read(output,header)) return;
                    id = BitConverter.ToInt32(header,0);
                }
                if (id == -2) continue; // No new offscreen frame yet.
                bool direct = id == -3;
                if (direct) {
                    if (!Read(output,header)) return;
                    id = BitConverter.ToInt32(header,0);
                }
                if (id >= 0) {
                    if (shared == IntPtr.Zero) {
                        var address = shmat(id,IntPtr.Zero,0x1000); // SHM_RDONLY
                        if (address == new IntPtr(-1)) throw new IOException("Shared image attach failed.");
                        shared = address;
                    }
                    Transport = direct ? "shared memory" : "MIT-SHM";
                    // Publish only complete images. The reader holds gate until
                    // Texture2D has copied its bank, before the host reuses it.
                    lock (gate) PublishBank(direct,ref next);
                } else {
                    if (frame == null) {
                        frame = new byte[Bytes];
                        pending = new byte[Bytes];
                        Transport = "pipe";
                    }
                    if (!Read(output,frame)) return;
                    lock (gate) {
                        var temp = pending;
                        pending = frame;
                        frame = temp;
                        if (ready) ++overwritten;
                        readyAt=Stopwatch.GetTimestamp();
                        ready=true;
                    }
                }
                if (direct) continue;
                int delay = 16 - (int)clock.ElapsedMilliseconds;
                if (delay > 0) Thread.Sleep(delay);
            }
        } catch (Exception ex) { Error = ex.Message; }
        finally { if (channel>=0) shutdown(channel,2); else host.StandardInput.Close(); }
    }

    bool Read(Stream output, byte[] data)
    {
        for (int offset=0; offset<data.Length;) {
            int n=channel>=0 ? Transfer(data,false) : output.Read(data,offset,data.Length-offset);
            if (n == 0 && Wait(1500)) {
                Exited = true;
                return false;
            }
            if (n == 0) throw new EndOfStreamException("AC1 stopped. Check .local/game.log");
            offset += n;
        }
        return true;
    }

    public bool Take(Action<IntPtr,int> upload, Action<byte[]> fallback, Func<IntPtr,int,bool> scene, bool paceFrames)
    {
        lock (gate) {
            pace=paceFrames;
            if (!ready) return false;
            FrameArrival=(double)readyAt/Stopwatch.Frequency;
            ReadFrameFormat();
            if (shared == IntPtr.Zero) fallback(pending);
            else if (!sceneReady || scene==null || !scene(shared,bank))
                upload(IntPtr.Add(shared,bank*Bytes),FrameWidth*FrameHeight*4);
            ready = false;
            if (waiting) Monitor.Pulse(gate);
            return true;
        }
    }

    public void Dispose()
    {
        closing = true;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        worker.Join();
#else
        if (channel>=0) shutdown(channel,2);
        if (!worker.Join(1000)) {
            host?.StandardInput.Close();
            if (!worker.Join(3000)) return;
        }
        Wait(3500);
        if (channel>=0) close(channel);
        host?.Dispose();
        if (shared != IntPtr.Zero) shmdt(shared);
#endif
    }
}
