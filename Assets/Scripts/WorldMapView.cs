using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// 세계지도 화면: 공항 점, 노선(지구 둘레를 따라 가장 짧은 길) 선
// - 노선을 고르면 그 노선이 한눈에 보이게 부드럽게 확대·이동해요
// - 끌어서 이동, 마우스 휠·두 손가락(핀치)·+/- 버튼으로 확대·축소
// - '맞춤' 버튼을 누르면 다시 자동으로 맞춰요
public class WorldMapView
{
    public RectTransform Area { get; }
    public System.Action<AirportDatabase.Info> OnPick;   // 공항 점을 누르면 불려요

    static readonly Color RouteColor = new Color(0.93f, 0.45f, 0.62f, 1f);
    const int Segments = 48;
    const float MaxZoom = 16f;   // 가장 작게 볼 때보다 몇 배까지 확대할 수 있는지

    readonly RawImage image;
    readonly RectTransform routeLayer, dotLayer;
    readonly List<Dot> dots = new List<Dot>();
    readonly List<RectTransform> segs = new List<RectTransform>();
    readonly Dictionary<int, Vector2> pointers = new Dictionary<int, Vector2>();   // 지도를 누르고 있는 손가락들
    readonly List<Rect> placedLabels = new List<Rect>();
    List<Vector2> arc;                     // 노선 위의 점들 (x = 경도, y = 위도)
    AirportDatabase.Info from, to;
    float centerLon, centerLat, scale = -1f;   // scale = 1도가 화면에서 몇 픽셀인지
    float minScale = 1f;
    bool manual;                           // 직접 움직였으면 자동 맞춤을 멈춰요

    class Dot
    {
        public AirportDatabase.Info info;
        public int order;
        public float size;
        public RectTransform root;
        public Image img;
        public TextMeshProUGUI label;
    }

    public WorldMapView(Transform parent)
    {
        var bg = UIKit.MakePanel("WorldMap", parent, new Color(0.055f, 0.11f, 0.153f, 1f));   // 바다색
        Area = bg.rectTransform;
        bg.gameObject.AddComponent<RectMask2D>();

        image = UIKit.Node("Map", Area).gameObject.AddComponent<RawImage>();
        UIKit.Fill(image.rectTransform);
        image.raycastTarget = false;
        var tex = Resources.Load<Texture2D>("UI/WorldMap");
        if (tex != null)
        {
            tex.wrapModeU = TextureWrapMode.Repeat;   // 좌우는 끝없이 이어지게
            tex.wrapModeV = TextureWrapMode.Clamp;
            image.texture = tex;
        }
        else
        {
            image.enabled = false;
            Debug.LogWarning("Assets/Resources/UI/WorldMap.png 그림을 못 찾았어요");
        }

        routeLayer = Layer("Route");
        dotLayer = Layer("Airports");
        for (int i = 0; i < Segments; i++)
        {
            var s = UIKit.Node("Seg", routeLayer);
            s.anchorMin = s.anchorMax = new Vector2(0.5f, 0.5f);
            s.pivot = new Vector2(0f, 0.5f);
            var img = s.gameObject.AddComponent<Image>();
            img.color = RouteColor; img.raycastTarget = false;
            s.gameObject.SetActive(false);
            segs.Add(s);
        }
        foreach (var a in AirportDatabase.All) MakeDot(a);

        // 끌기·핀치·휠
        var et = bg.gameObject.AddComponent<EventTrigger>();
        Add(et, EventTriggerType.PointerDown, e => pointers[e.pointerId] = ToLocal(e));
        Add(et, EventTriggerType.PointerUp, e => pointers.Remove(e.pointerId));
        Add(et, EventTriggerType.EndDrag, e => pointers.Remove(e.pointerId));
        Add(et, EventTriggerType.Drag, OnDrag);
        Add(et, EventTriggerType.Scroll, e =>
        {
            if (e.scrollDelta.y != 0f) ZoomAt(ToLocal(e), e.scrollDelta.y > 0f ? 1.25f : 0.8f);
        });

        // 오른쪽 위 버튼들
        Btn("+", 34f, -12f, () => ZoomAt(Vector2.zero, 1.5f));
        Btn("-", 34f, -84f, () => ZoomAt(Vector2.zero, 1f / 1.5f));
        Btn("맞춤", 22f, -156f, Fit);
    }

