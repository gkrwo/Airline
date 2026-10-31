using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

// 노선 관련 화면 (FlightManager 가 만들어요)
// - 왼쪽 위: 상태 카드 (현재 위치 / 노선 진행 상황)
// - 오른쪽 위: 보유 자금·계급, '노선 선택'·'격납고' 버튼
// - 가운데: 알림 카드 (출발, 도착 정산, 실패 등)
// - 노선 선택 화면: 세계지도 + 목적지 목록 → 탑재 계획
public class RouteUI
{
    static readonly Color Good = new Color(0.06f, 0.43f, 0.34f, 0.94f);
    static readonly Color Bad = new Color(0.64f, 0.18f, 0.18f, 0.94f);
    static readonly Color Yellow = new Color(0.98f, 0.78f, 0.46f, 1f);
    static readonly Color Magenta = new Color(0.93f, 0.45f, 0.62f, 1f);
    static readonly Color Teal = new Color(0.36f, 0.79f, 0.65f, 1f);
    static readonly Color Gray = new Color(0.55f, 0.55f, 0.52f, 1f);
    static readonly Color Dim = new Color(0.22f, 0.23f, 0.24f, 1f);
    const float SideW = 640f;   // 오른쪽 칸 너비

    readonly FlightManager fm;
    readonly TouchControls touch;
    RectTransform safe; Rect lastSafe;
    CanvasGroup hudGroup, menuGroup, noticeGroup;
    GameObject statusCard, hudButtons, listView, loadView;
    TextMeshProUGUI statusTitle, statusDetail, moneyText, rankText, noticeText;
    Image noticePanel;

    // 노선 선택 화면
    TextMeshProUGUI headerText, selInfo, planText, loadTitle, paxText, cargoText, fuelText, summaryText, warnText;
    Image planBtn, goBtn;
    Slider paxSlider, cargoSlider, fuelSlider;
    WorldMapView map;
    RectTransform listContent;
    readonly List<Image> rows = new List<Image>();
    List<FlightManager.RouteOption> routes = new List<FlightManager.RouteOption>();
    int selected = -1;
    bool wasOpen, wasLoad;

    public RouteUI(FlightManager fm)
    {
        this.fm = fm;
        touch = Object.FindAnyObjectByType<TouchControls>();
        UIKit.EnsureEventSystem();
        var canvas = UIKit.MakeCanvas("RouteUI Canvas", 11);
        safe = UIKit.Node("SafeArea", canvas.transform);
        ApplySafeArea();
        BuildHud();
        BuildMenu();
        BuildNotice();
    }

