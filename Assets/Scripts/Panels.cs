using System.Collections.Generic;
using UnityEngine;

// 화면 가운데에 뜨는 미션/대화 창들
public abstract class Panel
{
    public bool close;
    public virtual bool Cancelable { get { return true; } }
    public virtual bool IsMission { get { return false; } }
    public virtual void Tick(GameController g) { }
    public abstract void Draw(GameController g, float W, float H);

    protected static Rect Win(float W, float H, float w, float h)
    {
        return new Rect((W - w) / 2f, (H - h) / 2f, w, h);
    }
}

// ------------------------------------------------------------------ 대화
public class DialogPanel : Panel
{
    public struct Line
    {
        public string who, text, bg; // bg: 배경 일러스트 이름(Resources/Art), 없으면 ""
        public Line(string w, string t, string b = "") { who = w; text = t; bg = b; }
    }

    readonly Line[] lines;
    int idx;
    readonly System.Collections.Generic.Dictionary<string, Texture2D> bgCache = new System.Collections.Generic.Dictionary<string, Texture2D>();

    public DialogPanel(Line[] l) { lines = l; }
    public override bool Cancelable { get { return false; } }

    public override void Tick(GameController g)
    {
        if (g.Pressed(KeyCode.Space) || g.Pressed(KeyCode.Return)) Next();
    }

    // 문장이 끝날 때마다 줄바꿈, 긴 문장은 쉼표에서 한 번 더 나눈다
    static string Narration(string t)
    {
        string[] parts = t.Split(new[] { ". " }, System.StringSplitOptions.None);
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (i < parts.Length - 1) p += ".";
            if (p.Length > 30)
            {
                int c = p.IndexOf(", ", System.StringComparison.Ordinal);
                if (c > 0) p = p.Substring(0, c + 1) + "\n" + p.Substring(c + 2);
            }
            if (i > 0) sb.Append("\n");
            sb.Append(p);
        }
        return sb.ToString();
    }

    void Next()
    {
        idx++;
        if (idx >= lines.Length) close = true;
    }

    public override void Draw(GameController g, float W, float H)
    {
        if (close) return;
        Line l = lines[idx];
        if (!string.IsNullOrEmpty(l.bg))
        {
            Texture2D t;
            if (!bgCache.TryGetValue(l.bg, out t)) { t = Resources.Load<Texture2D>("Art/" + l.bg); bgCache[l.bg] = t; }
            UI.Fill(new Rect(0, 0, W, H), Color.black);
            if (t != null) GUI.DrawTexture(new Rect(0, 0, W, H), t, ScaleMode.ScaleAndCrop, false);
        }
        Rect bar = new Rect(40, H - 210, W - 80, 170);
        UI.Fill(bar, new Color(0.04f, 0.05f, 0.16f, 0.95f));
        UI.Outline(bar, UI.Yellow, 2f);
        if (l.who != "") UI.Text(new Rect(bar.x + 28, bar.y + 16, 300, 30), l.who, 22, UI.Yellow, TextAnchor.UpperLeft, true);
        if (l.who == "")
        {
            // 나레이션: 대사창 안에서 가운데 정렬(위치 고정), 문장 단위 줄바꿈
            UI.Text(new Rect(bar.x + 28, bar.y + 12, bar.width - 56, bar.height - 44), Narration(l.text), 26, Color.white, TextAnchor.MiddleCenter, false, true);
        }
        else
            UI.Text(new Rect(bar.x + 28, bar.y + 52, bar.width - 56, 90), l.text, 26, Color.white, TextAnchor.UpperLeft, false, true);
        UI.Text(new Rect(bar.xMax - 260, bar.yMax - 36, 240, 26), "SPACE · 다음", 16, UI.Gray, TextAnchor.UpperRight);
        if (UI.Clicked(bar)) Next();
    }
}

// ------------------------------------------------------------------ 서적
public class BookPanel : Panel
{
    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 860, 560);
        UI.Window(w, "교양 서적 - E-SPORTS의 역사");
        string[] heads =
        {
            "페이커 데뷔 년도: 2013년",
            "롤드컵 첫 우승: 2013년",
            "MSI 우승 횟수: 2회",
            "T1 2024년 로스터: 제오페구케",
        };
        string[] subs =
        {
            "리그 오브 레전드 프로게이머, SKT T1(현 T1) 소속으로 데뷔",
            "LoL 월드 챔피언십(롤드컵), 데뷔 첫 해에 팀과 함께 첫 우승",
            "2016년, 2017년 우승 (T1의 국제대회 경쟁력 확립)",
            "Zeus · Oner · Faker · Gumayusi · Keria (제 오 페 구 케)",
        };
        for (int i = 0; i < 4; i++)
        {
            float y = w.y + 80 + i * 100;
            UI.Fill(new Rect(w.x + 40, y + 6, 10, 56), UI.Yellow);
            UI.Text(new Rect(w.x + 66, y, w.width - 100, 36), heads[i], 28, Color.white, TextAnchor.UpperLeft, true);
            UI.Text(new Rect(w.x + 66, y + 38, w.width - 100, 30), subs[i], 18, UI.Gray);
        }
        if (UI.Btn(new Rect(w.xMax - 180, w.yMax - 70, 140, 46), "닫기", 20)) close = true;
    }
}

