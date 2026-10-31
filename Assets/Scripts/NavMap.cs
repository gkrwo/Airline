using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 노선 지도 (중간 거리): 내 비행기는 아래쪽에 있고, 내가 가는 방향이 항상 위쪽이에요
public class NavMap
{
    static readonly float[] Ranges = { 5000f, 10000f, 20000f, 40000f };   // 비행기 ~ 지도 위쪽 끝 거리 (m)
    static readonly Color Magenta = new Color(0.83f, 0.33f, 0.49f, 1f);
    static readonly Color Teal = new Color(0.36f, 0.79f, 0.65f, 0.8f);
    static readonly Color Yellow = new Color(0.98f, 0.78f, 0.46f, 1f);
    static Sprite ringSprite;

    readonly AirplaneController plane;
    readonly Autopilot autopilot;
    readonly RectTransform area, rwyLayer, hdgLine, wptLine, wptDot;
    readonly TextMeshProUGUI rangeText, ringText, wptLabel, infoText;
    readonly GameObject wptButton;
    readonly Vector2 planePos;
    readonly float radiusPx;
    readonly List<Airport> shown = new List<Airport>();
    readonly List<RectTransform> rwys = new List<RectTransform>();
    readonly List<TextMeshProUGUI> rwyLabels = new List<TextMeshProUGUI>();
    int rangeIndex = 1;
    GameObject waypoint;
    float findTimer, wptBearing;

