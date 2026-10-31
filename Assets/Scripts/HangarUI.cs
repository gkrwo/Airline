using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

// 격납고 화면 (Hangar 가 만들어요)
// - 비행기 카드를 옆으로 넘겨보며 구매·면허 시험·탑승 (끌기, 화살표, 아래 목록)
// - 면허 시험 중 안내, 불합격 카드, 짧은 알림
public class HangarUI
{
    static readonly Color Good = new Color(0.06f, 0.43f, 0.34f, 1f);
    static readonly Color Amber = new Color(0.73f, 0.46f, 0.09f, 1f);
    static readonly Color Bad = new Color(0.64f, 0.18f, 0.18f, 0.94f);
    static readonly Color Locked = new Color(0.30f, 0.31f, 0.32f, 1f);
    static readonly Color Dim = new Color(0.22f, 0.23f, 0.24f, 1f);
    static readonly Color CardColor = new Color(0.11f, 0.13f, 0.15f, 1f);
    static readonly Color Silhouette = new Color(0.85f, 0.87f, 0.9f, 1f);
    const float CardW = 760f, CardH = 720f, Spacing = 820f;

    readonly Hangar hangar;
    readonly TouchControls touch;
    Canvas canvas;
    RectTransform safe; Rect lastSafe;
    CanvasGroup modalGroup, toastGroup, failGroup;
    GameObject examBanner;
    TextMeshProUGUI headerText, examTitle, toastText, failText;
    RectTransform carousel, chipMark;
    readonly List<Card> cards = new List<Card>();
    readonly List<Image> chips = new List<Image>();
    float pos, dragStart;
    int index;
    bool dragging, wasOpen;
    float maxSeats = 1f, maxRange = 1f, maxCruise = 1f, maxMtow = 1f;

    class Card
    {
        public AircraftData a;
        public RectTransform root;
        public CanvasGroup group;
        public Image badge, button;
        public TextMeshProUGUI badgeText, buttonText, hint;
    }

    public HangarUI(Hangar hangar)
    {
        this.hangar = hangar;
        touch = Object.FindAnyObjectByType<TouchControls>();
        foreach (var a in hangar.Catalog)
        {
            maxSeats = Mathf.Max(maxSeats, a.seats);
            maxRange = Mathf.Max(maxRange, a.rangeKm);
            maxCruise = Mathf.Max(maxCruise, a.cruiseSpeedKt);
            maxMtow = Mathf.Max(maxMtow, a.maxTakeoffMass);
        }
        UIKit.EnsureEventSystem();
        canvas = UIKit.MakeCanvas("HangarUI Canvas", 12);
        safe = UIKit.Node("SafeArea", canvas.transform);
        ApplySafeArea();
        BuildModal();
        BuildExamHud();
        BuildToast();
    }

    // ================= 격납고 화면 =================
    void BuildModal()
    {
        var root = UIKit.Node("HangarMenu", safe);
        UIKit.Fill(root);
        modalGroup = root.gameObject.AddComponent<CanvasGroup>();
        modalGroup.alpha = 0f;
        modalGroup.blocksRaycasts = false;

        var dim = UIKit.Node("Dim", root).gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.6f);
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = new Vector2(-300f, -300f); dim.rectTransform.offsetMax = new Vector2(300f, 300f);

        var panel = UIKit.MakePanel("Panel", root, new Color(0.06f, 0.08f, 0.1f, 0.97f));
        UIKit.Fill(panel.rectTransform, 30f);
        var p = panel.transform;

