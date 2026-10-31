using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 왼쪽 '설정' 패널: 다시 시작, 착륙 연습, 기울기 조종 설정, 조작법 보기
public class SettingsPanel
{
    public CanvasGroup Group { get; }
    readonly TouchControls touch;
    readonly ControlsHelp help;
    readonly Image invPitchBtn, invRollBtn, helpBtn;
    readonly TextMeshProUGUI sensText;

    public SettingsPanel(Transform parent, TouchControls touch, ControlsHelp help)
    {
        this.touch = touch;
        this.help = help;
        var panel = UIKit.MakePanel("Settings Panel", parent, UIKit.PanelColor);
        panel.rectTransform.Place(new Vector2(0f, 0f), new Vector2(20f, 250f), new Vector2(520f, 640f));
        Group = panel.gameObject.AddComponent<CanvasGroup>();
        Group.alpha = 0f;
        var t = panel.transform;

        Title(t, "비행", -16f);
        Btn(t, "처음부터 다시", new Rect(20f, -60f, 234f, 80f), () => { if (touch != null) touch.Restart(); });
        Btn(t, "착륙 연습", new Rect(266f, -60f, 234f, 80f), () => { if (touch != null) touch.Practice(); });

        Title(t, "기울기 조종 (폰)", -160f);
        Btn(t, "지금 자세를 영점으로", new Rect(20f, -204f, 480f, 76f), () => { if (touch != null) touch.Calibrate(); });
        sensText = UIKit.MakeLabel("Sens", t, "", 28f, Color.white, TextAlignmentOptions.Left);
        sensText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -292f), new Vector2(300f, 70f));
        Btn(t, "-", new Rect(330f, -292f, 80f, 70f), () => ChangeSens(2.5f));    // 최대 기울기 ↑ = 덜 민감
        Btn(t, "+", new Rect(420f, -292f, 80f, 70f), () => ChangeSens(-2.5f));   // 최대 기울기 ↓ = 더 민감
        invPitchBtn = Btn(t, "위아래 반전", new Rect(20f, -374f, 234f, 76f), () =>
        { if (touch != null) { touch.invertPitch = !touch.invertPitch; touch.SaveSettings(); } });
        invRollBtn = Btn(t, "좌우 반전", new Rect(266f, -374f, 234f, 76f), () =>
        { if (touch != null) { touch.invertRoll = !touch.invertRoll; touch.SaveSettings(); } });

        Title(t, "도움말", -474f);
        helpBtn = Btn(t, "키보드 조작법 보기", new Rect(20f, -518f, 480f, 76f), () => { if (help != null) help.show = !help.show; });
        UIKit.MakeLabel("Note", t, "설정은 자동으로 저장돼요", 20f, UIKit.SubText).rectTransform
            .Place(new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(480f, 30f));
    }

    void ChangeSens(float delta)
    {
        if (touch == null) return;
        touch.maxTiltDeg = Mathf.Clamp(touch.maxTiltDeg + delta, 15f, 40f);
        touch.SaveSettings();
    }

    public void Tick()
    {
        if (touch != null)
        {
            int level = Mathf.RoundToInt((40f - touch.maxTiltDeg) / 2.5f) + 1;   // 1 ~ 11
            sensText.text = $"민감도  {level} / 11";
            invPitchBtn.color = touch.invertPitch ? UIKit.OnColor : UIKit.ButtonColor;
            invRollBtn.color = touch.invertRoll ? UIKit.OnColor : UIKit.ButtonColor;
        }
        if (help != null) helpBtn.color = help.show ? UIKit.OnColor : UIKit.ButtonColor;
    }

    static void Title(Transform t, string text, float y)
    {
        UIKit.MakeLabel(text, t, text, 24f, UIKit.SubText, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(24f, y), new Vector2(472f, 36f));
    }

    static Image Btn(Transform t, string label, Rect r, System.Action onClick)
    {
        var b = UIKit.MakeButton(label, t, label, 28f, onClick);
        b.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), r.position, r.size);
        return b.GetComponent<Image>();
    }
}