    public NavMap(Transform parent, Vector2 topLeft, Vector2 size, AirplaneController plane, Autopilot autopilot)
    {
        this.plane = plane;
        this.autopilot = autopilot;
        var bg = UIKit.MakePanel("NavMap", parent, new Color(0.03f, 0.03f, 0.04f, 1f));
        area = bg.rectTransform.Place(new Vector2(0f, 1f), topLeft, size);
        bg.gameObject.AddComponent<RectMask2D>();   // 지도 밖으로 나간 그림은 잘라내요
        planePos = new Vector2(0f, -size.y * 0.5f + 40f);
        radiusPx = size.y - 56f;

        Ring(radiusPx, new Color(1f, 1f, 1f, 0.25f));
        Ring(radiusPx * 0.5f, new Color(1f, 1f, 1f, 0.15f));
        float d = radiusPx * 0.5f * 0.707f;
        ringText = UIKit.MakeLabel("RingText", area, "", 20f, UIKit.SubText);
        ringText.rectTransform.Place(new Vector2(0.5f, 0.5f), planePos + new Vector2(d + 40f, d), new Vector2(90f, 26f));

        rwyLayer = Layer("Runways");
        hdgLine = Line("HdgLine", Teal, 3f);
        wptLine = Line("WptLine", Magenta, 3f);
        wptDot = UIKit.MakeCircle("Wpt", area, Magenta).rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
        wptLabel = UIKit.MakeLabel("WptLabel", area, "WPT", 20f, Magenta);
        wptLabel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 26f));

        var icon = Layer("Plane");   // 노란 비행기 모양
        icon.anchoredPosition = planePos;
        Bar(icon, new Vector2(0f, 0f), new Vector2(6f, 30f));
        Bar(icon, new Vector2(0f, 4f), new Vector2(30f, 6f));
        Bar(icon, new Vector2(0f, -11f), new Vector2(14f, 4f));

        var rangeBtn = UIKit.MakeButton("Range", area, "", 22f, CycleRange);
        rangeBtn.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(110f, 40f));
        rangeText = rangeBtn.GetComponentInChildren<TextMeshProUGUI>();
        rangeText.text = $"{Ranges[rangeIndex] / 1000f:0} km";

        infoText = UIKit.MakeLabel("Info", area, "", 22f, Color.white, TextAlignmentOptions.Left);
        infoText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(12f, 10f), new Vector2(280f, 34f));

        if (autopilot != null)
        {
            var b = UIKit.MakeButton("WptHdg", area, "WPT 방향으로", 22f, () => autopilot.targetHdg = Mathf.Round(wptBearing) % 360f);
            b.GetComponent<RectTransform>().Place(new Vector2(1f, 0f), new Vector2(-10f, 10f), new Vector2(170f, 40f));
            wptButton = b.gameObject;
        }
    }

    public void Tick()
    {
        if (plane == null) return;
        foreach (var ap in Airport.All)
            if (!shown.Contains(ap)) AddRunway(ap);

        float range = Ranges[rangeIndex];
        float k = radiusPx / range;   // 1m 가 지도에서 몇 픽셀인지
        Vector3 p = plane.transform.position;
        float h = plane.transform.eulerAngles.y;
        float hr = h * Mathf.Deg2Rad, c = Mathf.Cos(hr), s = Mathf.Sin(hr);

        // 활주로
        for (int i = 0; i < shown.Count; i++)
        {
            var ap = shown[i];
            bool ok = ap != null && ap.isActiveAndEnabled;
            rwys[i].gameObject.SetActive(ok);
            rwyLabels[i].gameObject.SetActive(ok);
            if (!ok) continue;
            var t = ap.transform;
            Vector2 m = ToMap(t.position, p, c, s, k);
            rwys[i].anchoredPosition = m;
            rwys[i].sizeDelta = new Vector2(Mathf.Max(4f, t.localScale.x * k), Mathf.Max(8f, t.localScale.z * k));
            rwys[i].localEulerAngles = new Vector3(0f, 0f, -(t.eulerAngles.y - h));
            rwyLabels[i].rectTransform.anchoredPosition = m + new Vector2(0f, 24f);
            rwyLabels[i].text = $"{ap.code}  {Flat(t.position - p) / 1000f:0.0} km";
        }

        // 웨이포인트 (보라색)
        findTimer -= Time.unscaledDeltaTime;
        if (waypoint == null && findTimer <= 0f) { waypoint = GameObject.Find("WaypointMarker"); findTimer = 1f; }
        bool wpt = waypoint != null && waypoint.activeInHierarchy;
        wptDot.gameObject.SetActive(wpt);
        wptLine.gameObject.SetActive(wpt);
        wptLabel.gameObject.SetActive(wpt);
        if (wptButton != null) wptButton.SetActive(wpt);
        if (wpt)
        {
            Vector3 d = waypoint.transform.position - p;
            Vector2 m = ToMap(waypoint.transform.position, p, c, s, k);
            wptDot.anchoredPosition = m;
            wptLabel.rectTransform.anchoredPosition = m + new Vector2(0f, 22f);
            wptBearing = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
            SetLine(wptLine, planePos, Mathf.DeltaAngle(h, wptBearing), (m - planePos).magnitude);
            infoText.text = $"WPT {Flat(d) / 1000f:0.0} km · {Mathf.RoundToInt(wptBearing) % 360:000}°";
        }
        else infoText.text = "";

        // 오토파일럿 목표 방향 (청록색 선)
        bool showHdg = autopilot != null && autopilot.apOn;
        hdgLine.gameObject.SetActive(showHdg);
        if (showHdg) SetLine(hdgLine, planePos, Mathf.DeltaAngle(h, autopilot.targetHdg), radiusPx);

        ringText.text = $"{range * 0.5f / 1000f:0.#} km";
    }

    // 세상 위치 → 지도 위치 (내 방향이 위쪽이 되게 돌려요)
    Vector2 ToMap(Vector3 w, Vector3 p, float c, float s, float k)
    {
        float dx = w.x - p.x, dz = w.z - p.z;
        return planePos + new Vector2(dx * c - dz * s, dx * s + dz * c) * k;
    }

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    void CycleRange()
    {
        rangeIndex = (rangeIndex + 1) % Ranges.Length;
        rangeText.text = $"{Ranges[rangeIndex] / 1000f:0} km";
    }

    void AddRunway(Airport ap)
    {
        shown.Add(ap);
        var img = UIKit.Node("Rwy " + ap.code, rwyLayer).gameObject.AddComponent<Image>();
        img.color = new Color(0.8f, 0.8f, 0.78f, 1f);
        img.raycastTarget = false;
        var r = img.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        rwys.Add(r);
        var l = UIKit.MakeLabel("Label " + ap.code, rwyLayer, ap.code, 20f, Color.white);
        l.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 26f));
        rwyLabels.Add(l);
    }

    RectTransform Layer(string name)
    {
        var r = UIKit.Node(name, area);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = Vector2.zero;
        return r;
    }

    void Ring(float radius, Color color)
    {
        var img = UIKit.Node("Ring", area).gameObject.AddComponent<Image>();
        img.sprite = RingSprite(); img.color = color; img.raycastTarget = false;
        img.rectTransform.Place(new Vector2(0.5f, 0.5f), planePos, Vector2.one * radius * 2f);
    }

    RectTransform Line(string name, Color color, float width)
    {
        var r = UIKit.Node(name, area);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0f);
        r.sizeDelta = new Vector2(width, 0f);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color; img.raycastTarget = false;
        return r;
    }

    static void SetLine(RectTransform r, Vector2 from, float angle, float length)
    {
        r.anchoredPosition = from;
        r.sizeDelta = new Vector2(r.sizeDelta.x, length);
        r.localEulerAngles = new Vector3(0f, 0f, -angle);
    }

    static void Bar(RectTransform parent, Vector2 pos, Vector2 size)
    {
        var img = UIKit.Node("Bar", parent).gameObject.AddComponent<Image>();
        img.color = Yellow; img.raycastTarget = false;
        img.rectTransform.Place(new Vector2(0.5f, 0.5f), pos, size);
    }

    // 동그란 테두리 그림을 코드로 그려요
    static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int size = 256; const float radius = 126f, half = 1.5f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        var c = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(half + 0.5f - Mathf.Abs(d - radius));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return ringSprite;
    }
}