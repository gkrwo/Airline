using UnityEngine;

// 기종 카드: 비행기 한 종류의 성능과 정보를 담는 데이터 파일
[CreateAssetMenu(fileName = "NewAircraft", menuName = "Airline/기종 카드")]
public class AircraftData : ScriptableObject
{
    [Header("기본 정보")]
    public string displayName = "ATR 72";
    public string manufacturer = "ATR";
    public float lengthMeters = 27f;      // 기체 길이 (임시 모델 크기에 사용)

    [Header("비행 성능")]
    public float mass = 20000f;           // 자유 비행할 때 기본 무게 (kg)
    public float wingArea = 61f;          // 날개 면적 (m²)
    public float maxThrust = 45000f;      // 최대 엔진 힘 (N)
    public float approachSpeedKt = 115f;  // 착륙 접근 속도 (kt)

    [Header("공기역학")]
    public float liftBase = 0.3f;
    public float liftPerDegree = 0.08f;
    public float stallAngle = 15f;
    public float dragBase = 0.05f;
    public float inducedDrag = 0.04f;
    public int maxFlaps = 3;
    public float flapLiftPerStep = 0.2f;
    public float flapDragPerStep = 0.01f;
    public float gearDrag = 0.015f;

    [Header("조종 감각 (클수록 민첩)")]
    public float pitchPower = 0.5f;
    public float rollPower = 1.2f;
    public float yawPower = 0.3f;
    public float stability = 1.5f;

    [Header("게임 정보")]
    public int seats = 70;                // 좌석 수
    public float rangeKm = 1500f;         // 항속거리 (km)
    public float cruiseSpeedKt = 275f;    // 순항 속도 (kt)
    public float price = 30000f;          // 가격 ($)
    public int requiredRank = 1;          // 필요 계급 (0 = 훈련생)

    [Header("탑재 / 연료")]
    public float emptyMass = 0f;          // 빈 비행기 무게 (kg)
    public float maxTakeoffMass = 0f;     // 최대 이륙 중량 (kg)
    public float maxFuelKg = 0f;          // 최대 연료 (kg)
    public float fuelBurnKgH = 0f;        // 순항 연료 소모 (kg/시간)
    public float maxCargoKg = 0f;         // 최대 화물 (kg)
}