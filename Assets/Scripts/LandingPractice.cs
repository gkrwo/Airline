using UnityEngine;
using UnityEngine.InputSystem;

// 착륙 연습: L 키를 누르면 목적지 활주로 앞, 착륙 경로 위로 순간이동
// (나중에 "빠른 비행"의 착륙 단계로 발전시킬 거예요)
public class LandingPractice : MonoBehaviour
{
    public string airportCode = "CJU";  // 연습할 공항
    public float distance = 8000f;      // 활주로 시작점에서 얼마나 앞에서 시작할지 (m)
    public float glideAngle = 3f;       // 착륙 경로 각도 (실제 여객기도 보통 3도)
    public float speedKnots = 125f;     // 시작 속도 (kt)

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame) StartApproach();
    }

    public void StartApproach()
    {
        var plane = FindFirstObjectByType<AirplaneController>();
        Airport target = null;
        foreach (var a in FindObjectsByType<Airport>(FindObjectsSortMode.None))
            if (a.code == airportCode) target = a;
        if (plane == null || target == null) { Debug.LogWarning("비행기나 공항을 못 찾았어요"); return; }

        // 활주로 방향과 시작 지점 계산
        Transform rwy = target.transform;
        Vector3 dir = rwy.forward; dir.y = 0f; dir.Normalize();
        Vector3 threshold = rwy.position - dir * (rwy.localScale.z / 2f) + dir * 300f; // 착지 목표점 (PAPI 위치)
        float slope = Mathf.Tan(glideAngle * Mathf.Deg2Rad);
        Vector3 pos = threshold - dir * distance + Vector3.up * (distance * slope + 2f);

        // 비행기를 그 위치에, 착륙 경로를 따라 내려가는 상태로 놓기
        plane.ResetPlane();
        var rb = plane.GetComponent<Rigidbody>();
        float speed = (plane.aircraft != null ? plane.aircraft.approachSpeedKt : speedKnots) / 1.944f;
        speed *= Mathf.Sqrt(rb.mass / plane.mass); // 무거우면 더 빠르게 접근
        plane.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        rb.position = pos;
        rb.rotation = plane.transform.rotation;
        rb.linearVelocity = dir * speed + Vector3.down * speed * slope;
        rb.angularVelocity = Vector3.zero;

        // 착륙 설정
        plane.flaps = 3;
        plane.gearDown = true;
        plane.throttle = 0.32f;
        plane.trim = 0.18f;
    }
}