// ------------------------------------------------------------------ 노트북 메뉴 / 제출
public class NotebookPanel : Panel
{
    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 560, 420);
        UI.Window(w, "승준이의 노트북");
        if (UI.Btn(new Rect(w.x + 60, w.y + 90, w.width - 120, 64), g.done[1] ? "에펙 작업 (완료)" : "에펙 작업", 24, null, !g.done[1]))
        {
            if (g.CanWork()) g.panel = new AePanel();
        }
        bool all = g.DoneCount() >= 4;
        if (UI.Btn(new Rect(w.x + 60, w.y + 180, w.width - 120, 64), "TLS에 과제 제출", 24, null, all))
            g.panel = new SubmitPanel();
        if (!all)
            UI.Text(new Rect(w.x + 60, w.y + 252, w.width - 120, 30), "과제 4개를 모두 끝내야 제출할 수 있다. (" + g.DoneCount() + " / 4)", 16, UI.Gray, TextAnchor.UpperCenter);
        if (UI.Btn(new Rect(w.x + 60, w.y + 320, w.width - 120, 48), "닫기", 20, UI.Gray)) close = true;
    }
}

public class SubmitPanel : Panel
{
    readonly string[] names = { "만화작법과이론1", "3D 모델링", "E-SPORTS의 역사", "미디어파사드" };
    readonly bool[] attached = new bool[4];

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 900, 520);
        UI.Window(w, "TLS 과제 제출 - 승준이의 노트북");
        UI.Text(new Rect(w.x + 40, w.y + 64, 500, 28), "파일을 눌러 과제첨부함에 올리자", 18, UI.Gray);
        for (int i = 0; i < 4; i++)
        {
            Rect slot = new Rect(w.x + 40 + (i % 2) * 220, w.y + 110 + (i / 2) * 150, 200, 130);
            UI.Fill(slot, new Color(1, 1, 1, 0.08f));
            UI.Outline(slot, attached[i] ? UI.Green : UI.Gray, 2f);
            UI.Text(new Rect(slot.x + 10, slot.y + 8, 180, 24), "과제첨부함", 14, UI.Gray);
            UI.Text(new Rect(slot.x, slot.y + 40, slot.width, 40), attached[i] ? "OK" : "", 34, UI.Green, TextAnchor.MiddleCenter, true);
            UI.Text(new Rect(slot.x, slot.y + 96, slot.width, 26), names[i], 15, Color.white, TextAnchor.MiddleCenter);
        }
        for (int i = 0; i < 4; i++)
        {
            Rect f = new Rect(w.x + 520, w.y + 110 + i * 62, 330, 52);
            if (UI.Btn(f, (attached[i] ? "첨부됨 - " : "") + names[i], 18, attached[i] ? UI.Green : UI.Yellow))
                attached[i] = !attached[i];
        }
        bool all = attached[0] && attached[1] && attached[2] && attached[3];
        if (UI.Btn(new Rect(w.xMax - 260, w.yMax - 70, 220, 50), "제출", 24, null, all)) g.Submit();
    }
}

// ------------------------------------------------------------------ 3D 모델링 (드래그 앤 드롭)
public class ModelingPanel : Panel
{
    // 원본 이미지(483x605) 안에서 각 파츠가 차지하는 영역(px)
    class P
    {
        public string n;
        public Texture2D tex;
        public RectInt bb;   // 원본 이미지 기준 영역
        public Vector2 home; // 파츠 영역 안쪽(Parts) 배치 위치(창 기준)
        public bool placed;
    }

    const float ImgW = 483f, ImgH = 605f;
    const float S = 0.66f;                 // 화면 배율
    static readonly Rect Stage = new Rect(140, 90, 320, 400); // 완성될 모델 영역(창 기준)

    readonly List<P> parts = new List<P>();
    Texture2D baseTex;
    P drag;
    Vector2 grab;
    bool finished;

    public override bool IsMission { get { return true; } }

    static Texture2D Tex(string n) { return Resources.Load<Texture2D>("Art/Modeling/" + n); }

    public ModelingPanel()
    {
        baseTex = Tex("base");
        parts.Add(new P { n = "머리", tex = Tex("head"), bb = new RectInt(85, 46, 281, 252), home = new Vector2(575, 128) });
        parts.Add(new P { n = "몸통", tex = Tex("body"), bb = new RectInt(158, 287, 154, 145), home = new Vector2(800, 140) });
        parts.Add(new P { n = "왼팔", tex = Tex("arm_l"), bb = new RectInt(61, 270, 126, 69), home = new Vector2(575, 340) });
        parts.Add(new P { n = "오른팔", tex = Tex("arm_r"), bb = new RectInt(275, 283, 140, 83), home = new Vector2(690, 340) });
        parts.Add(new P { n = "왼다리", tex = Tex("leg_l"), bb = new RectInt(146, 420, 88, 120), home = new Vector2(820, 300) });
        parts.Add(new P { n = "오른다리", tex = Tex("leg_r"), bb = new RectInt(232, 419, 84, 138), home = new Vector2(895, 300) });
    }

