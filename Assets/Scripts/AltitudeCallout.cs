using UnityEngine;

// 고도 콜아웃: 착륙할 때 땅까지 남은 높이를 화면에 크게 알려줘요
// (실제 여객기의 "Fifty, Forty, Thirty..." 음성 안내처럼)
public class AltitudeCallout : MonoBehaviour
{
    public int[] calloutsFt = { 500, 100, 50, 40, 30, 20, 10 };
    public float showTime = 1.2f;

    Rigidbody rb;
    float lastAltFt;
    string text = "";
    float timer;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        lastAltFt = AltFt();
    }

    // 동체 바닥 기준 높이 (ft)
    float AltFt() => (transform.position.y + 0.5f * transform.localScale.y) * 3.281f;

    void Update()
    {
        float alt = AltFt();
        bool descending = rb != null && rb.linearVelocity.y < -0.3f;

        // 내려가는 중에 기준 높이를 지나가면 표시
        if (descending)
            foreach (int c in calloutsFt)
                if (lastAltFt > c && alt <= c) { text = c.ToString(); timer = showTime; }

        lastAltFt = alt;
        if (timer > 0f) timer -= Time.deltaTime;
    }

    void OnGUI()
    {
        if (timer <= 0f) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 72, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = new Color(0.3f, 1f, 0.4f);
        GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height / 2f + 60f, 400f, 120f), text, style);
    }
}