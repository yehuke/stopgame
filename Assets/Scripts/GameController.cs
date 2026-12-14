using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// "잠깐만요 아직 저장 못했어요" - 스텔스 / 2D 탑뷰 / 테스크 기반 미니게임
// 모든 오브젝트를 코드로 생성한다. (씬 세팅 불필요)
public class GameController : MonoBehaviour
{
    public enum State { Title, Intro, Play, Ending }
    public enum EndKind { None, Success, TimeOut, Caught, Run, Dead }

    public State state = State.Title;
    public EndKind endKind = EndKind.None;

    // 22:30 시작, 05:00 마감. 현실 1초 = 게임 1분
    const float StartMinute = 22f * 60f + 30f;
    const float TotalGameMin = 390f;

    public float gameMin;
    public bool[] done = new bool[4]; // 0 모델링, 1 에펙, 2 만화, 3 교양
    public bool blackout;
    public int comicStep; // 0: 글자 배치 진행 중, 1: 글자 배치 완료(컷 순서 해금), 2: 만화 완료
    public float focus = 100f;
    float focusMul = 1f;
    [NonSerialized] public Panel panel;

    bool hidden, guardWarn, guardActive, guardSeeking;
    float warnLeft;
    bool laptopOff, guardBusy;
    float nextGuard = 30f; // 경비 경고 간격: 30~40초
    float toastLeft;
    string toastText = "";

    Camera cam;
    Transform playerT, playerVis, guardT, guardVis;

    // 주인공 걷기 스프라이트 (좌/우 6프레임 순환)
    const int WalkFrames = 6;
    const float WalkFrameTime = 0.09f;
    Sprite[] walkR, walkL;
    SpriteRenderer playerSr;
    float walkT;
    static readonly Vector2 PivotR = new Vector2(0.514f, 0.085f), PivotL = new Vector2(0.426f, 0.085f);

