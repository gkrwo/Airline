using UnityEngine;
using UnityEngine.InputSystem;

// 비행 담당: 엔진, 양력, 공기 저항, 플랩, 랜딩기어, 트림, 착륙 판정
[RequireComponent(typeof(Rigidbody))]
public class AirplaneController : MonoBehaviour
{
    [Header("기체 성능 (ATR72 비슷하게)")]
    public float mass = 20000f;
    public float wingArea = 61f;
    public float maxThrust = 45000f;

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
    public float trimSpeed = 0.15f;   // 트림이 변하는 속도 (1초에 15%)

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
    public float trim;                // -1 ~ 1

    // 착륙하거나 추락하면 다른 코드에게 알려주는 신호
    // (판정 문구, 성공 여부, 닿은 물체)
    public event System.Action<string, bool, GameObject> Landed;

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

        // 조종 입력 + 트림
        float pitch = Mathf.Clamp(input.Pitch.ReadValue<float>() + trim, -1f, 1f);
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
        else if (bank > 15f) Crash("날개가 땅에 닿았어요!", c.gameObject);
        else if (noseUp < -3f) Crash("기수부터 땅에 박혔어요!", c.gameObject);
        else if (sink > crashLanding) Crash($"너무 세게 내렸어요! ({sink:0} fpm)", c.gameObject);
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
        crashed = false; airTime = 0f; message = ""; messageTime = 0f;
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 24 };
        style.normal.textColor = Color.white;
        string s = $"속도: {airspeed * 1.944f:0} kt\n" +
                   $"고도: {Mathf.Max(0f, transform.position.y) * 3.281f:0} ft\n" +
                   $"상승률: {verticalSpeed:0} fpm\n" +
                   $"스로틀: {throttle * 100f:0}%\n" +
                   $"트림: {trim * 100f:0}%\n" +
                   $"플랩: {flaps} / {maxFlaps}\n" +
                   $"랜딩기어: {(gearDown ? "내림" : "올림")}\n" +
                   $"받음각: {alpha:0.0}°";
        if (alpha > stallAngle && !grounded && !crashed) s += "\n[실속 경고!]";

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(10, 10, 300, 305), Texture2D.whiteTexture);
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