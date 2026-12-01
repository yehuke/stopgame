using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// "잠깐만요 아직 저장 못했어요" - 스텔스 / 2D 탑뷰 / 테스크 기반 미니게임
// 모든 오브젝트를 코드로 생성한다. (씬 세팅 불필요)
public class GameController : MonoBehaviour
{
    public enum State { Title, Intro, Play, Ending }
    public enum EndKind { None, Success, TimeOut, Caught }

    public State state = State.Title;
    public EndKind endKind = EndKind.None;

    // 22:30 시작, 05:00 마감. 현실 1초 = 게임 1분
    const float StartMinute = 22f * 60f + 30f;
    const float TotalGameMin = 390f;

    public float gameMin;
    public bool[] done = new bool[4]; // 0 모델링, 1 에펙, 2 만화, 3 교양
    public bool blackout;
    public float focus = 100f;
    float focusMul = 1f;
    public Panel panel;

    bool hidden, guardWarn, guardActive, guardSeeking;
    float warnLeft;
    float toastLeft;
    string toastText = "";

    Camera cam;
    Transform playerT, playerVis, guardT, guardVis;
    Vector2 pos = new Vector2(0f, 3.6f);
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
        public Transform marker;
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
    Rect classBounds = Rect.MinMaxRect(-9.6f, -5.0f, 9.6f, 5.0f);
    Rect corrBounds = Rect.MinMaxRect(30.6f, -1.5f, 49.4f, 1.5f);

    static Sprite whiteSprite;

    // ---------------------------------------------------------------- 시작
    void Awake()
    {
        Application.targetFrameRate = 60;
        BuildWorld();
        BuildObjects();
        BuildEvents();
        UpdateCamera();
    }

    public bool Pressed(KeyCode k) { return pressed.Contains(k); }
    public bool Held(KeyCode k) { return held.Contains(k); }

    void OnApplicationFocus(bool focusState)
    {
        if (!focusState) held.Clear();
    }

    // ---------------------------------------------------------------- 월드 생성
    static Color C(int r, int g, int b, float a = 1f) { return new Color(r / 255f, g / 255f, b / 255f, a); }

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
        Box(root.transform, "shadow", new Vector2(0, -0.45f), new Vector2(0.75f, 0.22f), new Color(0, 0, 0, 0.3f), o - 1);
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
        cam.orthographicSize = 6.2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = C(8, 8, 22);

        BuildClassroom();
        BuildCorridor();

