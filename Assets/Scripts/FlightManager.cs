using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 비행 관리 (빠른 비행 모드)
// 노선 선택 → 탑재 계획(승객·화물·연료) → 출발 → 웨이포인트 → 착륙 접근 → 착륙 → 정산
// 지금 맵의 활주로 두 개를 "출발 공항 / 도착 공항" 대역으로 써요
// 화면은 RouteUI 가 그려요
public class FlightManager : MonoBehaviour
{
    public enum Phase { Idle, Departing, Approach, Done }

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

    // 노선 목록 한 줄
    public struct RouteOption
    {
        public AirportDatabase.Info to;
        public float km;
        public bool canFly;
        public float profit;
        public float minFuel;
        public int xp;
    }

    AirplaneController plane;
    Rigidbody planeRb;
    LandingPractice practice;
    Airport depRunway, arrRunway;
    Phase phase = Phase.Idle;
    Vector3 waypoint;
    GameObject waypointMarker;
    RouteUI ui;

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

    // ---------- 화면(RouteUI)에서 쓰는 정보 ----------
    public Phase CurrentPhase => phase;
    public bool OnRoute => phase == Phase.Departing || phase == Phase.Approach;
    public bool LoadView => loadView;
    public AirportDatabase.Info SelectedTo => selTo;
    public float SelectedKm => selKm;
    public int LoadPax { get => loadPax; set => loadPax = value; }
    public int LoadCargo { get => loadCargo; set => loadCargo = value; }
    public int LoadFuel { get => loadFuel; set => loadFuel = value; }
    public AirportDatabase.Info Here => AirportDatabase.Get(SaveSystem.Data.currentAirport);
    public AircraftData Aircraft => plane != null ? plane.aircraft : null;
    public string Notice => resultTime > 0f ? resultText : "";
    public bool NoticeFail => resultFail;

    void Start()
    {
        SaveSystem.Load();
        RankSystem.GrantRetroXp();
        if (AirportDatabase.Get(SaveSystem.Data.currentAirport) == null) SaveSystem.Data.currentAirport = "GMP";
        Debug.Log("저장 위치: " + Application.persistentDataPath);

        plane = FindAnyObjectByType<AirplaneController>();
        if (plane != null) { planeRb = plane.GetComponent<Rigidbody>(); plane.Landed += OnLanded; }
        practice = FindAnyObjectByType<LandingPractice>();
        foreach (var a in Airport.All)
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
        ui = new RouteUI(this);
    }

    void OnDestroy()
    {
        if (plane != null) plane.Landed -= OnLanded;
        MenuOpen = false;
    }

    void OnApplicationPause(bool paused) { if (paused) SaveSystem.Save(); }
    void OnApplicationQuit() { SaveSystem.Save(); }

    // ---------- 경제 / 탑재 계산 ----------
    public static bool HasLoadInfo(AircraftData a) => a != null && a.emptyMass > 0f && a.maxFuelKg > 0f;

    public float Fare(float km) => fareBase + farePerKm * km;
    public float PaxRevenue(int pax, float km) => pax * Fare(km) * rewardRate;
    public float CargoRevenue(int kg, float km) => kg * cargoRatePerKgKm * km * rewardRate;
    public float Ticket(AircraftData a, float km) => a.seats * Fare(km) * ticketRate;
    public int Xp(float km) => 20 + Mathf.RoundToInt(km / 40f);

    public float TripFuel(AircraftData a, float km) => a.fuelBurnKgH * (km / (a.cruiseSpeedKt * 1.852f)) * 1.05f;
    public float ReserveFuel(AircraftData a) => a.fuelBurnKgH * reserveHours;
    public float MinFuel(AircraftData a, float km) => TripFuel(a, km) + ReserveFuel(a);
    public float TakeoffWeight(AircraftData a, int pax, int cargo, int fuel) => a.emptyMass + pax * paxWeightKg + cargo + fuel;

