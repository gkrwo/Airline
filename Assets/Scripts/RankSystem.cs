using UnityEngine;

// 계급 담당: 경험치(XP)에 따라 계급을 계산해요
// 이 파일은 어디에 붙이지 않아도 돼요
public static class RankSystem
{
    public static readonly string[] Names = { "훈련생", "부기장", "선임 부기장", "기장", "선임 기장", "수석 기장", "교관 기장", "최고 기장" };
    public static readonly int[] XpNeeded = { 0, 100, 300, 700, 1500, 3000, 5500, 9000 };

    public static int Rank => RankFor(SaveSystem.Data.xp);
    public static string RankName => Names[Rank];
    public static string NameOf(int rank) => Names[Mathf.Clamp(rank, 0, Names.Length - 1)];

    public static int RankFor(int xp)
    {
        int r = 0;
        for (int i = 0; i < XpNeeded.Length; i++) if (xp >= XpNeeded[i]) r = i;
        return r;
    }

    // 다음 계급 정보 (최고 계급이면 빈 값)
    public static bool IsMax => Rank >= Names.Length - 1;
    public static int XpToNext => IsMax ? 0 : XpNeeded[Rank + 1] - SaveSystem.Data.xp;
    public static string NextName => IsMax ? "" : Names[Rank + 1];

    // XP를 더하고, 계급이 올랐으면 true
    public static bool AddXp(int amount)
    {
        int before = Rank;
        SaveSystem.Data.xp += amount;
        return Rank > before;
    }

    // 예전 저장 파일: 이미 완료한 비행 수만큼 XP 챙겨주기
    public static void GrantRetroXp()
    {
        var d = SaveSystem.Data;
        if (d.xp == 0 && d.flightsCompleted > 0)
        {
            d.xp = d.flightsCompleted * 30;
            SaveSystem.Save();
        }
    }
}