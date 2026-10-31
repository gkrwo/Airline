using UnityEngine;
using UnityEngine.InputSystem;

// 비행 관리: 출발/도착 공항, 길 안내, 도착 판정, 수익, XP, 저장
public class FlightManager : MonoBehaviour
{
    public string originCode = "GMP";       // 출발 공항 코드
    public string destinationCode = "CJU";  // 도착 공항 코드
    public float basePay = 200f;            // 기본 수익 ($)
    public float payPerKm = 30f;            // 1km당 수익 ($)

    AirplaneController plane;
    Airport origin, destination;
    string resultText = "";
    float resultTime;
    bool arrived;
    float flightTimer; // 이번 비행에 걸린 시간 (초)

    void Start()
    {
        SaveSystem.Load();
        RankSystem.GrantRetroXp();
        Debug.Log("저장 위치: " + Application.persistentDataPath);

        plane = FindFirstObjectByType<AirplaneController>();
        foreach (var a in FindObjectsByType<Airport>(FindObjectsSortMode.None))
        {
            if (a.code == originCode) origin = a;
            if (a.code == destinationCode) destination = a;
        }
        if (plane != null) plane.Landed += OnLanded;
        if (origin == null || destination == null) Debug.LogWarning("공항 코드를 확인해 주세요!");
    }

    void OnDestroy() { if (plane != null) plane.Landed -= OnLanded; }

    void OnApplicationPause(bool paused) { if (paused) SaveSystem.Save(); }
    void OnApplicationQuit() { SaveSystem.Save(); }

    float RouteKm => (origin != null && destination != null)
        ? Vector3.Distance(origin.transform.position, destination.transform.position) / 1000f : 0f;

    void OnLanded(string result, bool success, GameObject hit)
    {
        if (Hangar.ExamActive) return; // 면허 시험 중에는 노선 수익 없음
        if (!success || arrived || destination == null) return;

        var airport = hit.GetComponentInParent<Airport>();
        if (airport != destination)
        {
            ShowResult(airport == null ? "활주로가 아닌 곳에 착륙했어요"
                                       : $"{airport.airportName}은(는) 목적지가 아니에요");
            return;
        }

        bool butter = result.StartsWith("버터");
        bool soft = result.StartsWith("부드러운");
        float bonus = butter ? 1.5f : soft ? 1.2f : 1.0f;
        float pay = (basePay + payPerKm * RouteKm) * bonus;
        int xp = 20 + (butter ? 20 : soft ? 10 : 0);

        // 기록하고 저장
        var d = SaveSystem.Data;
        d.money += pay;
        d.flightsCompleted++;
        if (butter) d.butterLandings++;
        d.totalFlightMinutes += flightTimer / 60f;
        bool rankUp = RankSystem.AddXp(xp);
        SaveSystem.Save();

        arrived = true;
        string rankText = rankUp ? $"\n승급! 이제 {RankSystem.RankName}이에요!" : "";
        ShowResult($"도착 완료! {origin.airportName} → {destination.airportName}\n" +
                   $"수익 +${pay:0}   XP +{xp}   (착륙 보너스 x{bonus:0.0}){rankText}\nR 키로 다시 출발");
    }

    void ShowResult(string t) { resultText = t; resultTime = 8f; }

    void Update()
    {
        if (resultTime > 0f) resultTime -= Time.deltaTime;
        if (!arrived) flightTimer += Time.deltaTime;

        if (Keyboard.current != null && (Keyboard.current.rKey.wasPressedThisFrame || Keyboard.current.lKey.wasPressedThisFrame))
        {
            arrived = false;
            flightTimer = 0f;
        }
    }

    // Inspector에서 FlightManager 칸의 점 세 개(⋮)를 누르면 나오는 메뉴예요
    [ContextMenu("저장 데이터 초기화")]
    void ResetSave()
    {
        SaveSystem.ResetData();
        Debug.Log("저장 데이터를 초기화했어요");
    }

    [ContextMenu("[테스트] XP +1000")]
    void AddTestXp()
    {
        RankSystem.AddXp(1000);
        SaveSystem.Save();
        Debug.Log($"테스트용 XP를 추가했어요. 현재 계급: {RankSystem.RankName}");
    }

    void OnGUI()
    {
        if (plane == null || destination == null || Hangar.IsOpen) return;

        Vector3 to = destination.transform.position - plane.transform.position; to.y = 0f;
        Vector3 fwd = plane.transform.forward; fwd.y = 0f;
        Vector3 rwy = destination.transform.forward; rwy.y = 0f;
        float km = to.magnitude / 1000f;
        float turn = Vector3.SignedAngle(fwd, to, Vector3.up);
        float align = Vector3.SignedAngle(fwd, rwy, Vector3.up);
        string dir = Mathf.Abs(turn) < 5f ? "정면" : turn > 0f ? $"오른쪽 {turn:0}°" : $"왼쪽 {-turn:0}°";

        var d = SaveSystem.Data;
        string next = RankSystem.IsMax ? "최고 계급 달성!" : $"다음 계급 {RankSystem.NextName}까지 {RankSystem.XpToNext} XP";
        var style = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;
        string s = $"목적지: {destination.airportName} ({destination.code})    남은 거리: {km:0.0} km    방향: {dir}    활주로 방향 차이: {align:0}°\n" +
                   $"보유 자금: ${d.money:N0}    완료 비행: {d.flightsCompleted}회 (버터 {d.butterLandings}회)\n" +
                   $"계급: {RankSystem.RankName} ({d.xp} XP)    {next}";
        var box = new Rect(Screen.width / 2f - 550f, Screen.height - 125f, 1100f, 110f);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(box, s, style);

        if (resultTime > 0f)
        {
            var big = new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            var rbox = new Rect(Screen.width / 2f - 450f, 240f, 900f, 190f);
            GUI.color = new Color(0f, 0.3f, 0f, 0.7f);
            GUI.DrawTexture(rbox, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rbox, resultText, big);
        }
    }
}