    public bool CanFly(AircraftData a, float km) => HasLoadInfo(a) && km <= a.rangeKm && MinFuel(a, km) <= a.maxFuelKg;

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
    public int PaxDemand(AircraftData a, AirportDatabase.Info to) =>
        Mathf.RoundToInt(a.seats * (0.65f + 0.35f * Demand01(SaveSystem.Data.currentAirport + to.code)));
    public int CargoDemand(AircraftData a, AirportDatabase.Info to) =>
        Mathf.RoundToInt(a.maxCargoKg * (0.4f + 0.6f * Demand01(to.code + "cargo")) / 100f) * 100;

    // 추천 탑재: 수요만큼 태우고, 필요한 연료를 싣고, 무게가 넘으면 화물 → 승객 순으로 줄이기
    public (int pax, int cargo, int fuel) Recommend(AircraftData a, AirportDatabase.Info to, float km)
    {
        int fuel = Mathf.Min(Mathf.CeilToInt(MinFuel(a, km) / 100f) * 100, Mathf.FloorToInt(a.maxFuelKg));
        int pax = PaxDemand(a, to);
        int cargo = CargoDemand(a, to);
        while (TakeoffWeight(a, pax, cargo, fuel) > a.maxTakeoffMass && cargo > 0) cargo -= 100;
        while (TakeoffWeight(a, pax, cargo, fuel) > a.maxTakeoffMass && pax > 0) pax--;
        return (pax, Mathf.Max(0, cargo), fuel);
    }

    public float Profit(AircraftData a, float km, int pax, int cargo) =>
        PaxRevenue(pax, km) + CargoRevenue(cargo, km) - Ticket(a, km) - TripFuel(a, km) * fuelPricePerKg;

    // 지금 공항에서 갈 수 있는 노선 목록 (가까운 순)
    public List<RouteOption> GetRoutes()
    {
        var list = new List<RouteOption>();
        var here = Here;
        var a = Aircraft;
        if (here == null) return list;
        foreach (var to in AirportDatabase.All)
        {
            if (to.code == here.code) continue;
            float km = AirportDatabase.DistanceKm(here, to);
            if (km < minRouteKm) continue;
            var r = new RouteOption { to = to, km = km, canFly = CanFly(a, km), xp = Xp(km) };
            if (r.canFly)
            {
                var plan = Recommend(a, to, km);
                r.profit = Profit(a, km, plan.pax, plan.cargo);
                r.minFuel = MinFuel(a, km);
            }
            list.Add(r);
        }
        list.Sort((x, y) => x.km.CompareTo(y.km));
        return list;
    }

    float AltFt => (plane.transform.position.y + 0.5f * plane.transform.localScale.y) * 3.281f;