        playerT = MakeChar("Player", C(110, 70, 60), C(30, 28, 34), C(240, 190, 60), C(66, 100, 160), C(245, 235, 225), false, out playerVis);
        guardT = MakeChar("Guard", C(90, 90, 90), C(30, 44, 96), C(30, 44, 96), C(28, 30, 50), C(20, 20, 24), true, out guardVis);
        guardT.gameObject.SetActive(false);
    }

    void BuildClassroom()
    {
        Transform r = new GameObject("Classroom").transform;
        r.SetParent(transform, false);
        Box(r, "floor", Vector2.zero, new Vector2(20.8f, 11.8f), C(40, 40, 90), 0);
        for (int i = -5; i < 5; i++)
            for (int j = -3; j < 3; j++)
            {
                bool a = ((i + j) & 1) == 0;
                Box(r, "tile", new Vector2(i * 2f + 1f, j * 2f + 1f), new Vector2(2f, 2f), a ? C(74, 70, 150) : C(64, 60, 136), 1);
            }
        Box(r, "wallTop", new Vector2(0, 5.8f), new Vector2(21.4f, 1.2f), C(90, 80, 140), 2);
        Box(r, "wallL", new Vector2(-10.4f, 0), new Vector2(0.8f, 12f), C(50, 46, 100), 2);
        Box(r, "wallR", new Vector2(10.4f, 0), new Vector2(0.8f, 12f), C(50, 46, 100), 2);
        Box(r, "wallB", new Vector2(0, -5.9f), new Vector2(21.4f, 0.8f), C(40, 36, 90), 2);
        // 창문
        for (int i = 0; i < 2; i++)
        {
            float x = -4.5f + i * 9f;
            Box(r, "win", new Vector2(x, 5.7f), new Vector2(3.6f, 0.9f), C(200, 200, 240), 3);
            Box(r, "winG", new Vector2(x, 5.7f), new Vector2(3.4f, 0.7f), C(14, 18, 50), 4);
            Box(r, "winB", new Vector2(x, 5.7f), new Vector2(0.08f, 0.7f), C(200, 200, 240), 5);
        }
        // 문 (오른쪽 위: 복도, 왼쪽 위: 비상구)
        Box(r, "doorR", new Vector2(8.3f, 5.65f), new Vector2(1.6f, 1.1f), C(20, 30, 100), 3);
        Box(r, "doorRg", new Vector2(8.3f, 5.7f), new Vector2(0.5f, 0.7f), C(120, 200, 255), 4);
        Box(r, "doorL", new Vector2(-8.3f, 5.65f), new Vector2(1.6f, 1.1f), C(20, 30, 100), 3);
        // 교탁
        Box(r, "teacherDesk", new Vector2(-8.8f, 2.6f), new Vector2(1.6f, 2.8f), C(240, 225, 200), 5);
        Box(r, "teacherChair", new Vector2(-9.1f, 4.4f), new Vector2(0.8f, 0.8f), C(30, 30, 60), 5);
        blocks.Add(Rect.MinMaxRect(-9.6f, 1.2f, -8.0f, 4.0f));
        // 긴 책상 두 줄
        DrawTable(r, 2.0f, new[] { -4.2f, 0.4f, 4.4f }, new[] { C(60, 90, 200), C(30, 30, 40), C(230, 230, 250) });
        DrawTable(r, -1.6f, new[] { -2.2f, 2.6f, 5.0f }, new[] { C(30, 30, 40), C(20, 20, 20), C(70, 60, 80) });
        blocks.Add(Rect.MinMaxRect(-5.6f, 1.4f, 5.6f, 2.6f));
        blocks.Add(Rect.MinMaxRect(-5.6f, -2.2f, 5.6f, -1.0f));
        // 침낭
        Box(r, "bagShadow", new Vector2(8.3f, -4.4f), new Vector2(1.9f, 2.7f), new Color(0, 0, 0, 0.3f), 5);
        Box(r, "bag", new Vector2(8.3f, -4.2f), new Vector2(1.7f, 2.5f), C(40, 70, 190), 6);
        Box(r, "bagPillow", new Vector2(8.3f, -3.4f), new Vector2(1.1f, 0.6f), C(120, 120, 140), 7);
        // 바닥 전기코드
        Box(r, "outlet", new Vector2(0f, -3.5f), new Vector2(0.9f, 0.6f), C(150, 150, 170), 6);
        Box(r, "outletHole", new Vector2(-0.18f, -3.5f), new Vector2(0.16f, 0.3f), C(30, 30, 40), 7);
        Box(r, "outletHole", new Vector2(0.18f, -3.5f), new Vector2(0.16f, 0.3f), C(30, 30, 40), 7);
        // 화분
        Box(r, "plant", new Vector2(-9.4f, -4.6f), new Vector2(0.8f, 0.8f), C(40, 130, 90), 5);
        Box(r, "plant", new Vector2(9.5f, 4.4f), new Vector2(0.7f, 0.7f), C(40, 130, 90), 5);
    }

    void DrawTable(Transform r, float y, float[] itemX, Color[] itemColors)
    {
        Box(r, "table", new Vector2(0, y), new Vector2(11.2f, 1.2f), C(222, 140, 90), 5);
        Box(r, "tableEdge", new Vector2(0, y - 0.55f), new Vector2(11.2f, 0.1f), C(170, 100, 66), 6);
        for (int i = 0; i < 8; i++)
        {
            float x = -4.9f + i * 1.4f;
            Box(r, "chair", new Vector2(x, y + 1.15f), new Vector2(0.8f, 0.6f), C(24, 24, 48), 4);
            Box(r, "chair", new Vector2(x, y - 1.15f), new Vector2(0.8f, 0.6f), C(24, 24, 48), 4);
        }
        for (int i = 0; i < itemX.Length; i++)
            Box(r, "item", new Vector2(itemX[i], y + 0.05f), new Vector2(0.8f, 0.55f), itemColors[i], 7);
    }

    void BuildCorridor()
    {
        Transform r = new GameObject("Corridor").transform;
        r.SetParent(transform, false);
        r.position = Vector3.zero;
        Box(r, "floor", new Vector2(40f, 0f), new Vector2(20.8f, 3.6f), C(46, 56, 130), 0);
        for (int i = 0; i < 10; i++)
            Box(r, "tile", new Vector2(31f + i * 2f, 0f), new Vector2(2f, 3.2f), (i & 1) == 0 ? C(66, 80, 170) : C(56, 70, 156), 1);
        Box(r, "wall", new Vector2(40f, 2.1f), new Vector2(21.4f, 1.2f), C(110, 90, 150), 2);
        for (int i = 0; i < 4; i++)
            Box(r, "door", new Vector2(34f + i * 4f, 2.1f), new Vector2(1.2f, 1.0f), C(20, 30, 100), 3);
        Box(r, "wallB", new Vector2(40f, -1.9f), new Vector2(21.4f, 0.6f), C(40, 40, 100), 2);
        // 과실 문
        Box(r, "doorToRoom", new Vector2(30.4f, 0f), new Vector2(0.8f, 1.8f), C(20, 30, 100), 3);
        Box(r, "doorToRoomG", new Vector2(30.5f, 0.2f), new Vector2(0.3f, 0.8f), C(120, 200, 255), 4);
        // 소파
        Box(r, "sofa", new Vector2(33.5f, -1.15f), new Vector2(2.2f, 0.8f), C(160, 80, 60), 5);
        // 자판기
        Box(r, "vm", new Vector2(46f, 1.0f), new Vector2(1.4f, 1.7f), C(40, 110, 120), 5);
        Box(r, "vmWin", new Vector2(45.85f, 1.1f), new Vector2(0.9f, 1.1f), C(20, 40, 50), 6);
        Color[] cans = { C(230, 70, 70), C(70, 120, 230), C(90, 200, 110), C(240, 200, 60) };
        for (int i = 0; i < 4; i++)
            Box(r, "can", new Vector2(45.6f + (i % 2) * 0.35f, 1.35f - (i / 2) * 0.45f), new Vector2(0.22f, 0.32f), cans[i], 7);
        blocks.Add(Rect.MinMaxRect(45.3f, 0.6f, 46.7f, 1.5f));
    }

    // ---------------------------------------------------------------- 상호작용 오브젝트
    void AddObj(string label, Vector2 p, Func<bool> active, Action use, float radius = 2.4f)
    {
        Obj o = new Obj { label = label, pos = p, active = active, use = use, radius = radius };
        GameObject m = Box(transform, "marker", p + new Vector2(0, 0.85f), new Vector2(0.28f, 0.28f), UI.Yellow, 30);
        m.transform.rotation = Quaternion.Euler(0, 0, 45f);
        o.marker = m.transform;
        objs.Add(o);
    }

    void BuildObjects()
    {
        AddObj("교양 서적", new Vector2(-4.2f, 2.0f), () => !hidden, () => { panel = new BookPanel(); });
        AddObj("승준이의 노트북", new Vector2(0.4f, 2.0f), () => !hidden, UseNotebook);
        AddObj("사과패드 (교양 과제)", new Vector2(4.4f, 2.0f), () => !hidden, () => StartMission(3));
        AddObj("상협이의 데스크톱 (3D 모델링)", new Vector2(-2.2f, -1.6f), () => !hidden, () => StartMission(0));
        AddObj("액정 타블렛 (만화)", new Vector2(2.6f, -1.6f), () => !hidden, () => StartMission(2));
        AddObj("전기코드", new Vector2(0f, -3.5f), () => !hidden && blackout, () => { panel = new PowerPanel(); });
        AddObj("침낭", new Vector2(8.3f, -4.2f), () => true, ToggleHide);
        AddObj("복도로 나가기", new Vector2(8.3f, 4.6f), () => !hidden, () =>
        {
            if (guardWarn) { Toast("경비 아저씨가 온다! 침낭으로 숨자!"); return; }
            Teleport(31.8f, 0f);
        });
        AddObj("자판기", new Vector2(46f, 0f), () => !hidden, () => { panel = new VendingPanel(); }, 2.2f);
        AddObj("과실로 돌아가기", new Vector2(30.9f, 0f), () => !hidden, () => Teleport(8.3f, 4.0f), 2.0f);
    }

    void UseNotebook()
    {
        if (blackout) { Toast("정전이다! 책상 아래 전기코드부터 연결하자."); return; }
        if (guardWarn) { Toast("경비 아저씨가 온다! 침낭으로 숨자!"); return; }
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

    public bool CanWork()
    {
        if (blackout) { Toast("정전이다! 책상 아래 전기코드부터 연결하자."); return false; }
        if (guardWarn) { Toast("경비 아저씨가 온다! 침낭으로 숨자!"); return false; }
        if (focus <= 0.5f) { Toast("집중력이 바닥났다... 복도 자판기에서 음료를 마시자."); return false; }
        return true;
    }

    public void Complete(int i)
    {
        done[i] = true;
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
        pos = new Vector2(x, y);
        UpdateCamera();
    }

    void ToggleHide()
    {
        if (!hidden)
        {
            hidden = true;
            pos = new Vector2(8.3f, -3.3f);
            playerT.gameObject.SetActive(false);
            Toast("침낭에 숨었다...");
        }
        else
        {
            if (guardActive) { Toast("아직 경비 아저씨가 있다. 숨죽이자..."); return; }
            hidden = false;
            playerT.gameObject.SetActive(true);
        }
    }

    // ---------------------------------------------------------------- 이벤트
    void BuildEvents()
    {
        events.Add(new Ev { t = 50f, act = () => { blackout = true; Toast("정전! 책상 아래 전기코드를 연결해야 한다.", 4f); } });
        events.Add(new Ev { t = 130f, act = () => StartCoroutine(GuardRoutine()) });
        events.Add(new Ev { t = 200f, act = () => { focus = Mathf.Min(focus, 22f); focusMul = 3f; Toast("집중력이 떨어진다... 자판기에서 음료를 마시자.", 4f); } });
        events.Add(new Ev { t = 280f, act = () => StartCoroutine(GuardRoutine()) });
    }

    IEnumerator GuardRoutine()
    {
        // 과실에 있을 때만 발소리가 들린다
        while (pos.x > 20f && state == State.Play) yield return null;
        guardWarn = true;
        warnLeft = 5f;
        while (warnLeft > 0f && !hidden && state == State.Play)
        {
            warnLeft -= Time.deltaTime;
            yield return null;
        }
        if (state != State.Play) yield break;
        guardWarn = false;
        if (!hidden) { EndGame(EndKind.Caught); yield break; }

        guardActive = true;
        guardT.gameObject.SetActive(true);
        guardT.position = new Vector3(8.3f, 4.6f, 0f);
        Vector2[] path = { new Vector2(8.3f, 4.2f), new Vector2(2f, 4.2f), new Vector2(2f, 0.2f), new Vector2(-3f, 0.2f) };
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
        Toast("경비 아저씨가 돌아갔다. [F]로 침낭에서 나오자.", 3.5f);
    }

    void EndGame(EndKind k)
    {
        if (state == State.Ending) return;
        endKind = k;
        state = State.Ending;
        panel = null;
        StopAllCoroutines();
    }

    void Restart()
    {
        StopAllCoroutines();
        GameObject go = new GameObject("StopGame");
        go.AddComponent<GameController>();
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- 업데이트
    void Update()
    {
        float dt = Time.deltaTime;
        if (toastLeft > 0f) toastLeft -= dt;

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
                if (panel == null) state = State.Play;
                break;
            case State.Play:
                PlayUpdate(dt);
                break;
            case State.Ending:
                if (Pressed(KeyCode.R)) Restart();
                break;
        }
        pressed.Clear();
        clickPending = false;
    }

    void BeginIntro()
    {
        state = State.Intro;
        panel = new DialogPanel(new[]
        {
            new DialogPanel.Line("", "애니과 학생들이 다니는 건띵대학교에는 밤늦게까지 작업을 하는 야작문화가 있었다."),
            new DialogPanel.Line("", "하지만 승준은 야작 허가서를 제출하지 못했다. 그래도 아침까지 과제를 올려야 한다."),
            new DialogPanel.Line("승준", "……그냥 몰래 하면 되는 거 아닌가?"),
            new DialogPanel.Line("승준", "아침 다섯 시까지 과제를 제출해야 해. 3D랑 애니메이션부터 하자."),
            new DialogPanel.Line("조작법", "WASD 이동  /  F 또는 마우스 좌클릭: 상호작용.  발소리가 들리면 노트북을 끄고 침낭에 숨어라!"),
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

        bool working = panel != null && panel.IsMission;
        focus = Mathf.Max(0f, focus - (working ? 1.2f : 0.15f) * focusMul * dt);

        TickPanel();
        if (state != State.Play) return;

        if (panel == null)
        {
            Move(dt);
            if (Pressed(KeyCode.F) || clickPending) TryInteract();
        }
        UpdateVisuals(dt);
        UpdateCamera();
    }

    bool Blocked(Vector2 q)
    {
        Rect feet = new Rect(q.x - 0.3f, q.y - 0.42f, 0.6f, 0.5f);
        Rect b = q.x > 20f ? corrBounds : classBounds;
        if (feet.xMin < b.xMin || feet.xMax > b.xMax || feet.yMin < b.yMin || feet.yMax > b.yMax) return true;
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
        moving = true;
        d = d.normalized * 5f * dt;
        if (d.x != 0f) facingLeft = d.x < 0f;
        Vector2 n = new Vector2(pos.x + d.x, pos.y);
        if (!Blocked(n)) pos = n;
        n = new Vector2(pos.x, pos.y + d.y);
        if (!Blocked(n)) pos = n;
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
        float bob = moving ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.08f : 0f;
        playerVis.localPosition = new Vector3(0, bob, 0);
        playerVis.localScale = new Vector3(facingLeft ? -1f : 1f, 1f, 1f);
        if (guardT.gameObject.activeSelf)
            guardVis.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.06f, 0);
        for (int i = 0; i < objs.Count; i++)
        {
            Obj o = objs[i];
            bool on = o.active() && panel == null;
            o.marker.gameObject.SetActive(on);
            if (on)
                o.marker.position = new Vector3(o.pos.x, o.pos.y + 0.85f + Mathf.Sin(Time.time * 4f) * 0.08f, 0f);
        }
    }

    void UpdateCamera()
    {
        bool corr = pos.x > 20f;
        cam.orthographicSize = corr ? 4.2f : 6.2f;
        cam.transform.position = new Vector3(corr ? 40f : 0f, 0f, -10f);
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

        if (state == State.Play || state == State.Intro) DrawOverlays(W, H, s);
        DrawHud(W, H);

        if (panel != null)
        {
            panel.Draw(this, W, H);
            if (panel.close) panel = null;
        }

        if (toastLeft > 0f && state != State.Ending)
        {
            Rect tr = new Rect((W - 760) / 2, H - 70, 760, 44);
            UI.Fill(tr, new Color(0, 0, 0, 0.75f));
            UI.Text(tr, toastText, 20, Color.white, TextAnchor.MiddleCenter, true);
        }

        if (state == State.Ending) DrawEnding(W, H);
    }

    void DrawTitle(float W, float H)
    {
        UI.Fill(new Rect(0, 0, W, H), C(14, 14, 40));
        UI.Fill(new Rect(0, 0, 14, H), UI.Yellow);
        UI.Text(new Rect(80, 190, W - 160, 110), "잠깐만요", 84, Color.white, TextAnchor.MiddleLeft, true);
        UI.Text(new Rect(80, 290, W - 160, 110), "아직 저장 못했어요", 84, UI.Yellow, TextAnchor.MiddleLeft, true);
        UI.Text(new Rect(84, 410, W - 160, 40), "아침까지 과제를 TLS에 업로드 해야만 한다...!", 26, UI.Gray, TextAnchor.MiddleLeft);
        if (UI.Btn(new Rect(84, 480, 340, 70), "야작 시작     ENTER", 26)) startClicked = true;
        UI.Text(new Rect(84, H - 50, 600, 30), "게임콘텐츠 기획서 · 202520277 정예서", 16, UI.Gray);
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

        if (guardWarn)
        {
            Vector2 g = WtoG(new Vector3(8.3f, 6.5f, 0), s);
            Rect b = new Rect(g.x - 28, g.y - 28, 56, 56);
            UI.Fill(b, Color.white);
            UI.Outline(b, UI.Red, 3f);
            UI.Text(b, "!", 44, UI.Red, TextAnchor.MiddleCenter, true);
            Rect ban = new Rect((W - 820) / 2, 18, 820, 50);
            UI.Fill(ban, new Color(0.7f, 0.1f, 0.15f, 0.92f));
            UI.Text(ban, "발소리가 들린다! 노트북을 끄고 침낭으로 숨자!  (" + Mathf.CeilToInt(warnLeft) + ")", 24, Color.white, TextAnchor.MiddleCenter, true);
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
        if (state == State.Play && panel == null)
            UI.Text(new Rect(20, H - 40, 600, 28), "WASD 이동  ·  F / 마우스 클릭: 상호작용", 16, UI.Gray);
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
        else
        {
            title = "과제 제출 실패";
            body = "미완료 과제가 남은 채 제출 시간이 끝났다. " + DoneCount() + "개만 완료했다.";
            col = UI.Red;
        }
        UI.Text(new Rect(0, 230, W, 90), title, 64, col, TextAnchor.MiddleCenter, true);
        UI.Text(new Rect((W - 900) / 2, 330, 900, 80), body, 24, Color.white, TextAnchor.UpperCenter, false, true);
        if (UI.Btn(new Rect((W - 240) / 2, 440, 240, 60), "다시 시작     R", 24)) Restart();
    }
}
