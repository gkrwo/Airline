using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// 오른쪽 '조종' 패널: 스로틀 레버, 플랩·기어·스포일러·브레이크, 레이더, 트림·러더
public class ControlPanel
{
    public CanvasGroup Group { get; }
    readonly AirplaneController plane;
    readonly Autopilot autopilot;
    readonly SpeedBrake speedBrake;
    readonly TouchControls touch;
    readonly NavMap radar;
    readonly RectTransform lever, handle;
    readonly Image handleImg, gearBtn, spoilerBtn, brakeBtn;
    readonly TextMeshProUGUI thrText, flapText, gearText, spoilerText, trimText;
    int trimDir;
    bool leverHeld;

    static readonly Color Amber = new Color(0.73f, 0.46f, 0.09f, 1f);

    public ControlPanel(Transform parent, AirplaneController plane, TouchControls touch)
    {
        this.plane = plane;
        this.touch = touch;
        if (plane != null)
        {
            autopilot = plane.GetComponent<Autopilot>();
            speedBrake = plane.GetComponent<SpeedBrake>();
        }
        var panel = UIKit.MakePanel("Control Panel", parent, UIKit.PanelColor);
        panel.rectTransform.Place(new Vector2(1f, 0f), new Vector2(-20f, 250f), new Vector2(520f, 640f));
        Group = panel.gameObject.AddComponent<CanvasGroup>();
        Group.alpha = 0f;
        var t = panel.transform;

        // ① 스로틀 레버 (손가락 위치로 바로 설정)
        thrText = UIKit.MakeLabel("Throttle", t, "", 26f, Color.white);
        thrText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(110f, 70f));
        var track = UIKit.MakePanel("Lever", t, new Color(0f, 0f, 0f, 0.5f));
        lever = track.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -96f), new Vector2(110f, 524f));
        var groove = UIKit.Node("Groove", lever).gameObject.AddComponent<Image>();
        groove.color = new Color(1f, 1f, 1f, 0.15f); groove.raycastTarget = false;
        groove.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        groove.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        groove.rectTransform.sizeDelta = new Vector2(8f, -40f);
        handleImg = UIKit.MakePanel("Handle", lever, Color.white);
        handleImg.raycastTarget = false;
        handle = handleImg.rectTransform;
        handle.anchorMin = handle.anchorMax = new Vector2(0.5f, 0f);
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.sizeDelta = new Vector2(124f, 50f);
        var et = track.gameObject.AddComponent<EventTrigger>();
        AddEvent(et, EventTriggerType.PointerDown, SetThrottle);
        AddEvent(et, EventTriggerType.Drag, SetThrottle);
        AddEvent(et, EventTriggerType.PointerUp, d => leverHeld = false);

        // ② 버튼 열
        const float bx = 145f, bw = 160f;
        Tap(t, "플랩 ▲", new Rect(bx, -20f, bw, 90f), () => { if (plane != null) plane.flaps = Mathf.Max(plane.flaps - 1, 0); }, out _);
        flapText = UIKit.MakeLabel("Flaps", t, "", 26f, Color.white);
        flapText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(bx, -116f), new Vector2(bw, 40f));
        Tap(t, "플랩 ▼", new Rect(bx, -162f, bw, 90f), () => { if (plane != null) plane.flaps = Mathf.Min(plane.flaps + 1, plane.maxFlaps); }, out _);
        gearBtn = Tap(t, "기어", new Rect(bx, -266f, bw, 90f), () => { if (plane != null) plane.gearDown = !plane.gearDown; }, out gearText);
        spoilerBtn = Tap(t, "스포일러", new Rect(bx, -366f, bw, 90f), () => { if (speedBrake != null) speedBrake.deployed = !speedBrake.deployed; }, out spoilerText);
        brakeBtn = Hold(t, "브레이크", new Rect(bx, -470f, bw, 150f), on => { if (touch != null) touch.brakeHeld = on; });

        // ③ 레이더 + 트림·러더
        const float cx = 320f;
        radar = new NavMap(t, new Vector2(cx, -20f), new Vector2(180f, 180f), plane, autopilot, true);
        trimText = UIKit.MakeLabel("Trim", t, "", 26f, Color.white);
        trimText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(cx, -210f), new Vector2(180f, 40f));
        Hold(t, "트림\n▲", new Rect(cx, -254f, 86f, 100f), on => trimDir = on ? 1 : (trimDir == 1 ? 0 : trimDir));
        Hold(t, "트림\n▼", new Rect(cx + 94f, -254f, 86f, 100f), on => trimDir = on ? -1 : (trimDir == -1 ? 0 : trimDir));
        Hold(t, "러더\n◀", new Rect(cx, -366f, 86f, 100f), on => { if (touch != null) touch.rudderLeftHeld = on; });
        Hold(t, "러더\n▶", new Rect(cx + 94f, -366f, 86f, 100f), on => { if (touch != null) touch.rudderRightHeld = on; });
        UIKit.MakeLabel("Hint", t, "레이더를 누르면\n범위가 바뀌어요", 20f, UIKit.SubText).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(cx, -490f), new Vector2(180f, 60f));
    }

    void SetThrottle(PointerEventData d)
    {
        if (plane == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(lever, d.position, d.pressEventCamera, out var p)) return;
        plane.throttle = Mathf.Clamp01((p.y - lever.rect.yMin - 25f) / (lever.rect.height - 50f));
        leverHeld = true;
        if (autopilot != null) autopilot.athrOn = false;   // 직접 만지면 오토스로틀 해제
    }

    public void Tick()
    {
        if (plane == null) return;
        radar.Tick();
        handle.anchoredPosition = new Vector2(0f, 25f + plane.throttle * (lever.rect.height - 50f));
        handleImg.color = leverHeld ? new Color(0.4f, 0.9f, 1f, 1f) : new Color(0.85f, 0.85f, 0.88f, 1f);
        thrText.text = $"추력\n{plane.throttle * 100f:0}%";
        flapText.text = $"플랩 {plane.flaps} / {plane.maxFlaps}";
        gearBtn.color = plane.gearDown ? UIKit.OnColor : UIKit.ButtonColor;
        gearText.text = plane.gearDown ? "기어 내림" : "기어 올림";
        bool sb = speedBrake != null && speedBrake.deployed;
        spoilerBtn.color = sb ? Amber : UIKit.ButtonColor;
        spoilerText.text = sb ? "스포일러\n펼침" : "스포일러";
        brakeBtn.color = touch != null && touch.brakeHeld ? Amber : UIKit.ButtonColor;
        if (trimDir != 0) plane.trim = Mathf.Clamp(plane.trim + trimDir * plane.trimSpeed * Time.unscaledDeltaTime, -1f, 1f);
        trimText.text = $"트림 {plane.trim * 100f:+0;-0;0}%";
    }

    // 한 번 누르는 버튼
    static Image Tap(Transform t, string label, Rect r, System.Action onClick, out TextMeshProUGUI text)
    {
        var b = UIKit.MakeButton(label, t, label, 26f, onClick);
        b.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), r.position, r.size);
        text = b.GetComponentInChildren<TextMeshProUGUI>();
        return b.GetComponent<Image>();
    }

    // 누르고 있는 동안 계속 동작하는 버튼
    static Image Hold(Transform t, string label, Rect r, System.Action<bool> setHeld)
    {
        var b = UIKit.MakeButton(label, t, label, 26f, null);
        b.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), r.position, r.size);
        var et = b.gameObject.AddComponent<EventTrigger>();
        AddEvent(et, EventTriggerType.PointerDown, d => setHeld(true));
        AddEvent(et, EventTriggerType.PointerUp, d => setHeld(false));
        AddEvent(et, EventTriggerType.PointerExit, d => setHeld(false));
        return b.GetComponent<Image>();
    }

    static void AddEvent(EventTrigger et, EventTriggerType type, System.Action<PointerEventData> action)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(d => action((PointerEventData)d));
        et.triggers.Add(e);
    }
}