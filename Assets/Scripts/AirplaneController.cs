using UnityEngine;
using UnityEngine.InputSystem;

// 비행 담당: 엔진, 양력, 공기 저항, 플랩, 랜딩기어, 착륙 판정
[RequireComponent(typeof(Rigidbody))]
public class AirplaneController : MonoBehaviour
{
    [Header("기체 성능 (ATR72 비슷하게)")]
    public float mass = 20000f;       // 무게 (kg)
    public float wingArea = 61f;      // 날개 면적 (m²)
    public float maxThrust = 45000f;  // 최대 엔진 힘 (N)

    [Header("공기역학")]
    public float liftBase = 0.3f;
    public float liftPerDegree = 0.1f;
    public float stallAngle = 15f;
    public float dragBase = 0.05f;
    public float inducedDrag = 0.04f;
    public int maxFlaps = 3;
    public float flapLiftPerStep = 0.2f;
    public float flapDragPerStep = 0.01f;
    public float gearDrag = 0.015f;

    [Header("조종")]
    public float pitchPower = 0.5f;
    public float rollPower = 1.2f;
    public float yawPower = 0.3f;
    public float stability = 1.5f;
    public float groundSteer = 0.6f;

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

    Rigidbody rb;
    FlightInput input;
    bool touching, grounded, crashed;
    float airspeed, alpha, verticalSpeed, lastAirVS, airTime;
    string message = "";
    float messageTime;
    Vector3 startPos;
    Quaternion startRot;

    void Awake()
    {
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

    void OnEnable() => input.Enable();
    void OnDisable() => input.Disable();

    void Update()
    {
        // R 키: 처음 위치에서 다시 시작 (개발용 임시 기능)
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ResetPlane();

        if (messageTime > 0f) messageTime -= Time.deltaTime;
        if (crashed) return;

        throttle = Mathf.Clamp01(throttle + input.Throttle.ReadValue<float>() * 0.5f * Time.deltaTime);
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
        verticalSpeed = vel.y * 196.85f; // m/s → fpm

        // 공중에 있는 시간과 마지막 하강률 기록 (착륙 판정용)
        if (!grounded) { airTime += Time.fixedDeltaTime; lastAirVS = verticalSpeed; }

        if (crashed) return; // 추락하면 조종 불가

        float altitude = Mathf.Max(0f, transform.position.y);
        float airDensity = 1.225f * Mathf.Exp(-altitude / 8500f);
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

        float pitch = input.Pitch.ReadValue<float>();
        float roll = input.Roll.ReadValue<float>();
        float yaw = input.Yaw.ReadValue<float>();
        float control = Mathf.Clamp01(q / 4000f);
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

    // 무언가에 처음 닿는 순간: 착륙 판정
    void OnCollisionEnter(Collision c)
    {
        if (crashed) return;
        if (c.gameObject.name == "Building") { Crash("건물과 충돌했어요!"); return; }
        if (airTime < 1f) return; // 잠깐 튄 건 무시
        airTime = 0f;

        float sink = -lastAirVS; // 내려오던 속도 (양수)
        float bank = Mathf.Abs(Mathf.DeltaAngle(0f, transform.eulerAngles.z));
        float noseUp = -Mathf.DeltaAngle(0f, transform.eulerAngles.x);

        if (!gearDown) Crash("랜딩기어를 안 내렸어요! (동체 착륙)");
        else if (bank > 15f) Crash("날개가 땅에 닿았어요!");
        else if (noseUp < -3f) Crash("기수부터 땅에 박혔어요!");
        else if (sink > crashLanding) Crash($"너무 세게 내렸어요! ({sink:0} fpm)");
        else if (sink > softLanding) ShowMessage($"거친 착륙 ({sink:0} fpm)");
        else if (sink > butterLanding) ShowMessage($"부드러운 착륙! ({sink:0} fpm)");
        else ShowMessage($"버터 착륙! 완벽해요 ({sink:0} fpm)");
    }

    void Crash(string why)
    {
        crashed = true;
        throttle = 0f;
        message = "추락: " + why + "\nR 키를 누르면 다시 시작해요";
        messageTime = 9999f;
    }

    void ShowMessage(string m) { message = m; messageTime = 5f; }

    void ResetPlane()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(startPos, startRot);
        rb.position = startPos;
        rb.rotation = startRot;
        throttle = 0f; flaps = 0; gearDown = true;
        crashed = false; airTime = 0f; message = ""; messageTime = 0f;
    }

    // 임시 계기판
    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 24 };
        style.normal.textColor = Color.white;
        string s = $"속도: {airspeed * 1.944f:0} kt\n" +
                   $"고도: {Mathf.Max(0f, transform.position.y) * 3.281f:0} ft\n" +
                   $"상승률: {verticalSpeed:0} fpm\n" +
                   $"스로틀: {throttle * 100f:0}%\n" +
                   $"플랩: {flaps} / {maxFlaps}\n" +
                   $"랜딩기어: {(gearDown ? "내림" : "올림")}\n" +
                   $"받음각: {alpha:0.0}°";
        if (alpha > stallAngle && !grounded && !crashed) s += "\n[실속 경고!]";

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(10, 10, 300, 270), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(20, 15, 500, 400), s, style);

        // 가운데 큰 메시지 (착륙 판정, 추락)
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