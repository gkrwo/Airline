using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// 비행 관리 (빠른 비행 모드)
// 노선 선택 → 탑재 계획(승객·화물·연료) → 출발 → 웨이포인트 → 착륙 접근 → 착륙 → 정산
// 지금 맵의 활주로 두 개를 "출발 공항 / 도착 공항" 대역으로 써요
public class FlightManager : MonoBehaviour
{
    enum Phase { Idle, Departing, Approach, Done }

    [Header("대역 활주로 (맵에 있는 활주로의 Airport 코드)")]
    public string departureRunwayCode = "GMP";
    public string arrivalRunwayCode = "CJU";

    [Header("빠른 비행")]
    public float waypointDistance = 5000f;   // 활주로 끝에서 웨이포인트까지 (m)
    public float waypointRadius = 1000f;     // 이 거리 안에 들어오면 통과 (m)
    public float waypointMinAltFt = 1000f;   // 통과 최소 고도 (ft)

    [Header("경제")]
    public float minRouteKm = 150f;          // 이보다 가까운 공항은 노선 없음
    public float fareBase = 50f;             // 기본 요금 ($/명)
    public float farePerKm = 0.14f;          // 거리당 요금 ($/명/km)
    public float cargoRatePerKgKm = 0.0004f; // 화물 운임 ($/kg/km)
    public float ticketRate = 0.08f;         // 통행권 = 만석 승객 수입의 8%
    public float fuelPricePerKg = 0.9f;      // 연료 가격 ($/kg)
    public float reserveHours = 0.75f;       // 예비 연료 (시간)
    public float paxWeightKg = 100f;         // 승객 1명 + 짐 무게 (kg)
    public float rewardRate = 1f;            // 빠른 비행 수입 비율 (나중에 밸런스 조정)

    public static bool MenuOpen { get; private set; }

    AirplaneController plane;
    Rigidbody planeRb;
    LandingPractice practice;
    Airport depRunway, arrRunway;
    Phase phase = Phase.Idle;
    Vector3 waypoint;
    GameObject waypointMarker;

    // 탑재 계획 화면
    bool loadView;
    AirportDatabase.Info selTo;
    float selKm;
    int loadPax, loadCargo, loadFuel;

    // 진행 중인 노선
    AirportDatabase.Info routeFrom, routeTo;
    AircraftData routeAircraft;
    float routeKm, routeCost, routeTripFuel, flightTimer;
    int routePax, routeCargo, routeFuel;
    bool airborne;

    string resultText = "";
    float resultTime;
    bool resultFail;
    Vector2 scroll;

