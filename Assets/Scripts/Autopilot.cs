using UnityEngine;
using UnityEngine.InputSystem;

// 오토파일럿: 고도(ALT), 방향(HDG) 유지 + 오토스로틀(SPD)
// P: 오토파일럿 켜기/끄기,  O: 오토스로틀 켜기/끄기
// 직접 조종하면 자동으로 해제돼요
[RequireComponent(typeof(AirplaneController))]
public class Autopilot : MonoBehaviour
{
    [Header("상태")]
    public bool apOn;
    public bool athrOn;
    public float targetAltFt = 5000f;
    public float targetHdg = 0f;
    public float targetSpdKt = 250f;
    public float maxVsFpm = 1500f;       // 최대 상승·하강률

    [Header("튜닝 (흔들리면 여기 숫자를 조절)")]
    public float pitchKp = 0.04f;
    public float pitchKi = 0.01f;
    public float pitchKd = 0.02f;
    public float rollKp = 0.06f;
    public float rollKd = 0.03f;
    public float maxBank = 25f;          // 선회할 때 최대 기울기
    public float altGain = 3f;           // 고도 차이(ft) × 이 값 = 목표 상승률(fpm)
    public float thrGain = 0.02f;        // 오토스로틀 반응 속도
    public float minEngageFt = 400f;     // 이 고도 이상에서만 켜기

    AirplaneController plane;
    Rigidbody rb;
    FlightInput input;
    float pitchI;
    Vector3 lastPos;
    string msg = "";
    float msgTime;

    void Awake()
    {
        plane = GetComponent<AirplaneController>();
        rb = GetComponent<Rigidbody>();
        input = new FlightInput();
        lastPos = transform.position;
    }

    void OnEnable() => input.Enable();
    void OnDisable() => input.Disable();