    // 파츠 영역의 화면상 위치(완성 위치)
    Rect Target(P p, Rect w)
    {
        float ox = w.x + Stage.x + (Stage.width - ImgW * S) / 2f;
        float oy = w.y + Stage.y;
        return new Rect(ox + p.bb.x * S, oy + p.bb.y * S, p.bb.width * S, p.bb.height * S);
    }

    Rect Home(P p, Rect w) { return new Rect(w.x + p.home.x, w.y + p.home.y, p.bb.width * S, p.bb.height * S); }

    // 원본 이미지에서 파츠 영역만 잘라서 그린다
    static void DrawCrop(P p, Rect r)
    {
        if (p.tex == null) return;
        Rect uv = new Rect(p.bb.x / ImgW, 1f - (p.bb.y + p.bb.height) / ImgH, p.bb.width / ImgW, p.bb.height / ImgH);
        GUI.DrawTextureWithTexCoords(r, p.tex, uv, true);
    }

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 1000, 600);
        UI.Window(w, "3D 모델링 - 상협이의 데스크톱");
        UI.Text(new Rect(w.x + 40, w.y + 56, 900, 30), "회색 베이스 모델에 알맞은 컬러 파츠를 드래그 앤 드롭하여 캐릭터를 완성하자", 17, UI.Gray);
        UI.Fill(new Rect(w.x + 140, w.y + 90, 320, 400), new Color(1, 1, 1, 0.06f));
        UI.Fill(new Rect(w.x + 560, w.y + 90, 400, 440), new Color(1, 1, 1, 0.06f));
        UI.Text(new Rect(w.x + 560, w.y + 96, 400, 24), "  Parts", 16, UI.Gray);

        // 회색 베이스 + 완성된 파츠 (같은 크기의 이미지를 겹쳐 그리면 위치가 그대로 맞는다)
        Rect full = new Rect(w.x + Stage.x + (Stage.width - ImgW * S) / 2f, w.y + Stage.y, ImgW * S, ImgH * S);
        if (baseTex != null) GUI.DrawTexture(full, baseTex, ScaleMode.StretchToFill, true);
        foreach (P p in parts) if (p.placed) DrawCrop(p, Target(p, w));

        Event e = Event.current;
        Vector2 m = e.mousePosition;
        if (e.type == EventType.MouseDown && e.button == 0 && !finished)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                P p = parts[i];
                Rect hr = Home(p, w);
                if (!p.placed && hr.Contains(m))
                {
                    drag = p;
                    grab = m - new Vector2(hr.x, hr.y);
                    Sfx.Click();
                    e.Use();
                    break;
                }
            }
        }
        if (e.type == EventType.MouseUp && drag != null)
        {
            Rect t = Target(drag, w);
            Rect hr = Home(drag, w);
            // 파츠를 놓은 위치가 제자리와 거의 정확히 겹칠 때만 인정(자석 X). 아니면 원래 자리로 튕겨 돌아간다.
            Vector2 pos = m - grab;
            if (Mathf.Abs(pos.x - t.x) <= 12f && Mathf.Abs(pos.y - t.y) <= 12f) { drag.placed = true; Sfx.Click(); }
            drag = null;
            e.Use();
        }

        bool all = true;
        foreach (P p in parts)
        {
            if (p.placed) continue;
            all = false;
            Rect hr = Home(p, w);
            if (p == drag) hr = new Rect(m.x - grab.x, m.y - grab.y, hr.width, hr.height);
            DrawCrop(p, hr);
        }

        if (all)
        {
            finished = true;
            UI.Text(new Rect(w.x + 140, w.y + 500, 320, 30), "완성!", 24, UI.Green, TextAnchor.MiddleCenter, true);
            if (UI.Btn(new Rect(w.xMax - 260, w.yMax - 66, 220, 46), "과제 완료", 22))
            {
                g.Complete(0);
                close = true;
            }
        }
    }
}

// ------------------------------------------------------------------ 에펙 (키프레임 타이밍)
public class AePanel : Panel
{
    float phase;
    int hits;
    string msg = "플레이 헤드가 노란 키프레임 구간에 들어오는 순간 SPACE!";
    readonly float[] zones = { 0.28f, 0.52f, 0.76f };
    bool finished;

    public override bool IsMission { get { return true; } }

    public override void Tick(GameController g)
    {
        if (finished) return;
        phase += Time.deltaTime * 0.32f;
        if (phase >= 1f) phase -= 1f;
        if (g.Pressed(KeyCode.Space))
        {
            if (Mathf.Abs(phase - zones[hits]) <= 0.035f)
            {
                hits++;
                msg = "좋아! 키프레임 " + hits + " / 3";
                if (hits >= 3) { finished = true; msg = "모든 키프레임을 맞췄다!"; }
            }
            else
            {
                hits = 0;
                msg = "빗나갔다! 처음부터 다시.";
            }
        }
    }

