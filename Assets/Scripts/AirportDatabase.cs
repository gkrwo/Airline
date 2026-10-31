using System;
using System.Collections.Generic;

// 공항 목록: 실제 위치(위도, 경도)로 공항 사이 거리를 계산해요
// 이 파일은 어디에 붙이지 않아도 돼요
public static class AirportDatabase
{
    public class Info
    {
        public string code, name;
        public double lat, lon;
        public Info(string code, string name, double lat, double lon)
        { this.code = code; this.name = name; this.lat = lat; this.lon = lon; }
    }

    public static readonly List<Info> All = new List<Info>
    {
        new Info("GMP", "김포",        37.558, 126.791),
        new Info("ICN", "인천",        37.460, 126.441),
        new Info("CJU", "제주",        33.511, 126.493),
        new Info("PUS", "김해",        35.180, 128.938),
        new Info("FUK", "후쿠오카",    33.586, 130.451),
        new Info("NRT", "나리타",      35.765, 140.386),
        new Info("PVG", "상하이 푸동", 31.143, 121.805),
        new Info("SIN", "싱가포르",     1.364, 103.991),
        new Info("AUH", "아부다비",    24.433,  54.651),
        new Info("LHR", "런던 히드로", 51.470,  -0.454),
        new Info("LAX", "로스앤젤레스", 33.942, -118.408),
    };

    public static Info Get(string code) => All.Find(a => a.code == code);

    // 두 공항 사이 거리 (km, 지구가 둥근 걸 반영한 대원 거리)
    public static float DistanceKm(Info a, Info b)
    {
        const double R = 6371.0;
        double toRad = Math.PI / 180.0;
        double dLat = (b.lat - a.lat) * toRad, dLon = (b.lon - a.lon) * toRad;
        double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(a.lat * toRad) * Math.Cos(b.lat * toRad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return (float)(2 * R * Math.Asin(Math.Sqrt(h)));
    }
}