using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// 폰 터치 조작: 폰 기울여서 조종 + 화면 버튼
// "가상 게임패드/키보드"에 신호를 보내서, 기존 조작 코드를 그대로 써요
public class TouchControls : MonoBehaviour
{
    [Header("표시")]
    public bool showInEditor = false;      // PC에서 마우스로 버튼 배치를 확인할 때 켜기

    [Header("기울기 조종")]
    public float maxTiltDeg = 25f;         // 이만큼 기울이면 최대 조종
    public float deadZoneDeg = 2f;         // 이 정도 기울기는 무시 (손 떨림 방지)
    public bool invertPitch = false;       // 위아래가 반대로 움직이면 체크
    public bool invertRoll = false;        // 좌우가 반대로 움직이면 체크

    class Btn { public string label; public Rect rect; public bool held; }

    AirplaneController plane;
    Autopilot autopilot;
    Gamepad pad;
    Keyboard vkb;
    Accelerometer accel;
    Vector3 gSmooth, gNeutral;
    bool calibrated;
    float pitch, roll;
    int lastKeys = -1;
    Rect lever;
    bool leverHeld;
    readonly List<Vector2> pointers = new List<Vector2>();

    Btn flapsUp, flapsDn, gear, spoiler, brake, restart, practice, trimUp, trimDn, rudL, rudR, calib;
    List<Btn> all;

    bool Active => Application.isMobilePlatform || showInEditor;

    void Awake()
    {
        Btn B(string l) => new Btn { label = l };
        flapsUp = B("플랩 ▲"); flapsDn = B("플랩 ▼"); gear = B("랜딩기어"); spoiler = B("스포일러"); brake = B("브레이크");
        restart = B("다시 (R)"); practice = B("착륙 연습 (L)"); trimUp = B("트림 ▲"); trimDn = B("트림 ▼");
        rudL = B("러더 ◀"); rudR = B("러더 ▶"); calib = B("기울기 영점");
        all = new List<Btn> { flapsUp, flapsDn, gear, spoiler, brake, restart, practice, trimUp, trimDn, rudL, rudR, calib };
    }

    void OnEnable()
    {
        if (!Active) return;
        pad = InputSystem.AddDevice<Gamepad>("TouchPad");
        vkb = InputSystem.AddDevice<Keyboard>("TouchKeys");
        accel = Accelerometer.current;
        if (accel != null) InputSystem.EnableDevice(accel);
    }

    void OnDisable()
    {
        if (pad != null) InputSystem.RemoveDevice(pad);
        if (vkb != null) InputSystem.RemoveDevice(vkb);
        pad = null; vkb = null;
    }

