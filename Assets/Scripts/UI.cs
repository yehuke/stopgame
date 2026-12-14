using System.Collections.Generic;
using UnityEngine;

// 효과음(클릭, 미션 성공, 문): Resources/Audio/Sfx 의 클립을 한 곳에서 재생 (모든 소리의 크기가 비슷하도록 미리 맞춰 둠)
public static class Sfx
{
    static AudioSource src;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    public static void Play(string name, float vol = 1f)
    {
        if (src == null)
        {
            GameObject go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
        }
        AudioClip c;
        if (!clips.TryGetValue(name, out c) || c == null) { c = Resources.Load<AudioClip>("Audio/Sfx/" + name); clips[name] = c; }
        if (c != null) src.PlayOneShot(c, vol);
    }

    public static void Click() { Play("click", 0.9f); }
    public static void Success() { Play("success", 0.9f); }
    public static void Door() { Play("door", 0.9f); }
}

// OnGUI 기반 간단 UI 도우미 (한글 폰트는 OS 폰트를 사용)
public static class UI
{
    static Font font;
    static Texture2D px;
    static readonly Dictionary<string, GUIStyle> cache = new Dictionary<string, GUIStyle>();

    public static readonly Color Yellow = new Color(0.98f, 0.82f, 0.25f);
    public static readonly Color Navy = new Color(0.06f, 0.07f, 0.16f, 0.97f);
    public static readonly Color Ink = new Color(0.1f, 0.1f, 0.15f);
    public static readonly Color Gray = new Color(0.6f, 0.62f, 0.7f);
    public static readonly Color Green = new Color(0.45f, 0.9f, 0.6f);
    public static readonly Color Red = new Color(1f, 0.4f, 0.45f);

    static Font fontTitle;

    // 본문: Apple SD Gothic Neo Light / 제목(굵게): Apple SD Gothic Neo ExtraBold
    static Font GetFont(bool title)
    {
        if (font == null)
        {
            font = Resources.Load<Font>("Fonts/AppleSDGothicNeoL");
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
        }
        if (fontTitle == null)
        {
            fontTitle = Resources.Load<Font>("Fonts/AppleSDGothicNeoEB");
            if (fontTitle == null) fontTitle = font;
        }
        return title ? fontTitle : font;
    }

    static Texture2D Px()
    {
        if (px == null)
        {
            px = new Texture2D(1, 1);
            px.SetPixel(0, 0, Color.white);
            px.Apply();
        }
        return px;
    }

    public static GUIStyle Style(int size, TextAnchor anchor, bool bold, Color c, bool wrap)
    {
        string key = size + "|" + (int)anchor + "|" + bold + "|" + c + "|" + wrap;
        GUIStyle s;
        if (!cache.TryGetValue(key, out s))
        {
            s = new GUIStyle(GUI.skin.label);
            s.font = GetFont(bold);
            s.fontSize = size;
            s.alignment = anchor;
            s.fontStyle = FontStyle.Normal;
            s.wordWrap = wrap;
            s.normal.textColor = c;
            cache[key] = s;
        }
        return s;
    }

    static Texture2D circle;

    static Texture2D Circle()
    {
        if (circle == null)
        {
            const int N = 128;
            circle = new Texture2D(N, N, TextureFormat.RGBA32, false);
            Color[] px2 = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px2[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01((1f - d) * N * 0.5f));
                }
            circle.SetPixels(px2);
            circle.filterMode = FilterMode.Bilinear;
            circle.wrapMode = TextureWrapMode.Clamp;
            circle.Apply();
        }
        return circle;
    }

    // 사각형 영역에 꽉 차는 타원 (가로세로가 같으면 원)
    public static void Ellipse(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Circle());
        GUI.color = old;
    }

    public static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Px());
        GUI.color = old;
    }

    public static void Outline(Rect r, Color c, float t = 2f)
    {
        Fill(new Rect(r.x, r.y, r.width, t), c);
        Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
        Fill(new Rect(r.x, r.y, t, r.height), c);
        Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
    }

    public static void Text(Rect r, string t, int size = 20, Color? c = null,
        TextAnchor a = TextAnchor.UpperLeft, bool bold = false, bool wrap = false)
    {
        GUI.Label(r, t, Style(size, a, bold, c ?? Color.white, wrap));
    }

    public static bool Clicked(Rect r)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
        {
            e.Use();
            Sfx.Click();
            return true;
        }
        return false;
    }

    public static bool Btn(Rect r, string t, int size = 20, Color? bg = null, bool enabled = true)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        Color col = bg ?? Yellow;
        if (!enabled) col = new Color(0.35f, 0.36f, 0.42f);
        else if (hover) col = Color.Lerp(col, Color.white, 0.25f);
        Fill(r, col);
        Text(r, t, size, enabled ? Ink : new Color(0.65f, 0.66f, 0.72f), TextAnchor.MiddleCenter, true);
        return enabled && Clicked(r);
    }

    public static void Window(Rect r, string title, bool showEsc = true)
    {
        Fill(r, Navy);
        Outline(r, Yellow, 2f);
        Text(new Rect(r.x + 24, r.y + 14, r.width - 200, 36), title, 24, Yellow, TextAnchor.UpperLeft, true);
        if (showEsc)
            Text(new Rect(r.xMax - 180, r.y + 18, 160, 30), "ESC 닫기", 16, Gray, TextAnchor.UpperRight);
    }
}
