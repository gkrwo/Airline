using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// 격납고: 보유 비행기 확인, 구매, 탈 비행기 고르기 (임시 화면)
public class Hangar : MonoBehaviour
{
    List<AircraftData> catalog;
    AirplaneController plane;
    bool open;
    Vector2 scroll;
    string notice = "";
    float noticeTime;

    void Start()
    {
        plane = FindFirstObjectByType<AirplaneController>();

        // Resources/Aircraft 폴더의 카드를 전부 불러와서 계급, 가격 순으로 정렬
        catalog = Resources.LoadAll<AircraftData>("Aircraft")
                           .OrderBy(a => a.requiredRank).ThenBy(a => a.price).ToList();
        if (catalog.Count == 0) Debug.LogWarning("Resources/Aircraft 폴더에서 기종 카드를 못 찾았어요");

        // 저장된 "타던 비행기"로 시작
        var selected = catalog.FirstOrDefault(a => a.name == SaveSystem.Data.selectedAircraft);
        if (selected != null && plane != null) plane.SetAircraft(selected);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) Toggle();
        if (noticeTime > 0f) noticeTime -= Time.unscaledDeltaTime;
    }

    void Toggle()
    {
        if (!open && !CanOpen()) { Notice("비행기가 멈춰 있을 때만 격납고에 갈 수 있어요"); return; }
        open = !open;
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
        Notice($"{a.displayName} 구매 완료!");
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

    void Notice(string t) { notice = t; noticeTime = 2.5f; }

    // 테스트용: Inspector에서 Hangar 칸의 점 세 개(⋮)를 누르면 나와요
    [ContextMenu("[테스트] 돈 +$1,000,000")]
    void AddTestMoney()
    {
        SaveSystem.Data.money += 1000000f;
        SaveSystem.Save();
        Debug.Log("테스트용 돈을 추가했어요");
    }

    void OnGUI()
    {
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 22 };

        if (!open && GUI.Button(new Rect(Screen.width / 2f - 100f, 10f, 200f, 50f), "격납고 (Tab)", btn)) Toggle();
        if (open) DrawHangar(btn);

        if (noticeTime > 0f)
        {
            var ns = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            ns.normal.textColor = Color.yellow;
            GUI.Label(new Rect(Screen.width / 2f - 400f, 70f, 800f, 50f), notice, ns);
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
        GUILayout.Label($"격납고        보유 자금: ${d.money:N0}", title);
        GUILayout.Space(10f);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var a in catalog)
        {
            bool owned = d.ownedAircraft.Contains(a.name);
            bool boarding = d.selectedAircraft == a.name;

            GUILayout.BeginHorizontal("box");
            GUILayout.Label($"<b>{a.displayName}</b>  <color=#9ab>{a.manufacturer}</color>\n" +
                            $"<size=17>좌석 {a.seats}  ·  항속 {a.rangeKm:N0}km  ·  순항 {a.cruiseSpeedKt:0}kt  ·  필요 계급 {a.requiredRank}</size>",
                            label, GUILayout.Height(70f));
            GUILayout.FlexibleSpace();

            if (boarding)
                GUILayout.Label("<color=#6f6>탑승 중</color>", label, GUILayout.Width(170f), GUILayout.Height(70f));
            else if (owned)
            {
                if (GUILayout.Button("타기", btn, GUILayout.Width(170f), GUILayout.Height(70f))) Board(a);
            }
            else
            {
                GUI.enabled = d.money >= a.price;
                if (GUILayout.Button($"구매\n${a.price:N0}", btn, GUILayout.Width(170f), GUILayout.Height(70f))) Buy(a);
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