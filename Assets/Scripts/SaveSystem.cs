using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 저장할 플레이어 정보
[System.Serializable]
public class PlayerData
{
    public float money = 0f;              // 보유 자금
    public int flightsCompleted = 0;      // 완료한 비행 수
    public int butterLandings = 0;        // 버터 착륙 횟수
    public float totalFlightMinutes = 0f; // 총 비행 시간 (분)
    public int xp = 0;                    // 경험치
    public List<string> ownedAircraft = new List<string>(); // 보유 비행기 (카드 파일 이름)
    public List<string> licenses = new List<string>();      // 면허를 딴 기종
    public string selectedAircraft = "";                    // 지금 타는 비행기
    public string currentAirport = "GMP";                   // 지금 있는 공항
}

// 저장 담당: 플레이어 정보를 파일로 저장하고 불러와요
// 나중에 클라우드 저장으로 바꿀 때 이 파일만 고치면 돼요
public static class SaveSystem
{
    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");
    static PlayerData data;

    public static PlayerData Data
    {
        get { if (data == null) Load(); return data; }
    }

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                data = JsonUtility.FromJson<PlayerData>(File.ReadAllText(FilePath));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("저장 파일을 읽지 못했어요: " + e.Message);
        }
        if (data == null) data = new PlayerData();
        EnsureDefaults();
    }

    // 처음 시작하는 플레이어(또는 예전 저장 파일)에게 기본 비행기와 면허 주기
    static void EnsureDefaults()
    {
        if (data.ownedAircraft == null) data.ownedAircraft = new List<string>();
        if (data.licenses == null) data.licenses = new List<string>();

        foreach (var id in new[] { "C172", "ATR72" })
        {
            if (!data.ownedAircraft.Contains(id)) data.ownedAircraft.Add(id);
            if (!data.licenses.Contains(id)) data.licenses.Add(id);
        }
        if (string.IsNullOrEmpty(data.selectedAircraft)) data.selectedAircraft = "ATR72";
    }

    public static void Save()
    {
        try
        {
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(Data, true));
            File.Copy(temp, FilePath, true);
            File.Delete(temp);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("저장하지 못했어요: " + e.Message);
        }
    }

    public static void ResetData()
    {
        data = new PlayerData();
        EnsureDefaults();
        Save();
    }
}