    void Btn(string label, float fontSize, float y, System.Action onClick)
    {
        UIKit.MakeButton("Btn " + label, Area, label, fontSize, onClick).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 1f), new Vector2(-12f, y), new Vector2(64f, 64f));
    }

    RectTransform Layer(string name)
    {
        var r = UIKit.Node(name, Area);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = Vector2.zero;
        return r;
    }

    void MakeDot(AirportDatabase.Info a)
    {
        var root = UIKit.Node("Dot " + a.code, dotLayer);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(60f, 60f);
        var hit = root.gameObject.AddComponent<Image>();   // 손가락으로 누르기 쉬운 넓은 투명 영역
        hit.color = Color.clear;
        var b = root.gameObject.AddComponent<Button>();
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { OnPick?.Invoke(a); UIKit.Deselect(); });

        var img = UIKit.MakeCircle("Dot", root, Color.white);
        img.raycastTarget = false;
        img.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
        var label = UIKit.MakeLabel("Code", root, a.code, 22f, Color.white, TextAlignmentOptions.Left);
        label.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(116f, 0f), new Vector2(200f, 30f));
        dots.Add(new Dot { info = a, order = dots.Count, size = 16f, root = root, img = img, label = label });
    }

    // 공항 점의 색·크기·이름표 (큰 점일수록 이름표가 우선으로 보여요)
    public void SetDot(string code, Color color, float size, string text)
    {
        foreach (var d in dots)
        {
            if (d.info.code != code) continue;
            d.size = size;
            d.img.color = color;
            d.img.rectTransform.sizeDelta = new Vector2(size, size);
            d.label.text = text;
            d.label.color = Color.Lerp(color, Color.white, 0.4f);
        }
    }

    // 보여줄 노선 (to 가 null 이면 출발 공항 주변만). 노선이 바뀌면 자동 맞춤으로 돌아가요
    public void SetRoute(AirportDatabase.Info from, AirportDatabase.Info to)
    {
        if (this.from == from && this.to == to) return;
        this.from = from;
        this.to = to;
        arc = (from != null && to != null) ? Arc(from, to, Segments) : null;
        manual = false;
    }

    // 자동 맞춤으로 돌아가기
    public void Fit() => manual = false;

    // ---------- 직접 움직이기 ----------
    Vector2 ToLocal(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(Area, e.position, null, out var p);
        return p - Area.rect.center;
    }

    void OnDrag(PointerEventData e)
    {
        Vector2 p = ToLocal(e);
        if (!pointers.TryGetValue(e.pointerId, out var old)) { pointers[e.pointerId] = p; return; }

        if (pointers.Count >= 2)
        {
            // 두 손가락: 벌리면 확대, 오므리면 축소
            foreach (var kv in pointers)
            {
                if (kv.Key == e.pointerId) continue;
                Vector2 other = kv.Value;
                float before = Vector2.Distance(old, other), after = Vector2.Distance(p, other);
                if (before > 10f) ZoomAt((old + other) * 0.5f, after / before);
                Pan((p - old) * 0.5f);
                break;
            }
        }
        else Pan(p - old);   // 한 손가락: 이동
        pointers[e.pointerId] = p;
    }

    void Pan(Vector2 delta)
    {
        if (scale <= 0f) return;
        centerLon -= delta.x / scale;
        centerLat -= delta.y / scale;
        manual = true;
    }

    // p 지점을 기준으로 확대·축소 (그 지점의 땅은 제자리에 있어요)
    void ZoomAt(Vector2 p, float factor)
    {
        if (scale <= 0f) return;
        float lon = centerLon + p.x / scale, lat = centerLat + p.y / scale;
        scale = Mathf.Clamp(scale * factor, minScale, minScale * MaxZoom);
        centerLon = lon - p.x / scale;
        centerLat = lat - p.y / scale;
        manual = true;
    }

    // ---------- 매 프레임 ----------
    public void Tick(float dt)
    {
        Vector2 size = Area.rect.size;
        if (size.x < 10f || size.y < 10f) return;
        minScale = Mathf.Max(size.x / 360f, size.y / 180f);   // 이보다 작으면 지도 밖이 보여요

        if (!manual)
        {
            // 어디를 얼마나 크게 볼지 정하기
            float tLon = 0f, tLat = 20f, tScale = minScale;
            if (arc != null)
            {
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                foreach (var pt in arc)
                {
                    x0 = Mathf.Min(x0, pt.x); x1 = Mathf.Max(x1, pt.x);
                    y0 = Mathf.Min(y0, pt.y); y1 = Mathf.Max(y1, pt.y);
                }
                tLon = (x0 + x1) * 0.5f;
                tLat = (y0 + y1) * 0.5f;
                float spanX = Mathf.Max(x1 - x0, 3f) * 1.5f, spanY = Mathf.Max(y1 - y0, 3f) * 1.6f;
                tScale = Mathf.Clamp(Mathf.Min(size.x / spanX, size.y / spanY), minScale, minScale * 8f);
            }
            else if (from != null) { tLon = from.lon; tLat = from.lat; }

            // 부드럽게 따라가기
            if (scale < 0f) { scale = tScale; centerLon = tLon; centerLat = tLat; }
            float k = 1f - Mathf.Exp(-6f * dt);
            tLon = Unwrap(tLon, centerLon);
            centerLon = Mathf.Lerp(centerLon, tLon, k);
            centerLat = Mathf.Lerp(centerLat, tLat, k);
            scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(scale), Mathf.Log(tScale), k));
        }

        scale = Mathf.Clamp(scale, minScale, minScale * MaxZoom);
        float half = size.y / (2f * scale);
        centerLat = Mathf.Clamp(centerLat, -90f + half, 90f - half);
        centerLon = Mathf.Repeat(centerLon + 180f, 360f) - 180f;

        // 지도 그림에서 보여줄 부분
        float wDeg = size.x / scale, hDeg = size.y / scale;
        image.uvRect = new Rect((centerLon - wDeg * 0.5f + 180f) / 360f, (centerLat - hDeg * 0.5f + 90f) / 180f, wDeg / 360f, hDeg / 180f);

        foreach (var d in dots) d.root.anchoredPosition = Local(Unwrap(d.info.lon, centerLon), d.info.lat);
        HideOverlappingLabels();

        // 노선 선
        int n = arc != null ? arc.Count - 1 : 0;
        for (int i = 0; i < segs.Count; i++) segs[i].gameObject.SetActive(i < n);
        if (arc != null)
        {
            float shift = Unwrap(arc[0].x, centerLon) - arc[0].x;
            Vector2 prev = Local(arc[0].x + shift, arc[0].y);
            for (int i = 1; i < arc.Count && i - 1 < segs.Count; i++)
            {
                Vector2 cur = Local(arc[i].x + shift, arc[i].y);
                Vector2 dlt = cur - prev;
                var s = segs[i - 1];
                s.anchoredPosition = prev;
                s.sizeDelta = new Vector2(dlt.magnitude + 2f, 4f);
                s.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dlt.y, dlt.x) * Mathf.Rad2Deg);
                prev = cur;
            }
        }
    }

    // 이름표끼리 겹치면 덜 중요한(작은 점) 쪽 이름표를 숨겨요
    void HideOverlappingLabels()
    {
        dots.Sort((a, b) => a.size != b.size ? b.size.CompareTo(a.size) : a.order.CompareTo(b.order));
        placedLabels.Clear();
        foreach (var d in dots)
        {
            if (string.IsNullOrEmpty(d.label.text)) { d.label.enabled = false; continue; }
            Vector2 p = d.root.anchoredPosition;
            var r = new Rect(p.x + 14f, p.y - 14f, d.label.preferredWidth + 4f, 28f);
            bool hit = false;
            foreach (var o in placedLabels) if (o.Overlaps(r)) { hit = true; break; }
            d.label.enabled = !hit;
            if (!hit) placedLabels.Add(r);
        }
    }

    Vector2 Local(float lon, float lat) => new Vector2((lon - centerLon) * scale, (lat - centerLat) * scale);

    // 경도를 기준값에 가장 가까운 쪽으로 (예: 기준 170 이면 -170 → 190)
    static float Unwrap(float lon, float reference) => lon + 360f * Mathf.Round((reference - lon) / 360f);

    // 지구 둘레를 따라 가는 가장 짧은 길 (대권 항로) 위의 점들
    static List<Vector2> Arc(AirportDatabase.Info a, AirportDatabase.Info b, int n)
    {
        Vector3 p = Unit(a.lat, a.lon), q = Unit(b.lat, b.lon);
        var pts = new List<Vector2>(n + 1);
        float prevLon = a.lon;
        for (int i = 0; i <= n; i++)
        {
            Vector3 v = Vector3.Slerp(p, q, i / (float)n).normalized;
            float lat = Mathf.Asin(Mathf.Clamp(v.y, -1f, 1f)) * Mathf.Rad2Deg;
            float lon = Unwrap(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, prevLon);
            prevLon = lon;
            pts.Add(new Vector2(lon, lat));
        }
        return pts;
    }

    static Vector3 Unit(float lat, float lon)
    {
        float la = lat * Mathf.Deg2Rad, lo = lon * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(la) * Mathf.Sin(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Cos(lo));
    }

    static void Add(EventTrigger et, EventTriggerType type, System.Action<PointerEventData> action)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(d => action((PointerEventData)d));
        et.triggers.Add(e);
    }
}
