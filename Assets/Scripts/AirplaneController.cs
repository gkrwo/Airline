using UnityEngine;
using UnityEngine.InputSystem;

// 비행 담당: 엔진, 양력, 공기 저항, 플랩, 랜딩기어, 트림, 착륙 판정
// 성능 숫자는 "기종 카드(AircraftData)"에서 가져와요
[RequireComponent(typeof(Rigidbody))]
public class AirplaneController : MonoBehaviour
{
    [Header("기종 카드 (여기 넣은 비행기로 날아요)")]
    public AircraftData aircraft;

    [Header("기체 성능 (기종 카드가 없을 때만 사용)")]
    public float mass = 20000f;
    public float wingArea = 61f;
    public float maxThrust = 45000f;
    public float approachSpeedKt = 115f;

    [Header("공기역학 (기종 카드가 없을 때만 사용)")]
    public float liftBase = 0.3f;
    public float liftPerDegree = 0.08f;
    public float stallAngle = 15f;
    public float dragBase = 0.05f;
    public float inducedDrag = 0.04f;
    public int maxFlaps = 3;
    public float flapLiftPerStep = 0.2f;
    public float flapDragPerStep = 0.01f;
    public float gearDrag = 0.015f;

    [Header("조종 (기종 카드가 없을 때만 사용)")]
    public float pitchPower = 0.5f;
    public float rollPower = 1.2f;
    public float yawPower = 0.3f;
    public float stability = 1.5f;

    [Header("공통 조종 설정")]
    public float groundSteer = 0.6f;
    public float trimSpeed = 0.15f;   // 트림이 변하는 속도 (1초에 15%)
    public float inputRamp = 2.5f;    // 키를 누르고 있을 때 조종량이 커지는 속도
    public float inputReturn = 5f;    // 키를 뗐을 때 조종량이 돌아오는 속도

    [Header("지상")]
    public float rollingFriction = 0.02f;
    public float brakeFriction = 0.3f;

    [Header("착륙 판정 (fpm = 분당 피트)")]
    public float butterLanding = 150f;
    public float softLanding = 300f;
    public float crashLanding = 600f;

    [Header("현재 상태 (보기용)")]
    public float throttle;
    public int flaps;
    public bool gearDown = true;
    public float trim;

    // 착륙하거나 추락하면 다른 코드에게 알려주는 신호 (판정 문구, 성공 여부, 닿은 물체)
    public event System.Action<string, bool, GameObject> Landed;
    public static bool UseNewUI = true;
    public string Message => messageTime > 0f ? message : "";
    public float AirspeedKt => airspeed * 1.944f;
    public float AltitudeFt => AltitudeM * 3.281f;
    public float Alpha => alpha;
    public bool Grounded => grounded;
    public bool Crashed => crashed;

    Rigidbody rb;
    FlightInput input;
    bool touching, grounded, crashed;
    float airspeed, alpha, verticalSpeed, lastAirVS, airTime;
    float smoothPitch, smoothRoll;
    string message = "";
    float messageTime;
    Vector3 startPos;
    Quaternion startRot;

    // 동체 바닥 기준 높이 (m)
    float AltitudeM => transform.position.y + 0.5f * transform.localScale.y;

    void Awake()
    {
        ApplyAircraft();

        // 동체 바닥이 활주로에 닿게 높이 맞추기
        var p = transform.position;
        p.y = 0.15f - 0.5f * transform.localScale.y;
        transform.position = p;

        rb = GetComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = 0f;
        rb.angularDamping = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        var slippery = new PhysicsMaterial("NoFriction")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        foreach (var c in GetComponentsInChildren<Collider>()) c.material = slippery;

        input = new FlightInput();
        startPos = transform.position;
        startRot = transform.rotation;
    }

    // 기종 카드의 숫자를 가져오기
    void ApplyAircraft()
    {
        if (aircraft == null) return;
        var a = aircraft;
        mass = a.mass; wingArea = a.wingArea; maxThrust = a.maxThrust; approachSpeedKt = a.approachSpeedKt;
        liftBase = a.liftBase; liftPerDegree = a.liftPerDegree; stallAngle = a.stallAngle;
        dragBase = a.dragBase; inducedDrag = a.inducedDrag; maxFlaps = a.maxFlaps;
        flapLiftPerStep = a.flapLiftPerStep; flapDragPerStep = a.flapDragPerStep; gearDrag = a.gearDrag;
        pitchPower = a.pitchPower; rollPower = a.rollPower; yawPower = a.yawPower; stability = a.stability;

        // 임시 큐브 모델 크기를 실제 길이에 맞추기 (몸통 길이 6 = 1배)
        transform.localScale = Vector3.one * (a.lengthMeters / 6f);
    }

