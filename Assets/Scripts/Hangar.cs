using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// 격납고: 보유 비행기 확인, 구매, 면허 시험, 탈 비행기 고르기 (임시 화면)
public class Hangar : MonoBehaviour
{
    public static bool ExamActive;   // 면허 시험 중인지 (다른 코드도 확인할 수 있게)
    public float examFeeRate = 0.03f; // 면허 시험 비용 (비행기 가격의 3%)
    List<AircraftData> catalog;
    AirplaneController plane;
    LandingPractice practice;
    static bool open;
    public static bool IsOpen => open;
    Vector2 scroll;
    string notice = "";
    float noticeTime;
    AircraftData examAircraft, previousAircraft;
    string examResult = "";

    void Start()
    {
        ExamActive = false;
        plane = FindFirstObjectByType<AirplaneController>();
        practice = FindFirstObjectByType<LandingPractice>();

        catalog = Resources.LoadAll<AircraftData>("Aircraft")
                           .OrderBy(a => a.requiredRank).ThenBy(a => a.price).ToList();
        if (catalog.Count == 0) Debug.LogWarning("Resources/Aircraft 폴더에서 기종 카드를 못 찾았어요");

        // 저장된 "타던 비행기"로 시작 (면허가 없으면 ATR 72로)
        var selected = Find(SaveSystem.Data.selectedAircraft);
        if (selected == null || !Licensed(selected))
        {
            selected = Find("ATR72");
            if (selected != null) { SaveSystem.Data.selectedAircraft = selected.name; SaveSystem.Save(); }
        }
        if (selected != null && plane != null) plane.SetAircraft(selected);

        if (plane != null) plane.Landed += OnLanded;
    }

    void OnDestroy()
    {
        if (plane != null) plane.Landed -= OnLanded;
        ExamActive = false;
    }