    void Start()
    {
        SaveSystem.Load();
        RankSystem.GrantRetroXp();
        if (AirportDatabase.Get(SaveSystem.Data.currentAirport) == null) SaveSystem.Data.currentAirport = "GMP";
        Debug.Log("저장 위치: " + Application.persistentDataPath);

        plane = FindFirstObjectByType<AirplaneController>();
        if (plane != null) { planeRb = plane.GetComponent<Rigidbody>(); plane.Landed += OnLanded; }
        practice = FindFirstObjectByType<LandingPractice>();
        foreach (var a in FindObjectsByType<Airport>(FindObjectsSortMode.None))
        {
            if (a.code == departureRunwayCode) depRunway = a;
            if (a.code == arrivalRunwayCode) arrRunway = a;
        }
        if (depRunway == null || arrRunway == null) Debug.LogWarning("대역 활주로의 Airport 코드를 확인해 주세요!");

        if (depRunway != null)
        {
            Vector3 dir = depRunway.transform.forward; dir.y = 0f; dir.Normalize();
            waypoint = depRunway.transform.position + dir * (depRunway.transform.localScale.z / 2f + waypointDistance);
            waypoint.y = 0f;

            waypointMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            waypointMarker.name = "WaypointMarker";
            Destroy(waypointMarker.GetComponent<Collider>());
            waypointMarker.transform.position = waypoint + Vector3.up * 400f;
            waypointMarker.transform.localScale = new Vector3(25f, 400f, 25f);
            waypointMarker.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.8f, 0.2f, 1f));
            waypointMarker.SetActive(false);
        }
        MenuOpen = false;
    }

    void OnDestroy()
    {
        if (plane != null) plane.Landed -= OnLanded;
        MenuOpen = false;
    }

    void OnApplicationPause(bool paused) { if (paused) SaveSystem.Save(); }
    void OnApplicationQuit() { SaveSystem.Save(); }

    // ---------- 경제 / 탑재 계산 ----------
    AircraftData Aircraft => plane != null ? plane.aircraft : null;
    static bool HasLoadInfo(AircraftData a) => a != null && a.emptyMass > 0f && a.maxFuelKg > 0f;

    float Fare(float km) => fareBase + farePerKm * km;
    float PaxRevenue(int pax, float km) => pax * Fare(km) * rewardRate;
    float CargoRevenue(int kg, float km) => kg * cargoRatePerKgKm * km * rewardRate;
    float Ticket(AircraftData a, float km) => a.seats * Fare(km) * ticketRate;
    int Xp(float km) => 20 + Mathf.RoundToInt(km / 40f);

    float TripFuel(AircraftData a, float km) => a.fuelBurnKgH * (km / (a.cruiseSpeedKt * 1.852f)) * 1.05f;
    float ReserveFuel(AircraftData a) => a.fuelBurnKgH * reserveHours;
    float MinFuel(AircraftData a, float km) => TripFuel(a, km) + ReserveFuel(a);
    float TakeoffWeight(AircraftData a, int pax, int cargo, int fuel) => a.emptyMass + pax * paxWeightKg + cargo + fuel;

    bool CanFly(AircraftData a, float km) => HasLoadInfo(a) && km <= a.rangeKm && MinFuel(a, km) <= a.maxFuelKg;

    // 노선마다 수요가 조금씩 달라요 (비행할 때마다 바뀜)
    float Demand01(string key)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in key) h = h * 31 + c;
            h ^= SaveSystem.Data.flightsCompleted * 7919;
            return ((h & 0x7fffffff) % 1000) / 1000f;
        }
    }
    int PaxDemand(AircraftData a, AirportDatabase.Info to) =>
        Mathf.RoundToInt(a.seats * (0.65f + 0.35f * Demand01(SaveSystem.Data.currentAirport + to.code)));
    int CargoDemand(AircraftData a, AirportDatabase.Info to) =>
        Mathf.RoundToInt(a.maxCargoKg * (0.4f + 0.6f * Demand01(to.code + "cargo")) / 100f) * 100;

    // 추천 탑재: 수요만큼 태우고, 필요한 연료를 싣고, 무게가 넘으면 화물 → 승객 순으로 줄이기
    (int pax, int cargo, int fuel) Recommend(AircraftData a, AirportDatabase.Info to, float km)
    {
        int fuel = Mathf.Min(Mathf.CeilToInt(MinFuel(a, km) / 100f) * 100, Mathf.FloorToInt(a.maxFuelKg));
        int pax = PaxDemand(a, to);
        int cargo = CargoDemand(a, to);
        while (TakeoffWeight(a, pax, cargo, fuel) > a.maxTakeoffMass && cargo > 0) cargo -= 100;
        while (TakeoffWeight(a, pax, cargo, fuel) > a.maxTakeoffMass && pax > 0) pax--;
        return (pax, Mathf.Max(0, cargo), fuel);
    }

    float Profit(AircraftData a, float km, int pax, int cargo) =>
        PaxRevenue(pax, km) + CargoRevenue(cargo, km) - Ticket(a, km) - TripFuel(a, km) * fuelPricePerKg;

    float AltFt => (plane.transform.position.y + 0.5f * plane.transform.localScale.y) * 3.281f;

    // ---------- 진행 ----------
    void Update()
    {
        if (resultTime > 0f) resultTime -= Time.unscaledDeltaTime;
        if (plane == null) return;
        var kb = Keyboard.current;

        if (MenuOpen && Hangar.IsOpen) { MenuOpen = false; loadView = false; }

        // R / L: 비행 중이면 포기, 무게는 기본값으로
        if (kb != null && (kb.rKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame))
        {
            if (phase == Phase.Departing || phase == Phase.Approach) Fail("비행을 포기했어요");
            phase = Phase.Idle;
            planeRb.mass = plane.mass;
        }

        if (kb != null && kb.mKey.wasPressedThisFrame) ToggleMenu();

        if (phase == Phase.Departing || phase == Phase.Approach) flightTimer += Time.deltaTime;

        // 아직 안 떴는데 비행기를 바꾸면 노선 취소 + 환불
        if (phase == Phase.Departing && !airborne && Aircraft != routeAircraft)
        {
            SaveSystem.Data.money += routeCost;
            SaveSystem.Save();
            phase = Phase.Idle;
            ShowResult("비행기를 바꿔서 노선을 취소했어요. 낸 돈은 환불됐어요", 4f);
        }

        if (phase == Phase.Departing)
        {
            if (AltFt > 30f) airborne = true;
            Vector3 p = plane.transform.position; p.y = 0f;
            if (Vector3.Distance(p, waypoint) < waypointRadius && AltFt >= waypointMinAltFt) StartApproachPhase();
        }

        if (waypointMarker != null) waypointMarker.SetActive(phase == Phase.Departing);
    }

    void ToggleMenu()
    {
        if (MenuOpen) { MenuOpen = false; loadView = false; Time.timeScale = 1f; return; }
        if (Hangar.IsOpen || Hangar.ExamActive) return;
        if (phase == Phase.Departing || phase == Phase.Approach) { ShowResult("비행 중에는 노선을 바꿀 수 없어요 (R: 포기)", 3f); return; }
        if (planeRb.linearVelocity.magnitude > 1f) { ShowResult("비행기가 멈춰 있을 때만 노선을 고를 수 있어요", 3f); return; }
        MenuOpen = true;
        loadView = false;
        Time.timeScale = 0f;
    }

    void OpenLoadPlan(AirportDatabase.Info to, float km)
    {
        selTo = to;
        selKm = km;
        (loadPax, loadCargo, loadFuel) = Recommend(Aircraft, to, km);
        loadView = true;
    }

    void StartRoute()
    {
        var a = Aircraft;
        var d = SaveSystem.Data;
        float tow = TakeoffWeight(a, loadPax, loadCargo, loadFuel);
        float cost = Ticket(a, selKm) + loadFuel * fuelPricePerKg;

        if (loadFuel < MinFuel(a, selKm)) { ShowResult("연료가 부족해서 출발할 수 없어요", 3f); return; }
        if (tow > a.maxTakeoffMass) { ShowResult("최대 이륙 중량을 넘었어요", 3f); return; }
        if (d.money < cost) { ShowResult("돈이 부족해요", 3f); return; }

        d.money -= cost;
        SaveSystem.Save();

        routeFrom = AirportDatabase.Get(d.currentAirport);
        routeTo = selTo;
        routeKm = selKm;
        routeAircraft = a;
        routePax = loadPax; routeCargo = loadCargo; routeFuel = loadFuel;
        routeTripFuel = TripFuel(a, selKm);
        routeCost = cost;
        flightTimer = 0f;
        airborne = false;
        phase = Phase.Departing;

        MenuOpen = false;
        loadView = false;
        Time.timeScale = 1f;
        plane.ResetPlane();
        planeRb.mass = tow; // 실은 무게만큼 무거워져요

        ShowResult($"{routeFrom.name} → {routeTo.name} 출발!  (이륙 중량 {tow:N0}kg)\n" +
                   $"보라색 기둥까지 {waypointMinAltFt:N0}ft 이상으로 날아가세요", 5f);
    }

    void StartApproachPhase()
    {
        if (practice == null) { Fail("LandingPractice가 없어요"); return; }
        phase = Phase.Approach;
        planeRb.mass = TakeoffWeight(routeAircraft, routePax, routeCargo, routeFuel) - routeTripFuel; // 연료를 쓴 만큼 가벼워짐
        practice.StartApproach();
        ShowResult($"순항 구간 생략! (연료 {routeTripFuel:N0}kg 사용)\n{routeTo.name} ({routeTo.code}) 착륙 접근을 시작해요", 4f);
    }

    void OnLanded(string result, bool success, GameObject hit)
    {
        if (Hangar.ExamActive) return;

        if (phase == Phase.Departing)
        {
            if (!success) Fail("추락: " + result);
            else if (airborne) Fail("웨이포인트 전에 착륙했어요 (회항)");
            return;
        }
        if (phase != Phase.Approach) return;

        if (!success) { Fail("추락: " + result); return; }
        if (hit.GetComponentInParent<Airport>() != arrRunway) { Fail("활주로가 아닌 곳에 착륙했어요"); return; }
        Arrive(result);
    }

    void Arrive(string result)
    {
        bool butter = result.StartsWith("버터");
        bool soft = result.StartsWith("부드러운");
        float bonus = butter ? 1.5f : soft ? 1.2f : 1f;

        float paxIncome = PaxRevenue(routePax, routeKm) * bonus;
        float cargoIncome = CargoRevenue(routeCargo, routeKm) * bonus;
        float refund = Mathf.Max(0f, routeFuel - routeTripFuel) * fuelPricePerKg;
        float net = paxIncome + cargoIncome + refund - routeCost;
        int xp = Xp(routeKm) + (butter ? 20 : soft ? 10 : 0);

        var d = SaveSystem.Data;
        d.money += paxIncome + cargoIncome + refund;
        d.flightsCompleted++;
        if (butter) d.butterLandings++;
        d.totalFlightMinutes += flightTimer / 60f;
        d.currentAirport = routeTo.code;
        bool rankUp = RankSystem.AddXp(xp);
        SaveSystem.Save();

        phase = Phase.Done;
        string up = rankUp ? $"\n승급! 이제 {RankSystem.RankName}이에요!" : "";
        ShowResult($"도착 완료! {routeFrom.name} → {routeTo.name} ({routeKm:N0}km)   착륙 보너스 x{bonus:0.0}\n" +
                   $"승객 ${paxIncome:N0} + 화물 ${cargoIncome:N0} + 연료 환급 ${refund:N0}\n" +
                   $"순이익 ${net:N0}   XP +{xp}{up}\nR: 다음 비행 준비", 12f);
    }

    void Fail(string why)
    {
        phase = Phase.Done;
        ShowResult($"비행 실패: {why}\n통행권과 연료비 ${routeCost:N0}을 잃었어요\nR: 다시 준비", 8f, true);
    }

    void ShowResult(string t, float time = 8f, bool fail = false)
    {
        resultText = t; resultTime = time; resultFail = fail;
    }

    // ---------- 테스트 메뉴 (Inspector의 점 세 개 ⋮) ----------
    [ContextMenu("저장 데이터 초기화")]
    void ResetSave() { SaveSystem.ResetData(); Debug.Log("저장 데이터를 초기화했어요"); }

    [ContextMenu("[테스트] XP +1000")]
    void AddTestXp() { RankSystem.AddXp(1000); SaveSystem.Save(); Debug.Log($"현재 계급: {RankSystem.RankName}"); }

    // ---------- 화면 ----------
    string DirText(Vector3 target)
    {
        Vector3 to = target - plane.transform.position; to.y = 0f;
        Vector3 fwd = plane.transform.forward; fwd.y = 0f;
        float turn = Vector3.SignedAngle(fwd, to, Vector3.up);
        return Mathf.Abs(turn) < 5f ? "정면" : turn > 0f ? $"오른쪽 {turn:0}°" : $"왼쪽 {-turn:0}°";
    }

    float DistKm(Vector3 target)
    {
        Vector3 d = target - plane.transform.position; d.y = 0f;
        return d.magnitude / 1000f;
    }

    void OnGUI()
    {
        if (plane == null) return;
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 22 };

        if (MenuOpen) { DrawMenu(btn); return; }
        if (Hangar.IsOpen) return;

        if ((phase == Phase.Idle || phase == Phase.Done) && !Hangar.ExamActive &&
            GUI.Button(new Rect(Screen.width / 2f - 320f, 10f, 200f, 50f), "노선 선택 (M)", btn)) ToggleMenu();

        var d = SaveSystem.Data;
        var here = AirportDatabase.Get(d.currentAirport);
        string line1;
        if (phase == Phase.Departing)
            line1 = $"{routeFrom.name} → {routeTo.name} ({routeKm:N0}km)    보라색 기둥까지 {DistKm(waypoint):0.0}km, {DirText(waypoint)}    고도 {AltFt:N0} / {waypointMinAltFt:N0}ft 이상";
        else if (phase == Phase.Approach && arrRunway != null)
        {
            Vector3 rwy = arrRunway.transform.forward; rwy.y = 0f;
            Vector3 fwd = plane.transform.forward; fwd.y = 0f;
            float align = Vector3.SignedAngle(fwd, rwy, Vector3.up);
            line1 = $"{routeTo.name} 착륙 접근    활주로까지 {DistKm(arrRunway.transform.position):0.0}km, {DirText(arrRunway.transform.position)}    활주로 방향 차이 {align:0}°";
        }
        else
            line1 = $"현재 위치: {here.name} ({here.code})    M: 노선 선택  (노선 없이 날면 보상 없음)";

        string next = RankSystem.IsMax ? "최고 계급 달성!" : $"다음 계급 {RankSystem.NextName}까지 {RankSystem.XpToNext} XP";
        string s = line1 + "\n" +
                   $"보유 자금: ${d.money:N0}    완료 비행: {d.flightsCompleted}회 (버터 {d.butterLandings}회)\n" +
                   $"계급: {RankSystem.RankName} ({d.xp} XP)    {next}";

        var style = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;
        var box = new Rect(Screen.width / 2f - 600f, Screen.height - 125f, 1200f, 110f);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(box, s, style);

        if (resultTime > 0f)
        {
            var big = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            var rbox = new Rect(Screen.width / 2f - 520f, 230f, 1040f, 210f);
            GUI.color = resultFail ? new Color(0.5f, 0f, 0f, 0.75f) : new Color(0f, 0.3f, 0f, 0.7f);
            GUI.DrawTexture(rbox, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rbox, resultText, big);
        }
    }

    void DrawMenu(GUIStyle btn)
    {
        var area = new Rect(Screen.width * 0.1f, Screen.height * 0.08f, Screen.width * 0.8f, Screen.height * 0.84f);
        GUI.color = new Color(0.05f, 0.1f, 0.15f, 0.95f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUILayout.BeginArea(new Rect(area.x + 20f, area.y + 15f, area.width - 40f, area.height - 30f));
        if (loadView) DrawLoadPlan(btn); else DrawRouteList(btn);
        GUILayout.EndArea();
    }

    void DrawRouteList(GUIStyle btn)
    {
        var d = SaveSystem.Data;
        var here = AirportDatabase.Get(d.currentAirport);
        var a = Aircraft;

        var title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
        title.normal.textColor = Color.white;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
        label.normal.textColor = Color.white;

        GUILayout.Label($"노선 선택    출발: {here.name} ({here.code})", title);
        GUILayout.Label($"기체: {(a != null ? a.displayName : "없음")}  (좌석 {(a != null ? a.seats : 0)}, 항속 {(a != null ? a.rangeKm : 0):N0}km)    보유 자금: ${d.money:N0}", label);
        if (a != null && !HasLoadInfo(a))
            GUILayout.Label("<color=#f77>이 기종 카드에 연료·탑재 정보가 없어요. Tools 메뉴에서 채워주세요.</color>", label);
        GUILayout.Space(8f);

        var routes = AirportDatabase.All
            .Where(x => x.code != here.code)
            .Select(x => new { to = x, km = AirportDatabase.DistanceKm(here, x) })
            .Where(r => r.km >= minRouteKm)
            .OrderBy(r => r.km);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var r in routes)
        {
            bool can = CanFly(a, r.km);
            string info;
            if (can)
            {
                var plan = Recommend(a, r.to, r.km);
                info = $"예상 순이익 ${Profit(a, r.km, plan.pax, plan.cargo):N0}  ·  XP {Xp(r.km)}  ·  필요 연료 {MinFuel(a, r.km):N0}kg";
            }
            else info = "<color=#f77>이 기체로는 갈 수 없어요</color>";

            GUILayout.BeginHorizontal("box");
            GUILayout.Label($"<b>{r.to.name}</b> <color=#9ab>{r.to.code}</color>    {r.km:N0}km\n<size=17>{info}</size>",
                            label, GUILayout.Height(70f));
            GUILayout.FlexibleSpace();

            var size = new[] { GUILayout.Width(200f), GUILayout.Height(70f) };
            GUI.enabled = can;
            if (GUILayout.Button(can ? "탑재 계획" : "항속거리 부족", btn, size)) OpenLoadPlan(r.to, r.km);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }
        GUILayout.EndScrollView();

        GUILayout.Space(10f);
        if (GUILayout.Button("닫기 (M)", btn, GUILayout.Height(55f))) ToggleMenu();
    }

    void DrawLoadPlan(GUIStyle btn)
    {
        var d = SaveSystem.Data;
        var here = AirportDatabase.Get(d.currentAirport);
        var a = Aircraft;
        float km = selKm;

        var title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
        title.normal.textColor = Color.white;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
        label.normal.textColor = Color.white;

        int paxDemand = PaxDemand(a, selTo);
        int cargoDemand = CargoDemand(a, selTo);
        float minFuel = MinFuel(a, km);

        GUILayout.Label($"탑재 계획    {here.name} → {selTo.name} ({km:N0}km)    기체: {a.displayName}", title);
        GUILayout.Space(10f);

        // 승객
        GUILayout.Label($"승객: <b>{loadPax}</b>명   (좌석 {a.seats}, 이번 노선 수요 {paxDemand}명)", label);
        loadPax = Mathf.RoundToInt(GUILayout.HorizontalSlider(loadPax, 0, paxDemand, GUILayout.Height(30f)));
        GUILayout.Space(8f);

        // 화물
        GUILayout.Label($"화물: <b>{loadCargo:N0}</b>kg   (최대 {a.maxCargoKg:N0}kg, 이번 노선 수요 {cargoDemand:N0}kg)", label);
        loadCargo = Mathf.RoundToInt(GUILayout.HorizontalSlider(loadCargo, 0, cargoDemand, GUILayout.Height(30f)) / 100f) * 100;
        GUILayout.Space(8f);

        // 연료
        string fuelColor = loadFuel >= minFuel ? "#6f6" : "#f77";
        GUILayout.Label($"연료: <color={fuelColor}><b>{loadFuel:N0}</b>kg</color>   (최대 {a.maxFuelKg:N0}kg, 필요 {minFuel:N0}kg = 운항 {TripFuel(a, km):N0} + 예비 {ReserveFuel(a):N0})", label);
        loadFuel = Mathf.RoundToInt(GUILayout.HorizontalSlider(loadFuel, 0, a.maxFuelKg, GUILayout.Height(30f)) / 100f) * 100;
        GUILayout.Space(14f);

        // 요약
        float tow = TakeoffWeight(a, loadPax, loadCargo, loadFuel);
        float ticket = Ticket(a, km);
        float fuelCost = loadFuel * fuelPricePerKg;
        float income = PaxRevenue(loadPax, km) + CargoRevenue(loadCargo, km);
        float refund = Mathf.Max(0f, loadFuel - TripFuel(a, km)) * fuelPricePerKg;
        float net = income + refund - ticket - fuelCost;
        string towColor = tow <= a.maxTakeoffMass ? "#6f6" : "#f77";

        GUILayout.Label($"이륙 중량: <color={towColor}><b>{tow:N0}</b>kg</color> / 최대 {a.maxTakeoffMass:N0}kg   (빈 무게 {a.emptyMass:N0}kg)", label);
        GUILayout.Label($"출발할 때 내는 돈: 통행권 ${ticket:N0} + 연료 ${fuelCost:N0} = <b>${ticket + fuelCost:N0}</b>   (보유 ${d.money:N0})", label);
        GUILayout.Label($"도착하면 받는 돈: 승객 ${PaxRevenue(loadPax, km):N0} + 화물 ${CargoRevenue(loadCargo, km):N0} + 남은 연료 환급 ${refund:N0}", label);
        GUILayout.Label($"예상 순이익: <b>${net:N0}</b>  (착륙 보너스 전)   XP {Xp(km)}", label);

        string warn = "";
        if (loadFuel < minFuel) warn += "연료가 부족해요.  ";
        if (tow > a.maxTakeoffMass) warn += "무게가 너무 무거워요.  ";
        if (d.money < ticket + fuelCost) warn += "돈이 부족해요.";
        if (warn != "") GUILayout.Label($"<color=#f77>{warn}</color>", label);

        GUILayout.FlexibleSpace();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("추천값", btn, GUILayout.Height(60f))) (loadPax, loadCargo, loadFuel) = Recommend(a, selTo, km);
        if (GUILayout.Button("뒤로", btn, GUILayout.Height(60f))) loadView = false;
        GUI.enabled = warn == "";
        if (GUILayout.Button("출발", btn, GUILayout.Height(60f))) StartRoute();
        GUI.enabled = true;
        GUILayout.EndHorizontal();
    }
}