        UIKit.MakeLabel("Title", p, "격납고", 40f, Color.white, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(30f, -20f), new Vector2(600f, 54f));
        headerText = UIKit.MakeLabel("Header", p, "", 24f, UIKit.SubText, TextAlignmentOptions.Left);
        headerText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(30f, -80f), new Vector2(1500f, 34f));
        UIKit.MakeButton("Close", p, "닫기", 28f, () => hangar.Toggle()).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(170f, 70f));

        // 카드가 지나가는 영역 (옆으로 끌어서 넘기기)
        carousel = UIKit.Node("Carousel", p);
        carousel.anchorMin = Vector2.zero; carousel.anchorMax = Vector2.one;
        carousel.offsetMin = new Vector2(30f, 150f); carousel.offsetMax = new Vector2(-30f, -130f);
        carousel.gameObject.AddComponent<Image>().color = Color.clear;
        carousel.gameObject.AddComponent<RectMask2D>();
        var et = carousel.gameObject.AddComponent<EventTrigger>();
        Add(et, EventTriggerType.BeginDrag, e => { dragging = true; dragStart = pos; });
        Add(et, EventTriggerType.Drag, e => pos = Mathf.Clamp(pos - e.delta.x / (Spacing * canvas.scaleFactor), -0.4f, cards.Count - 0.6f));
        Add(et, EventTriggerType.EndDrag, e =>
        {
            dragging = false;
            float moved = pos - dragStart;
            int target = Mathf.Abs(moved) < 0.12f ? Mathf.RoundToInt(dragStart)
                       : Mathf.RoundToInt(dragStart + Mathf.Sign(moved) * Mathf.Max(Mathf.Abs(moved), 0.5f));
            Go(target);
        });

        for (int i = 0; i < hangar.Catalog.Count; i++) BuildCard(hangar.Catalog[i], i);

        UIKit.MakeButton("Prev", carousel, "◀", 36f, () => Go(index - 1)).GetComponent<RectTransform>()
            .Place(new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(84f, 140f));
        UIKit.MakeButton("Next", carousel, "▶", 36f, () => Go(index + 1)).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(84f, 140f));

        // 아래쪽 기종 목록 (누르면 그 카드로)
        int n = hangar.Catalog.Count;
        for (int i = 0; i < n; i++)
        {
            int idx = i;
            var chip = UIKit.MakeButton("Chip", p, hangar.Catalog[i].name, 24f, () => Go(idx));
            chip.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2((i - (n - 1) * 0.5f) * 202f, 40f), new Vector2(190f, 80f));
            chips.Add(chip.GetComponent<Image>());
        }
        var mark = UIKit.Node("ChipMark", p).gameObject.AddComponent<Image>();
        mark.color = Color.white; mark.raycastTarget = false;
        chipMark = mark.rectTransform;
        chipMark.Place(new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(150f, 6f));
    }

    void BuildCard(AircraftData a, int i)
    {
        var bg = UIKit.MakePanel("Card " + a.name, carousel, CardColor);
        var r = bg.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(CardW, CardH);
        var c = new Card { a = a, root = r, group = bg.gameObject.AddComponent<CanvasGroup>() };
        var t = bg.transform;

        UIKit.MakeLabel("Maker", t, a.manufacturer, 24f, UIKit.SubText, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(36f, -26f), new Vector2(460f, 32f));
        UIKit.MakeLabel("Name", t, a.displayName, 46f, Color.white, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(36f, -58f), new Vector2(470f, 60f));
        c.badge = UIKit.MakePanel("Badge", t, Locked);
        c.badge.raycastTarget = false;
        c.badge.rectTransform.Place(new Vector2(1f, 1f), new Vector2(-30f, -34f), new Vector2(210f, 48f));
        c.badgeText = UIKit.MakeLabel("Text", c.badge.transform, "", 22f, Color.white);
        UIKit.Fill(c.badgeText.rectTransform);

        // 위에서 본 모양 (모든 기종이 같은 비율이라 크기를 비교할 수 있어요)
        var sil = UIKit.Node("Silhouette", t);
        sil.Place(new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(CardW - 72f, 180f));
        DrawPlane(sil, a);
        UIKit.MakeLabel("SilNote", t, "실제 크기 비율로 그렸어요", 20f, UIKit.SubText).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0f, -308f), new Vector2(600f, 26f));

        StatRow(t, 0, "좌석", a.seats / maxSeats, $"{a.seats}석");
        StatRow(t, 1, "항속거리", a.rangeKm / maxRange, $"{a.rangeKm:N0} km");
        StatRow(t, 2, "순항 속도", a.cruiseSpeedKt / maxCruise, $"{a.cruiseSpeedKt:0} kt");
        StatRow(t, 3, "최대 이륙 중량", a.maxTakeoffMass / maxMtow, $"{a.maxTakeoffMass / 1000f:N0} t");

        c.hint = UIKit.MakeLabel("Hint", t, "", 22f, UIKit.SubText, TextAlignmentOptions.TopLeft);
        c.hint.textWrappingMode = TextWrappingModes.Normal;
        c.hint.rectTransform.Place(new Vector2(0f, 1f), new Vector2(36f, -530f), new Vector2(CardW - 72f, 60f));

        var btn = UIKit.MakeButton("Action", t, "", 30f, () => Act(i));
        btn.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(CardW - 72f, 86f));
        c.button = btn.GetComponent<Image>();
        c.buttonText = btn.GetComponentInChildren<TextMeshProUGUI>();
        cards.Add(c);
    }

    void StatRow(Transform t, int row, string name, float frac, string value)
    {
        float y = -346f - row * 44f;
        UIKit.MakeLabel(name, t, name, 24f, UIKit.SubText, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(36f, y), new Vector2(200f, 40f));
        var bar = UIKit.MakePanel("Bar", t, new Color(0.22f, 0.24f, 0.26f, 1f));
        bar.pixelsPerUnitMultiplier = 3f; bar.raycastTarget = false;
        bar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(250f, y - 14f), new Vector2(300f, 12f));
        var fill = UIKit.MakePanel("Fill", bar.transform, new Color(0.36f, 0.79f, 0.65f, 1f));
        fill.pixelsPerUnitMultiplier = 3f; fill.raycastTarget = false;
        var fr = fill.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
        fr.offsetMin = fr.offsetMax = Vector2.zero;
        UIKit.MakeLabel(name + " 값", t, value, 24f, Color.white, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(570f, y), new Vector2(160f, 40f));
    }

    // 위에서 본 비행기 모양 (A380 길이 72.7m = 170px 기준)
    static void DrawPlane(RectTransform parent, AircraftData a)
    {
        float k = 170f / 72.7f;
        float len = a.lengthMeters * k;
        float span = len * SpanRatio(a.name);
        bool prop = a.name == "C172" || a.name == "ATR72";
        float sweep = prop ? 0f : 25f;
        float body = Mathf.Max(3f, len * 0.09f);
        float chord = Mathf.Max(3f, len * 0.13f);

        Part(parent, new Vector2(0f, 0f), new Vector2(body, len), new Vector2(0.5f, 0.5f), 0f);                        // 동체
        Part(parent, new Vector2(0f, len * 0.05f), new Vector2(span * 0.5f, chord), new Vector2(1f, 0.5f), sweep);    // 왼쪽 날개
        Part(parent, new Vector2(0f, len * 0.05f), new Vector2(span * 0.5f, chord), new Vector2(0f, 0.5f), -sweep);   // 오른쪽 날개
        float tail = span * 0.17f, tChord = Mathf.Max(2f, len * 0.07f);
        Part(parent, new Vector2(0f, -len * 0.42f), new Vector2(tail, tChord), new Vector2(1f, 0.5f), sweep);         // 꼬리 날개
        Part(parent, new Vector2(0f, -len * 0.42f), new Vector2(tail, tChord), new Vector2(0f, 0.5f), -sweep);
    }

    // 날개 폭 ÷ 동체 길이 (실제 비행기 비율)
    static float SpanRatio(string id)
    {
        switch (id)
        {
            case "C172": return 1.33f;
            case "ATR72": return 1.0f;
            case "E190": return 0.79f;
            case "B737": return 0.91f;
            case "A330": return 0.95f;
            case "B777": return 0.96f;
            case "A350": return 0.97f;
            case "A380": return 1.10f;
            default: return 1f;
        }
    }

    static void Part(RectTransform parent, Vector2 pos, Vector2 size, Vector2 pivot, float angle)
    {
        var img = UIKit.Node("Part", parent).gameObject.AddComponent<Image>();
        img.color = Silhouette; img.raycastTarget = false;
        var r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = pivot;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        r.localEulerAngles = new Vector3(0f, 0f, angle);
    }

    // ================= 면허 시험 안내 =================
    void BuildExamHud()
    {
        var banner = UIKit.MakePanel("ExamBanner", safe, new Color(0.38f, 0.25f, 0.05f, 0.92f));
        banner.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(590f, 140f));
        examBanner = banner.gameObject;
        examTitle = UIKit.MakeLabel("Title", banner.transform, "", 28f, Color.white, TextAlignmentOptions.Left);
        examTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(540f, 40f));
        var detail = UIKit.MakeLabel("Detail", banner.transform, "제주 활주로에 '부드러운 착륙' 이상으로 내리면 합격이에요",
                                     22f, new Color(1f, 0.9f, 0.7f), TextAlignmentOptions.TopLeft);
        detail.textWrappingMode = TextWrappingModes.Normal;
        detail.rectTransform.Place(new Vector2(0f, 1f), new Vector2(24f, -60f), new Vector2(400f, 70f));
        UIKit.MakeButton("Cancel", banner.transform, "시험 취소", 22f, () => hangar.CancelExam()).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 0f), new Vector2(-14f, 14f), new Vector2(140f, 56f));
        examBanner.SetActive(false);

        var fail = UIKit.MakePanel("ExamFail", safe, Bad);
        fail.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(900f, 250f));
        failGroup = fail.gameObject.AddComponent<CanvasGroup>();
        failGroup.alpha = 0f; failGroup.blocksRaycasts = false;
        failText = UIKit.MakeLabel("Text", fail.transform, "", 28f, Color.white);
        failText.textWrappingMode = TextWrappingModes.Normal;
        failText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(860f, 110f));
        UIKit.MakeButton("Retry", fail.transform, "다시 도전", 28f, Retry).GetComponent<RectTransform>()
            .Place(new Vector2(0.5f, 0f), new Vector2(-150f, 24f), new Vector2(270f, 80f));
        UIKit.MakeButton("Quit", fail.transform, "시험 취소", 28f, () => hangar.CancelExam()).GetComponent<RectTransform>()
            .Place(new Vector2(0.5f, 0f), new Vector2(150f, 24f), new Vector2(270f, 80f));
    }

    void BuildToast()
    {
        var toast = UIKit.MakePanel("Toast", safe, UIKit.PanelColor);
        toast.raycastTarget = false;
        toast.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(900f, 90f));
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f; toastGroup.blocksRaycasts = false;
        toastText = UIKit.MakeLabel("Text", toast.transform, "", 28f, new Color(0.98f, 0.78f, 0.46f));
        toastText.textWrappingMode = TextWrappingModes.Normal;
        UIKit.Fill(toastText.rectTransform, 12f);
    }

    // R 키와 똑같이 (비행기 리셋 + 시험 접근 다시 시작)
    void Retry()
    {
        if (touch != null) touch.Pulse(Key.R);
        else hangar.RetryExam();
    }

    // ================= 동작 =================
    void Go(int i)
    {
        if (cards.Count == 0) return;
        index = Mathf.Clamp(i, 0, cards.Count - 1);
    }

    void Act(int i)
    {
        if (i != index) { Go(i); return; }   // 옆 카드를 누르면 먼저 가운데로
        var a = cards[i].a;
        if (Hangar.Boarding(a)) return;
        if (Hangar.Owned(a) && Hangar.Licensed(a)) hangar.Board(a);
        else if (Hangar.Owned(a)) hangar.StartExam(a);
        else hangar.Buy(a);
    }

    public void Tick()
    {
        float dt = Time.unscaledDeltaTime;
        if (Screen.safeArea != lastSafe) ApplySafeArea();

        bool open = Hangar.IsOpen;
        if (open && !wasOpen) OnOpened();
        wasOpen = open;
        modalGroup.alpha = open ? 1f : 0f;
        modalGroup.blocksRaycasts = open;
        if (open) TickModal(dt);

        // 면허 시험 안내
        bool exam = Hangar.ExamActive && !open && hangar.ExamAircraft != null;
        examBanner.SetActive(exam);
        if (exam) examTitle.text = $"면허 시험: {hangar.ExamAircraft.displayName}";

        bool fail = !open && hangar.ExamResult != "";
        if (fail) failText.text = hangar.ExamResult;
        failGroup.alpha = Mathf.MoveTowards(failGroup.alpha, fail ? 1f : 0f, dt * 6f);
        failGroup.blocksRaycasts = fail;

        string n = hangar.Notice;
        bool show = n != "" && !fail;
        if (show) toastText.text = n;
        toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, show ? 1f : 0f, dt * 6f);
    }

    void OnOpened()
    {
        index = 0;
        for (int i = 0; i < cards.Count; i++)
            if (Hangar.Boarding(cards[i].a)) index = i;
        pos = index;
    }

    void TickModal(float dt)
    {
        var d = SaveSystem.Data;
        headerText.text = $"보유 ${d.money:N0}   ·   계급 {RankSystem.RankName} ({d.xp} XP)" +
                          (RankSystem.IsMax ? "" : $"   ·   {RankSystem.NextName}까지 {RankSystem.XpToNext} XP");

        if (!dragging) pos = Mathf.Lerp(pos, index, 1f - Mathf.Exp(-12f * dt));

        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            float off = i - pos;
            float far = Mathf.Min(Mathf.Abs(off), 1.5f);
            c.root.anchoredPosition = new Vector2(off * Spacing, 0f);
            c.root.localScale = Vector3.one * Mathf.Lerp(1f, 0.85f, Mathf.Min(far, 1f));
            c.group.alpha = Mathf.Lerp(1f, 0.4f, Mathf.Min(far, 1f));
            c.group.blocksRaycasts = Mathf.Abs(off) < 1.6f;
            if (Mathf.Abs(off) < 2.5f) UpdateCard(c);

            chips[i].color = ChipColor(c.a);
        }
        chipMark.anchoredPosition = new Vector2((index - (cards.Count - 1) * 0.5f) * 202f, 26f);
    }

    Color ChipColor(AircraftData a)
    {
        if (Hangar.Boarding(a)) return Good;
        if (Hangar.Owned(a) && Hangar.Licensed(a)) return new Color(0.1f, 0.32f, 0.3f, 1f);
        if (Hangar.Owned(a)) return new Color(0.42f, 0.28f, 0.07f, 1f);
        return RankSystem.Rank >= a.requiredRank ? UIKit.ButtonColor : Dim;
    }

    void UpdateCard(Card c)
    {
        var a = c.a;
        var d = SaveSystem.Data;
        bool owned = Hangar.Owned(a), lic = Hangar.Licensed(a);
        bool rankOk = RankSystem.Rank >= a.requiredRank;

        if (Hangar.Boarding(a))
            Set(c, "탑승 중", Good, "탑승 중", Dim, "지금 이 비행기를 타고 있어요");
        else if (owned && lic)
            Set(c, "면허 보유", Good, "탑승하기", UIKit.OnColor, "보유 중 · 면허 있음. 바로 탈 수 있어요");
        else if (owned)
        {
            float fee = hangar.ExamFee(a);
            Set(c, "면허 없음", Amber, $"면허 시험   ${fee:N0}", d.money >= fee ? Amber : Dim,
                "보유 중이에요. 제주 활주로에 '부드러운 착륙' 이상으로 내리면 면허를 받아요");
        }
        else if (!rankOk)
            Set(c, "잠김", Locked, $"{RankSystem.NameOf(a.requiredRank)} 계급 필요", Dim,
                $"지금 계급은 {RankSystem.RankName}이에요. 비행해서 XP를 모으면 열려요");
        else
        {
            bool afford = d.money >= a.price;
            Set(c, "미보유", Locked, $"구매   ${a.price:N0}", afford ? UIKit.OnColor : Dim,
                afford ? "구매한 뒤 면허 시험을 통과하면 탈 수 있어요" : $"${a.price - d.money:N0}이 더 필요해요");
        }
    }

    static void Set(Card c, string badge, Color badgeColor, string button, Color buttonColor, string hint)
    {
        c.badgeText.text = badge;
        c.badge.color = badgeColor;
        c.buttonText.text = button;
        c.button.color = buttonColor;
        c.hint.text = hint;
    }

    static void Add(EventTrigger et, EventTriggerType type, System.Action<PointerEventData> action)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(d => action((PointerEventData)d));
        et.triggers.Add(e);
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