    AircraftData Find(string id) => catalog.FirstOrDefault(a => a.name == id);
    static bool Licensed(AircraftData a) => SaveSystem.Data.licenses.Contains(a.name);

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) Toggle();
        if (noticeTime > 0f) noticeTime -= Time.unscaledDeltaTime;
    }

    void LateUpdate()
    {
        // 시험 중에 R: 시험 처음부터 (비행기 리셋 다음에 실행되도록 LateUpdate에서)
        if (ExamActive && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) BeginApproach();
    }

    void Toggle()
    {
        if (!open && !CanOpen()) { Notice("비행기가 멈춰 있을 때만 격납고에 갈 수 있어요"); return; }
        open = !open;
        if (open && ExamActive) CancelExam();
        Time.timeScale = open ? 0f : 1f; // 격납고에 있는 동안 게임 일시정지
    }

    bool CanOpen()
    {
        if (plane == null) return false;
        return plane.GetComponent<Rigidbody>().linearVelocity.magnitude < 1f;
    }

    void Buy(AircraftData a)
    {
        var d = SaveSystem.Data;
        if (d.money < a.price) { Notice("돈이 부족해요"); return; }
        d.money -= a.price;
        d.ownedAircraft.Add(a.name);
        SaveSystem.Save();
        Notice($"{a.displayName} 구매 완료! 면허 시험을 통과하면 탈 수 있어요");
    }

    void Board(AircraftData a)
    {
        SaveSystem.Data.selectedAircraft = a.name;
        SaveSystem.Save();
        open = false;
        Time.timeScale = 1f;
        plane.SetAircraft(a);
        Notice($"{a.displayName} 탑승!");
    }

    // ---------- 면허 시험 ----------

    void StartExam(AircraftData a)
    {
        if (practice == null) { Notice("LandingPractice가 없어서 시험을 볼 수 없어요"); return; }
        float fee = a.price * examFeeRate;
        if (SaveSystem.Data.money < fee) { Notice($"시험 비용 ${fee:N0}이 부족해요"); return; }
        SaveSystem.Data.money -= fee;
        SaveSystem.Save();
        previousAircraft = Find(SaveSystem.Data.selectedAircraft);
        examAircraft = a;
        open = false;
        Time.timeScale = 1f;
        plane.SetAircraft(a);
        ExamActive = true;
        BeginApproach();
        Notice($"{a.displayName} 면허 시험 시작! 제주 활주로에 부드럽게 착륙하세요");
    }

    void BeginApproach()
    {
        examResult = "";
        practice.StartApproach();
    }

    void CancelExam()
    {
        ExamActive = false;
        examResult = "";
        var back = previousAircraft != null ? previousAircraft : Find("ATR72");
        if (back != null) plane.SetAircraft(back);
        Notice("면허 시험을 취소했어요");
    }

    void OnLanded(string result, bool success, GameObject hit)
    {
        if (!ExamActive) return;

        bool onRunway = hit != null && hit.GetComponentInParent<Airport>() != null;
        bool good = success && onRunway && (result.StartsWith("버터") || result.StartsWith("부드러운"));

        if (good)
        {
            var d = SaveSystem.Data;
            if (!d.licenses.Contains(examAircraft.name)) d.licenses.Add(examAircraft.name);
            RankSystem.AddXp(30);
            d.selectedAircraft = examAircraft.name;
            SaveSystem.Save();
            ExamActive = false;
            examResult = "";
            Notice($"합격! {examAircraft.displayName} 면허를 취득했어요!", 6f);
        }
        else
        {
            string why = success && !onRunway ? "활주로가 아닌 곳에 착륙했어요" : result;
            examResult = $"불합격: {why}\n부드러운 착륙 이상이어야 해요\nR: 다시 도전    Tab: 격납고 (시험 취소)";
        }
    }

    void Notice(string t, float time = 2.5f) { notice = t; noticeTime = time; }

    // 테스트용: Inspector에서 Hangar 칸의 점 세 개(⋮)를 누르면 나와요
    [ContextMenu("[테스트] 돈 +$1,000,000")]
    void AddTestMoney()
    {
        SaveSystem.Data.money += 1000000f;
        SaveSystem.Save();
        Debug.Log("테스트용 돈을 추가했어요");
    }

    // ---------- 화면 ----------

    void OnGUI()
    {
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 22 };

        if (!open && GUI.Button(new Rect(Screen.width / 2f - 100f, 10f, 200f, 50f), "격납고 (Tab)", btn)) Toggle();
        if (open) DrawHangar(btn);

        // 시험 중 표시
        if (ExamActive && examAircraft != null)
        {
            var es = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            es.normal.textColor = new Color(1f, 0.85f, 0.3f);
            GUI.Label(new Rect(Screen.width / 2f - 400f, 62f, 800f, 36f),
                      $"면허 시험 중: {examAircraft.displayName}  (부드러운 착륙 이상 합격)", es);
        }

        // 불합격 안내
        if (examResult != "")
        {
            var rs = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            rs.normal.textColor = Color.white;
            var box = new Rect(Screen.width / 2f - 400f, 400f, 800f, 150f);
            GUI.color = new Color(0.5f, 0f, 0f, 0.75f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(box, examResult, rs);
        }

        // 짧은 알림
        if (noticeTime > 0f)
        {
            var ns = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            ns.normal.textColor = Color.yellow;
            GUI.Label(new Rect(Screen.width / 2f - 450f, 100f, 900f, 50f), notice, ns);
        }
    }

    void DrawHangar(GUIStyle btn)
    {
        var d = SaveSystem.Data;
        var area = new Rect(Screen.width * 0.1f, Screen.height * 0.08f, Screen.width * 0.8f, Screen.height * 0.84f);

        GUI.color = new Color(0.05f, 0.1f, 0.15f, 0.95f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold };
        title.normal.textColor = Color.white;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
        label.normal.textColor = Color.white;

        GUILayout.BeginArea(new Rect(area.x + 20f, area.y + 15f, area.width - 40f, area.height - 30f));
        GUILayout.Label($"격납고    보유 자금: ${d.money:N0}    계급: {RankSystem.RankName} ({d.xp} XP)", title);
        GUILayout.Space(10f);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var a in catalog)
        {
            bool owned = d.ownedAircraft.Contains(a.name);
            bool licensed = Licensed(a);
            bool boarding = d.selectedAircraft == a.name && licensed;

            string status = !owned ? "" : licensed ? "  <color=#6f6>[면허 보유]</color>" : "  <color=#fc6>[면허 없음]</color>";

            GUILayout.BeginHorizontal("box");
            GUILayout.Label($"<b>{a.displayName}</b>  <color=#9ab>{a.manufacturer}</color>{status}\n" +
                            $"<size=17>좌석 {a.seats}  ·  항속 {a.rangeKm:N0}km  ·  순항 {a.cruiseSpeedKt:0}kt  ·  필요 계급: <color={(RankSystem.Rank >= a.requiredRank ? "#6f6" : "#f77")}>{RankSystem.NameOf(a.requiredRank)}</color></size>",
                            label, GUILayout.Height(70f));
            GUILayout.FlexibleSpace();

            var size = new[] { GUILayout.Width(170f), GUILayout.Height(70f) };
            if (boarding)
                GUILayout.Label("<color=#6f6>탑승 중</color>", label, size);
            else if (owned && licensed)
            {
                if (GUILayout.Button("타기", btn, size)) Board(a);
            }
            else if (owned)
            {
                if (GUILayout.Button($"면허 시험\n${a.price * examFeeRate:N0}", btn, size)) StartExam(a);
            }
            else
            {
                GUI.enabled = d.money >= a.price;
                bool rankOk = RankSystem.Rank >= a.requiredRank;
                if (!rankOk) GUI.enabled = false;
                if (GUILayout.Button(rankOk ? $"구매\n${a.price:N0}" : $"{RankSystem.NameOf(a.requiredRank)}\n계급 필요", btn, size)) Buy(a);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }
        GUILayout.EndScrollView();

        GUILayout.Space(10f);
        if (GUILayout.Button("닫기 (Tab)", btn, GUILayout.Height(55f))) Toggle();
        GUILayout.EndArea();
    }
}