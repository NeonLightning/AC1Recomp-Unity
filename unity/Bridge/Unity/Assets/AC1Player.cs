using UnityEngine;
using System.IO;

public sealed class AC1Player : MonoBehaviour
{
    static readonly KeyCode[] Keys = {
        KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
        KeyCode.A, KeyCode.S, KeyCode.X, KeyCode.Z, KeyCode.Q, KeyCode.E,
        KeyCode.W, KeyCode.R, KeyCode.T, KeyCode.Y, KeyCode.Return, KeyCode.RightShift,
        KeyCode.Escape, KeyCode.Backspace, KeyCode.Space, KeyCode.Tab,
        KeyCode.LeftShift, KeyCode.LeftControl, KeyCode.LeftAlt, KeyCode.RightControl,
        KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6,
        KeyCode.F7, KeyCode.F8, KeyCode.F9, KeyCode.F10, KeyCode.F11, KeyCode.F12,
        KeyCode.B, KeyCode.C, KeyCode.D, KeyCode.F, KeyCode.G, KeyCode.H, KeyCode.I,
        KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.M, KeyCode.N, KeyCode.O, KeyCode.P,
        KeyCode.U, KeyCode.V, KeyCode.Alpha0, KeyCode.Alpha1, KeyCode.Alpha2,
        KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
        KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Minus, KeyCode.Equals
    };
    Texture2D screen, previous;
    int movieFilter=-1;
    bool blendReady, blendLogged, mouseCaptured;
    float mouseRemainderX, mouseRemainderY;
    double lastFrameTime, frameInterval, firstDraw;
    bool BlendFrames => display.Interpolate && !menu.Visible && (geometry==null || !geometry.Visible);

