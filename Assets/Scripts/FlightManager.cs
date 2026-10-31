using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// 비행 관리 (빠른 비행 모드)
// 노선 선택 → 통행권 구매 → 이륙 → 웨이포인트 도달 → 착륙 접근으로 이동 → 착륙 → 보상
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
    public float loadFactor = 0.85f;         // 탑승률
    public float fareBase = 50f;             // 기본 요금 ($/명)
    public float farePerKm = 0.14f;          // 거리당 요금 ($/명/km)
    public float ticketRate = 0.1f;          // 통행권 = 예상 수익의 10%
    public float rewardRate = 1f;            // 빠른 비행 보상 비율 (나중에 밸런스 조정)

    public static bool MenuOpen { get; private set; }

    AirplaneController plane;
    Rigidbody planeRb;
    LandingPractice practice;
    Airport depRunway, arrRunway;
    Phase phase = Phase.Idle;
    AirportDatabase.Info routeFrom, routeTo;
    AircraftData routeAircraft;
    float routeKm, ticketPaid, flightTimer;
    bool airborne;
    Vector3 waypoint;
    GameObject waypointMarker;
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

        // 웨이포인트: 출발 활주로 끝에서 앞으로
        if (depRunway != null)
        {
            Vector3 dir = depRunway.transform.forward; dir.y = 0f; dir.Normalize();
            waypoint = depRunway.transform.position + dir * (depRunway.transform.localScale.z / 2f + waypointDistance);
            waypoint.y = 0f;

            // 보라색 기둥 표시
            waypointMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            waypointMarker.name = "WaypointMarker";
            Destroy(waypointMarker.GetComponent<Collider>());
            waypointMarker.transform.position = waypoint + Vector3.up * 400f;
            waypointMarker.transform.localScale = new Vector3(25f, 400f, 25f);
            waypointMarker.GetComponent<Renderer>().material.color = new Color(0.8f, 0.2f, 1f);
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

    // ---------- 경제 계산 ----------
    AircraftData Aircraft => plane != null ? plane.aircraft : null;
    float Fare(float km) => fareBase + farePerKm * km;
    float Revenue(AircraftData a, float km) => a == null ? 0f : a.seats * loadFactor * Fare(km) * rewardRate;
    float Ticket(AircraftData a, float km) => Revenue(a, km) * ticketRate;
    int Xp(float km) => 20 + Mathf.RoundToInt(km / 40f);

    float AltFt => (plane.transform.position.y + 0.5f * plane.transform.localScale.y) * 3.281f;

    // ---------- 진행 ----------
    void Update()
    {
        if (resultTime > 0f) resultTime -= Time.unscaledDeltaTime;
        if (plane == null) return;
        var kb = Keyboard.current;

        if (MenuOpen && Hangar.IsOpen) MenuOpen = false;

        // R / L: 비행 중이면 포기
        if (kb != null && (kb.rKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame))
        {
            if (phase == Phase.Departing || phase == Phase.Approach) Fail("비행을 포기했어요");
            phase = Phase.Idle;
        }

        if (kb != null && kb.mKey.wasPressedThisFrame) ToggleMenu();

        if (phase == Phase.Departing || phase == Phase.Approach) flightTimer += Time.deltaTime;

        // 아직 안 떴는데 비행기를 바꾸면 노선 취소 + 환불
        if (phase == Phase.Departing && !airborne && Aircraft != routeAircraft)
        {
            SaveSystem.Data.money += ticketPaid;
            SaveSystem.Save();
            phase = Phase.Idle;
            ShowResult("비행기를 바꿔서 노선을 취소했어요. 통행권은 환불됐어요", 4f);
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
        if (MenuOpen) { MenuOpen = false; Time.timeScale = 1f; return; }
        if (Hangar.IsOpen || Hangar.ExamActive) return;
        if (phase == Phase.Departing || phase == Phase.Approach) { ShowResult("비행 중에는 노선을 바꿀 수 없어요 (R: 포기)", 3f); return; }
        if (planeRb.linearVelocity.magnitude > 1f) { ShowResult("비행기가 멈춰 있을 때만 노선을 고를 수 있어요", 3f); return; }
        MenuOpen = true;
        Time.timeScale = 0f;
    }

    void StartRoute(AirportDatabase.Info to, float km)
    {
        var a = Aircraft;
        float ticket = Ticket(a, km);
        var d = SaveSystem.Data;
        if (d.money < ticket) { ShowResult("통행권을 살 돈이 부족해요", 3f); return; }

        d.money -= ticket;
        SaveSystem.Save();

        routeFrom = AirportDatabase.Get(d.currentAirport);
        routeTo = to;
        routeKm = km;
        routeAircraft = a;
        ticketPaid = ticket;
        flightTimer = 0f;
        airborne = false;
        phase = Phase.Departing;

        MenuOpen = false;
        Time.timeScale = 1f;
        plane.ResetPlane();
        ShowResult($"{routeFrom.name} → {routeTo.name} 출발!\n보라색 기둥까지 {waypointMinAltFt:N0}ft 이상으로 날아가세요", 5f);
    }

    void StartApproachPhase()
    {
        if (practice == null) { Fail("LandingPractice가 없어요"); return; }
        phase = Phase.Approach;
        practice.StartApproach();
        ShowResult($"순항 구간 생략!\n{routeTo.name} ({routeTo.code}) 착륙 접근을 시작해요", 4f);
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
        float pay = Revenue(routeAircraft, routeKm) * bonus;
        int xp = Xp(routeKm) + (butter ? 20 : soft ? 10 : 0);

        var d = SaveSystem.Data;
        d.money += pay;
        d.flightsCompleted++;
        if (butter) d.butterLandings++;
        d.totalFlightMinutes += flightTimer / 60f;
        d.currentAirport = routeTo.code;
        bool rankUp = RankSystem.AddXp(xp);
        SaveSystem.Save();

        phase = Phase.Done;
        string up = rankUp ? $"\n승급! 이제 {RankSystem.RankName}이에요!" : "";
        ShowResult($"도착 완료! {routeFrom.name} → {routeTo.name} ({routeKm:N0}km)\n" +
                   $"수익 +${pay:N0}   XP +{xp}   (착륙 보너스 x{bonus:0.0}){up}\nR: 다음 비행 준비", 10f);
    }

    void Fail(string why)
    {
        phase = Phase.Done;
        ShowResult($"비행 실패: {why}\n통행권 ${ticketPaid:N0}을 잃었어요\nR: 다시 준비", 8f, true);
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

        // 노선 선택 버튼
        if ((phase == Phase.Idle || phase == Phase.Done) && !Hangar.ExamActive &&
            GUI.Button(new Rect(Screen.width / 2f - 320f, 10f, 200f, 50f), "노선 선택 (M)", btn)) ToggleMenu();

        // 아래 안내 막대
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

        // 결과 / 안내 메시지
        if (resultTime > 0f)
        {
            var big = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            var rbox = new Rect(Screen.width / 2f - 480f, 240f, 960f, 190f);
            GUI.color = resultFail ? new Color(0.5f, 0f, 0f, 0.75f) : new Color(0f, 0.3f, 0f, 0.7f);
            GUI.DrawTexture(rbox, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rbox, resultText, big);
        }
    }

    void DrawMenu(GUIStyle btn)
    {
        var d = SaveSystem.Data;
        var here = AirportDatabase.Get(d.currentAirport);
        var a = Aircraft;
        float range = a != null ? a.rangeKm : 0f;

        var area = new Rect(Screen.width * 0.1f, Screen.height * 0.08f, Screen.width * 0.8f, Screen.height * 0.84f);
        GUI.color = new Color(0.05f, 0.1f, 0.15f, 0.95f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, richText = true };
        title.normal.textColor = Color.white;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
        label.normal.textColor = Color.white;

        GUILayout.BeginArea(new Rect(area.x + 20f, area.y + 15f, area.width - 40f, area.height - 30f));
        GUILayout.Label($"노선 선택    출발: {here.name} ({here.code})", title);
        GUILayout.Label($"기체: {(a != null ? a.displayName : "없음")} (좌석 {(a != null ? a.seats : 0)}, 항속 {range:N0}km)    보유 자금: ${d.money:N0}", label);
        GUILayout.Space(8f);

        var routes = AirportDatabase.All
            .Where(x => x.code != here.code)
            .Select(x => new { to = x, km = AirportDatabase.DistanceKm(here, x) })
            .Where(r => r.km >= minRouteKm)
            .OrderBy(r => r.km);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var r in routes)
        {
            float ticket = Ticket(a, r.km);
            bool inRange = r.km <= range;
            string rangeColor = inRange ? "#ffffff" : "#f77";

            GUILayout.BeginHorizontal("box");
            GUILayout.Label($"<b>{r.to.name}</b> <color=#9ab>{r.to.code}</color>    <color={rangeColor}>{r.km:N0}km</color>\n" +
                            $"<size=17>예상 수익 ${Revenue(a, r.km):N0}  ·  XP {Xp(r.km)}  ·  통행권 ${ticket:N0}</size>",
                            label, GUILayout.Height(70f));
            GUILayout.FlexibleSpace();

            var size = new[] { GUILayout.Width(200f), GUILayout.Height(70f) };
            if (a == null || !inRange)
            {
                GUI.enabled = false;
                GUILayout.Button("항속거리 부족", btn, size);
                GUI.enabled = true;
            }
            else
            {
                GUI.enabled = d.money >= ticket;
                if (GUILayout.Button($"출발\n통행권 ${ticket:N0}", btn, size)) StartRoute(r.to, r.km);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }
        GUILayout.EndScrollView();

        GUILayout.Space(10f);
        if (GUILayout.Button("닫기 (M)", btn, GUILayout.Height(55f))) ToggleMenu();
        GUILayout.EndArea();
    }
}