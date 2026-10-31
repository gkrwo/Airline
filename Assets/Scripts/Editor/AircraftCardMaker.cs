using UnityEditor;
using UnityEngine;

// 에디터 전용: 기종 카드를 만들고 정보를 채워주는 메뉴
// 숫자는 실제 기체를 참고한 대략값이고, 밸런스 보면서 조정할 거예요
public static class AircraftCardMaker
{
    const string Folder = "Assets/Resources/Aircraft";

    [MenuItem("Tools/기종 카드 8종 만들기")]
    static void MakeAll()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "Aircraft");

        //   파일명     표시 이름        제조사      길이   무게(kg)  날개   추력(N)   접근kt 저항    플랩   피치  롤    요    좌석 항속km  순항kt 가격$     계급
        Make("C172", "Cessna 172", "Cessna", 8.3f, 1000f, 16.2f, 2400f, 60f, 0.050f, 0.20f, 1.0f, 2.0f, 0.6f, 3, 1200f, 120f, 0f, 0);
        Make("ATR72", "ATR 72", "ATR", 27.2f, 20000f, 61f, 45000f, 115f, 0.050f, 0.20f, 0.5f, 1.2f, 0.3f, 70, 1500f, 275f, 30000f, 1);
        Make("E190", "Embraer 190", "Embraer", 36.2f, 42000f, 92.5f, 140000f, 140f, 0.035f, 0.25f, 0.45f, 1.0f, 0.3f, 100, 4500f, 470f, 120000f, 2);
        Make("B737", "Boeing 737", "Boeing", 39.5f, 65000f, 124.6f, 200000f, 152f, 0.035f, 0.25f, 0.4f, 0.9f, 0.25f, 189, 5400f, 455f, 400000f, 3);
        Make("A330", "Airbus A330", "Airbus", 63.7f, 180000f, 361.6f, 520000f, 150f, 0.035f, 0.25f, 0.3f, 0.6f, 0.2f, 300, 11700f, 470f, 1200000f, 4);
        Make("B777", "Boeing 777-200ER", "Boeing", 63.7f, 230000f, 427.8f, 680000f, 155f, 0.035f, 0.25f, 0.28f, 0.55f, 0.18f, 310, 14300f, 490f, 2500000f, 5);
        Make("A350", "Airbus A350", "Airbus", 66.8f, 210000f, 442f, 640000f, 147f, 0.030f, 0.25f, 0.3f, 0.6f, 0.2f, 325, 15000f, 490f, 4000000f, 6);
        Make("A380", "Airbus A380", "Airbus", 72.7f, 450000f, 845f, 1050000f, 155f, 0.035f, 0.25f, 0.22f, 0.45f, 0.15f, 520, 15000f, 490f, 8000000f, 7);

        FillLoadInfo();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("기종 카드를 만들었어요: " + Folder);
    }

    [MenuItem("Tools/기종 카드 연료·탑재 정보 채우기")]
    static void FillLoadInfo()
    {
        //   파일명    빈 무게    최대 이륙   최대 연료  연료 소모/h  최대 화물 (전부 kg)
        Fill("C172", 770f, 1110f, 145f, 30f, 50f);
        Fill("ATR72", 13500f, 23000f, 5000f, 750f, 2000f);
        Fill("E190", 28000f, 51800f, 13000f, 2000f, 3000f);
        Fill("B737", 41400f, 79000f, 21000f, 2500f, 5000f);
        Fill("A330", 125000f, 242000f, 110000f, 5800f, 20000f);
        Fill("B777", 138000f, 297000f, 137000f, 6800f, 20000f);
        Fill("A350", 142000f, 280000f, 110000f, 5800f, 20000f);
        Fill("A380", 277000f, 575000f, 254000f, 11000f, 15000f);
        AssetDatabase.SaveAssets();
        Debug.Log("연료·탑재 정보를 채웠어요");
    }

    static void Make(string file, string name, string maker, float length, float mass, float wing, float thrust,
                     float vapp, float drag, float flapLift, float pitch, float roll, float yaw,
                     int seats, float range, float cruise, float price, int rank)
    {
        string path = $"{Folder}/{file}.asset";
        if (AssetDatabase.LoadAssetAtPath<AircraftData>(path) != null) return; // 이미 있으면 건드리지 않기

        var a = ScriptableObject.CreateInstance<AircraftData>();
        a.displayName = name; a.manufacturer = maker; a.lengthMeters = length;
        a.mass = mass; a.wingArea = wing; a.maxThrust = thrust; a.approachSpeedKt = vapp;
        a.dragBase = drag; a.flapLiftPerStep = flapLift;
        a.pitchPower = pitch; a.rollPower = roll; a.yawPower = yaw;
        a.seats = seats; a.rangeKm = range; a.cruiseSpeedKt = cruise; a.price = price; a.requiredRank = rank;
        AssetDatabase.CreateAsset(a, path);
    }

    static void Fill(string file, float empty, float mtow, float fuel, float burn, float cargo)
    {
        var a = AssetDatabase.LoadAssetAtPath<AircraftData>($"{Folder}/{file}.asset");
        if (a == null) { Debug.LogWarning($"{file} 카드를 못 찾았어요"); return; }
        a.emptyMass = empty; a.maxTakeoffMass = mtow; a.maxFuelKg = fuel; a.fuelBurnKgH = burn; a.maxCargoKg = cargo;
        EditorUtility.SetDirty(a);
    }
}