    void OnEnable() => input.Enable();
    void OnDisable() => input.Disable();

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ResetPlane();

        if (messageTime > 0f) messageTime -= Time.deltaTime;
        if (crashed) return;

        throttle = Mathf.Clamp01(throttle + input.Throttle.ReadValue<float>() * 0.5f * Time.deltaTime);
        trim = Mathf.Clamp(trim + input.Trim.ReadValue<float>() * trimSpeed * Time.deltaTime, -1f, 1f);
        if (input.FlapsDown.WasPressedThisFrame()) flaps = Mathf.Min(flaps + 1, maxFlaps);
        if (input.FlapsUp.WasPressedThisFrame()) flaps = Mathf.Max(flaps - 1, 0);
        if (input.Gear.WasPressedThisFrame()) gearDown = !gearDown;
    }

    void FixedUpdate()
    {
        grounded = touching;
        touching = false;

        Vector3 vel = rb.linearVelocity;
        Vector3 localVel = transform.InverseTransformDirection(vel);
        float speed = vel.magnitude;
        airspeed = Mathf.Max(0f, localVel.z);
        verticalSpeed = vel.y * 196.85f;

        if (!grounded) { airTime += Time.fixedDeltaTime; lastAirVS = verticalSpeed; }

        if (crashed) return;

        float airDensity = 1.225f * Mathf.Exp(-Mathf.Max(0f, AltitudeM) / 8500f);
        float q = 0.5f * airDensity * speed * speed;

        alpha = speed > 1f ? Mathf.Atan2(-localVel.y, localVel.z) * Mathf.Rad2Deg : 0f;

        float cl = liftBase + liftPerDegree * alpha;
        float clMax = liftBase + liftPerDegree * stallAngle;
        if (alpha > stallAngle) cl = Mathf.Max(0.2f, clMax - (alpha - stallAngle) * 0.08f);
        if (alpha < -stallAngle) cl = liftBase - liftPerDegree * stallAngle;
        if (Mathf.Abs(alpha) > 90f) cl = 0f;
        cl += flaps * flapLiftPerStep;

        float cd = dragBase + inducedDrag * cl * cl + flaps * flapDragPerStep + (gearDown ? gearDrag : 0f);

        if (speed > 1f)
        {
            Vector3 vdir = vel / speed;
            Vector3 liftDir = Vector3.Cross(vdir, transform.right).normalized;
            rb.AddForce(liftDir * q * wingArea * cl);
            rb.AddForce(-vdir * q * wingArea * cd);
        }

        rb.AddForce(transform.forward * throttle * maxThrust);

        // 키보드 입력을 부드럽게: 누르고 있는 시간에 따라 조금씩 커져요
        float rawPitch = input.Pitch.ReadValue<float>();
        float rawRoll = input.Roll.ReadValue<float>();
        smoothPitch = Mathf.MoveTowards(smoothPitch, rawPitch, (rawPitch == 0f ? inputReturn : inputRamp) * Time.fixedDeltaTime);
        smoothRoll = Mathf.MoveTowards(smoothRoll, rawRoll, (rawRoll == 0f ? inputReturn : inputRamp) * Time.fixedDeltaTime);
        float pitch = Mathf.Clamp(smoothPitch + trim, -1f, 1f);
        float roll = smoothRoll;
        float yaw = input.Yaw.ReadValue<float>();

        // 조종면 효과: 접근 속도의 1.4배쯤에서 100%가 되게 (기종마다 자동 계산)
        float refSpeed = approachSpeedKt / 1.944f * 1.4f;
        float control = Mathf.Clamp01(q / (0.5f * 1.225f * refSpeed * refSpeed));
        rb.AddRelativeTorque(new Vector3(-pitch * pitchPower, yaw * yawPower, -roll * rollPower) * control,
                             ForceMode.Acceleration);

        if (speed > 5f)
        {
            Vector3 axis = Vector3.Cross(transform.forward, vel / speed);
            rb.AddTorque(axis * stability * control, ForceMode.Acceleration);
        }

        if (grounded)
        {
            rb.AddForce(-transform.right * localVel.x * rb.mass * 5f);
            if (speed > 0.3f)
            {
                float mu = rollingFriction + (input.Brake.IsPressed() ? brakeFriction : 0f);
                rb.AddForce(-vel.normalized * mu * rb.mass * 9.81f);
            }
            rb.AddRelativeTorque(Vector3.up * yaw * groundSteer * Mathf.Clamp01(speed / 10f),
                                 ForceMode.Acceleration);
        }
    }

    void OnCollisionStay(Collision c) { touching = true; }

    [Header("착륙 판정 - 자세")]
    public float noseDownWarn = 2f;   // 기수가 이만큼 숙여진 채 닿으면 감점
    public float noseDownCrash = 8f;  // 이보다 숙여지면 추락
    public float bankCrash = 20f;     // 날개가 이보다 기울면 추락

    void OnCollisionEnter(Collision c)
    {
        if (crashed) return;
        if (c.gameObject.name == "Building") { Crash("건물과 충돌했어요!", c.gameObject); return; }
        if (airTime < 1f) return;
        airTime = 0f;

        float sink = -lastAirVS;
        float bank = Mathf.Abs(Mathf.DeltaAngle(0f, transform.eulerAngles.z));
        float noseUp = -Mathf.DeltaAngle(0f, transform.eulerAngles.x);

        if (!gearDown) Crash("랜딩기어를 안 내렸어요! (동체 착륙)", c.gameObject);
        else if (bank > bankCrash) Crash("날개가 땅에 닿았어요!", c.gameObject);
        else if (noseUp < -noseDownCrash) Crash("기수부터 땅에 박혔어요!", c.gameObject);
        else if (sink > crashLanding) Crash($"너무 세게 내렸어요! ({sink:0} fpm)", c.gameObject);
        else if (noseUp < -noseDownWarn) Land($"거친 착륙: 앞바퀴가 먼저 닿았어요 ({sink:0} fpm)", c.gameObject);
        else if (sink > softLanding) Land($"거친 착륙 ({sink:0} fpm)", c.gameObject);
        else if (sink > butterLanding) Land($"부드러운 착륙! ({sink:0} fpm)", c.gameObject);
        else Land($"버터 착륙! 완벽해요 ({sink:0} fpm)", c.gameObject);
    }
    void Land(string result, GameObject hit)
    {
        ShowMessage(result);
        Landed?.Invoke(result, true, hit);
    }

    void Crash(string why, GameObject hit)
    {
        crashed = true;
        throttle = 0f;
        message = "추락: " + why + "\nR 키를 누르면 다시 시작해요";
        messageTime = 9999f;
        Landed?.Invoke(why, false, hit);
    }

    void ShowMessage(string m) { message = m; messageTime = 5f; }

    public void ResetPlane()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(startPos, startRot);
        rb.position = startPos;
        rb.rotation = startRot;
        throttle = 0f; flaps = 0; gearDown = true; trim = 0f;
        smoothPitch = 0f; smoothRoll = 0f;
        crashed = false; airTime = 0f; message = ""; messageTime = 0f;
    }

    // 격납고에서 비행기를 바꿀 때 사용
    public void SetAircraft(AircraftData a)
    {
        aircraft = a;
        ApplyAircraft();
        rb.mass = mass;
        startPos.y = 0.15f - 0.5f * transform.localScale.y;
        ResetPlane();
    }
    void OnGUI() { if (UseNewUI) return; OldGUI(); }
    void OldGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 24 };
        style.normal.textColor = Color.white;
        string name = aircraft != null ? aircraft.displayName : "기본 기체";
        string s = $"기종: {name}\n" +
                   $"속도: {airspeed * 1.944f:0} kt\n" +
                   $"고도: {Mathf.Max(0f, AltitudeM) * 3.281f:0} ft\n" +
                   $"상승률: {verticalSpeed:0} fpm\n" +
                   $"스로틀: {throttle * 100f:0}%\n" +
                   $"트림: {trim * 100f:0}%\n" +
                   $"플랩: {flaps} / {maxFlaps}\n" +
                   $"랜딩기어: {(gearDown ? "내림" : "올림")}\n" +
                   $"받음각: {alpha:0.0}°";
        if (alpha > stallAngle && !grounded && !crashed) s += "\n[실속 경고!]";

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(10, 10, 320, 340), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(20, 15, 500, 400), s, style);

        if (messageTime > 0f && message != "")
        {
            var big = new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            var box = new Rect(Screen.width / 2f - 400f, 80f, 800f, 140f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(box, message, big);
        }
    }
}