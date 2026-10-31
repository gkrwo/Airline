using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// 왼쪽 패널: 오토파일럿 켜기/끄기, 목표값 조절, 아래에 노선 지도
public class ApPanel
{
    public CanvasGroup Group { get; }
    readonly Autopilot ap;
    readonly Image apBtn, athrBtn;
    readonly TextMeshProUGUI msgText;
    readonly NavMap map;
    readonly List<Setter> setters = new List<Setter>();

    // 목표값 한 줄 (SPD, HDG, ALT, V/S)
    class Setter
    {
        public TextMeshProUGUI value;
        public System.Func<float> get;
        public System.Action<float> set;
        public System.Func<float, string> show;
        public float tap, rate, min, max;   // 한 번 누를 때 / 누르고 있을 때(1초당) 바뀌는 양
        public bool wrap;                   // 방향처럼 360 다음이 0 인 값
        public int dir;                     // 누르고 있는 버튼: -1, +1, 없으면 0
        public float held;                  // 누르고 있던 시간
    }

    public ApPanel(Transform parent, AirplaneController plane, Autopilot ap)
    {
        this.ap = ap;
        var panel = UIKit.MakePanel("AP Panel", parent, UIKit.PanelColor);
        panel.rectTransform.Place(new Vector2(0f, 0f), new Vector2(20f, 250f), new Vector2(520f, 640f));
        Group = panel.gameObject.AddComponent<CanvasGroup>();
        Group.alpha = 0f;
        var t = panel.transform;

        map = new NavMap(t, new Vector2(20f, -366f), new Vector2(480f, 254f), plane, ap);
        if (ap == null)
        {
            UIKit.MakeLabel("None", t, "오토파일럿이 없어요", 28f, Color.white).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(480f, 50f));
            return;
        }

        apBtn = UIKit.MakeButton("AP", t, "AP", 30f, () => ap.ToggleAP()).GetComponent<Image>();
        apBtn.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(234f, 60f));
        athrBtn = UIKit.MakeButton("A/THR", t, "A/THR", 30f, () => ap.ToggleATHR()).GetComponent<Image>();
        athrBtn.rectTransform.Place(new Vector2(0f, 1f), new Vector2(266f, -20f), new Vector2(234f, 60f));

        AddSetter(t, 0, "SPD", () => ap.targetSpdKt, v => ap.targetSpdKt = v, v => $"{v:0} kt", 1f, 20f, 60f, 600f, false);
        AddSetter(t, 1, "HDG", () => ap.targetHdg, v => ap.targetHdg = v, v => $"{Mathf.RoundToInt(v) % 360:000}°", 1f, 30f, 0f, 360f, true);
        AddSetter(t, 2, "ALT", () => ap.targetAltFt, v => ap.targetAltFt = v, v => $"{Mathf.Round(v / 100f) * 100f:N0} ft", 100f, 1000f, 0f, 43000f, false);
        AddSetter(t, 3, "V/S", () => ap.maxVsFpm, v => ap.maxVsFpm = v, v => $"{v:N0} fpm", 100f, 1000f, 300f, 4000f, false);

        msgText = UIKit.MakeLabel("Msg", t, "", 22f, new Color(0.98f, 0.78f, 0.46f), TextAlignmentOptions.Left);
        msgText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -326f), new Vector2(480f, 34f));
    }

    void AddSetter(Transform t, int row, string name, System.Func<float> get, System.Action<float> set,
        System.Func<float, string> show, float tap, float rate, float min, float max, bool wrap)
    {
        float y = -96f - row * 58f;
        var s = new Setter { get = get, set = set, show = show, tap = tap, rate = rate, min = min, max = max, wrap = wrap };
        UIKit.MakeLabel(name, t, name, 26f, UIKit.SubText, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(20f, y), new Vector2(90f, 50f));
        s.value = UIKit.MakeLabel(name + " 값", t, "", 30f, Color.white, TextAlignmentOptions.Left);
        s.value.rectTransform.Place(new Vector2(0f, 1f), new Vector2(110f, y), new Vector2(210f, 50f));
        HoldButton(t, "-", new Vector2(330f, y), s, -1);
        HoldButton(t, "+", new Vector2(420f, y), s, +1);
        setters.Add(s);
    }

    // 한 번 누르면 한 칸, 누르고 있으면 계속 빠르게 바뀌는 버튼
    void HoldButton(Transform t, string label, Vector2 pos, Setter s, int dir)
    {
        var b = UIKit.MakeButton(label, t, label, 34f, null);
        b.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), pos, new Vector2(80f, 50f));
        var et = b.gameObject.AddComponent<EventTrigger>();
        AddEvent(et, EventTriggerType.PointerDown, () => { s.dir = dir; s.held = 0f; Change(s, dir * s.tap); });
        AddEvent(et, EventTriggerType.PointerUp, () => Release(s));
        AddEvent(et, EventTriggerType.PointerExit, () => Release(s));
    }

    static void Change(Setter s, float delta)
    {
        float v = s.get() + delta;
        s.set(s.wrap ? Mathf.Repeat(v, 360f) : Mathf.Clamp(v, s.min, s.max));
    }

    // 손을 떼면 깔끔한 숫자로 맞춰요 (예: 고도는 100ft 단위)
    static void Release(Setter s)
    {
        if (s.dir == 0) return;
        s.dir = 0;
        if (s.wrap) s.set(Mathf.Repeat(Mathf.Round(s.get()), 360f));
        else s.set(Mathf.Clamp(Mathf.Round(s.get() / s.tap) * s.tap, s.min, s.max));
        UIKit.Deselect();
    }

    public void Tick()
    {
        map.Tick();
        if (ap == null) return;
        apBtn.color = ap.apOn ? UIKit.OnColor : UIKit.ButtonColor;
        athrBtn.color = ap.athrOn ? UIKit.OnColor : UIKit.ButtonColor;
        float dt = Time.unscaledDeltaTime;
        foreach (var s in setters)
        {
            if (s.dir != 0) { s.held += dt; if (s.held > 0.4f) Change(s, s.dir * s.rate * dt); }
            s.value.text = s.show(s.get());
        }
        msgText.text = ap.Message;
    }

    static void AddEvent(EventTrigger et, EventTriggerType type, System.Action action)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(_ => action());
        et.triggers.Add(e);
    }
}