    void Start()
    {
        plane = FindFirstObjectByType<AirplaneController>();
        autopilot = FindFirstObjectByType<Autopilot>();
        if (Application.isMobilePlatform)
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // 비행 중에 화면 안 꺼지게
            Application.targetFrameRate = 60;              // 부드럽게 60프레임
        }
    }

    void Layout()
    {
        float u = Screen.height / 1080f;
        float W = Screen.width;

        // 왼쪽: 스로틀 레버 + 버튼 열
        lever = new Rect(40 * u, 380 * u, 120 * u, 560 * u);
        float lx = 180 * u, lw = 160 * u, lh = 90 * u, g = 12 * u;
        flapsUp.rect = new Rect(lx, 380 * u, lw, lh);
        flapsDn.rect = new Rect(lx, 380 * u + (lh + g), lw, lh);
        gear.rect = new Rect(lx, 380 * u + 2 * (lh + g), lw, lh);
        spoiler.rect = new Rect(lx, 380 * u + 3 * (lh + g), lw, lh);
        brake.rect = new Rect(lx, 380 * u + 4 * (lh + g), lw, 150 * u);

        // 오른쪽 위: 두 줄 버튼
        float rw = 230 * u, rh = 85 * u, c1 = W - 500 * u, c2 = W - 260 * u;
        float Row(int i) => 70 * u + i * 95 * u;
        restart.rect = new Rect(c1, Row(0), rw, rh); practice.rect = new Rect(c2, Row(0), rw, rh);
        trimUp.rect = new Rect(c1, Row(1), rw, rh); trimDn.rect = new Rect(c2, Row(1), rw, rh);
        rudL.rect = new Rect(c1, Row(2), rw, rh); rudR.rect = new Rect(c2, Row(2), rw, rh);
        calib.rect = new Rect(c1, Row(3), rw * 2 + 10 * u, rh);
    }

    void CollectPointers()
    {
        pointers.Clear();
        var ts = Touchscreen.current;
        if (ts != null)
            foreach (var t in ts.touches)
                if (t.press.isPressed)
                {
                    var p = t.position.ReadValue();
                    pointers.Add(new Vector2(p.x, Screen.height - p.y)); // 화면 좌표를 GUI 좌표로
                }
        // PC 테스트용: 마우스 왼쪽 버튼을 손가락처럼
        if (pointers.Count == 0 && Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            var p = Mouse.current.position.ReadValue();
            pointers.Add(new Vector2(p.x, Screen.height - p.y));
        }
    }

    bool Hit(Rect r) { foreach (var p in pointers) if (r.Contains(p)) return true; return false; }

    void Update()
    {
        if (!Active || pad == null || plane == null) return;
        if (Hangar.IsOpen || FlightManager.MenuOpen) { SendNeutral(); return; }

        Layout();
        CollectPointers();
        foreach (var b in all) b.held = Hit(b.rect);

        // 스로틀 레버: 손가락 위치로 바로 설정
        leverHeld = false;
        var grab = new Rect(lever.x - 20, lever.y - 20, lever.width + 40, lever.height + 40);
        foreach (var p in pointers)
            if (grab.Contains(p))
            {
                plane.throttle = Mathf.Clamp01(1f - (p.y - lever.y) / lever.height);
                leverHeld = true;
                if (autopilot != null) autopilot.athrOn = false; // 직접 만지면 오토스로틀 해제
            }

        // 폰 기울기 → 조종
        if (accel != null)
        {
            Vector3 gr = accel.acceleration.ReadValue();
            if (gr.sqrMagnitude > 0.01f)
            {
                gr.Normalize();
                gSmooth = calibrated ? Vector3.Lerp(gSmooth, gr, Time.deltaTime * 10f) : gr;
                if (!calibrated || calib.held) { gNeutral = gSmooth; calibrated = true; }

                float pitchDeg = (Mathf.Atan2(gSmooth.y, -gSmooth.z) - Mathf.Atan2(gNeutral.y, -gNeutral.z)) * Mathf.Rad2Deg;
                float rollDeg = (Mathf.Asin(Mathf.Clamp(gSmooth.x, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(gNeutral.x, -1f, 1f))) * Mathf.Rad2Deg;
                pitch = Axis(-pitchDeg) * (invertPitch ? -1f : 1f);  // 앞으로 숙이면 기수 내림
                roll = Axis(rollDeg) * (invertRoll ? -1f : 1f);      // 오른쪽으로 기울이면 오른쪽 선회
            }
        }

        // 지상에서는 좌우 기울기로 방향 전환
        bool onGround = plane.transform.position.y + 0.5f * plane.transform.localScale.y < 2f;
        float groundYaw = onGround ? roll : 0f;

        // 가상 게임패드로 보내기 (FlightInput의 게임패드 연결을 그대로 사용)
        var s = new GamepadState { leftStick = new Vector2(roll, -pitch) };
        s = s.WithButton(GamepadButton.DpadUp, flapsUp.held)
             .WithButton(GamepadButton.DpadDown, flapsDn.held)
             .WithButton(GamepadButton.North, gear.held)
             .WithButton(GamepadButton.South, brake.held)
             .WithButton(GamepadButton.LeftStick, spoiler.held)
             .WithButton(GamepadButton.DpadRight, trimUp.held)
             .WithButton(GamepadButton.DpadLeft, trimDn.held)
             .WithButton(GamepadButton.LeftShoulder, rudL.held || groundYaw < -0.3f)
             .WithButton(GamepadButton.RightShoulder, rudR.held || groundYaw > 0.3f);
        InputSystem.QueueStateEvent(pad, s);

        // R / L 버튼은 가상 키보드로 (바뀔 때만 보내기)
        int keys = (restart.held ? 1 : 0) | (practice.held ? 2 : 0);
        if (keys != lastKeys)
        {
            var list = new List<Key>();
            if (restart.held) list.Add(Key.R);
            if (practice.held) list.Add(Key.L);
            InputSystem.QueueStateEvent(vkb, new KeyboardState(list.ToArray()));
            lastKeys = keys;
        }
    }

    float Axis(float deg)
    {
        if (Mathf.Abs(deg) < deadZoneDeg) return 0f;
        return Mathf.Clamp((deg - Mathf.Sign(deg) * deadZoneDeg) / (maxTiltDeg - deadZoneDeg), -1f, 1f);
    }

    void SendNeutral()
    {
        if (pad != null) InputSystem.QueueStateEvent(pad, new GamepadState());
        if (vkb != null && lastKeys != 0) { InputSystem.QueueStateEvent(vkb, new KeyboardState()); lastKeys = 0; }
    }

    void OnGUI()
    {
        if (!Active || plane == null || Hangar.IsOpen || FlightManager.MenuOpen) return;
        Layout();
        float u = Screen.height / 1080f;

        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(24 * u), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;

        // 스로틀 레버
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(lever, Texture2D.whiteTexture);
        float hy = lever.y + (1f - plane.throttle) * lever.height;
        GUI.color = leverHeld ? new Color(0.4f, 0.9f, 1f, 0.9f) : new Color(0.8f, 0.8f, 0.85f, 0.85f);
        GUI.DrawTexture(new Rect(lever.x - 10 * u, hy - 25 * u, lever.width + 20 * u, 50 * u), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(lever.x - 20 * u, lever.y - 50 * u, lever.width + 40 * u, 40 * u), $"추력 {plane.throttle * 100f:0}%", style);

        // 버튼들
        foreach (var b in all)
        {
            GUI.color = b.held ? new Color(0.3f, 0.8f, 1f, 0.75f) : new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(b.rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(b.rect, b.label, style);
        }
    }
}