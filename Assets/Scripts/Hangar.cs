using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// 격납고: 보유 비행기 확인, 구매, 면허 시험, 탈 비행기 고르기
// 화면은 HangarUI 가 그려요
public class Hangar : MonoBehaviour
{
    public static bool ExamActive;    // 면허 시험 중인지 (다른 코드도 확인할 수 있게)
    public float examFeeRate = 0.03f; // 면허 시험 비용 (비행기 가격의 3%)
    List<AircraftData> catalog;
    AirplaneController plane;
    LandingPractice practice;
    static bool open;
    public static bool IsOpen => open;
    string notice = "";
    float noticeTime;
    AircraftData examAircraft, previousAircraft;
    string examResult = "";
    HangarUI ui;

    // ---------- 화면(HangarUI)에서 쓰는 정보 ----------
    public IReadOnlyList<AircraftData> Catalog => catalog;
    public string Notice => noticeTime > 0f ? notice : "";
    public AircraftData ExamAircraft => examAircraft;
    public string ExamResult => examResult;
    public float ExamFee(AircraftData a) => a.price * examFeeRate;
    public static bool Owned(AircraftData a) => SaveSystem.Data.ownedAircraft.Contains(a.name);
    public static bool Licensed(AircraftData a) => SaveSystem.Data.licenses.Contains(a.name);
    public static bool Boarding(AircraftData a) => SaveSystem.Data.selectedAircraft == a.name && Licensed(a);

    void Start()
    {
        ExamActive = false;
        plane = FindAnyObjectByType<AirplaneController>();
        practice = FindAnyObjectByType<LandingPractice>();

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
        ui = new HangarUI(this);
    }

    void OnDestroy()
    {
        if (plane != null) plane.Landed -= OnLanded;
        ExamActive = false;
        open = false;
    }

    AircraftData Find(string id) => catalog.FirstOrDefault(a => a.name == id);

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) Toggle();
        if (noticeTime > 0f) noticeTime -= Time.unscaledDeltaTime;
        if (ui != null) ui.Tick();
    }

    void LateUpdate()
    {
        // 시험 중에 R: 시험 처음부터 (비행기 리셋 다음에 실행되도록 LateUpdate에서)
        if (ExamActive && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) BeginApproach();
    }

    public void Toggle()
    {
        if (!open && !CanOpen()) { ShowNotice("비행기가 멈춰 있을 때만 격납고에 갈 수 있어요"); return; }
        if (!open && FlightManager.MenuOpen) return;
        open = !open;
        if (open && ExamActive) CancelExam();
        Time.timeScale = open ? 0f : 1f; // 격납고에 있는 동안 게임 일시정지
    }

    bool CanOpen()
    {
        if (plane == null) return false;
        return plane.GetComponent<Rigidbody>().linearVelocity.magnitude < 1f;
    }

    public void Buy(AircraftData a)
    {
        var d = SaveSystem.Data;
        if (Owned(a)) return;
        if (RankSystem.Rank < a.requiredRank) { ShowNotice($"{RankSystem.NameOf(a.requiredRank)} 계급이 필요해요"); return; }
        if (d.money < a.price) { ShowNotice("돈이 부족해요"); return; }
        d.money -= a.price;
        d.ownedAircraft.Add(a.name);
        SaveSystem.Save();
        ShowNotice($"{a.displayName} 구매 완료! 면허 시험을 통과하면 탈 수 있어요", 4f);
    }

    public void Board(AircraftData a)
    {
        if (!Owned(a) || !Licensed(a)) return;
        SaveSystem.Data.selectedAircraft = a.name;
        SaveSystem.Save();
        open = false;
        Time.timeScale = 1f;
        plane.SetAircraft(a);
        ShowNotice($"{a.displayName} 탑승!");
    }

    // ---------- 면허 시험 ----------
    public void StartExam(AircraftData a)
    {
        if (practice == null) { ShowNotice("LandingPractice가 없어서 시험을 볼 수 없어요"); return; }
        float fee = ExamFee(a);
        if (SaveSystem.Data.money < fee) { ShowNotice($"시험 비용 ${fee:N0}이 부족해요"); return; }
        SaveSystem.Data.money -= fee;
        SaveSystem.Save();
        previousAircraft = Find(SaveSystem.Data.selectedAircraft);
        examAircraft = a;
        open = false;
        Time.timeScale = 1f;
        plane.SetAircraft(a);
        ExamActive = true;
        BeginApproach();
        ShowNotice($"{a.displayName} 면허 시험 시작! 제주 활주로에 부드럽게 착륙하세요", 4f);
    }

    void BeginApproach()
    {
        examResult = "";
        practice.StartApproach();
    }

    // R 키 없이 다시 도전 (화면 버튼용)
    public void RetryExam()
    {
        if (!ExamActive) return;
        plane.ResetPlane();
        BeginApproach();
    }

    public void CancelExam()
    {
        if (!ExamActive) return;
        ExamActive = false;
        examResult = "";
        var back = previousAircraft != null ? previousAircraft : Find("ATR72");
        if (back != null) plane.SetAircraft(back);
        ShowNotice("면허 시험을 취소했어요");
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
            ShowNotice($"합격! {examAircraft.displayName} 면허를 취득했어요!", 6f);
        }
        else
        {
            string why = success && !onRunway ? "활주로가 아닌 곳에 착륙했어요" : result;
            examResult = $"불합격: {why}\n'부드러운 착륙' 이상이어야 합격이에요";
        }
    }

    public void ShowNotice(string t, float time = 2.5f) { notice = t; noticeTime = time; }

    // 테스트용: Inspector에서 Hangar 칸의 점 세 개(⋮)를 누르면 나와요
    [ContextMenu("[테스트] 돈 +$1,000,000")]
    void AddTestMoney()
    {
        SaveSystem.Data.money += 1000000f;
        SaveSystem.Save();
        Debug.Log("테스트용 돈을 추가했어요");
    }
}