    Material present;
    bool filter;
    public Texture2D Display => screen;
    AC1Session session;
    System.Action<System.IntPtr,int> upload;
    System.Action<byte[]> fallback;
    string logged;
    AC1Display display;
    AC1Menu menu;
    AC1Geometry geometry;
    System.Func<System.IntPtr,int,bool> receive;
    bool hasFrame;
    GUIStyle loading;
    Font hudFont;
    int lastWidth,lastHeight;
    FullScreenMode lastMode;


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var player = new GameObject("AC1Unity");
        DontDestroyOnLoad(player);
        player.AddComponent<AC1Player>();
    }

    void OnEnable()
    {
        screen = new Texture2D(AC1Session.Width, AC1Session.Height, TextureFormat.BGRA32, false);
        upload = (pixels,bytes) => {
            BeginUpload();
            screen.LoadRawTextureData(pixels,bytes);
        };
        fallback = pixels => {
            BeginUpload();
            screen.LoadRawTextureData(pixels);
        };
        screen.wrapMode = TextureWrapMode.Clamp;
        present = new Material(Resources.Load<Shader>("AC1Present"));
        present.SetTexture("_Game", screen);
        filter = PlayerPrefs.GetInt("AC1EdgeFilter", 1) != 0;
        var camera = gameObject.AddComponent<Camera>();
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(12,17,24,255);
        camera.depth = 100;
        Application.targetFrameRate = 60;
        var root = Directory.GetParent(Application.dataPath);
        string path=Application.isEditor ? root.Parent.Parent.FullName : root.Parent.FullName;
        display=new AC1Display(path);
        menu=new AC1Menu();
        if (System.Environment.GetEnvironmentVariable("AC1_MESH")=="1") {
            geometry=new AC1Geometry();
            receive=geometry.Receive;
        }
        session = new AC1Session(path);
    }

    void BeginUpload()
    {
        SetFrameFormat();
        double interval=session.FrameArrival-lastFrameTime;
        blendReady=BlendFrames && lastFrameTime>0 && interval>=.006 && interval<=.05;
        if (!blendReady) return;

        // Upload into the older texture. Both stay CPU-writable, and the
        // just-displayed texture is already the correct history on the GPU.
        var next=previous;
        if (!next) {
            next=new Texture2D(screen.width,screen.height,TextureFormat.BGRA32,false);
            next.wrapMode=TextureWrapMode.Clamp;
            next.filterMode=screen.filterMode;
        }
        previous=screen;
        screen=next;
        present.SetTexture("_Game",screen);
        present.SetTexture("_Previous",previous);
        frameInterval=interval;
        firstDraw=0;
    }

    void SetFrameFormat()
    {
        int mode=session.MovieFilter;
        int width=session.FrameWidth, height=session.FrameHeight;
        if (mode==movieFilter && width==screen.width && height==screen.height) return;
        // Never blend the last gameplay frame into a movie or across a mode change.
        lastFrameTime=0;
        blendReady=false;
        if (previous) {
            Destroy(previous);
            previous=null;
        }
        if (width!=screen.width || height!=screen.height)
            screen.Reinitialize(width,height);
        movieFilter=mode;
        if (mode>=0) {
            present.EnableKeyword("AC1_MOVIE");
            present.SetFloat("_MovieFilter",mode);
            Debug.Log($"AC1 Unity FMV {width}x{height} filter={mode}");
        } else present.DisableKeyword("AC1_MOVIE");
        screen.filterMode=Sampling;
    }

    FilterMode Sampling => (movieFilter>=0 ? movieFilter!=0 : display.Smooth)
        ? FilterMode.Bilinear : FilterMode.Point;

    void Update()
    {
        if (session.Error!=null && session.Error!=logged) { logged=session.Error; Debug.LogError(logged); }
        if (session.Exited && !Application.isEditor) {
            string signal=System.Environment.GetEnvironmentVariable("AC1_RETURN_FILE");
            if (File.Exists(signal)) {
                File.Delete(signal);
                if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AC1_DATA"))) { Application.Quit(); return; }
                var options=new System.Diagnostics.ProcessStartInfo("/bin/bash","AC1Settings.sh") {
                    WorkingDirectory=Directory.GetParent(Application.dataPath).Parent.FullName,
                    UseShellExecute=false
                };
                options.EnvironmentVariables.Remove("AC1_BOOT_CHANNEL");
                options.EnvironmentVariables.Remove("AC1_RETURN_FILE");
                System.Diagnostics.Process.Start(options);
            }
            Application.Quit();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Insert)) {
            filter = !filter;
            PlayerPrefs.SetInt("AC1EdgeFilter", filter ? 1 : 0);
        }
        display.Refresh();
        screen.filterMode=Sampling;
        if (previous) previous.filterMode=screen.filterMode;
        if (!BlendFrames) { blendReady=false; lastFrameTime=0; }
        if (Screen.width!=lastWidth || Screen.height!=lastHeight || Screen.fullScreenMode!=lastMode) {
            lastWidth=Screen.width; lastHeight=Screen.height; lastMode=Screen.fullScreenMode;
            Debug.Log($"AC1 Unity window {lastWidth}x{lastHeight} {lastMode}");
        }
        if (geometry!=null && Input.GetKeyDown(KeyCode.Home)) geometry.Enabled=!geometry.Enabled;
        session.WantMesh=geometry!=null && geometry.Enabled;
        bool alt=Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
        bool ctrl=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
        if ((alt && Input.GetKeyDown(KeyCode.Return)) || (ctrl && Input.GetKeyDown(KeyCode.F)))
            display.Resize(!Screen.fullScreen);
        ulong buttons = 0;
        int mouse = 0;
        if (Application.isFocused) {
            for (int i = 0; i < Keys.Length; i++)
                if (!(alt && Keys[i]==KeyCode.Return) && !(ctrl && Keys[i]==KeyCode.F) && (Input.GetKey(Keys[i]) || Input.GetKeyDown(Keys[i]))) buttons |= 1UL << i;
            if (Input.GetMouseButton(0)) mouse |= 1;
            if (Input.GetMouseButton(1)) mouse |= 2;
            if (Input.GetMouseButton(2)) mouse |= 32;
        }
        float scale = display.Inset * Mathf.Max(960f / Screen.width, 540f / Screen.height);
        int x = Mathf.RoundToInt((Input.mousePosition.x - Screen.width / 2f) * scale + 480);
        int y = Mathf.RoundToInt((Screen.height / 2f - Input.mousePosition.y) * scale + 270);
        if (menu.Visible) {
            x=Mathf.RoundToInt(Input.mousePosition.x*960f/Screen.width);
            y=Mathf.RoundToInt((Screen.height-Input.mousePosition.y)*540f/Screen.height);
        }
        bool direct=session.Transport=="shared memory" || session.Transport=="Windows shared memory";
        bool aim=display.MouseAim && direct && hasFrame && Application.isFocused &&
                 !menu.Visible && session.CombatActive;
        int dx=0,dy=0;
        if (aim && mouseCaptured) {
            float mouseX=Input.GetAxisRaw("Mouse X")*10f*display.MouseAimSensitivity+mouseRemainderX;
            float mouseY=-Input.GetAxisRaw("Mouse Y")*10f*display.MouseAimSensitivity+mouseRemainderY;
            dx=Mathf.RoundToInt(mouseX);
            dy=Mathf.RoundToInt(mouseY);
            mouseRemainderX=mouseX-dx;
            mouseRemainderY=mouseY-dy;
        } else {
            mouseRemainderX=0f;
            mouseRemainderY=0f;
        }
        if (aim!=mouseCaptured) {
            mouseRemainderX=0f;
            mouseRemainderY=0f;
            mouseCaptured=aim;
            Cursor.lockState=aim?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!aim;
        }
        session.SetInput(buttons, Mathf.Clamp(x, 0, 959), Mathf.Clamp(y, 0, 539),
            mouse, Application.isFocused ? (int)Mathf.Sign(Input.mouseScrollDelta.y) *
            (Input.mouseScrollDelta.y == 0 ? 0 : 1) : 0, Application.isFocused,aim,dx,dy);
        float dt=Time.unscaledDeltaTime;
        bool fresh=session.Take(upload,fallback,receive,hasFrame && dt>=.013f && dt<=.021f);
        if (hasFrame) menu.Performance?.Sample(session,fresh);
        if (fresh) {
            if (logged != session.Transport) { logged = session.Transport; Debug.Log("AC1 frame transport: " + logged); }
            bool mesh=geometry!=null && geometry.Visible;
            if (mesh && movieFilter>=0) SetFrameFormat();
            if (!hasFrame) {
                if (!mesh && !HasContent()) return;
                hasFrame=true;
                Debug.Log("AC1 first frame");
            }
            if (!mesh) {
                screen.Apply(false,false);
                lastFrameTime=BlendFrames ? session.FrameArrival : 0;
            } else { blendReady=false; lastFrameTime=0; }
        }
    }

    // Ignore the empty X display and blank scanout during device setup.
    bool HasContent()
    {
        var pixels=screen.GetRawTextureData<Color32>();
        int lit=0, dark=0;
        for (int i=0; i<pixels.Length; i+=433) {
            var c=pixels[i];
            if (c.r>36 || c.g>36 || c.b>36) lit++;
            else dark++;
            if (lit>=8 && dark>=8) return true;
        }
        return false;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) {
            if (session!=null) session.SetInput(0,0,0,0,0,false);
            mouseRemainderX=0f;
            mouseRemainderY=0f;
            mouseCaptured=false;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!hasFrame) { Graphics.Blit(source,destination); return; }
        float aspect = (float)source.width / source.height * 9f / 16f;
        present.SetTexture("_Bezel", display.Bezel ? display.Bezel : Texture2D.blackTexture);
        present.SetVector("_Fit", display.Inset * new Vector4(Mathf.Max(1, aspect), Mathf.Max(1, 1/aspect), 0, 0));
        present.SetFloat("_Filter", filter ? 1 : 0);
        float blend=1f;
        if (blendReady && BlendFrames) {
            // Reduce history for queued frames. Fade the remaining weight
            // from first draw so a late pickup cannot restart a full blend.
            double now=AC1Session.Clock;
            if (firstDraw==0) firstDraw=now;
            double queued=firstDraw-lastFrameTime;
            double weight=System.Math.Min(.5, (1.0/120)/frameInterval);
            float history=(float)weight * Mathf.Clamp01(1f-(float)(queued*30));
            blend=1f-history*Mathf.Clamp01(1f-(float)((now-firstDraw)/frameInterval));
            menu.Performance?.SampleBlend((1f-blend)*frameInterval*1000);
        }
        present.SetFloat("_Blend",blend);
        if (blend<1f && !blendLogged) {
            blendLogged=true;
            Debug.Log("AC1 interpolation blending consecutive frames");
        }
        present.SetFloat("_Scan",display.Scanlines);
        present.SetFloat("_Model",display.Model);
        if (geometry!=null && geometry.Visible) {
            var frame=geometry.Draw(source.width,source.height,display.Aspect);
            present.SetTexture("_Game",frame);
            present.SetVector("_Fit",Vector4.one*display.Inset);
            Graphics.Blit(source,destination,present);
            present.SetTexture("_Game",screen);

        } else Graphics.Blit(source, destination, present);
    }

    void OnGUI()
    {
        // Use embedded glyphs even when the OS has no LegacyRuntime font.
        if (!hudFont) hudFont=Resources.Load<Font>("LatoLatin-Regular");
        if (hudFont && GUI.skin.label.font!=hudFont) GUI.skin.label.font=hudFont;
        if (!hasFrame && session.Error==null) {
            if (loading==null) loading=new GUIStyle(GUI.skin.label) {
                alignment=TextAnchor.MiddleCenter, fontSize=18, fontStyle=FontStyle.Bold
            };
            float x=Screen.width*.5f, y=Screen.height*.5f;
            GUI.Label(new Rect(x-150,y-36,300,32),"AC1   /   LOADING",loading);
            GUI.color=new Color32(55,69,81,255);
            GUI.DrawTexture(new Rect(x-120,y+12,240,3),Texture2D.whiteTexture);
            GUI.color=new Color32(255,148,48,255);
            GUI.DrawTexture(new Rect(x-120+Mathf.PingPong(Time.realtimeSinceStartup*180,192),y+12,48,3),Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        if (hasFrame) menu?.DrawCounter();
        menu?.DrawCacheStatus();
        menu?.Draw();
        if (session.Error != null) GUI.Label(new Rect(16,16,700,60), session.Error);
    }

    void OnDisable()
    {
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        session?.Dispose();
        menu?.Dispose();
        display?.Close();
        geometry?.Dispose();
        Destroy(present);
        Destroy(screen);
        if (previous) Destroy(previous);
    }
}
