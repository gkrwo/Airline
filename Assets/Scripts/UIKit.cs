using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;

// UI를 코드로 만들 때 쓰는 도구 모음 (글꼴, 둥근 상자, 글자, 버튼)
public static class UIKit
{
    public static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.12f, 0.82f);
    public static readonly Color PanelSoft = new Color(0.08f, 0.09f, 0.12f, 0.5f);
    public static readonly Color ButtonColor = new Color(0.27f, 0.27f, 0.26f, 1f);
    public static readonly Color OnColor = new Color(0.06f, 0.43f, 0.34f, 1f);
    public static readonly Color SubText = new Color(0.71f, 0.70f, 0.66f, 1f);

    static TMP_FontAsset font; static bool fontChecked;
    static Sprite rounded, circle;

    public static TMP_FontAsset Font
    {
        get
        {
            if (!fontChecked)
            {
                fontChecked = true;
                font = Resources.Load<TMP_FontAsset>("Fonts/KoreanFont");
                if (font == null) Debug.LogWarning("Assets/Resources/Fonts/KoreanFont 글꼴을 못 찾았어요. 한글이 네모로 나올 수 있어요.");
            }
            return font;
        }
    }

    public static Sprite Rounded { get { if (rounded == null) rounded = MakeSprite(64, 20); return rounded; } }
    public static Sprite Circle { get { if (circle == null) circle = MakeSprite(128, 64); return circle; } }

    // 모서리가 둥근 흰색 그림을 코드로 그려요 (반지름이 절반이면 동그라미)
    static Sprite MakeSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var c = new Vector2(Mathf.Clamp(p.x, radius, size - radius), Mathf.Clamp(p.y, radius, size - radius));
                float a = Mathf.Clamp01(radius - Vector2.Distance(p, c) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        float b = radius * 2 < size ? radius : 0;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    public static RectTransform Node(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // 기준점(anchor) 위치에 붙이고, 거기서 pos 만큼 떨어뜨리고, 크기를 size 로
    public static RectTransform Place(this RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor; r.pivot = anchor;
        r.anchoredPosition = pos; r.sizeDelta = size;
        return r;
    }

    // 부모 크기에 꽉 채우기 (pad 만큼 안쪽 여백)
    public static void Fill(RectTransform r, float pad = 0f)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
    }

    public static Image MakePanel(string name, Transform parent, Color color)
    {
        var img = Node(name, parent).gameObject.AddComponent<Image>();
        img.sprite = Rounded; img.type = Image.Type.Sliced; img.color = color;
        return img;
    }

    public static Image MakeCircle(string name, Transform parent, Color color)
    {
        var img = Node(name, parent).gameObject.AddComponent<Image>();
        img.sprite = Circle; img.color = color;
        return img;
    }

    public static TextMeshProUGUI MakeLabel(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var t = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = Font;
        t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
        t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    public static Button MakeButton(string name, Transform parent, string label, float fontSize, System.Action onClick)
    {
        var img = MakePanel(name, parent, ButtonColor);
        var b = img.gameObject.AddComponent<Button>();
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => { onClick?.Invoke(); Deselect(); });
        Fill(MakeLabel("Label", img.transform, label, fontSize, Color.white).rectTransform);
        return b;
    }

    // 버튼을 누른 뒤 '선택됨' 상태를 풀어요 (안 풀면 브레이크 버튼이 메뉴 버튼을 또 누르는 일이 생겨요)
    public static void Deselect()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public static Canvas MakeCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        s.matchWidthOrHeight = 1f;
        return c;
    }

    // UI 버튼이 터치/클릭을 받으려면 EventSystem 이 하나 있어야 해요
    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}

// 돌리는 다이얼: 누르면 다음 칸, 끌면 손가락 따라 돌다가 가까운 칸에 딱 멈춰요
public class UIDial
{
    public int Index { get; private set; }
    readonly float[] angles;
    readonly RectTransform knob, pointer;
    readonly Image[] labelBg;
    readonly TextMeshProUGUI[] labelText;
    float shown, dragAngle;
    bool dragging, dragged;