    Sprite[] LoadWalk(string tag, Vector2 pivot)
    {
        Sprite[] arr = new Sprite[WalkFrames];
        for (int i = 0; i < WalkFrames; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Art/Player/walk_" + tag + "_" + (i + 1));
            if (t == null) return null;
            arr[i] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, 150f, 0, SpriteMeshType.FullRect);
        }
        return arr;
    }

    // 상자로 만든 임시 캐릭터를 걷기 스프라이트로 교체
    void BuildPlayerSprite()
    {
        walkR = LoadWalk("r", PivotR);
        walkL = LoadWalk("l", PivotL);
        if (walkR == null || walkL == null) { walkR = walkL = null; return; }
        for (int i = 0; i < playerVis.childCount; i++) playerVis.GetChild(i).gameObject.SetActive(false);
        GameObject s = new GameObject("sprite");
        s.transform.SetParent(playerVis, false);
        s.transform.localPosition = new Vector3(0f, -0.44f, 0f);
        playerSr = s.AddComponent<SpriteRenderer>();
        playerSr.sortingOrder = 21;
        playerSr.sprite = walkR[3];
    }

    Vector2 pos = new Vector2(0f, -1.2f);
    bool facingLeft, moving;

    readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
    readonly HashSet<KeyCode> pressed = new HashSet<KeyCode>();
    bool clickPending, startClicked;

    class Obj
    {
        public string label;
        public Vector2 pos;
        public float radius = 2.4f;
        public Func<bool> active;
        public Action use;
        public SpriteRenderer outline;
        public GameObject frame;
    }

    class Ev
    {
        public float t;
        public Action act;
        public bool fired;
    }

    readonly List<Obj> objs = new List<Obj>();
    readonly List<Rect> blocks = new List<Rect>();
    readonly List<Ev> events = new List<Ev>();
    Rect classBounds = Rect.MinMaxRect(-7.4f, -4.75f, 7.0f, 2.5f);
    // 복도 바닥(걸을 수 있는 영역) - 복도 맵 이미지의 픽셀 좌표
    static readonly Vector2[] CorrFloorPx =
    {
        new Vector2(300,185), new Vector2(560,232), new Vector2(690,282), new Vector2(830,348), new Vector2(1000,425),
        new Vector2(1240,550), new Vector2(1520,695), new Vector2(1635,740), new Vector2(1070,1015), new Vector2(900,930),
        new Vector2(895,835), new Vector2(1070,742), new Vector2(1068,692), new Vector2(900,592), new Vector2(630,448),
        new Vector2(400,338), new Vector2(275,262),
    };
    // 복도 가구(못 지나가는 곳) 픽셀 사각형: 자판기, 정수기, 소파, 왼쪽 책상
    static readonly Rect[] CorrBlockPx =
    {
        Rect.MinMaxRect(1335,598,1435,668), Rect.MinMaxRect(1432,600,1476,668), Rect.MinMaxRect(920,780,1070,905), Rect.MinMaxRect(255,205,392,302),
    };
    static readonly Vector2 CorrOffset = new Vector2(40f, 0f);
    static Vector2 CPx(float x, float y) { return Px(x, y) + CorrOffset; }

    static Sprite whiteSprite;

    // ---------------------------------------------------------------- 시작
    // 게임오버 후 "게임 다시하기"는 시작 화면/인트로를 건너뛰고 바로 맵으로
    static bool skipToPlay;

    // 맵 진입 시 검정 화면에서 서서히 밝아지는 페이드 인
    const float FadeTime = 1.6f;
    float fadeLeft, fadeLen = FadeTime;
    void StartFade(float len) { fadeLen = len; fadeLeft = len; }

    // 플레이 중 반복 재생되는 배경음악: 과실 / 복도 곡을 서로 부드럽게 크로스페이드
    AudioSource bgm, corrBgm;
    float roomVol, corrVol;
    const float BgmMax = 0.6f;
    const float BgmFadeSec = 1.6f;

    AudioSource MakeBgm(string clipName)
    {
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.clip = Resources.Load<AudioClip>(clipName);
        a.loop = true;
        a.playOnAwake = false;
        a.volume = 0f;
        return a;
    }

    void StartBgm()
    {
        if (bgm == null)
        {
            bgm = MakeBgm("Audio/CTRL_S");
            corrBgm = MakeBgm("Audio/CTRL_S_Corridor");
        }
        roomVol = BgmMax;
        corrVol = 0f;
        bgm.volume = roomVol;
        if (bgm.clip != null && !bgm.isPlaying) bgm.Play();
    }

    void StopBgm()
    {
        if (bgm != null) bgm.Stop();
        if (corrBgm != null) corrBgm.Stop();
    }

    // 복도에 있으면 복도 곡, 과실이면 과실 곡으로 서서히 전환
    void UpdateBgm(float dt)
    {
        if (bgm == null || state != State.Play) return;
        bool inCorrNow = pos.x > 20f;
        float step = BgmMax / BgmFadeSec * dt;
        roomVol = Mathf.MoveTowards(roomVol, inCorrNow ? 0f : BgmMax, step);
        corrVol = Mathf.MoveTowards(corrVol, inCorrNow ? BgmMax : 0f, step);
        bgm.volume = roomVol;
        corrBgm.volume = corrVol;
        // 복도 곡은 들어갈 때마다 처음부터, 과실 곡은 멈췄던 자리에서 이어서 재생
        if (corrBgm.clip != null)
        {
            if (inCorrNow && !corrBgm.isPlaying) corrBgm.Play();
            else if (!inCorrNow && corrVol <= 0.001f && corrBgm.isPlaying) corrBgm.Stop();
        }
        if (bgm.clip != null)
        {
            if (roomVol <= 0.001f) { if (bgm.isPlaying) bgm.Pause(); }
            else if (!bgm.isPlaying) bgm.UnPause();
        }
    }

    // 발걸음: 걷는 동안 반복 재생, 멈추면 소리를 서서히 줄여 자연스럽게 끝낸다
    AudioSource stepRoom, stepCorr, heart;   // heart: 침낭에 숨어 있을 때 심장 소리
    float stepRoomVol, stepCorrVol, heartVol;
    const float HeartMax = 0.8f;
    const float StepRoomMax = 1.0f, StepCorrMax = 0.6f;
    const float StepFadeIn = 0.08f, StepFadeOut = 0.35f;

    AudioSource MakeStep(string clipName)
    {
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.clip = Resources.Load<AudioClip>(clipName);
        a.loop = true;
        a.playOnAwake = false;
        a.volume = 0f;
        return a;
    }

    void UpdateSteps(float dt)
    {
        if (stepRoom == null)
        {
            stepRoom = MakeStep("Audio/Sfx/room_steps");
            stepCorr = MakeStep("Audio/Sfx/corr_steps");
        }
        bool walk = moving && panel == null && state == State.Play && !hidden;
        bool inCorr = pos.x > 20f;
        float tr = (walk && !inCorr) ? StepRoomMax : 0f;
        float tc = (walk && inCorr) ? StepCorrMax : 0f;
        stepRoomVol = Mathf.MoveTowards(stepRoomVol, tr, StepRoomMax / (tr > stepRoomVol ? StepFadeIn : StepFadeOut) * dt);
        stepCorrVol = Mathf.MoveTowards(stepCorrVol, tc, StepCorrMax / (tc > stepCorrVol ? StepFadeIn : StepFadeOut) * dt);
        DriveStep(stepRoom, stepRoomVol);
        DriveStep(stepCorr, stepCorrVol);

        // 침낭 안: 심장 소리 (들어갈 때 서서히 커지고, 나올 때 서서히 사라진다)
        if (heart == null) heart = MakeStep("Audio/Sfx/heartbeat");
        float th = (hidden && state == State.Play) ? HeartMax : 0f;
        heartVol = Mathf.MoveTowards(heartVol, th, HeartMax / (th > heartVol ? 0.4f : 0.5f) * dt);
        if (heart.clip != null)
        {
            heart.volume = heartVol;
            if (heartVol > 0.001f) { if (!heart.isPlaying) heart.Play(); }
            else if (heart.isPlaying) heart.Stop();
        }
    }

    void DriveStep(AudioSource a, float vol)
    {
        if (a == null || a.clip == null) return;
        a.volume = vol;
        a.pitch = LowFocus ? 0.7f : 1f;
        if (vol > 0.001f) { if (!a.isPlaying) { a.time = UnityEngine.Random.value * Mathf.Max(0f, a.clip.length - 1f); a.Play(); } }
        else if (a.isPlaying) a.Stop();
    }

    void StopSteps()
    {
        stepRoomVol = stepCorrVol = 0f;
        if (stepRoom != null) stepRoom.Stop();
        if (stepCorr != null) stepCorr.Stop();
    }

    void Awake()
    {
        Application.targetFrameRate = 60;
        BuildWorld();
        BuildObjects();
        BuildEvents();
        UpdateCamera();
        if (skipToPlay) { skipToPlay = false; state = State.Play; StartFade(FadeTime); StartBgm(); }
    }

    public bool Pressed(KeyCode k) { return pressed.Contains(k); }
    public bool Held(KeyCode k) { return held.Contains(k); }

    void OnApplicationFocus(bool focusState)
    {
        if (!focusState) held.Clear();
    }

    // ---------------------------------------------------------------- 월드 생성
    static Color C(int r, int g, int b, float a = 1f) { return new Color(r / 255f, g / 255f, b / 255f, a); }

    static Sprite ellipseSprite;
    static Sprite EllipseSprite()
    {
        if (ellipseSprite == null)
        {
            const int N = 64;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            Color[] px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01((1f - d) * N * 0.5f));
                }
            t.SetPixels(px);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply();
            ellipseSprite = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }
        return ellipseSprite;
    }

    static Sprite White()
    {
        if (whiteSprite == null)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, Color.white);
            t.Apply();
            t.filterMode = FilterMode.Point;
            whiteSprite = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        return whiteSprite;
    }

    GameObject Box(Transform parent, string n, Vector2 c, Vector2 size, Color col, int order = 0)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(c.x, c.y, 0f);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = White();
        sr.color = col;
        sr.sortingOrder = order;
        return go;
    }

    Transform MakeChar(string n, Color hair, Color top, Color stripe, Color pants, Color shoes, bool cap, out Transform vis)
    {
        GameObject root = new GameObject(n);
        root.transform.SetParent(transform, false);
        GameObject v = new GameObject("vis");
        v.transform.SetParent(root.transform, false);
        Color skin = C(250, 214, 180);
        int o = n == "Player" ? 20 : 22;
        GameObject sh = Box(root.transform, "shadow", new Vector2(0, -0.45f), new Vector2(0.8f, 0.26f), new Color(0, 0, 0, 0.32f), o - 1);
        sh.GetComponent<SpriteRenderer>().sprite = EllipseSprite(); // 타원형 그림자
        Box(v.transform, "shoeL", new Vector2(-0.12f, -0.4f), new Vector2(0.2f, 0.12f), shoes, o);
        Box(v.transform, "shoeR", new Vector2(0.12f, -0.4f), new Vector2(0.2f, 0.12f), shoes, o);
        Box(v.transform, "pants", new Vector2(0, -0.22f), new Vector2(0.4f, 0.3f), pants, o);
        Box(v.transform, "top", new Vector2(0, 0.08f), new Vector2(0.5f, 0.42f), top, o);
        Box(v.transform, "stripeL", new Vector2(-0.2f, 0.08f), new Vector2(0.06f, 0.42f), stripe, o + 1);
        Box(v.transform, "stripeR", new Vector2(0.2f, 0.08f), new Vector2(0.06f, 0.42f), stripe, o + 1);
        Box(v.transform, "head", new Vector2(0, 0.48f), new Vector2(0.42f, 0.4f), skin, o);
        Box(v.transform, "eyeL", new Vector2(-0.09f, 0.5f), new Vector2(0.06f, 0.07f), C(40, 30, 30), o + 2);
        Box(v.transform, "eyeR", new Vector2(0.09f, 0.5f), new Vector2(0.06f, 0.07f), C(40, 30, 30), o + 2);
        if (cap)
        {
            Box(v.transform, "cap", new Vector2(0, 0.7f), new Vector2(0.5f, 0.18f), C(24, 36, 84), o + 2);
            Box(v.transform, "brim", new Vector2(0, 0.62f), new Vector2(0.56f, 0.06f), C(14, 22, 56), o + 2);
        }
        else
        {
            Box(v.transform, "hair", new Vector2(0, 0.68f), new Vector2(0.48f, 0.2f), hair, o + 2);
            Box(v.transform, "bang", new Vector2(0.16f, 0.6f), new Vector2(0.14f, 0.12f), C(238, 190, 120), o + 2);
        }
        vis = v.transform;
        return root.transform;
    }

    void BuildWorld()
    {
        cam = Camera.main;
        if (cam == null)
        {
            GameObject cg = new GameObject("Main Camera");
            cg.tag = "MainCamera";
            cam = cg.AddComponent<Camera>();
            cg.AddComponent<AudioListener>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 3.6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = C(8, 8, 22);

        BuildClassroom();
        BuildCorridor();

        playerT = MakeChar("Player", C(110, 70, 60), C(30, 28, 34), C(240, 190, 60), C(66, 100, 160), C(245, 235, 225), false, out playerVis);
        guardT = MakeChar("Guard", C(90, 90, 90), C(30, 44, 96), C(30, 44, 96), C(28, 30, 50), C(20, 20, 24), true, out guardVis);
        playerT.localScale = Vector3.one * 0.85f;
        BuildPlayerSprite();
        guardT.localScale = Vector3.one * 0.85f;
        guardT.gameObject.SetActive(false);
    }

    // 1920x1080 맵 이미지 = 가로 19.2 x 세로 10.8 유닛 (100px = 1유닛). 픽셀 좌표 -> 월드 좌표 변환
    static Vector2 Px(float x, float y) { return new Vector2((x - 960f) / 100f, (540f - y) / 100f); }

    // 이미지 전체를 그대로 스프라이트로 만든다. (유니티가 자동 슬라이스해서 여백을 잘라내면 위치가 어긋나므로 Texture2D로 직접 만든다)
    static Sprite LoadSprite(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("Art/" + name);
        if (t == null) return null;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    SpriteRenderer Spr(Transform parent, string name, string art, Vector2 world, int order)
    {
        Sprite sp = LoadSprite(art);
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(world.x, world.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingOrder = order;
        return sr;
    }

    void BuildClassroom()
    {
        Transform r = new GameObject("Classroom").transform;
        // 맵 이미지
        if (LoadSprite("classroom_map") != null) Spr(r, "map", "classroom_map", Vector2.zero, 0);
        else Box(r, "floor", Vector2.zero, new Vector2(19.2f, 10.8f), C(60, 60, 130), 0);
        // 상호작용 아이템 (누끼 이미지는 맵과 같은 위치에 겹쳐진다)
        foreach (var it in ItemPx) MakeItem(r, it.Key, Px(it.Value.x, it.Value.y));
        // 막히는 곳: 교탁(선생님 책상), 긴 책상 두 개
        blocks.Add(Rect.MinMaxRect(-7.25f, -0.1f, -5.0f, 2.0f));
        blocks.Add(Rect.MinMaxRect(-4.2f, -0.39f, 4.54f, 1.02f));   // 책상 1 + 위쪽 의자
        blocks.Add(Rect.MinMaxRect(-4.45f, -3.88f, 4.95f, -2.05f)); // 책상 2 + 아래쪽 의자
        // 바닥 전기코드 (이미지 없음: 임시 도형)
        Vector2 o = new Vector2(0f, -4.2f);
        Box(r, "outlet", o, new Vector2(0.7f, 0.45f), C(150, 150, 170), 6);
        Box(r, "outletHole", o + new Vector2(-0.14f, 0f), new Vector2(0.12f, 0.24f), C(30, 30, 40), 7);
        Box(r, "outletHole", o + new Vector2(0.14f, 0f), new Vector2(0.12f, 0.24f), C(30, 30, 40), 7);
    }

    // 누끼 이미지가 있던 자리 (원본 1920x1080 기준 픽셀 중심)
    static readonly Dictionary<string, Vector2> ItemPx = new Dictionary<string, Vector2>
    {
        { "book", new Vector2(957.0f, 531.5f) },
        { "laptop", new Vector2(685.0f, 524.0f) },
        { "desktop", new Vector2(1198.5f, 779.0f) },
        { "applepad", new Vector2(1413.0f, 797.5f) },
        { "drawtablet", new Vector2(900.5f, 790.0f) },
        { "bag", new Vector2(1667.5f, 893.5f) },
    };
    static readonly Dictionary<string, Vector2> CorrItemPx = new Dictionary<string, Vector2>
    {
        { "door", new Vector2(1230.0f, 476.5f) },
        { "vending", new Vector2(1381.5f, 576.5f) },
    };
    readonly Dictionary<string, SpriteRenderer> outlineSr = new Dictionary<string, SpriteRenderer>();

    // 아이템 그림 + 그 뒤에 깔리는 흰색 외곽선(평소엔 꺼둔다)
    void MakeItem(Transform r, string key, Vector2 world)
    {
        Spr(r, "item_" + key, "item_" + key, world, 7);
        SpriteRenderer ol = Spr(r, "outline_" + key, "item_" + key + "_outline", world, 6);
        ol.gameObject.SetActive(false);
        outlineSr[key] = ol;
    }

    // 그림이 없는 물건용: 흰색 테두리 네 줄
    GameObject MakeFrame(Transform r, Rect w)
    {
        GameObject g = new GameObject("frame");
        g.transform.SetParent(r, false);
        float t = 0.05f;
        Box(g.transform, "t", new Vector2(w.center.x, w.yMax), new Vector2(w.width + t, t), Color.white, 6);
        Box(g.transform, "b", new Vector2(w.center.x, w.yMin), new Vector2(w.width + t, t), Color.white, 6);
        Box(g.transform, "l", new Vector2(w.xMin, w.center.y), new Vector2(t, w.height), Color.white, 6);
        Box(g.transform, "r", new Vector2(w.xMax, w.center.y), new Vector2(t, w.height), Color.white, 6);
        g.SetActive(false);
        return g;
    }

    void BuildCorridor()
    {
        Transform r = new GameObject("Corridor").transform;
        r.SetParent(transform, false);
        r.position = Vector3.zero;
        if (LoadSprite("corridor_map") != null) Spr(r, "map", "corridor_map", CorrOffset, 0);
        else Box(r, "floor", CorrOffset, new Vector2(19.2f, 10.8f), C(46, 56, 130), 0);
        foreach (var it in CorrItemPx) MakeItem(r, it.Key, CPx(it.Value.x, it.Value.y));
        for (int i = 0; i < CorrBlockPx.Length; i++)
        {
            Rect q = CorrBlockPx[i];
            Vector2 lo = CPx(q.xMin, q.yMax), hi = CPx(q.xMax, q.yMin);
            blocks.Add(Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y));
        }
    }

    static bool InCorridorFloor(Vector2 w)
    {
        float px = (w.x - CorrOffset.x) * 100f + 960f, py = 540f - w.y * 100f;
        bool inside = false;
        for (int i = 0, j = CorrFloorPx.Length - 1; i < CorrFloorPx.Length; j = i++)
        {
            Vector2 a = CorrFloorPx[i], b = CorrFloorPx[j];
            if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }

    // ---------------------------------------------------------------- 상호작용 오브젝트
    void AddObj(string label, Vector2 p, Func<bool> active, Action use, string art = null, float radius = 1.7f, Rect? frame = null)
    {
        Obj o = new Obj { label = label, pos = p, active = active, use = use, radius = radius };
        if (art != null && outlineSr.ContainsKey(art)) o.outline = outlineSr[art];
        if (frame.HasValue) o.frame = MakeFrame(transform, frame.Value);
        objs.Add(o);
    }

    void BuildObjects()
    {
        AddObj("교양 서적", ItemPos("book"), () => !hidden, () => { panel = new BookPanel(); }, "book");
        AddObj("승준이의 노트북", ItemPos("laptop"), () => !hidden, UseNotebook, "laptop");
        AddObj("사과패드 (교양 과제)", ItemPos("applepad"), () => !hidden, () => StartMission(3), "applepad");
        AddObj("상협이의 데스크톱 (3D 모델링)", ItemPos("desktop"), () => !hidden, () => StartMission(0), "desktop");
        AddObj("액정 타블렛 (만화)", ItemPos("drawtablet"), () => !hidden, () => StartMission(2), "drawtablet");
        AddObj("전기코드", new Vector2(0f, -4.2f), () => !hidden && blackout, () => { panel = new PowerPanel(); }, null, 1.7f, Rect.MinMaxRect(-0.42f, -4.44f, 0.42f, -3.96f));
        AddObj("침낭", ItemPos("bag"), () => true, ToggleHide, "bag");
        AddObj("복도로 나가기", Px(1570f, 215f), () => !hidden, () =>
        {
            if (guardWarn) { Toast("경비 아저씨가 온다! 침낭으로 숨자!"); return; }
            Vector2 e = CPx(1185f, 590f);
            Teleport(e.x, e.y);
            Toast("복도에서는 SHIFT를 누른 채로 이동해야 한다! 그냥 걸으면 경비에게 들킨다.", 4f);
        }, null, 1.9f, Rect.MinMaxRect(5.4f, 2.55f, 6.8f, 4.1f));
        AddObj("자판기", CPx(1330f, 650f), () => !hidden, () =>
        {
            if (guardWarn) { Toast("경비 아저씨가 온다! 빨리 과실로 돌아가자!"); return; }
            panel = new VendingPanel();
        }, "vending", 1.8f);
        AddObj("과실로 돌아가기", CPx(1200f, 570f), () => !hidden, () =>
        {
            Teleport(6.1f, 2.0f);
        }, "door", 1.8f);
    }

    Vector2 ItemPos(string key) { return Px(ItemPx[key].x, ItemPx[key].y); }

    void UseNotebook()
    {
        if (guardWarn)
        {
            if (laptopOff) Toast("이미 껐다. 얼른 침낭으로 숨자!");
            else { laptopOff = true; Toast("노트북을 껐다! 얼른 침낭으로 숨자!", 3f); }
            return;
        }
        if (blackout) { Toast("정전으로 컴퓨터가 꺼졌다! 얼른 전기코드를 연결해 전원을 켜야 한다.", 3.5f); return; }
        panel = new NotebookPanel();
    }

    void StartMission(int i)
    {
        if (done[i]) { Toast("이미 끝낸 과제다."); return; }
        if (!CanWork()) return;
        if (i == 0) panel = new ModelingPanel();
        else if (i == 2) panel = new ComicPanel();
        else if (i == 3) panel = new QuizPanel();
    }

    public bool LowFocus { get { return focus <= 30f; } }

    public bool CanWork()
    {
        if (blackout) { Toast("정전으로 컴퓨터가 꺼졌다! 얼른 전기코드를 연결해 전원을 켜야 한다.", 3.5f); return false; }
        if (guardWarn) { Toast("경비 아저씨가 온다! 침낭으로 숨자!"); return false; }
        if (LowFocus) { Toast("집중력이 떨어져서 과제를 할 수 없다! 복도 자판기에서 에너지 음료를 마시자.", 3.5f); return false; }
        return true;
    }

    public void Complete(int i)
    {
        done[i] = true;
        Sfx.Success();
        if (i == 2) comicStep = 2;
        int n = 0;
        for (int k = 0; k < 4; k++) if (done[k]) n++;
        Toast(n >= 4 ? "모든 과제 완료! 노트북에서 TLS에 제출하자." : "과제 완료! (" + n + " / 4)");
    }

    public int DoneCount()
    {
        int n = 0;
        for (int k = 0; k < 4; k++) if (done[k]) n++;
        return n;
    }

    public void RefillFocus()
    {
        focus = 100f;
        Toast("에너지 드링크를 마셨다. 집중력 회복!");
    }

    public void FixPower()
    {
        blackout = false;
        Toast("전기가 돌아왔다!");
    }

    public void Submit()
    {
        EndGame(EndKind.Success);
    }

    public void Toast(string t, float sec = 2.6f)
    {
        toastText = t;
        toastLeft = sec;
    }

    void Teleport(float x, float y)
    {
        Sfx.Door();
        pos = new Vector2(x, y);
        UpdateCamera();
        StartFade(0.9f); // 공간 이동 시 검은 화면에서 페이드 인
    }

    void ToggleHide()
    {
        if (!hidden)
        {
            hidden = true;
            pos = ItemPos("bag");
            playerT.gameObject.SetActive(false);
            Toast("침낭에 숨었다...");
        }
        else
        {
            if (guardActive) { Toast("아직 경비 아저씨가 있다. 숨죽이자..."); return; }
            hidden = false;
            pos = new Vector2(6.2f, -3.2f);
            playerT.gameObject.SetActive(true);
        }
    }

    // ---------------------------------------------------------------- 이벤트
    void BuildEvents()
    {
        events.Add(new Ev { t = 50f, act = () => { blackout = true; if (panel != null && panel.IsMission) panel = null; Toast("정전으로 컴퓨터가 꺼졌다!! 얼른 책상 아래 전기코드를 연결해 전원을 켜고 다시 과제를 하자!", 5f); } });
        events.Add(new Ev { t = 200f, act = () => { focus = Mathf.Min(focus, 22f); focusMul = 3f; if (panel != null && panel.IsMission) panel = null; Toast("집중력이 바닥났다... 걸음이 느려지고 앞이 흐릿하다. 복도 자판기에서 에너지 음료를 마셔야 한다!", 5f); } });
    }

    IEnumerator GuardRoutine()
    {
        guardBusy = true;
        guardWarn = true;
        laptopOff = false;
        bool inCorr = pos.x > 20f;
        warnLeft = 10f;
        panel = null; // 하던 작업 창은 닫는다
        if (inCorr) Toast("발걸음 소리가 들린다! 빨리 과실로 돌아가자!", 4f);
        else Toast("발소리가 들린다! 노트북을 끄고 침낭에 숨자!", 4f);
        if (inCorr)
        {
            // 복도에서는 그냥 과실로 돌아오면 해결
            while (warnLeft > 0f && pos.x > 20f && state == State.Play)
            {
                warnLeft -= Time.deltaTime;
                yield return null;
            }
            if (state != State.Play) yield break;
            guardWarn = false;
            if (pos.x > 20f) { EndGame(EndKind.Caught); yield break; }
            guardBusy = false;
            nextGuard = UnityEngine.Random.Range(30f, 40f);
            Toast("경비 아저씨에게 들키기 전에 돌아왔다!", 3f);
            yield break;
        }
        // 노트북을 끄고 침낭에 숨으면 통과
        while (warnLeft > 0f && !(hidden && laptopOff) && state == State.Play)
        {
            warnLeft -= Time.deltaTime;
            yield return null;
        }
        if (state != State.Play) yield break;
        guardWarn = false;
        if (!(hidden && laptopOff)) { EndGame(EndKind.Caught); yield break; }

        guardActive = true;
        guardT.gameObject.SetActive(true);
        guardT.position = new Vector3(6.15f, 3.0f, 0f);
        Vector2[] path = { new Vector2(6.1f, 2.0f), new Vector2(5.6f, 2.0f), new Vector2(5.6f, -1.2f), new Vector2(0.5f, -1.2f) };
        foreach (Vector2 p in path)
        {
            while (Vector2.Distance(guardT.position, p) > 0.05f && state == State.Play)
            {
                guardT.position = Vector2.MoveTowards(guardT.position, p, 3.2f * Time.deltaTime);
                if (!hidden) { EndGame(EndKind.Caught); yield break; }
                yield return null;
            }
        }
        guardSeeking = true;
        float t = 0f;
        while (t < 3.5f && state == State.Play)
        {
            t += Time.deltaTime;
            if (!hidden) { EndGame(EndKind.Caught); yield break; }
            yield return null;
        }
        guardSeeking = false;
        for (int i = path.Length - 1; i >= 0; i--)
        {
            Vector2 p = path[i];
            while (Vector2.Distance(guardT.position, p) > 0.05f && state == State.Play)
            {
                guardT.position = Vector2.MoveTowards(guardT.position, p, 3.2f * Time.deltaTime);
                yield return null;
            }
        }
        guardT.gameObject.SetActive(false);
        guardActive = false;
        guardBusy = false;
        nextGuard = UnityEngine.Random.Range(30f, 40f);
        Toast("경비 아저씨가 돌아갔다. [F]로 침낭에서 나오자.", 3.5f);
    }

    void EndGame(EndKind k)
    {
        if (state == State.Ending) return;
        endKind = k;
        state = State.Ending;
        panel = null;
        StopAllCoroutines();
        StopBgm();
    }

    void Restart(bool toPlay)
    {
        skipToPlay = toPlay;
        StopAllCoroutines();
        // 이전 판의 맵/오브젝트가 겹쳐 쌓이지 않도록 정리
        foreach (string nm in new[] { "Classroom", "Corridor" })
        {
            GameObject old = GameObject.Find(nm);
            if (old != null) Destroy(old);
        }
        GameObject go = new GameObject("StopGame");
        go.AddComponent<GameController>();
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- 업데이트
    void Update()
    {
        float dt = Time.deltaTime;
        if (toastLeft > 0f) toastLeft -= dt;
        if (fadeLeft > 0f) fadeLeft -= dt;

        switch (state)
        {
            case State.Title:
                if (Pressed(KeyCode.Return) || Pressed(KeyCode.KeypadEnter) || startClicked)
                {
                    startClicked = false;
                    BeginIntro();
                }
                break;
            case State.Intro:
                TickPanel();
                if (panel == null) { state = State.Play; StartFade(FadeTime); StartBgm(); }
                break;
            case State.Play:
                PlayUpdate(dt);
                break;
            case State.Ending:
                if (Pressed(KeyCode.R)) Restart(true);
                break;
        }
        UpdateBgm(dt);
        UpdateSteps(dt);
        pressed.Clear();
        clickPending = false;
    }

    void BeginIntro()
    {
        state = State.Intro;
        panel = new DialogPanel(new[]
        {
            // S#1
            new DialogPanel.Line("", "애니과 학생들이 다니는 건띵대학교에는 밤늦게까지 작업을 하는 야작문화가 있었습니다.", "intro_s1"),
            new DialogPanel.Line("", "하지만 불운하게도 애니메이션과는 따로 사용할 건물이 없어, 하필 공대 학생들과 같은 건물을 사용하고 있었습니다.", "intro_s1"),
            // S#2
            new DialogPanel.Line("", "주인공인 승준이 역시 내일 제출해야 하는 과제를 끝내기 위해 오늘도 학교에 남아 작업을 하고 있었습니다.", "intro_s2"),
            new DialogPanel.Line("", "하지만 과제는 좀처럼 끝날 기미가 보이지 않았고, 어느새 밤 10시가 가까워지고 있었습니다.", "intro_s2"),
            new DialogPanel.Line("", "원래라면 오후 6시까지 ‘야작계’를 제출해야만 밤늦게까지 건물에 남아 있을 수 있습니다.", "intro_s2"),
            new DialogPanel.Line("", "하지만 복잡한 절차에다 전공 수업까지 늦게 끝난 탓에 야작계를 제출하지 못한 승준이. 결국 승준이는 결심했습니다.", "intro_s2"),
            new DialogPanel.Line("승준", "……그냥 몰래 하면 되는 거 아닌가?", "intro_s2"),
            new DialogPanel.Line("", "그렇게 아무도 모르게 학교에 남아 야작을 시작한 승준이.", "intro_s2"),
            // S#3
            new DialogPanel.Line("", "하지만 밤이 깊어질수록 건물 안을 돌아다니는 경비 아저씨의 발소리가 들려오기 시작합니다.", "intro_s3"),
            new DialogPanel.Line("", "게다가 공대 학생들이 사용하는 과방 근처에는 정체불명의 냄새가 진동하고, 근처에 가는 것조차 위험해 보입니다.", "intro_s3"),
            new DialogPanel.Line("", "과연 승준이는 경비 아저씨에게 들키지 않고 아침이 오기 전까지 과제를 완성해 무사히 업로드할 수 있을까요?", "intro_s3"),
            new DialogPanel.Line("조작법", "WASD 이동  /  F 또는 마우스 좌클릭: 상호작용.  복도에서는 SHIFT를 누른 채 이동!  발소리가 들리면 노트북을 끄고 침낭에 숨어라!", "intro_s3"),
        });
    }

    void TickPanel()
    {
        if (panel == null) return;
        panel.Tick(this);
        if (panel.close) { panel = null; return; }
        if (panel.Cancelable && Pressed(KeyCode.Escape)) panel = null;
    }

    void PlayUpdate(float dt)
    {
        gameMin += dt;
        for (int i = 0; i < events.Count; i++)
        {
            Ev ev = events[i];
            if (!ev.fired && gameMin >= ev.t) { ev.fired = true; ev.act(); }
        }
        if (gameMin >= TotalGameMin) { EndGame(EndKind.TimeOut); return; }
        // 30~40초마다 경비 아저씨 발소리 경고
        if (!guardBusy)
        {
            nextGuard -= dt;
            if (nextGuard <= 0f) StartCoroutine(GuardRoutine());
        }

        bool working = panel != null && panel.IsMission;
        focus = Mathf.Max(0f, focus - (working ? 2.0f : 0.26f) * focusMul * dt);

        TickPanel();
        if (state != State.Play) return;

        if (panel == null)
        {
            Move(dt);
            if (state != State.Play) return;
            CheckDeathZone();
            if (Pressed(KeyCode.F) || clickPending) TryInteract();
        }
        UpdateVisuals(dt);
        UpdateCamera();
    }

    bool Blocked(Vector2 q)
    {
        Rect feet = new Rect(q.x - 0.3f, q.y - 0.42f, 0.6f, 0.5f);
        if (q.x > 20f)
        {
            if (!InCorridorFloor(new Vector2(feet.xMin, feet.yMin)) || !InCorridorFloor(new Vector2(feet.xMax, feet.yMin)) ||
                !InCorridorFloor(new Vector2(feet.xMin, feet.yMax)) || !InCorridorFloor(new Vector2(feet.xMax, feet.yMax))) return true;
        }
        else
        {
            Rect b = classBounds;
            if (feet.xMin < b.xMin || feet.xMax > b.xMax || feet.yMin < b.yMin || feet.yMax > b.yMax) return true;
        }
        for (int i = 0; i < blocks.Count; i++)
            if (blocks[i].Overlaps(feet)) return true;
        return false;
    }

    void Move(float dt)
    {
        moving = false;
        if (hidden) return;
        Vector2 d = Vector2.zero;
        if (Held(KeyCode.W) || Held(KeyCode.UpArrow)) d.y += 1;
        if (Held(KeyCode.S) || Held(KeyCode.DownArrow)) d.y -= 1;
        if (Held(KeyCode.A) || Held(KeyCode.LeftArrow)) d.x -= 1;
        if (Held(KeyCode.D) || Held(KeyCode.RightArrow)) d.x += 1;
        if (d == Vector2.zero) return;
        float speed = 5f;
        if (LowFocus) speed *= 0.4f; // 집중력이 떨어지면 걸음이 매우 느려진다
        if (pos.x > 20f)
        {
            // 복도: SHIFT를 누르지 않고 이동하면 발소리 때문에 경비에게 발각
            if (!(Held(KeyCode.LeftShift) || Held(KeyCode.RightShift))) { EndGame(EndKind.Run); return; }
            speed = LowFocus ? 1.2f : 2.6f;
        }
        moving = true;
        d = d.normalized * speed * dt;
        if (d.x != 0f) facingLeft = d.x < 0f;
        Vector2 n = new Vector2(pos.x + d.x, pos.y);
        if (!Blocked(n)) pos = n;
        n = new Vector2(pos.x, pos.y + d.y);
        if (!Blocked(n)) pos = n;
    }

    // 복도 끝의 어두운 곳(공대 과방)에 닿으면 즉사
    void CheckDeathZone()
    {
        if (pos.x <= 20f) return;
        float px = (pos.x - CorrOffset.x) * 100f + 960f;
        if (px < 680f) EndGame(EndKind.Dead);   // 이미지가 어두워지기 시작하는 지점에 닿으면 즉사
    }

    Obj Nearest()
    {
        Obj best = null;
        float bd = 999f;
        for (int i = 0; i < objs.Count; i++)
        {
            Obj o = objs[i];
            if (!o.active()) continue;
            float d = Vector2.Distance(pos, o.pos);
            if (d <= o.radius && d < bd) { bd = d; best = o; }
        }
        return best;
    }

    void TryInteract()
    {
        Obj o = Nearest();
        if (o != null) o.use();
    }

    void UpdateVisuals(float dt)
    {
        playerT.position = new Vector3(pos.x, pos.y, 0f);
        if (playerSr != null)
        {
            // 이동 중에는 걷기 프레임을 순환, 멈추면 서 있는 프레임(3번)
            Sprite[] set = facingLeft ? walkL : walkR;
            if (moving) { walkT += dt; playerSr.sprite = set[(int)(walkT / WalkFrameTime) % WalkFrames]; }
            else { walkT = 0f; playerSr.sprite = set[3]; }
            playerVis.localPosition = Vector3.zero;
            playerVis.localScale = Vector3.one;
        }
        else
        {
            float bob = moving ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.08f : 0f;
            playerVis.localPosition = new Vector3(0, bob, 0);
            playerVis.localScale = new Vector3(facingLeft ? -1f : 1f, 1f, 1f);
        }
        if (guardT.gameObject.activeSelf)
            guardVis.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.06f, 0);
        // 상호작용 가능한 아이템은 흰색 외곽선(약 2px)으로 표시
        for (int i = 0; i < objs.Count; i++)
        {
            Obj o = objs[i];
            if (o.outline != null) o.outline.gameObject.SetActive(o.active() && panel == null);
        }
    }

    void UpdateCamera()
    {
        cam.orthographicSize = 3.6f;
        cam.transform.position = new Vector3(pos.x, pos.y, -10f);
    }

    // ---------------------------------------------------------------- GUI
    string TimeLabel()
    {
        int m = Mathf.FloorToInt(StartMinute + gameMin) % 1440;
        int h = m / 60, mm = m % 60;
        string pre = h >= 18 ? "밤" : (h < 5 ? "새벽" : "아침");
        return pre + " " + h.ToString("00") + ":" + mm.ToString("00");
    }

    Vector2 WtoG(Vector3 w, float s)
    {
        Vector3 p = cam.WorldToScreenPoint(w);
        return new Vector2(p.x / s, (Screen.height - p.y) / s);
    }

    void OnGUI()
    {
        Event e = Event.current;
        if (e.isKey)
        {
            if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                if (held.Add(e.keyCode)) pressed.Add(e.keyCode);
            }
            else if (e.type == EventType.KeyUp) held.Remove(e.keyCode);
        }
        if (e.type == EventType.MouseDown && e.button == 0 && state == State.Play && panel == null) clickPending = true;

        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;

        if (state == State.Title)
        {
            DrawTitle(W, H);
            return;
        }

        if (blackout && state == State.Play) UI.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.66f));
        if (LowFocus && state == State.Play && !blackout)
            UI.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, Mathf.Lerp(0.4f, 0.78f, 1f - Mathf.Clamp01(focus / 30f))));

        // 경비 아저씨 경고: 빨간 사이렌처럼 화면이 천천히 깜빡인다 (최대 불투명도 60%)
        if (guardWarn && state == State.Play)
        {
            float pulse = 0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI);   // 2초 주기
            UI.Fill(new Rect(0, 0, W, H), new Color(1f, 0.05f, 0.05f, 0.6f * pulse));
        }

        if (state == State.Play || state == State.Intro) DrawOverlays(W, H, s);
        DrawHud(W, H);

        if (panel != null)
        {
            Panel cur = panel;
            cur.Draw(this, W, H);
            if (cur.close && panel == cur) panel = null;
        }

        if (toastLeft > 0f && state != State.Ending)
        {
            Rect tr = new Rect((W - 1040) / 2, H - 70, 1040, 44);
            UI.Fill(tr, new Color(0, 0, 0, 0.75f));
            UI.Text(tr, toastText, 20, Color.white, TextAnchor.MiddleCenter, true);
        }

        if (state == State.Ending) DrawEnding(W, H);

        if (fadeLeft > 0f && state == State.Play)
        {
            float a = Mathf.Clamp01(fadeLeft / fadeLen);
            UI.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, a * a * (3f - 2f * a)));
        }
    }

    Texture2D titleTex;

    void DrawTitle(float W, float H)
    {
        UI.Fill(new Rect(0, 0, W, H), C(14, 14, 40));
        if (titleTex == null) titleTex = Resources.Load<Texture2D>("Art/title_cover");
        // 제목 글자까지 들어있는 완성된 표지 이미지를 화면 가득 표시
        if (titleTex != null) GUI.DrawTexture(new Rect(0, 0, W, H), titleTex, ScaleMode.ScaleAndCrop, false);
        // 시작 버튼: 오른쪽 하단
        if (UI.Btn(new Rect(W - 340 - 50, H - 70 - 45, 340, 70), "야작 시작     ENTER", 26)) startClicked = true;
    }

    void DrawOverlays(float W, float H, float s)
    {
        if (state != State.Play) return;

        Obj o = panel == null ? Nearest() : null;
        if (o != null)
        {
            Vector2 g = WtoG(new Vector3(o.pos.x, o.pos.y + 1.5f, 0), s);
            Rect r = new Rect(g.x - 190, g.y - 18, 380, 36);
            UI.Fill(r, new Color(0, 0, 0, 0.78f));
            UI.Outline(r, UI.Yellow, 1.5f);
            UI.Text(r, "[F] " + o.label, 20, Color.white, TextAnchor.MiddleCenter, true);
        }

        if (pos.x > 20f && !guardWarn)
        {
            Rect hint = new Rect((W - 900) / 2, 18, 900, 44);
            UI.Fill(hint, new Color(0, 0, 0, 0.7f));
            UI.Text(hint, "복도: SHIFT를 누른 채 이동!", 22, UI.Yellow, TextAnchor.MiddleCenter, true);
        }
        if (guardWarn)
        {
            Vector2 g = new Vector2(W / 2f, 120f);
            Rect b = new Rect(g.x - 28, g.y - 28, 56, 56);
            UI.Fill(b, Color.white);
            UI.Outline(b, UI.Red, 3f);
            UI.Text(b, "!", 44, UI.Red, TextAnchor.MiddleCenter, true);
            Rect ban = new Rect((W - 1040) / 2, 18, 1040, 50);
            UI.Fill(ban, new Color(0.7f, 0.1f, 0.15f, 0.92f));
            UI.Text(ban, (pos.x > 20f ? "발걸음 소리가 들린다! 빨리 과실로 돌아가자!  (" : laptopOff ? "노트북 껐다! 침낭으로 숨자!  (" : "발소리가 들린다! 승준이의 노트북을 끄고 침낭에 숨자!  (") + Mathf.CeilToInt(warnLeft) + ")", 24, Color.white, TextAnchor.MiddleCenter, true);
        }
        if (guardSeeking && guardT.gameObject.activeSelf)
        {
            Vector2 g = WtoG(guardT.position + new Vector3(0, 1.4f, 0), s);
            Rect b = new Rect(g.x - 28, g.y - 28, 56, 56);
            UI.Fill(b, Color.white);
            UI.Outline(b, UI.Ink, 3f);
            UI.Text(b, "?", 44, UI.Ink, TextAnchor.MiddleCenter, true);
        }
    }

    void DrawHud(float W, float H)
    {
        if (state == State.Intro) return;
        Rect box = new Rect(20, 20, 300, 112);
        UI.Fill(box, new Color(0.04f, 0.05f, 0.14f, 0.88f));
        UI.Fill(new Rect(20, 20, 4, 112), UI.Yellow);
        UI.Text(new Rect(38, 26, 270, 30), TimeLabel(), 24, Color.white, TextAnchor.MiddleLeft, true);
        UI.Text(new Rect(38, 54, 270, 24), "마감 05:00", 15, UI.Gray, TextAnchor.MiddleLeft);
        UI.Text(new Rect(38, 76, 80, 24), "과제 " + DoneCount() + "/4", 16, Color.white, TextAnchor.MiddleLeft);
        for (int i = 0; i < 4; i++)
            UI.Fill(new Rect(120 + i * 44, 84, 38, 8), done[i] ? UI.Green : new Color(1, 1, 1, 0.2f));
        UI.Text(new Rect(38, 98, 60, 22), "집중력", 14, UI.Gray, TextAnchor.MiddleLeft);
        UI.Fill(new Rect(100, 106, 206, 8), new Color(1, 1, 1, 0.2f));
        UI.Fill(new Rect(100, 106, 206 * (focus / 100f), 8), focus > 30f ? UI.Yellow : UI.Red);
        if (state == State.Play) DrawTaskList(W);
        if (state == State.Play && panel == null)
            UI.Text(new Rect(20, H - 40, 600, 28), "WASD 이동  ·  F / 마우스 클릭: 상호작용", 16, UI.Gray);
    }

    // ---------------------------------------------------------------- 오른쪽 위 미션 목록
    struct TaskRow { public string text; public bool done; public bool alert; }

    void DrawTaskList(float W)
    {
        List<TaskRow> rows = new List<TaskRow>();
        // 돌발 이벤트: 평소에는 없다가 사건이 생기면 나타난다
        if (guardWarn)
        {
            string t = pos.x > 20f ? "교실로 돌아가기" : (laptopOff ? "침낭에 숨기" : "노트북 끄고 침낭에 숨기");
            rows.Add(new TaskRow { text = "경비 접근! " + t + " (" + Mathf.CeilToInt(warnLeft) + ")", alert = true });
        }
        if (blackout) rows.Add(new TaskRow { text = "정전! 컴퓨터가 꺼졌다: 전기코드 연결하기", alert = true });
        if (focus <= 30f) rows.Add(new TaskRow { text = "집중력 바닥: 복도 자판기에서 에너지 음료 마시기", alert = true });
        // 기본 과제
        rows.Add(new TaskRow { text = "3D 모델링 (상협이의 데스크톱)", done = done[0] });
        rows.Add(new TaskRow { text = "에펙 렌더링 (승준이의 노트북)", done = done[1] });
        if (done[2]) rows.Add(new TaskRow { text = "만화 (액정 타블렛)", done = true });
        else if (comicStep < 1) rows.Add(new TaskRow { text = "만화 1/2: 글자 배치 (액정 타블렛)" });
        else rows.Add(new TaskRow { text = "만화 2/2: 컷 순서 맞추기 (액정 타블렛)" });
        rows.Add(new TaskRow { text = "교양 출석 대체 과제 (사과패드)", done = done[3] });
        if (DoneCount() >= 4) rows.Add(new TaskRow { text = "TLS에 과제 제출 (승준이의 노트북)" });

        float w = 410f, rowH = 30f;
        float h = 40f + rows.Count * rowH;
        Rect box = new Rect(W - w - 20, 20, w, h);
        UI.Fill(box, new Color(0.04f, 0.05f, 0.14f, 0.88f));
        UI.Fill(new Rect(box.x, box.y, 4, h), UI.Yellow);
        UI.Text(new Rect(box.x + 18, box.y + 6, w - 30, 28), "해야 할 일", 18, UI.Yellow, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < rows.Count; i++)
        {
            TaskRow r = rows[i];
            float y = box.y + 36 + i * rowH;
            Color c = r.done ? UI.Green : (r.alert ? UI.Red : Color.white);
            if (r.alert && Mathf.Repeat(Time.time, 1f) < 0.5f) c = Color.white;
            UI.Text(new Rect(box.x + 18, y, 24, rowH), r.done ? "v" : (r.alert ? "!" : "-"), 16, c, TextAnchor.MiddleLeft, true);
            UI.Text(new Rect(box.x + 40, y, w - 50, rowH), r.text, 15, c, TextAnchor.MiddleLeft);
        }
    }

    void DrawEnding(float W, float H)
    {
        UI.Fill(new Rect(0, 0, W, H), new Color(0.03f, 0.03f, 0.1f, 0.88f));
        string title, body;
        Color col;
        if (endKind == EndKind.Success)
        {
            title = "과제 제출 성공";
            body = "모든 과제를 마감 전에 제출했다. 승준은 밤새 쌓인 피로 속에서도 안도의 한숨을 내쉰다.";
            col = UI.Green;
        }
        else if (endKind == EndKind.Caught)
        {
            title = "경비 아저씨에게 발각";
            body = "야작 신청서 미소지 → 퇴실 → 게임 오버. 과제는 저장하지 못한 채로 남았다.";
            col = UI.Red;
        }
        else if (endKind == EndKind.Run)
        {
            title = "경비 아저씨에게 발각";
            body = "복도에서 발소리를 냈다. SHIFT를 누른 채 조심조심 이동해야 한다.";
            col = UI.Red;
        }
        else if (endKind == EndKind.Dead)
        {
            title = "공대 과방에 닿았다";
            body = "이상한 냄새가 난다...\n공대 과방 근처로는 가면 안될 듯 하다.";
            col = UI.Red;
        }
        else
        {
            title = "과제 제출 실패";
            body = "미완료 과제가 남은 채 제출 시간이 끝났다. " + DoneCount() + "개만 완료했다.";
            col = UI.Red;
        }
        UI.Text(new Rect(0, 230, W, 90), title, 64, col, TextAnchor.MiddleCenter, true);
        UI.Text(new Rect((W - 900) / 2, 330, 900, 80), body, 24, Color.white, TextAnchor.UpperCenter, false, true);
        if (UI.Btn(new Rect(W / 2 - 290, 440, 280, 60), "홈으로 돌아가기", 24, UI.Gray)) Restart(false);
        if (UI.Btn(new Rect(W / 2 + 10, 440, 280, 60), "게임 다시하기     R", 24)) Restart(true);
    }
}