    // 눈사람 (발밑 중심 x, 바닥 y)
    static void DrawSnowman(float x, float bottom)
    {
        Color white = new Color(0.97f, 0.98f, 1f);
        Color shade = new Color(0.82f, 0.87f, 0.96f);
        UI.Ellipse(new Rect(x - 36, bottom - 8, 72, 14), new Color(0, 0, 0, 0.25f)); // 그림자
        UI.Ellipse(new Rect(x - 31, bottom - 58, 62, 58), shade);
        UI.Ellipse(new Rect(x - 29, bottom - 60, 58, 56), white);
        UI.Ellipse(new Rect(x - 23, bottom - 96, 46, 44), shade);
        UI.Ellipse(new Rect(x - 21, bottom - 98, 42, 42), white);
        UI.Ellipse(new Rect(x - 17, bottom - 130, 34, 34), shade);
        UI.Ellipse(new Rect(x - 16, bottom - 131, 32, 32), white);
        // 눈, 코, 단추
        UI.Ellipse(new Rect(x - 9, bottom - 121, 5, 5), new Color(0.1f, 0.1f, 0.14f));
        UI.Ellipse(new Rect(x + 4, bottom - 121, 5, 5), new Color(0.1f, 0.1f, 0.14f));
        UI.Fill(new Rect(x - 1, bottom - 114, 16, 4), new Color(0.98f, 0.55f, 0.15f));
        UI.Ellipse(new Rect(x - 3, bottom - 86, 6, 6), new Color(0.1f, 0.1f, 0.14f));
        UI.Ellipse(new Rect(x - 3, bottom - 72, 6, 6), new Color(0.1f, 0.1f, 0.14f));
        UI.Ellipse(new Rect(x - 3, bottom - 40, 6, 6), new Color(0.1f, 0.1f, 0.14f));
        // 막대 팔
        UI.Fill(new Rect(x - 46, bottom - 82, 26, 3), new Color(0.43f, 0.27f, 0.2f));
        UI.Fill(new Rect(x + 20, bottom - 82, 26, 3), new Color(0.43f, 0.27f, 0.2f));
        // 모자
        UI.Fill(new Rect(x - 18, bottom - 136, 36, 5), new Color(0.12f, 0.12f, 0.2f));
        UI.Fill(new Rect(x - 11, bottom - 152, 22, 17), new Color(0.12f, 0.12f, 0.2f));
        UI.Fill(new Rect(x - 11, bottom - 142, 22, 4), new Color(0.85f, 0.25f, 0.3f));
    }

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 1000, 560);
        UI.Window(w, "에펙 - 승준이의 노트북");
        Rect prev = new Rect(w.x + 40, w.y + 70, 920, 250);
        UI.Fill(prev, new Color(0.1f, 0.12f, 0.25f));
        UI.Outline(prev, UI.Gray, 1.5f);
        float cx = prev.x + 60 + phase * (prev.width - 160);
        float cy = prev.y + 150 - Mathf.Abs(Mathf.Sin(phase * Mathf.PI * 6f)) * 60f;
        DrawSnowman(cx + 25f, cy + 70f);

        Rect tl = new Rect(w.x + 40, w.y + 350, 920, 130);
        UI.Fill(tl, new Color(0.08f, 0.08f, 0.18f));
        string[] layers = { "캐릭터", "빛", "배경", "조정 레이어" };
        Color[] lc = { new Color(0.9f, 0.35f, 0.55f), new Color(0.95f, 0.7f, 0.3f), new Color(0.6f, 0.5f, 0.9f), new Color(0.3f, 0.75f, 0.5f) };
        for (int i = 0; i < 4; i++)
        {
            float y = tl.y + 8 + i * 28;
            UI.Text(new Rect(tl.x + 8, y, 120, 24), layers[i], 14, Color.white);
            UI.Fill(new Rect(tl.x + 130, y + 4, tl.width - 150, 16), new Color(lc[i].r, lc[i].g, lc[i].b, 0.5f));
        }
        float x0 = tl.x + 130, ww = tl.width - 150;
        for (int i = 0; i < 3; i++)
        {
            bool got = i < hits;
            Rect z = new Rect(x0 + zones[i] * ww - 22, tl.y + 4, 44, tl.height - 8);
            UI.Fill(z, got ? new Color(0.4f, 0.9f, 0.55f, 0.45f) : new Color(1f, 0.85f, 0.2f, 0.28f));
            UI.Outline(z, got ? UI.Green : UI.Yellow, 1.5f);
        }
        UI.Fill(new Rect(x0 + phase * ww - 1.5f, tl.y, 3, tl.height), new Color(0.35f, 0.6f, 1f));
        UI.Text(new Rect(w.x + 40, w.y + 492, 700, 30), msg, 20, finished ? UI.Green : Color.white);
        if (finished && UI.Btn(new Rect(w.xMax - 260, w.yMax - 56, 220, 44), "렌더링 완료", 22))
        {
            g.Complete(1);
            close = true;
        }
    }
}

