using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// 화면 버튼·폰 기울기 입력을 "가상 게임패드/키보드" 신호로 바꿔서 기존 조작 코드에 전달해요
// (버튼 그림은 FlightHUD 의 패널들이 그려요)
public class TouchControls : MonoBehaviour
{
    [Header("기울기 조종 (설정 패널에서도 바꿀 수 있어요)")]
    public bool tiltInEditor = false;      // PC 에서도 기울기 조종 쓰기 (보통 끔)
    public float maxTiltDeg = 25f;         // 이만큼 기울이면 최대 조종 (작을수록 민감)
    public float deadZoneDeg = 2f;         // 이 정도 기울기는 무시 (손 떨림 방지)
    public bool invertPitch = false;
    public bool invertRoll = false;

    // 화면 버튼을 누르고 있는지 (패널이 바꿔줘요)
    [HideInInspector] public bool brakeHeld, rudderLeftHeld, rudderRightHeld;

    AirplaneController plane;
    Gamepad pad;
    Keyboard vkb, realKb;
    Accelerometer accel;
    Vector3 gSmooth, gNeutral;
    bool calibrated, calibrateNow;
    int pulseAge = -1;

    bool TiltOn => accel != null && (Application.isMobilePlatform || tiltInEditor);

    void Awake()
    {
        // 저장해 둔 설정 불러오기
        maxTiltDeg = PlayerPrefs.GetFloat("tilt.max", maxTiltDeg);
        invertPitch = PlayerPrefs.GetInt("tilt.invPitch", invertPitch ? 1 : 0) == 1;
        invertRoll = PlayerPrefs.GetInt("tilt.invRoll", invertRoll ? 1 : 0) == 1;
    }

    public void SaveSettings()
    {
        PlayerPrefs.SetFloat("tilt.max", maxTiltDeg);
        PlayerPrefs.SetInt("tilt.invPitch", invertPitch ? 1 : 0);
        PlayerPrefs.SetInt("tilt.invRoll", invertRoll ? 1 : 0);
        PlayerPrefs.Save();
    }

    void OnEnable()
    {
        realKb = Keyboard.current;
        pad = InputSystem.AddDevice<Gamepad>("TouchPad");
        vkb = InputSystem.AddDevice<Keyboard>("TouchKeys");
        if (realKb != null) realKb.MakeCurrent();   // 진짜 키보드를 계속 '지금 쓰는 키보드'로
        accel = Accelerometer.current;
        if (accel != null && (Application.isMobilePlatform || tiltInEditor)) InputSystem.EnableDevice(accel);
    }

    void OnDisable()
    {
        if (pad != null) InputSystem.RemoveDevice(pad);
        if (vkb != null) InputSystem.RemoveDevice(vkb);
        pad = null; vkb = null;
    }

    void Start()
    {
        plane = FindAnyObjectByType<AirplaneController>();
        if (Application.isMobilePlatform)
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // 비행 중에 화면 안 꺼지게
            Application.targetFrameRate = 60;              // 부드럽게 60프레임
        }
    }

    // 설정 패널 버튼이 부르는 기능들
    public void Restart() => Pulse(Key.R);
    public void Practice() => Pulse(Key.L);
    public void Calibrate() => calibrateNow = true;

    // 가상 키보드로 키를 한 번 '톡' 눌러요 (R, L 키를 쓰는 모든 코드가 그대로 반응)
    public void Pulse(Key key)
    {
        if (vkb == null) return;
        InputSystem.QueueStateEvent(vkb, new KeyboardState(key));
        vkb.MakeCurrent();
        pulseAge = 0;
    }

    void LateUpdate()
    {
        if (pulseAge < 0) return;
        if (vkb == null) { pulseAge = -1; return; }
        pulseAge++;
        if (pulseAge == 2) InputSystem.QueueStateEvent(vkb, new KeyboardState());          // 키 떼기
        if (pulseAge == 3) { if (realKb != null) realKb.MakeCurrent(); pulseAge = -1; }     // 진짜 키보드로 돌려놓기
    }

    void Update()
    {
        if (pad == null || plane == null) return;
        if (Hangar.IsOpen || FlightManager.MenuOpen)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState());
            return;
        }

        // 폰 기울기 → 조종
        float pitch = 0f, roll = 0f;
        if (TiltOn)
        {
            Vector3 gr = accel.acceleration.ReadValue();
            if (gr.sqrMagnitude > 0.01f)
            {
                gr.Normalize();
                gSmooth = calibrated ? Vector3.Lerp(gSmooth, gr, Time.deltaTime * 10f) : gr;
                if (!calibrated || calibrateNow) { gNeutral = gSmooth; calibrated = true; calibrateNow = false; }

                float pitchDeg = (Mathf.Atan2(gSmooth.y, -gSmooth.z) - Mathf.Atan2(gNeutral.y, -gNeutral.z)) * Mathf.Rad2Deg;
                float rollDeg = (Mathf.Asin(Mathf.Clamp(gSmooth.x, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(gNeutral.x, -1f, 1f))) * Mathf.Rad2Deg;
                pitch = Axis(-pitchDeg) * (invertPitch ? -1f : 1f);  // 앞으로 숙이면 기수 내림
                roll = Axis(rollDeg) * (invertRoll ? -1f : 1f);      // 오른쪽으로 기울이면 오른쪽 선회
            }
        }

        // 지상에서는 좌우 기울기로 방향 전환
        bool onGround = plane.transform.position.y + 0.5f * plane.transform.localScale.y < 2f;
        float groundYaw = onGround ? roll : 0f;

        // 가상 게임패드로 보내기 (FlightInput 의 게임패드 연결을 그대로 사용)
        var s = new GamepadState { leftStick = new Vector2(roll, -pitch) };
        s = s.WithButton(GamepadButton.South, brakeHeld)
             .WithButton(GamepadButton.LeftShoulder, rudderLeftHeld || groundYaw < -0.3f)
             .WithButton(GamepadButton.RightShoulder, rudderRightHeld || groundYaw > 0.3f);
        InputSystem.QueueStateEvent(pad, s);
    }

    float Axis(float deg)
    {
        if (Mathf.Abs(deg) < deadZoneDeg) return 0f;
        return Mathf.Clamp((deg - Mathf.Sign(deg) * deadZoneDeg) / (maxTiltDeg - deadZoneDeg), -1f, 1f);
    }
}