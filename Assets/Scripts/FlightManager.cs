using UnityEngine;
using UnityEngine.InputSystem;

// 비행 관리: 출발/도착 공항, 길 안내, 도착 판정, 수익
public class FlightManager : MonoBehaviour
{
    public string originCode = "GMP";       // 출발 공항 코드
    public string destinationCode = "CJU";  // 도착 공항 코드
    public float basePay = 200f;            // 기본 수익 ($)
    public float payPerKm = 30f;            // 1km당 수익 ($)
    public float money;                     // 보유 자금 (아직 저장은 안 돼요)

    AirplaneController plane;
    Airport origin, destination;
    string resultText = "";
    float resultTime;
    bool arrived;

    void Start()
    {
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

    float RouteKm => (origin != null && destination != null)
        ? Vector3.Distance(origin.transform.position, destination.transform.position) / 1000f : 0f;

    // 비행기가 착륙하면 여기로 신호가 와요
    void OnLanded(string result, bool success, GameObject hit)
    {
        if (!success || arrived || destination == null) return;

        var airport = hit.GetComponentInParent<Airport>();
        if (airport != destination)
        {
            ShowResult(airport == null ? "활주로가 아닌 곳에 착륙했어요"
                                       : $"{airport.airportName}은(는) 목적지가 아니에요");
            return;
        }

        // 착륙 점수에 따른 보너스 (임시 방식)
        float bonus = result.StartsWith("버터") ? 1.5f : result.StartsWith("부드러운") ? 1.2f : 1.0f;
        float pay = (basePay + payPerKm * RouteKm) * bonus;
        money += pay;
        arrived = true;
        ShowResult($"도착 완료! {origin.airportName} → {destination.airportName}\n" +
                   $"수익 +${pay:0}  (착륙 보너스 x{bonus:0.0})\nR 키로 다시 출발");
    }

    void ShowResult(string t) { resultText = t; resultTime = 8f; }

    void Update()
    {
        if (resultTime > 0f) resultTime -= Time.deltaTime;
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) arrived = false;
    }

    void OnGUI()
    {
        if (plane == null || destination == null) return;

        // 길 안내 계산
        Vector3 to = destination.transform.position - plane.transform.position; to.y = 0f;
        Vector3 fwd = plane.transform.forward; fwd.y = 0f;
        Vector3 rwy = destination.transform.forward; rwy.y = 0f;
        float km = to.magnitude / 1000f;
        float turn = Vector3.SignedAngle(fwd, to, Vector3.up);
        float align = Vector3.SignedAngle(fwd, rwy, Vector3.up);
        string dir = Mathf.Abs(turn) < 5f ? "정면" : turn > 0f ? $"오른쪽 {turn:0}°" : $"왼쪽 {-turn:0}°";

        var style = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;
        string s = $"목적지: {destination.airportName} ({destination.code})    남은 거리: {km:0.0} km    방향: {dir}\n" +
                   $"활주로 방향과 차이: {align:0}°        보유 자금: ${money:0}";
        var box = new Rect(Screen.width / 2f - 450f, Screen.height - 100f, 900f, 80f);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(box, s, style);

        // 도착 결과
        if (resultTime > 0f)
        {
            var big = new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            var rbox = new Rect(Screen.width / 2f - 400f, 240f, 800f, 150f);
            GUI.color = new Color(0f, 0.3f, 0f, 0.7f);
            GUI.DrawTexture(rbox, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rbox, resultText, big);
        }
    }
}