// ------------------------------------------------------------------ 만화 (컷 재배열 + 빈칸)
public class ComicPanel : Panel
{
    // step 0: 글자 배치(빈칸) -> step 1: 해금 화면 -> step 2: 컷 순서 맞추기
    int step;
    readonly int[] order = { 2, 0, 3, 1 };
    readonly string[] story = { "눈을 뜬 이현", "휴대폰을 켜본다", "고백했던 기억", "부끄러운 미소" };
    readonly List<int> clicked = new List<int>();
    string msg = "STEP 01. 단어를 고른 뒤 빈칸을 눌러 이야기를 완성하라.";
    readonly string[] words = { "미소", "아침", "고백", "휴대폰", "일" };
    readonly int[] fill = { -1, -1, -1, -1, -1 };
    readonly int[] ans = { 1, 4, 3, 2, 0 };
    int sel = -1;
    bool finished;      // 현재 단계 완료 여부
    float unlockT;      // 해금 연출 시간
    bool init;
    Texture2D[] cutTex;   // 컷 이미지 1~4 (이야기 순서 = 파일 번호 순서)

    public override bool IsMission { get { return true; } }

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 1000, 560);
        UI.Window(w, "만화 - 학과 소유의 액정타블렛");
        if (!init)
        {
            init = true;
            cutTex = new Texture2D[4];
            for (int k = 0; k < 4; k++) cutTex[k] = Resources.Load<Texture2D>("Art/Comic/cut" + (k + 1));
            if (g.comicStep >= 1) { step = 2; msg = "STEP 02. 컷을 끌어다 이야기의 흐름에 맞게 순서대로 배치하라."; }
        }

        if (step == 1) { DrawUnlock(w); return; }

        UI.Text(new Rect(w.x + 40, w.y + 60, 920, 30), msg, 19, finished ? UI.Green : UI.Gray);

        if (step == 0)
        {
            float x, y = w.y + 120;
            x = w.x + 40; Seg(ref x, y, "어느 날 "); Blank(ref x, y, 0); Seg(ref x, y, ", 이현은 눈을 떴다.");
            y += 56; x = w.x + 40; Seg(ref x, y, "어제 있었던 "); Blank(ref x, y, 1); Seg(ref x, y, "이 거짓말 같았던 이현은 "); Blank(ref x, y, 2); Seg(ref x, y, "을 켜본다.");
            y += 56; x = w.x + 40; Seg(ref x, y, "좋아하던 아이에게 "); Blank(ref x, y, 3); Seg(ref x, y, "을 했고, 받아주었던 기억.");
            y += 56; x = w.x + 40; Seg(ref x, y, "꿈이 아니라 현실이라는 걸 확인한 이현은 부끄러운 "); Blank(ref x, y, 4); Seg(ref x, y, "를 짓는다.");

            Rect lk = new Rect(w.x + 40, w.yMax - 70, 330, 46);
            UI.Fill(lk, new Color(0f, 0f, 0f, 0.35f));
            UI.Outline(lk, UI.Gray, 2f);
            UI.Text(lk, "STEP 02  컷 순서 맞추기  (잠김)", 18, UI.Gray, TextAnchor.MiddleCenter);

            for (int i = 0; i < 5; i++)
            {
                Rect b = new Rect(w.x + 60 + i * 150, w.y + 390, 130, 46);
                if (UI.Btn(b, words[i], 22, sel == i ? UI.Green : UI.Yellow)) sel = i;
            }
            if (!finished && UI.Btn(new Rect(w.xMax - 260, w.yMax - 70, 220, 46), "확인", 22))
            {
                bool ok = true;
                for (int i = 0; i < 5; i++) if (fill[i] != ans[i]) ok = false;
                if (ok) { finished = true; g.comicStep = 1; msg = "STEP 01 완료!"; }
                else msg = "아직 맞지 않는 단어가 있다.";
            }
            if (finished && UI.Btn(new Rect(w.xMax - 260, w.yMax - 70, 220, 46), "다음", 22))
            {
                step = 1; finished = false; unlockT = 0f;
            }
        }
        else
        {
            DrawCuts(g, w);
        }
    }

    // STEP 02: 컷을 끌어다 이야기 순서대로 칸에 배치 (파일 번호 1~4 = 정답 순서)
    readonly int[] slot = { -1, -1, -1, -1 };   // 칸 i 에 들어 있는 컷 번호(-1: 비어 있음)
    int dragCut = -1, dragFrom = -1;            // 들고 있는 컷, 출발한 칸(-1: 아래 대기 줄)
    Vector2 grab;

    static Rect SlotRect(Rect w, int i) { return new Rect(w.x + 60 + i * 220, w.y + 100, 200, 200); }
    Rect HomeRect(Rect w, int cut)
    {
        int j = System.Array.IndexOf(order, cut);
        return new Rect(w.x + 95 + j * 230, w.y + 335, 150, 150);
    }

    bool InSlot(int cut) { for (int i = 0; i < 4; i++) if (slot[i] == cut) return true; return false; }

    void DrawCut(Rect r, int cut)
    {
        UI.Fill(r, Color.white);
        if (cutTex != null && cutTex[cut] != null) GUI.DrawTexture(r, cutTex[cut], ScaleMode.ScaleToFit, true);
        UI.Outline(r, new Color(0.15f, 0.2f, 0.9f), 3f);
    }

    void DrawCuts(GameController g, Rect w)
    {
        Event e = Event.current;
        Vector2 m = e.mousePosition;

        // 빈 칸
        for (int i = 0; i < 4; i++)
        {
            Rect r = SlotRect(w, i);
            UI.Fill(r, new Color(1, 1, 1, 0.07f));
            UI.Outline(r, new Color(0.55f, 0.6f, 1f, 0.8f), 2f);
        }

        // 집기
        if (e.type == EventType.MouseDown && e.button == 0 && !finished && dragCut < 0)
        {
            for (int i = 0; i < 4 && dragCut < 0; i++)
            {
                Rect r = SlotRect(w, i);
                if (slot[i] >= 0 && r.Contains(m)) { dragCut = slot[i]; dragFrom = i; slot[i] = -1; grab = m - new Vector2(r.x, r.y); Sfx.Click(); e.Use(); }
            }
            for (int k = 0; k < 4 && dragCut < 0; k++)
            {
                Rect r = HomeRect(w, k);
                if (!InSlot(k) && r.Contains(m)) { dragCut = k; dragFrom = -1; grab = m - new Vector2(r.x, r.y); Sfx.Click(); e.Use(); }
            }
        }

        // 놓기
        if (e.type == EventType.MouseUp && dragCut >= 0)
        {
            int target = -1;
            for (int i = 0; i < 4; i++) if (SlotRect(w, i).Contains(m)) target = i;
            if (target < 0)
            {
                if (dragFrom >= 0) slot[dragFrom] = dragCut;   // 엉뚱한 곳 -> 원래 자리로 튕겨 돌아감
            }
            else
            {
                Sfx.Click();
                int other = slot[target];
                slot[target] = dragCut;
                if (other >= 0 && dragFrom >= 0) slot[dragFrom] = other;   // 칸끼리는 서로 교환
                bool full = true;
                for (int i = 0; i < 4; i++) if (slot[i] < 0) full = false;
                if (full)
                {
                    bool ok = true;
                    for (int i = 0; i < 4; i++) if (slot[i] != i) ok = false;
                    if (ok) { finished = true; msg = "이야기가 완성됐다!"; }
                    else msg = "순서가 맞지 않다. 컷을 끌어서 다시 배치해보자.";
                }
            }
            dragCut = -1; dragFrom = -1;
            e.Use();
        }

        // 그리기
        for (int i = 0; i < 4; i++) if (slot[i] >= 0) DrawCut(SlotRect(w, i), slot[i]);
        for (int k = 0; k < 4; k++) if (!InSlot(k) && k != dragCut) DrawCut(HomeRect(w, k), k);
        if (dragCut >= 0) DrawCut(new Rect(m.x - grab.x, m.y - grab.y, 150, 150), dragCut);

        if (finished && UI.Btn(new Rect(w.xMax - 260, w.yMax - 70, 220, 46), "과제 완료", 22))
        {
            g.Complete(2);
            close = true;
        }
    }

    // STEP 01 완료 -> STEP 02 가 잠금에서 풀리는 연출
    void DrawUnlock(Rect w)
    {
        unlockT += Time.unscaledDeltaTime;
        bool open = unlockT > 0.9f;

        Rect a = new Rect(w.x + 60, w.y + 150, 400, 230);
        Rect b = new Rect(w.x + 540, w.y + 150, 400, 230);

        UI.Fill(a, new Color(0.2f, 0.45f, 0.3f, 0.35f));
        UI.Outline(a, UI.Green, 3f);
        UI.Text(new Rect(a.x, a.y + 40, a.width, 40), "STEP 01", 26, UI.Green, TextAnchor.MiddleCenter, true);
        UI.Text(new Rect(a.x, a.y + 100, a.width, 40), "글자 배치", 22, Color.white, TextAnchor.MiddleCenter);
        UI.Text(new Rect(a.x, a.y + 160, a.width, 40), "완료", 24, UI.Green, TextAnchor.MiddleCenter, true);

        UI.Fill(b, open ? new Color(0.15f, 0.2f, 0.9f, 0.35f) : new Color(0f, 0f, 0f, 0.35f));
        UI.Outline(b, open ? UI.Yellow : UI.Gray, 3f);
        UI.Text(new Rect(b.x, b.y + 40, b.width, 40), "STEP 02", 26, open ? UI.Yellow : UI.Gray, TextAnchor.MiddleCenter, true);
        UI.Text(new Rect(b.x, b.y + 100, b.width, 40), "컷 순서 맞추기", 22, open ? Color.white : UI.Gray, TextAnchor.MiddleCenter);
        UI.Text(new Rect(b.x, b.y + 160, b.width, 40), open ? "해금!" : "잠금 해제 중...", 24, open ? UI.Yellow : UI.Gray, TextAnchor.MiddleCenter, true);

        UI.Text(new Rect(w.x + 40, w.y + 60, 920, 30), open ? "다음 단계가 해금되었다." : "STEP 01 클리어!", 19, UI.Green);

        if (open && UI.Btn(new Rect(w.xMax - 280, w.yMax - 70, 240, 46), "STEP 02 시작", 22))
        {
            step = 2;
            msg = "STEP 02. 컷을 끌어다 이야기의 흐름에 맞게 순서대로 배치하라.";
        }
    }

    void Seg(ref float x, float y, string t)
    {
        GUIStyle st = UI.Style(22, TextAnchor.MiddleLeft, false, Color.white, false);
        float wd = st.CalcSize(new GUIContent(t)).x;
        GUI.Label(new Rect(x, y, wd + 2, 40), t, st);
        x += wd;
    }

    void Blank(ref float x, float y, int b)
    {
        Rect r = new Rect(x + 4, y, 110, 40);
        bool filled = fill[b] >= 0;
        if (UI.Btn(r, filled ? words[fill[b]] : "______", 20, filled ? new Color(0.7f, 0.8f, 1f) : new Color(0.45f, 0.5f, 0.85f)) && !finished)
        {
            if (sel >= 0)
            {
                for (int i = 0; i < 5; i++) if (fill[i] == sel) fill[i] = -1;
                fill[b] = sel;
                sel = -1;
            }
            else if (filled) fill[b] = -1;
        }
        x += 120;
    }
}