    public UIDial(Transform parent, bool leftSide, string[] names, float[] angles, int start)
    {
        this.angles = angles;
        var anchor = leftSide ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        var root = UIKit.Node("Dial", parent).Place(anchor, new Vector2(leftSide ? 30f : -30f, 20f), new Vector2(320f, 240f));

        var rim = UIKit.MakeCircle("Rim", root, new Color(0.53f, 0.53f, 0.5f, 0.95f));
        knob = rim.rectTransform.Place(new Vector2(0.5f, 0f), Vector2.zero, new Vector2(136f, 136f));
        var face = UIKit.MakeCircle("Face", rim.transform, new Color(0.17f, 0.17f, 0.16f, 1f));
        face.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 124f));
        face.raycastTarget = false;

        foreach (float a in angles)   // 칸마다 작은 눈금
        {
            var tick = UIKit.Node("Tick", face.transform);
            tick.anchorMin = tick.anchorMax = new Vector2(0.5f, 0.5f); tick.pivot = new Vector2(0.5f, 0f);
            float rad = a * Mathf.Deg2Rad;
            tick.anchoredPosition = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 46f;
            tick.sizeDelta = new Vector2(4f, 12f); tick.localEulerAngles = new Vector3(0f, 0f, -a);
            var ti = tick.gameObject.AddComponent<Image>(); ti.color = UIKit.SubText; ti.raycastTarget = false;
        }

        pointer = UIKit.Node("Pointer", face.transform);
        pointer.anchorMin = pointer.anchorMax = new Vector2(0.5f, 0.5f); pointer.pivot = new Vector2(0.5f, 0f);
        pointer.anchoredPosition = Vector2.zero; pointer.sizeDelta = new Vector2(8f, 50f);
        var pi = pointer.gameObject.AddComponent<Image>(); pi.color = Color.white; pi.raycastTarget = false;
        var cap = UIKit.MakeCircle("Cap", face.transform, new Color(0.53f, 0.53f, 0.5f, 1f));
        cap.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f)); cap.raycastTarget = false;

        int n = names.Length;
        labelBg = new Image[n]; labelText = new TextMeshProUGUI[n];
        for (int i = 0; i < n; i++)
        {
            float rad = angles[i] * Mathf.Deg2Rad;
            var bg = UIKit.MakePanel("Label " + names[i], knob, UIKit.PanelSoft);
            bg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 130f, new Vector2(118f, 46f));
            var b = bg.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            int idx = i;
            b.onClick.AddListener(() => { Set(idx); UIKit.Deselect(); });
            var t = UIKit.MakeLabel("Text", bg.transform, names[i], 24f, UIKit.SubText);
            UIKit.Fill(t.rectTransform);
            labelBg[i] = bg; labelText[i] = t;
        }

        var et = rim.gameObject.AddComponent<EventTrigger>();
        Add(et, EventTriggerType.PointerDown, d => dragged = false);
        Add(et, EventTriggerType.BeginDrag, d => { dragging = true; dragged = true; dragAngle = shown; });
        Add(et, EventTriggerType.Drag, d =>
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(knob, d.position, d.pressEventCamera, out var p)) return;
            p -= knob.rect.center;
            if (p.sqrMagnitude < 100f) return;
            dragAngle = Mathf.Clamp(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, Min - 10f, Max + 10f);
        });
        Add(et, EventTriggerType.EndDrag, d => { dragging = false; Set(Nearest(dragAngle)); });
        Add(et, EventTriggerType.PointerClick, d => { if (!dragged) Set((Index + 1) % angles.Length); });

        Set(start);
        shown = angles[start];
    }

    float Min { get { float m = angles[0]; foreach (var a in angles) m = Mathf.Min(m, a); return m; } }
    float Max { get { float m = angles[0]; foreach (var a in angles) m = Mathf.Max(m, a); return m; } }

    int Nearest(float a)
    {
        int best = 0;
        for (int i = 1; i < angles.Length; i++)
            if (Mathf.Abs(angles[i] - a) < Mathf.Abs(angles[best] - a)) best = i;
        return best;
    }

    public void Set(int i)
    {
        Index = i;
        for (int k = 0; k < labelBg.Length; k++)
        {
            bool on = k == i;
            labelBg[k].color = on ? UIKit.OnColor : UIKit.PanelSoft;
            labelText[k].color = on ? Color.white : UIKit.SubText;
        }
    }

    // 매 프레임 바늘을 부드럽게 돌려요
    public void Tick()
    {
        float target = dragging ? dragAngle : angles[Index];
        shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        pointer.localEulerAngles = new Vector3(0f, 0f, -shown);
    }

    static void Add(EventTrigger et, EventTriggerType type, System.Action<PointerEventData> action)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(d => action((PointerEventData)d));
        et.triggers.Add(e);
    }
}