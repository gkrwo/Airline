using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 비행 화면: 위쪽 숫자(속도·고도·방향), 가운데 메시지, 양쪽 다이얼과 패널
public class FlightHUD : MonoBehaviour
{
    public AirplaneController plane;
    Autopilot autopilot;

    RectTransform safe; Rect lastSafe;
    CanvasGroup rootGroup, msgGroup, toastGroup;
    TextMeshProUGUI spdText, altText, hdgText, msgText, toastText, ctrlText;
    Image msgPanel;
    GameObject stallWarn;
    UIDial leftDial, rightDial;
    ApPanel apPanel;
    CanvasGroup[] leftPanels, rightPanels;   // 칸 번호와 같은 순서 (0번 '끔'은 비어 있음)

    static readonly Color GoodColor = new Color(0.06f, 0.43f, 0.34f, 0.92f);
    static readonly Color BadColor = new Color(0.64f, 0.18f, 0.18f, 0.92f);

    void Start()
    {
        if (plane == null) plane = FindAnyObjectByType<AirplaneController>();
        if (plane != null) autopilot = plane.GetComponent<Autopilot>();
        UIKit.EnsureEventSystem();
        Build();
    }

    void Build()
    {
        var canvas = UIKit.MakeCanvas("FlightHUD Canvas", 10);
        safe = UIKit.Node("SafeArea", canvas.transform);
        ApplySafeArea();
        rootGroup = safe.gameObject.AddComponent<CanvasGroup>();

        // 위쪽 숫자 3개
        var top = UIKit.MakePanel("TopReadout", safe, new Color(0.08f, 0.09f, 0.12f, 0.35f));
        top.raycastTarget = false;
        top.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -75f), new Vector2(660f, 120f));
        spdText = Readout(top.transform, "속도", -220f);
        altText = Readout(top.transform, "고도", 0f);
        hdgText = Readout(top.transform, "방향", 220f);

        // 실속 경고
        var stall = UIKit.MakePanel("StallWarning", safe, BadColor);
        stall.raycastTarget = false;
        stall.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(260f, 56f));
        UIKit.Fill(UIKit.MakeLabel("Text", stall.transform, "실속 경고!", 32f, Color.white).rectTransform);
        stallWarn = stall.gameObject;

        // 오토파일럿 알림 (왼쪽 패널이 꺼져 있을 때만 위쪽에 잠깐)
        var toast = UIKit.MakePanel("ApToast", safe, UIKit.PanelColor);
        toast.raycastTarget = false;
        toast.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -275f), new Vector2(600f, 50f));
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f; toastGroup.blocksRaycasts = false;
        toastText = UIKit.MakeLabel("Text", toast.transform, "", 26f, new Color(0.98f, 0.78f, 0.46f));
        UIKit.Fill(toastText.rectTransform);

        // 가운데 메시지 (착륙 결과, 추락 이유)
        msgPanel = UIKit.MakePanel("Message", safe, GoodColor);
        msgPanel.raycastTarget = false;
        msgPanel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(820f, 150f));
        msgGroup = msgPanel.gameObject.AddComponent<CanvasGroup>();
        msgGroup.alpha = 0f; msgGroup.blocksRaycasts = false;
        msgText = UIKit.MakeLabel("Text", msgPanel.transform, "", 36f, Color.white);
        msgText.textWrappingMode = TextWrappingModes.Normal;
        UIKit.Fill(msgText.rectTransform, 20f);

        // 왼쪽 다이얼: 끔 / AP·지도 / 설정
        leftPanels = new CanvasGroup[3];
        apPanel = new ApPanel(safe, plane, autopilot);
        leftPanels[1] = apPanel.Group;
        leftPanels[2] = SidePanel("Settings Panel", true, "빠른 설정", out var setText);
        setText.textWrappingMode = TextWrappingModes.Normal;
        setText.text = "조종 민감도, 기울기 반전·영점, 소리 크기 같은 설정이 들어갈 자리예요.\n\n<size=75%><color=#B4B2A9>다음 단계에서 채워요</color></size>";
        leftDial = new UIDial(safe, true, new[] { "끔", "AP·지도", "설정" }, new[] { -55f, 0f, 55f }, 1);

        // 오른쪽 다이얼: 끔 / 조종
        rightPanels = new CanvasGroup[2];
        rightPanels[1] = SidePanel("Control Panel", false, "조종", out ctrlText);
        rightDial = new UIDial(safe, false, new[] { "끔", "조종" }, new[] { -40f, 40f }, 1);
    }

    TextMeshProUGUI Readout(Transform parent, string label, float x)
    {
        UIKit.MakeLabel(label, parent, label, 24f, UIKit.SubText).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(x, -10f), new Vector2(200f, 30f));
        var v = UIKit.MakeLabel(label + " 값", parent, "-", 50f, Color.white);
        v.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(x, -42f), new Vector2(210f, 64f));
        return v;
    }

    CanvasGroup SidePanel(string name, bool left, string title, out TextMeshProUGUI body)
    {
        var img = UIKit.MakePanel(name, safe, UIKit.PanelColor);
        img.rectTransform.Place(left ? new Vector2(0f, 0f) : new Vector2(1f, 0f), new Vector2(left ? 20f : -20f, 250f), new Vector2(520f, 430f));
        UIKit.MakeLabel("Title", img.transform, title, 30f, Color.white, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(472f, 44f));
        body = UIKit.MakeLabel("Body", img.transform, "", 28f, Color.white, TextAlignmentOptions.TopLeft);
        body.lineSpacing = 20f;
        var r = body.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(24f, 20f); r.offsetMax = new Vector2(-24f, -76f);
        var cg = img.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        return cg;
    }

    void Update()
    {
        if (plane == null || safe == null) return;
        if (Screen.safeArea != lastSafe) ApplySafeArea();
        float dt = Time.unscaledDeltaTime;

        bool hide = Hangar.IsOpen || FlightManager.MenuOpen;
        rootGroup.alpha = hide ? 0f : 1f;
        rootGroup.blocksRaycasts = !hide;

        spdText.text = $"{plane.AirspeedKt:0}<size=55%> kt</size>";
        altText.text = $"{plane.AltitudeFt:N0}<size=55%> ft</size>";
        int hdg = Mathf.RoundToInt(Mathf.Repeat(plane.transform.eulerAngles.y, 360f)) % 360;
        hdgText.text = $"{hdg:000}°";
        stallWarn.SetActive(!plane.Grounded && !plane.Crashed && plane.Alpha > plane.stallAngle);

        string m = plane.Message;
        bool showMsg = !string.IsNullOrEmpty(m);
        if (showMsg) { msgText.text = m; msgPanel.color = plane.Crashed ? BadColor : GoodColor; }
        msgGroup.alpha = Mathf.MoveTowards(msgGroup.alpha, showMsg ? 1f : 0f, dt * 6f);

        string apMsg = autopilot != null ? autopilot.Message : "";
        bool showToast = leftDial.Index != 1 && !string.IsNullOrEmpty(apMsg);
        if (showToast) toastText.text = apMsg;
        toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, showToast ? 1f : 0f, dt * 6f);

        leftDial.Tick(); rightDial.Tick();
        Fade(leftPanels, leftDial.Index, dt);
        Fade(rightPanels, rightDial.Index, dt);
        if (leftDial.Index == 1) apPanel.Tick();
        if (rightDial.Index == 1) UpdateCtrlText();
    }

    void Fade(CanvasGroup[] panels, int index, float dt)
    {
        for (int i = 0; i < panels.Length; i++)
        {
            var p = panels[i];
            if (p == null) continue;
            bool on = i == index;
            p.alpha = Mathf.MoveTowards(p.alpha, on ? 1f : 0f, dt * 8f);
            p.blocksRaycasts = p.interactable = on;
            p.transform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, p.alpha);
        }
    }

    void UpdateCtrlText()
    {
        string name = plane.aircraft != null ? plane.aircraft.displayName : "-";
        ctrlText.text =
            $"기종<pos=40%>{name}\n" +
            $"스로틀<pos=40%>{plane.throttle * 100f:0}%\n" +
            $"플랩<pos=40%>{plane.flaps} / {plane.maxFlaps}\n" +
            $"랜딩기어<pos=40%>{(plane.gearDown ? "<color=#5DCAA5>내림</color>" : "올림")}\n" +
            $"트림<pos=40%>{plane.trim * 100f:+0;-0;0}%\n\n" +
            "<size=75%><color=#B4B2A9>버튼과 레이더는 다음 단계에서 들어가요</color></size>";
    }

    // 폰의 노치·둥근 모서리를 피해서 UI 를 안쪽에 배치해요
    void ApplySafeArea()
    {
        lastSafe = Screen.safeArea;
        Vector2 min = lastSafe.position, max = lastSafe.position + lastSafe.size;
        safe.anchorMin = new Vector2(min.x / Screen.width, min.y / Screen.height);
        safe.anchorMax = new Vector2(max.x / Screen.width, max.y / Screen.height);
        safe.offsetMin = safe.offsetMax = Vector2.zero;
    }
}