// ------------------------------------------------------------------ 교양 출석 대체 과제
public class QuizPanel : Panel
{
    static readonly string[] Q =
    {
        "Faker의 데뷔 년도는?",
        "Faker의 첫 Worlds(롤드컵) 우승 년도는?",
        "Faker의 MSI 우승 횟수는?",
        "T1의 2024년 로스터로 알맞은 것은?",
    };
    static readonly string[][] O =
    {
        new[] { "2011", "2012", "2013", "2014" },
        new[] { "2013", "2014", "2015", "2016" },
        new[] { "1회", "2회", "3회", "4회" },
        new[] { "제오페구케 (Zeus·Oner·Faker·Gumayusi·Keria)", "제오페페케 (Zeus·Oner·Faker·Payz·Keria)", "칸커페테에 (Khan·Cuzz·Faker·Teddy·Effort)", "칸쿨페테에 (Keria·Canna·Faker·Teddy·Effort)" },
    };
    static readonly int[] A = { 2, 0, 1, 0 };

    int q;
    string msg = "교양 서적에서 단서를 찾아 풀자. (책은 교실 위쪽 책상에 있다)";
    bool finished;

    public override bool IsMission { get { return true; } }

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 1000, 560);
        UI.Window(w, "교양 출석 대체 과제 : E-SPORTS의 역사");
        if (!finished)
        {
            UI.Text(new Rect(w.x + 40, w.y + 70, 920, 40), (q + 1) + " / 4.  " + Q[q], 28, Color.white, TextAnchor.UpperLeft, true);
            for (int i = 0; i < 4; i++)
            {
                Rect b = new Rect(w.x + 60, w.y + 140 + i * 74, 880, 60);
                if (UI.Btn(b, O[q][i], 22, new Color(0.85f, 0.88f, 1f)))
                {
                    if (i == A[q])
                    {
                        q++;
                        if (q >= 4) { finished = true; msg = "모든 문항을 맞혔다!"; }
                        else msg = "정답!";
                    }
                    else msg = "오답! 서적에서 다시 찾아보자.";
                    break;
                }
            }
        }
        else
        {
            UI.Text(new Rect(w.x, w.y + 200, w.width, 60), "출석 대체 과제 완료!", 40, UI.Green, TextAnchor.MiddleCenter, true);
            if (UI.Btn(new Rect(w.xMax - 260, w.yMax - 70, 220, 46), "과제 완료", 22))
            {
                g.Complete(3);
                close = true;
            }
        }
        UI.Text(new Rect(w.x + 40, w.yMax - 60, 600, 30), msg, 18, finished ? UI.Green : UI.Gray);
    }
}