    // ---------- 진행 ----------
    void Update()
    {
        if (resultTime > 0f) resultTime -= Time.unscaledDeltaTime;
        if (ui != null) ui.Tick();
        if (plane == null) return;
        var kb = Keyboard.current;

        if (MenuOpen && Hangar.IsOpen) { MenuOpen = false; loadView = false; }

        // R / L: 비행 중이면 포기, 무게는 기본값으로
        if (kb != null && (kb.rKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame))
        {
            if (OnRoute) Fail("비행을 포기했어요");
            phase = Phase.Idle;
            planeRb.mass = plane.mass;
        }

        if (kb != null && kb.mKey.wasPressedThisFrame) ToggleMenu();

        if (OnRoute) flightTimer += Time.deltaTime;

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

    public void ToggleMenu()
    {
        if (MenuOpen) { MenuOpen = false; loadView = false; Time.timeScale = 1f; return; }
        if (Hangar.IsOpen || Hangar.ExamActive) return;
        if (OnRoute) { ShowResult("비행 중에는 노선을 바꿀 수 없어요 (포기하려면 '처음부터 다시')", 3f); return; }
        if (planeRb.linearVelocity.magnitude > 1f) { ShowResult("비행기가 멈춰 있을 때만 노선을 고를 수 있어요", 3f); return; }
        MenuOpen = true;
        loadView = false;
        Time.timeScale = 0f;
    }

    public void OpenLoadPlan(AirportDatabase.Info to, float km)
    {
        if (!CanFly(Aircraft, km)) return;
        selTo = to;
        selKm = km;
        (loadPax, loadCargo, loadFuel) = Recommend(Aircraft, to, km);
        loadView = true;
    }

    public void BackToList() => loadView = false;

    public void ApplyRecommend()
    {
        if (selTo != null && Aircraft != null) (loadPax, loadCargo, loadFuel) = Recommend(Aircraft, selTo, selKm);
    }

    public void StartRoute()
    {
        var a = Aircraft;
        var d = SaveSystem.Data;
        if (a == null || selTo == null) return;
        float tow = TakeoffWeight(a, loadPax, loadCargo, loadFuel);
        float cost = Ticket(a, selKm) + loadFuel * fuelPricePerKg;

        if (loadFuel < MinFuel(a, selKm)) { ShowResult("연료가 부족해서 출발할 수 없어요", 3f, true); return; }
        if (tow > a.maxTakeoffMass) { ShowResult("최대 이륙 중량을 넘었어요", 3f, true); return; }
        if (d.money < cost) { ShowResult("돈이 부족해요", 3f, true); return; }

        d.money -= cost;
        SaveSystem.Save();

        routeFrom = Here;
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
                   $"순이익 ${net:N0}   XP +{xp}{up}\n멈춘 뒤 '노선 선택'으로 다음 비행을 준비하세요", 12f);
    }

    void Fail(string why)
    {
        phase = Phase.Done;
        ShowResult($"비행 실패: {why}\n통행권과 연료비 ${routeCost:N0}을 잃었어요\n'처음부터 다시'나 '노선 선택'으로 다시 준비하세요", 8f, true);
    }

    void ShowResult(string t, float time = 8f, bool fail = false)
    {
        resultText = t; resultTime = time; resultFail = fail;
    }

    // ---------- 상태 카드 글자 ----------
    public string StatusTitle
    {
        get
        {
            if (phase == Phase.Departing) return $"{routeFrom.name} → {routeTo.name}  ({routeKm:N0} km)";
            if (phase == Phase.Approach) return $"{routeTo.name} ({routeTo.code}) 착륙 접근";
            var here = Here;
            return here != null ? $"현재 위치: {here.name} ({here.code})" : "";
        }
    }

    public string StatusDetail
    {
        get
        {
            if (plane == null) return "";
            if (phase == Phase.Departing)
                return $"보라색 기둥까지 {DistKm(waypoint):0.0} km · {DirText(waypoint)}\n고도 {AltFt:N0} / {waypointMinAltFt:N0} ft 이상";
            if (phase == Phase.Approach && arrRunway != null)
            {
                Vector3 rwy = arrRunway.transform.forward; rwy.y = 0f;
                Vector3 fwd = plane.transform.forward; fwd.y = 0f;
                float align = Vector3.SignedAngle(fwd, rwy, Vector3.up);
                return $"활주로까지 {DistKm(arrRunway.transform.position):0.0} km · {DirText(arrRunway.transform.position)}\n활주로 방향 차이 {align:0}°";
            }
            return "노선을 골라서 날아야 보상을 받아요";
        }
    }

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

    // ---------- 테스트 메뉴 (Inspector의 점 세 개 ⋮) ----------
    [ContextMenu("저장 데이터 초기화")]
    void ResetSave() { SaveSystem.ResetData(); Debug.Log("저장 데이터를 초기화했어요"); }

    [ContextMenu("[테스트] XP +1000")]
    void AddTestXp() { RankSystem.AddXp(1000); SaveSystem.Save(); Debug.Log($"현재 계급: {RankSystem.RankName}"); }
}
