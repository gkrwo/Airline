using System.Collections.Generic;
using UnityEngine;

// PAPI 등: 활주로 옆 불빛 4개로 착륙 경로 높이를 알려줘요
// 흰 2 + 빨강 2 = 딱 맞음 / 흰색이 많으면 높음 / 빨간색이 많으면 낮음
public class PapiLights : MonoBehaviour
{
    public float aimPointDistance = 300f;                    // 활주로 시작점에서 착지 목표점까지 (m)
    public float[] angles = { 2.5f, 2.83f, 3.17f, 3.5f };     // 불빛별 기준 각도 (바깥쪽 → 활주로 쪽)
    public float spacing = 12f;                               // 불빛 사이 간격 (m)
    public float sideOffset = 20f;                            // 활주로 가장자리에서 떨어진 거리 (m)
    public bool showOnScreen = false;                         // 화면 위 PAPI 표시 (나중에 설정 메뉴에서)
    class Papi
    {
        public Vector3 aim, dir;
        public Transform[] lights = new Transform[4];
        public Material[] mats = new Material[4];
        public bool[] white = new bool[4];
    }

    readonly List<Papi> papis = new List<Papi>();
    Transform plane;
    Papi active;
    static readonly Color Red = new Color(1f, 0.1f, 0.1f), White = new Color(1f, 1f, 0.95f);

    void Start()
    {
        var pc = FindFirstObjectByType<AirplaneController>();
        if (pc != null) plane = pc.transform;

        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        foreach (var a in FindObjectsByType<Airport>(FindObjectsSortMode.None))
        {
            Transform r = a.transform;
            var p = new Papi();
            p.dir = r.forward; p.dir.y = 0f; p.dir.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, p.dir);
            Vector3 threshold = r.position - p.dir * (r.localScale.z / 2f);
            p.aim = threshold + p.dir * aimPointDistance;
            p.aim.y = 0f;
            float halfWidth = r.localScale.x / 2f;

            for (int i = 0; i < 4; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = $"PAPI_{a.code}_{i}";
                Destroy(g.GetComponent<Collider>());
                // i=0 이 가장 바깥쪽, i=3 이 활주로에 가장 가까운 불빛
                g.transform.position = p.aim - right * (halfWidth + sideOffset + (3 - i) * spacing) + Vector3.up * 2f;
                var m = shader != null ? new Material(shader) : g.GetComponent<Renderer>().material;
                m.color = Red;
                g.GetComponent<Renderer>().material = m;
                p.lights[i] = g.transform;
                p.mats[i] = m;
            }
            papis.Add(p);
        }
    }

    void Update()
    {
        if (plane == null) return;
        Vector3 eye = plane.position + Vector3.up * (0.5f * plane.localScale.y); // 동체 바닥 높이
        active = null;
        float best = float.MaxValue;

        foreach (var p in papis)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = eye - p.lights[i].position;
                float horiz = new Vector2(d.x, d.z).magnitude;
                float ang = Mathf.Atan2(d.y, horiz) * Mathf.Rad2Deg;
                bool w = ang > angles[i];
                if (w != p.white[i]) { p.white[i] = w; p.mats[i].color = w ? White : Red; }
                p.lights[i].localScale = Vector3.one * Mathf.Max(3f, horiz * 0.0015f); // 작게, 멀리서는 살짝만 크게
            }

            // 화면 표시용: 이 활주로로 접근 중인지
            Vector3 toAim = p.aim - eye; toAim.y = 0f;
            Vector3 fwd = plane.forward; fwd.y = 0f;
            bool approaching = Vector3.Dot(toAim, p.dir) > 0f && Vector3.Angle(fwd, p.dir) < 60f;
            float dist = toAim.magnitude;
            if (approaching && dist < 15000f && eye.y < 1600f && dist < best) { best = dist; active = p; }
        }
    }

    void OnGUI()
    {
        if (!showOnScreen || active == null || Hangar.IsOpen || FlightManager.MenuOpen) return;

        float size = 34f, gap = 12f;
        float total = 4 * size + 3 * gap;
        float x = Screen.width / 2f - total / 2f, y = 170f;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 70f, y - 8f, total + 90f, size + 16f), Texture2D.whiteTexture);
        var style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(x - 62f, y + 3f, 60f, 30f), "PAPI", style);

        for (int i = 0; i < 4; i++)
        {
            GUI.color = active.white[i] ? White : Red;
            GUI.DrawTexture(new Rect(x + i * (size + gap), y, size, size), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }
}