// ------------------------------------------------------------------ 자판기 (집중력 회복)
public class VendingPanel : Panel
{
    int step;
    string msg = "집중력이 필요하다. 먼저 카드를 태그하자.";
    static readonly Color[] Cans =
    {
        new Color(0.9f,0.25f,0.25f), new Color(0.25f,0.45f,0.9f), new Color(0.35f,0.75f,0.4f), new Color(0.95f,0.8f,0.25f), new Color(0.9f,0.5f,0.55f),
        new Color(0.15f,0.15f,0.18f), new Color(0.95f,0.95f,0.97f), new Color(0.45f,0.25f,0.6f), new Color(0.4f,0.25f,0.15f), new Color(0.6f,0.5f,0.4f),
    };

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 780, 580);
        UI.Window(w, "자판기 - 집중력 회복");
        Rect body = new Rect(w.x + 40, w.y + 70, 480, 470);
        UI.Fill(body, new Color(0.08f, 0.09f, 0.12f));
        UI.Outline(body, UI.Gray, 2f);
        for (int i = 0; i < 10; i++)
        {
            int col = i % 5, row = i / 5;
            Rect c = new Rect(body.x + 24 + col * 90, body.y + 30 + row * 150, 66, 100);
            UI.Fill(c, Cans[i]);
            if (i == 6) UI.Text(c, "번개\n에너지", 16, UI.Ink, TextAnchor.MiddleCenter, true);
            bool target = i == 6;
            UI.Fill(new Rect(c.x + 18, c.yMax + 8, 30, 8), (target && step == 1) ? UI.Green : UI.Red);
            if (step >= 1 && UI.Clicked(c))
            {
                if (target)
                {
                    g.RefillFocus();
                    close = true;
                    return;
                }
                msg = "그 음료는 아니다. 번개 표시가 있는 흰색 캔을 뽑자.";
            }
        }
        Rect reader = new Rect(w.x + 560, w.y + 120, 180, 130);
        UI.Fill(reader, new Color(0.15f, 0.18f, 0.22f));
        UI.Outline(reader, step == 0 ? UI.Yellow : UI.Green, 3f);
        UI.Fill(new Rect(reader.x + 50, reader.y + 14, 80, 8), step == 0 ? UI.Red : UI.Green);
        UI.Text(reader, step == 0 ? "카드 태그" : "결제 완료", 22, Color.white, TextAnchor.MiddleCenter, true);
        if (step == 0 && UI.Clicked(reader))
        {
            step = 1;
            msg = "결제 완료. 번개 표시가 있는 흰색 에너지 드링크를 뽑자.";
        }
        UI.Text(new Rect(w.x + 40, w.yMax - 36, 700, 28), msg, 18, UI.Gray);
    }
}

