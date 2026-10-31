using System.IO;
using UnityEngine;

// 저장할 플레이어 정보
// 나중에 보유 비행기, 면허, 계급도 여기에 추가할 거예요
[System.Serializable]
public class PlayerData
{
    public float money = 0f;              // 보유 자금
    public int flightsCompleted = 0;      // 완료한 비행 수
    public int butterLandings = 0;        // 버터 착륙 횟수
    public float totalFlightMinutes = 0f; // 총 비행 시간 (분)
}

// 저장 담당: 플레이어 정보를 파일로 저장하고 불러와요
// 나중에 클라우드 저장으로 바꿀 때 이 파일만 고치면 돼요
public static class SaveSystem
{
    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");
    static PlayerData data;

    // 어디서든 SaveSystem.Data 로 플레이어 정보를 꺼내 쓸 수 있어요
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
    }

    public static void Save()
    {
        try
        {
            // 임시 파일에 먼저 쓰고 바꿔치기 (저장 중에 꺼져도 파일이 안 깨지게)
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
        Save();
    }
}