    // ================= 만들기 =================
    void BuildHud()
    {
        var root = UIKit.Node("HUD", safe);
        UIKit.Fill(root);
        hudGroup = root.gameObject.AddComponent<CanvasGroup>();

        // 왼쪽 위 상태 카드
        var card = UIKit.MakePanel("Status", root, UIKit.PanelColor);
        card.raycastTarget = false;
        card.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(590f, 140f));
        statusCard = card.gameObject;
        statusTitle = UIKit.MakeLabel("Title", card.transform, "", 28f, Color.white, TextAlignmentOptions.Left);
        statusTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(550f, 40f));
        statusDetail = UIKit.MakeLabel("Detail", card.transform, "", 22f, UIKit.SubText, TextAlignmentOptions.TopLeft);
        statusDetail.textWrappingMode = TextWrappingModes.Normal;
        statusDetail.rectTransform.Place(new Vector2(0f, 1f), new Vector2(24f, -60f), new Vector2(550f, 72f));

        // 오른쪽 위 지갑
        var wallet = UIKit.MakePanel("Wallet", root, UIKit.PanelColor);
        wallet.raycastTarget = false;
        wallet.rectTransform.Place(new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(424f, 96f));
        moneyText = UIKit.MakeLabel("Money", wallet.transform, "", 34f, Color.white, TextAlignmentOptions.Left);
        moneyText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(22f, -8f), new Vector2(380f, 44f));
        rankText = UIKit.MakeLabel("Rank", wallet.transform, "", 22f, UIKit.SubText, TextAlignmentOptions.Left);
        rankText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(22f, -54f), new Vector2(380f, 30f));

        // 노선 선택 / 격납고 버튼
        var btns = UIKit.Node("Buttons", root);
        UIKit.Fill(btns);
        hudButtons = btns.gameObject;
        UIKit.MakeButton("RouteBtn", btns, "노선 선택", 28f, () => fm.ToggleMenu()).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 1f), new Vector2(-20f, -128f), new Vector2(206f, 68f));
        UIKit.MakeButton("HangarBtn", btns, "격납고", 28f, () => { if (touch != null) touch.Pulse(Key.Tab); }).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 1f), new Vector2(-238f, -128f), new Vector2(206f, 68f));
    }

    void BuildNotice()
    {
        noticePanel = UIKit.MakePanel("Notice", safe, Good);
        noticePanel.raycastTarget = false;
        noticePanel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(900f, 210f));
        noticeGroup = noticePanel.gameObject.AddComponent<CanvasGroup>();
        noticeGroup.alpha = 0f;
        noticeGroup.blocksRaycasts = false;
        noticeText = UIKit.MakeLabel("Text", noticePanel.transform, "", 28f, Color.white);
        noticeText.textWrappingMode = TextWrappingModes.Normal;
        UIKit.Fill(noticeText.rectTransform, 22f);
    }

    void BuildMenu()
    {
        var root = UIKit.Node("RouteMenu", safe);
        UIKit.Fill(root);
        menuGroup = root.gameObject.AddComponent<CanvasGroup>();
        menuGroup.alpha = 0f;
        menuGroup.blocksRaycasts = false;

        var dim = UIKit.Node("Dim", root).gameObject.AddComponent<Image>();   // 뒤쪽 어둡게
        dim.color = new Color(0f, 0f, 0f, 0.6f);
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = new Vector2(-300f, -300f); dim.rectTransform.offsetMax = new Vector2(300f, 300f);

        var panel = UIKit.MakePanel("Panel", root, new Color(0.06f, 0.08f, 0.1f, 0.97f));
        UIKit.Fill(panel.rectTransform, 30f);
        var p = panel.transform;

        UIKit.MakeLabel("Title", p, "노선 선택", 40f, Color.white, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(30f, -20f), new Vector2(600f, 54f));
        headerText = UIKit.MakeLabel("Header", p, "", 24f, UIKit.SubText, TextAlignmentOptions.Left);
        headerText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(30f, -80f), new Vector2(1500f, 34f));
        UIKit.MakeButton("Close", p, "닫기", 28f, () => fm.ToggleMenu()).GetComponent<RectTransform>()
            .Place(new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(170f, 70f));

        // 왼쪽: 세계지도
        map = new WorldMapView(p);
        var mr = map.Area;
        mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one;
        mr.offsetMin = new Vector2(30f, 30f);
        mr.offsetMax = new Vector2(-(SideW + 60f), -130f);
        map.OnPick = PickAirport;

        // 오른쪽: 목적지 목록 / 탑재 계획
        var side = UIKit.Node("Side", p);
        side.anchorMin = new Vector2(1f, 0f); side.anchorMax = new Vector2(1f, 1f);
        side.offsetMin = new Vector2(-(SideW + 30f), 30f);
        side.offsetMax = new Vector2(-30f, -130f);
        BuildList(side);
        BuildLoad(side);
    }

    void BuildList(Transform side)
    {
        var lv = UIKit.Node("List", side);
        UIKit.Fill(lv);
        listView = lv.gameObject;

        UIKit.MakeLabel("ListTitle", lv, "목적지 (가까운 순)", 24f, UIKit.SubText, TextAlignmentOptions.Left).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(4f, 0f), new Vector2(400f, 36f));

        // 위아래로 밀 수 있는 목록
        var scroll = UIKit.Node("Scroll", lv);
        scroll.anchorMin = Vector2.zero; scroll.anchorMax = Vector2.one;
        scroll.offsetMin = new Vector2(0f, 250f); scroll.offsetMax = new Vector2(0f, -46f);
        scroll.gameObject.AddComponent<Image>().color = Color.clear;
        scroll.gameObject.AddComponent<RectMask2D>();
        listContent = UIKit.Node("Content", scroll);
        listContent.anchorMin = new Vector2(0f, 1f); listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(0.5f, 1f);
        listContent.sizeDelta = Vector2.zero; listContent.anchoredPosition = Vector2.zero;
        var sr = scroll.gameObject.AddComponent<ScrollRect>();
        sr.content = listContent; sr.viewport = scroll;
        sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 40f;

        selInfo = UIKit.MakeLabel("SelInfo", lv, "", 24f, Color.white, TextAlignmentOptions.TopLeft);
        selInfo.textWrappingMode = TextWrappingModes.Normal;
        selInfo.rectTransform.Place(new Vector2(0f, 0f), new Vector2(4f, 110f), new Vector2(SideW - 8f, 130f));

        var pb = UIKit.MakeButton("Plan", lv, "탑재 계획", 30f, OnPlan);
        pb.GetComponent<RectTransform>().Place(new Vector2(0f, 0f), Vector2.zero, new Vector2(SideW, 96f));
        planBtn = pb.GetComponent<Image>();
        planText = pb.GetComponentInChildren<TextMeshProUGUI>();
    }

    void BuildLoad(Transform side)
    {
        var ld = UIKit.Node("Load", side);
        UIKit.Fill(ld);
        loadView = ld.gameObject;

        loadTitle = Label(ld, 28f, Color.white, 0f, 44f);
        paxText = Label(ld, 26f, Color.white, -60f, 64f);
        paxSlider = MakeSlider(ld, -128f, v => fm.LoadPax = Mathf.RoundToInt(v));
        cargoText = Label(ld, 26f, Color.white, -190f, 64f);
        cargoSlider = MakeSlider(ld, -258f, v => fm.LoadCargo = Mathf.RoundToInt(v) * 100);
        fuelText = Label(ld, 26f, Color.white, -320f, 64f);
        fuelSlider = MakeSlider(ld, -388f, v => fm.LoadFuel = Mathf.RoundToInt(v) * 100);
        summaryText = Label(ld, 24f, Color.white, -452f, 270f);
        warnText = Label(ld, 24f, new Color(0.94f, 0.58f, 0.58f), -724f, 36f);

        float w = (SideW - 24f) / 3f;
        UIKit.MakeButton("Recommend", ld, "추천값", 28f, () => fm.ApplyRecommend()).GetComponent<RectTransform>()
            .Place(new Vector2(0f, 0f), Vector2.zero, new Vector2(w, 90f));
        UIKit.MakeButton("Back", ld, "뒤로", 28f, () => fm.BackToList()).GetComponent<RectTransform>()
            .Place(new Vector2(0f, 0f), new Vector2(w + 12f, 0f), new Vector2(w, 90f));
        var go = UIKit.MakeButton("Go", ld, "출발", 30f, () => fm.StartRoute());
        go.GetComponent<RectTransform>().Place(new Vector2(0f, 0f), new Vector2(2f * (w + 12f), 0f), new Vector2(w, 90f));
        goBtn = go.GetComponent<Image>();
    }

    static TextMeshProUGUI Label(Transform t, float size, Color color, float y, float h)
    {
        var l = UIKit.MakeLabel("Label", t, "", size, color, TextAlignmentOptions.TopLeft);
        l.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(SideW, h));
        return l;
    }

    // 손가락으로 끄는 막대 (슬라이더)
    static Slider MakeSlider(Transform parent, float y, System.Action<float> onChange)
    {
        var root = UIKit.Node("Slider", parent);
        root.Place(new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(SideW, 50f));

        var track = UIKit.MakePanel("Track", root, new Color(0.22f, 0.24f, 0.26f, 1f));
        track.pixelsPerUnitMultiplier = 3f;
        var tr = track.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.5f); tr.anchorMax = new Vector2(1f, 0.5f); tr.sizeDelta = new Vector2(0f, 14f);

        var fillArea = UIKit.Node("Fill Area", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(-30f, 14f);
        var fill = UIKit.MakePanel("Fill", fillArea, UIKit.OnColor);
        fill.pixelsPerUnitMultiplier = 3f;
        fill.raycastTarget = false;
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = UIKit.Node("Handle Area", root);
        handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(25f, 0f); handleArea.offsetMax = new Vector2(-25f, 0f);
        var handle = UIKit.MakeCircle("Handle", handleArea, Color.white);
        handle.rectTransform.sizeDelta = new Vector2(50f, 0f);

        var s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.wholeNumbers = true;
        s.navigation = new Navigation { mode = Navigation.Mode.None };
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    // ================= 동작 =================
    public void Tick()
    {
        float dt = Time.unscaledDeltaTime;
        if (Screen.safeArea != lastSafe) ApplySafeArea();

        bool open = FlightManager.MenuOpen;
        if (open && !wasOpen) OnMenuOpened();
        wasOpen = open;
        menuGroup.alpha = open ? 1f : 0f;
        menuGroup.blocksRaycasts = open;

        bool hud = !open && !Hangar.IsOpen;
        hudGroup.alpha = hud ? 1f : 0f;
        hudGroup.blocksRaycasts = hud;
        if (hud) TickHud();
        if (open) TickMenu(dt);

        string n = fm.Notice;
        bool show = !string.IsNullOrEmpty(n);
        if (show) { noticeText.text = n; noticePanel.color = fm.NoticeFail ? Bad : Good; }
        noticeGroup.alpha = Mathf.MoveTowards(noticeGroup.alpha, show ? 1f : 0f, dt * 6f);
    }

    void TickHud()
    {
        var d = SaveSystem.Data;
        bool exam = Hangar.ExamActive;
        statusCard.SetActive(!exam);
        statusTitle.text = fm.StatusTitle;
        statusDetail.text = fm.StatusDetail;
        moneyText.text = $"${d.money:N0}";
        rankText.text = RankSystem.IsMax ? $"{RankSystem.RankName} · 최고 계급"
                                         : $"{RankSystem.RankName} · {RankSystem.NextName}까지 {RankSystem.XpToNext} XP";
        hudButtons.SetActive(!fm.OnRoute && !exam);
    }

    void OnMenuOpened()
    {
        routes = fm.GetRoutes();
        BuildRows();
        map.Fit();
        selected = -1;
        wasLoad = false;
    }

    void BuildRows()
    {
        foreach (var r in rows) Object.Destroy(r.gameObject);
        rows.Clear();
        const float rowH = 104f, gap = 8f;
        for (int i = 0; i < routes.Count; i++)
        {
            var r = routes[i];
            int idx = i;
            var b = UIKit.MakeButton("Row " + r.to.code, listContent, "", 26f, () => Select(idx));
            var rt = b.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, rowH);
            rt.anchoredPosition = new Vector2(0f, -i * (rowH + gap));
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Left;
            t.margin = new Vector4(20f, 0f, 20f, 0f);
            string info = r.canFly ? $"예상 순이익 ${r.profit:N0} · XP {r.xp}" : "<color=#F09595>이 기체로는 갈 수 없어요</color>";
            t.text = $"<b>{r.to.name}</b>  <color=#B4B2A9>{r.to.code}</color><pos=72%>{r.km:N0} km\n<size=80%>{info}</size>";
            rows.Add(b.GetComponent<Image>());
        }
        listContent.sizeDelta = new Vector2(0f, routes.Count * (rowH + gap));
        listContent.anchoredPosition = Vector2.zero;
    }

    void Select(int i)
    {
        if (fm.LoadView || i < 0 || i >= routes.Count) return;
        selected = i;
    }

    void PickAirport(AirportDatabase.Info a)
    {
        Select(routes.FindIndex(r => r.to.code == a.code));
    }

    void OnPlan()
    {
        if (selected < 0) return;
        var r = routes[selected];
        if (r.canFly) fm.OpenLoadPlan(r.to, r.km);
    }

    void TickMenu(float dt)
    {
        var here = fm.Here;
        var a = fm.Aircraft;
        var d = SaveSystem.Data;
        string ac = a != null ? $"{a.displayName}  좌석 {a.seats} · 항속 {a.rangeKm:N0} km" : "비행기 없음";
        string warn = a != null && !FlightManager.HasLoadInfo(a) ? "   <color=#F09595>이 기종 카드에 연료·탑재 정보가 없어요</color>" : "";
        headerText.text = $"출발  {here?.name} ({here?.code})   ·   {ac}   ·   보유 ${d.money:N0}{warn}";

        bool load = fm.LoadView;
        listView.SetActive(!load);
        loadView.SetActive(load);
        if (load && !wasLoad) ConfigureSliders();
        wasLoad = load;

        var target = load ? fm.SelectedTo : (selected >= 0 ? routes[selected].to : null);
        map.SetRoute(here, target);
        StyleDots(here, target);
        map.Tick(dt);

        if (load) TickLoad(); else TickList();
    }

    void StyleDots(AirportDatabase.Info here, AirportDatabase.Info target)
    {
        foreach (var ap in AirportDatabase.All)
        {
            int idx = routes.FindIndex(r => r.to.code == ap.code);
            if (here != null && ap.code == here.code) map.SetDot(ap.code, Yellow, 26f, $"{ap.code} {ap.name}");
            else if (target != null && ap.code == target.code) map.SetDot(ap.code, Magenta, 24f, $"{ap.code} {ap.name}");
            else if (idx >= 0) map.SetDot(ap.code, routes[idx].canFly ? Teal : Gray, 16f, ap.code);
            else map.SetDot(ap.code, Dim, 10f, "");
        }
    }

    void TickList()
    {
        for (int i = 0; i < rows.Count; i++)
            rows[i].color = i == selected ? UIKit.OnColor : routes[i].canFly ? UIKit.ButtonColor : Dim;

        if (selected < 0)
        {
            selInfo.text = "<color=#B4B2A9>목록이나 지도에서 목적지를 고르세요</color>";
            planBtn.color = Dim;
            planText.text = "탑재 계획";
            return;
        }
        var r = routes[selected];
        selInfo.text = $"<b>{fm.Here.name} → {r.to.name}</b>   {r.km:N0} km\n" +
            (r.canFly ? $"필요 연료 {r.minFuel:N0} kg · 예상 순이익 ${r.profit:N0} · XP {r.xp}"
                      : "<color=#F09595>항속거리나 연료 용량이 부족해요. 격납고에서 더 큰 비행기를 골라보세요</color>");
        planBtn.color = r.canFly ? UIKit.OnColor : Dim;
        planText.text = r.canFly ? "탑재 계획  →" : "갈 수 없어요";
    }

    void ConfigureSliders()
    {
        var a = fm.Aircraft;
        var to = fm.SelectedTo;
        if (a == null || to == null) return;
        SetRange(paxSlider, fm.PaxDemand(a, to));
        SetRange(cargoSlider, fm.CargoDemand(a, to) / 100);
        SetRange(fuelSlider, Mathf.FloorToInt(a.maxFuelKg / 100f));
    }

    static void SetRange(Slider s, int max)
    {
        s.SetValueWithoutNotify(0f);   // 범위를 바꿀 때 값이 엉뚱하게 바뀌지 않게
        s.minValue = 0f;
        s.maxValue = Mathf.Max(0, max);
    }

    void TickLoad()
    {
        var a = fm.Aircraft;
        var to = fm.SelectedTo;
        if (a == null || to == null) return;
        float km = fm.SelectedKm;

        paxSlider.SetValueWithoutNotify(fm.LoadPax);
        cargoSlider.SetValueWithoutNotify(fm.LoadCargo / 100);
        fuelSlider.SetValueWithoutNotify(fm.LoadFuel / 100);

        int paxDemand = fm.PaxDemand(a, to);
        int cargoDemand = fm.CargoDemand(a, to);
        float minFuel = fm.MinFuel(a, km);
        float trip = fm.TripFuel(a, km);

        loadTitle.text = $"탑재 계획   {fm.Here.name} → {to.name}  ({km:N0} km)";
        paxText.text = $"승객  <b>{fm.LoadPax}</b>명\n<size=80%><color=#B4B2A9>좌석 {a.seats} · 이번 수요 {paxDemand}명</color></size>";
        cargoText.text = $"화물  <b>{fm.LoadCargo:N0}</b> kg\n<size=80%><color=#B4B2A9>최대 {a.maxCargoKg:N0} · 이번 수요 {cargoDemand:N0} kg</color></size>";
        string fc = fm.LoadFuel >= minFuel ? "#97C459" : "#F09595";
        fuelText.text = $"연료  <color={fc}><b>{fm.LoadFuel:N0}</b> kg</color>\n<size=80%><color=#B4B2A9>필요 {minFuel:N0} = 운항 {trip:N0} + 예비 {fm.ReserveFuel(a):N0}</color></size>";

        float tow = fm.TakeoffWeight(a, fm.LoadPax, fm.LoadCargo, fm.LoadFuel);
        float ticket = fm.Ticket(a, km);
        float fuelCost = fm.LoadFuel * fm.fuelPricePerKg;
        float paxIncome = fm.PaxRevenue(fm.LoadPax, km);
        float cargoIncome = fm.CargoRevenue(fm.LoadCargo, km);
        float refund = Mathf.Max(0f, fm.LoadFuel - trip) * fm.fuelPricePerKg;
        float net = paxIncome + cargoIncome + refund - ticket - fuelCost;
        string tc = tow <= a.maxTakeoffMass ? "#97C459" : "#F09595";
        string sub = "<size=80%><color=#B4B2A9>";
        summaryText.text =
            $"이륙 중량<pos=40%><color={tc}>{tow:N0}</color> / {a.maxTakeoffMass:N0} kg\n" +
            $"출발 비용<pos=40%>${ticket + fuelCost:N0}\n" +
            $"{sub}    통행권 ${ticket:N0} + 연료 ${fuelCost:N0}</color></size>\n" +
            $"도착 수입<pos=40%>${paxIncome + cargoIncome + refund:N0}\n" +
            $"{sub}    승객 ${paxIncome:N0} + 화물 ${cargoIncome:N0} + 연료 환급 ${refund:N0}</color></size>\n" +
            $"예상 순이익<pos=40%><b>${net:N0}</b>\n" +
            $"{sub}    착륙 보너스 전 · XP +{fm.Xp(km)}</color></size>";

        string warn = "";
        if (fm.LoadFuel < minFuel) warn += "연료가 부족해요.  ";
        if (tow > a.maxTakeoffMass) warn += "너무 무거워요.  ";
        if (SaveSystem.Data.money < ticket + fuelCost) warn += "돈이 부족해요.";
        warnText.text = warn;
        goBtn.color = warn == "" ? UIKit.OnColor : Dim;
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