    float AltFt => (transform.position.y + 0.5f * transform.localScale.y) * 3.281f;
    float HeadingDeg => (transform.eulerAngles.y + 360f) % 360f;
    float PitchDeg => -Mathf.DeltaAngle(0f, transform.eulerAngles.x);   // 기수 들림 +
    float BankDeg => -Mathf.DeltaAngle(0f, transform.eulerAngles.z);    // 오른쪽 기울기 +
    float SpeedKt => Mathf.Max(0f, transform.InverseTransformDirection(rb.linearVelocity).z) * 1.944f;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.pKey.wasPressedThisFrame) ToggleAP();
            if (kb.oKey.wasPressedThisFrame) ToggleATHR();
            if (kb.rKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame) { apOn = false; athrOn = false; }
        }

        // 조종사가 직접 조종하면 해제
        if (apOn && (Mathf.Abs(input.Pitch.ReadValue<float>()) > 0.5f || Mathf.Abs(input.Roll.ReadValue<float>()) > 0.5f))
            Disconnect("조종 입력으로 오토파일럿 해제");
        if (athrOn && Mathf.Abs(input.Throttle.ReadValue<float>()) > 0.5f)
        { athrOn = false; Msg("스로틀 입력으로 오토스로틀 해제"); }

        // 착륙하거나 순간이동하면 해제
        if (apOn && AltFt < 50f) Disconnect("고도가 낮아서 오토파일럿 해제");
        if (Vector3.Distance(transform.position, lastPos) > 300f) { apOn = false; athrOn = false; }
        lastPos = transform.position;

        // 오토스로틀
        if (athrOn)
        {
            float err = targetSpdKt - SpeedKt;
            plane.throttle = Mathf.Clamp01(plane.throttle + Mathf.Clamp(err * thrGain, -0.3f, 0.3f) * Time.deltaTime);
        }

        if (msgTime > 0f) msgTime -= Time.unscaledDeltaTime;
    }

    void FixedUpdate()
    {
        if (!apOn) { pitchI = 0f; return; }
        Vector3 vel = rb.linearVelocity;
        float speed = vel.magnitude;
        if (speed < 20f) return;

        // 고도 → 목표 상승률 → 목표 비행 경로 각도
        float vsCmd = Mathf.Clamp((targetAltFt - AltFt) * altGain, -maxVsFpm, maxVsFpm) / 196.85f; // m/s
        float gammaCmd = Mathf.Asin(Mathf.Clamp(vsCmd / speed, -0.5f, 0.5f)) * Mathf.Rad2Deg;
        float gamma = Mathf.Asin(Mathf.Clamp(vel.y / speed, -1f, 1f)) * Mathf.Rad2Deg;
        float e = gammaCmd - gamma;
        pitchI = Mathf.Clamp(pitchI + e * Time.fixedDeltaTime, -20f, 20f);

        Vector3 w = transform.InverseTransformDirection(rb.angularVelocity) * Mathf.Rad2Deg; // 도/초
        float pitchRate = -w.x;   // 기수 올라가는 방향 +
        float rollRate = -w.z;    // 오른쪽으로 기우는 방향 +

        float uPitch = pitchKp * e + pitchKi * pitchI - pitchKd * pitchRate;
        if (PitchDeg > 20f && uPitch > 0f) uPitch = 0f;    // 기수를 너무 들지 않게
        if (PitchDeg < -12f && uPitch < 0f) uPitch = 0f;   // 너무 숙이지 않게
        uPitch = Mathf.Clamp(uPitch, -0.5f, 0.5f);

        // 방향 → 목표 기울기
        float hdgErr = Mathf.DeltaAngle(HeadingDeg, targetHdg);   // + 면 오른쪽으로 돌아야 함
        float bankCmd = Mathf.Clamp(hdgErr * 1.5f, -maxBank, maxBank);
        float uRoll = Mathf.Clamp(rollKp * (bankCmd - BankDeg) - rollKd * rollRate, -0.6f, 0.6f);

        rb.AddRelativeTorque(new Vector3(-uPitch, 0f, -uRoll), ForceMode.Acceleration);
    }

    public void ToggleAP()
    {
        if (apOn) { Disconnect("오토파일럿 꺼짐"); return; }
        if (AltFt < minEngageFt) { Msg($"{minEngageFt:N0}ft 이상에서 켤 수 있어요"); return; }
        targetAltFt = Mathf.Round(AltFt / 100f) * 100f;
        targetHdg = Mathf.Round(HeadingDeg);
        pitchI = 0f;
        apOn = true;
        Msg("오토파일럿 켜짐");
    }

    public void ToggleATHR()
    {
        athrOn = !athrOn;
        if (athrOn) targetSpdKt = Mathf.Round(SpeedKt);
        Msg(athrOn ? "오토스로틀 켜짐" : "오토스로틀 꺼짐");
    }

    void Disconnect(string why) { apOn = false; Msg(why); }
    void Msg(string m) { msg = m; msgTime = 2.5f; }
    public string Message => msgTime > 0f ? msg : "";

    // ---------- 패널 ----------
    void OnGUI() { if (AirplaneController.UseNewUI) return; OldGUI(); }
    void OldGUI()
    {
        if (Hangar.IsOpen || FlightManager.MenuOpen) return;

        float w = 450f, h = 300f;
        var area = new Rect(Screen.width - w - 20f, Screen.height - h - 140f, w, h);
        GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;

        var btn = new GUIStyle(GUI.skin.button) { fontSize = 20 };
        var label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true };
        label.normal.textColor = Color.white;
        var small = new GUIStyle(GUI.skin.label) { fontSize = 17 };
        small.normal.textColor = Color.yellow;

        GUILayout.BeginArea(new Rect(area.x + 12f, area.y + 8f, w - 24f, h - 16f));

        GUILayout.BeginHorizontal();
        GUI.color = apOn ? new Color(0.4f, 1f, 0.4f) : Color.white;
        if (GUILayout.Button($"AP {(apOn ? "ON" : "OFF")} (P)", btn, GUILayout.Height(42f))) ToggleAP();
        GUI.color = athrOn ? new Color(0.4f, 1f, 0.4f) : Color.white;
        if (GUILayout.Button($"A/THR {(athrOn ? "ON" : "OFF")} (O)", btn, GUILayout.Height(42f))) ToggleATHR();
        GUI.color = Color.white;
        GUILayout.EndHorizontal();

        float dt = Time.unscaledDeltaTime;
        targetSpdKt = Row("SPD", $"{targetSpdKt:0} kt", targetSpdKt, 20f * dt, 60f, 600f, btn, label);
        targetHdg = (Row("HDG", $"{targetHdg:000}°", targetHdg, 30f * dt, -1000f, 1000f, btn, label) + 360f) % 360f;
        targetAltFt = Row("ALT", $"{targetAltFt:N0} ft", targetAltFt, 1000f * dt, 0f, 43000f, btn, label);
        maxVsFpm = Row("V/S", $"{maxVsFpm:N0} fpm", maxVsFpm, 1000f * dt, 300f, 4000f, btn, label);

        if (msgTime > 0f) GUILayout.Label(msg, small);
        GUILayout.EndArea();
    }

    // 한 줄: 이름, 값, [-] [+] (누르고 있으면 계속 바뀜)
    float Row(string name, string valueText, float value, float step, float min, float max, GUIStyle btn, GUIStyle label)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label($"<color=#8cf>{name}</color>  <b>{valueText}</b>", label, GUILayout.Width(280f), GUILayout.Height(40f));
        if (GUILayout.RepeatButton("-", btn, GUILayout.Width(60f), GUILayout.Height(40f))) value -= step;
        if (GUILayout.RepeatButton("+", btn, GUILayout.Width(60f), GUILayout.Height(40f))) value += step;
        GUILayout.EndHorizontal();
        return Mathf.Clamp(value, min, max);
    }
}