using System.Collections.Generic;
using UnityEngine;

// 실제 공항 정보 (위도·경도) - 노선 거리 계산과 세계지도에 써요
public static class AirportDatabase
{
    public class Info
    {
        public string code;   // 공항 코드 (IATA)
        public string name;   // 화면에 보이는 이름
        public float lat;     // 위도 (북쪽 +)
        public float lon;     // 경도 (동쪽 +)

        public Info(string code, string name, float lat, float lon)
        {
            this.code = code; this.name = name; this.lat = lat; this.lon = lon;
        }
    }

    public static readonly List<Info> All = new List<Info>
    {
        new Info("GMP", "김포", 37.558f, 126.791f),
        new Info("ICN", "인천", 37.460f, 126.441f),
        new Info("CJU", "제주", 33.511f, 126.493f),
        new Info("PUS", "김해", 35.180f, 128.938f),
        new Info("FUK", "후쿠오카", 33.586f, 130.451f),
        new Info("NRT", "나리타", 35.765f, 140.386f),
        new Info("PVG", "상하이 푸동", 31.143f, 121.805f),
        new Info("SIN", "싱가포르", 1.364f, 103.991f),
        new Info("AUH", "아부다비", 24.433f, 54.651f),
        new Info("LHR", "런던 히드로", 51.470f, -0.454f),
        new Info("LAX", "로스앤젤레스", 33.942f, -118.408f),
    };

    public static Info Get(string code) => All.Find(a => a.code == code);

    // 두 공항 사이의 실제 거리 (지구 둘레를 따라, km)
    public static float DistanceKm(Info a, Info b)
    {
        const float R = 6371f;
        float lat1 = a.lat * Mathf.Deg2Rad, lat2 = b.lat * Mathf.Deg2Rad;
        float dLat = lat2 - lat1, dLon = (b.lon - a.lon) * Mathf.Deg2Rad;
        float h = Mathf.Sin(dLat / 2f) * Mathf.Sin(dLat / 2f) +
                  Mathf.Cos(lat1) * Mathf.Cos(lat2) * Mathf.Sin(dLon / 2f) * Mathf.Sin(dLon / 2f);
        return 2f * R * Mathf.Asin(Mathf.Min(1f, Mathf.Sqrt(h)));
    }
}