// ------------------------------------------------------------------ 정전 (전기코드)
public class PowerPanel : Panel
{
    int selCord = -1;
    readonly int[] plugged = { -1, -1 }; // 코드 -> 콘센트
    readonly int[] socketOf = { -1, -1, -1, -1 }; // 콘센트 -> 코드
    string msg = "코드를 누른 뒤, 같은 색 콘센트를 눌러 연결하자.";
    bool finished;

    // 콘센트 색: 0 흰색, 1 검정, 2 흰색, 3 검정. 코드 색: 0 흰색, 1 검정
    static readonly int[] SocketColor = { 0, 1, 0, 1 };

    public override void Draw(GameController g, float W, float H)
    {
        Rect w = Win(W, H, 800, 520);
        UI.Window(w, "정전 - 전기코드");
        Rect box = new Rect(w.x + 80, w.y + 90, 360, 240);
        UI.Fill(box, new Color(0.45f, 0.46f, 0.55f));
        UI.Outline(box, new Color(0.7f, 0.72f, 0.8f), 3f);
        for (int i = 0; i < 4; i++)
        {
            Rect s = new Rect(box.x + 40 + (i % 2) * 160, box.y + 30 + (i / 2) * 100, 120, 80);
            bool white = SocketColor[i] == 0;
            UI.Fill(s, white ? new Color(0.92f, 0.92f, 0.95f) : new Color(0.12f, 0.12f, 0.14f));
            UI.Outline(s, new Color(0, 0, 0, 0.4f), 2f);
            if (socketOf[i] >= 0)
            {
                UI.Fill(new Rect(s.x + 20, s.y + 15, 80, 50), socketOf[i] == 0 ? Color.white : new Color(0.05f, 0.05f, 0.06f));
                UI.Text(s, "연결", 18, socketOf[i] == 0 ? UI.Ink : Color.white, TextAnchor.MiddleCenter, true);
            }
            if (!finished && UI.Clicked(s) && socketOf[i] < 0)
            {
                if (selCord < 0) msg = "먼저 아래의 코드를 선택하자.";
                else if (SocketColor[i] != selCord) { msg = "색이 맞지 않는 콘센트다!"; }
                else
                {
                    socketOf[i] = selCord;
                    plugged[selCord] = i;
                    selCord = -1;
                    msg = "연결했다!";
                    if (plugged[0] >= 0 && plugged[1] >= 0) { finished = true; msg = "모든 코드를 연결했다!"; }
                }
            }
        }
        for (int c = 0; c < 2; c++)
        {
            Rect r = new Rect(w.x + 520 + c * 120, w.y + 120, 90, 90);
            bool used = plugged[c] >= 0;
            UI.Fill(r, c == 0 ? new Color(0.95f, 0.95f, 0.97f) : new Color(0.1f, 0.1f, 0.12f));
            UI.Outline(r, selCord == c ? UI.Yellow : new Color(0.5f, 0.5f, 0.6f), selCord == c ? 4f : 2f);
            UI.Text(new Rect(r.x - 10, r.yMax + 6, 110, 24), used ? "연결됨" : (c == 0 ? "흰색 코드" : "검정 코드"), 16, UI.Gray, TextAnchor.UpperCenter);
            if (!finished && !used && UI.Clicked(r)) selCord = c;
        }
        UI.Text(new Rect(w.x + 40, w.yMax - 110, 720, 30), msg, 20, finished ? UI.Green : Color.white);
        if (finished && UI.Btn(new Rect(w.xMax - 260, w.yMax - 70, 220, 46), "전원 복구", 22))
        {
            g.FixPower();
            close = true;
        }
    }
}
