using UnityEngine;

// 비행 담당: 엔진, 양력, 공기 저항, 플랩, 랜딩기어를 계산해요
[RequireComponent(typeof(Rigidbody))]
public class AirplaneController : MonoBehaviour
{
    [Header("기체 성능 (ATR72 비슷하게)")]
    public float mass = 20000f;       // 무게 (kg)
    public float wingArea = 61f;      // 날개 면적 (m²)
    public float maxThrust = 45000f;  // 최대 엔진 힘 (N)

    [Header("공기역학")]
    public float liftBase = 0.3f;        // 받음각 0도일 때 양력
    public float liftPerDegree = 0.1f;   // 받음각 1도당 늘어나는 양력
    public float stallAngle = 15f;       // 이 각도를 넘으면 실속
    public float dragBase = 0.05f;       // 기본 공기 저항
    public float inducedDrag = 0.04f;    // 양력이 클수록 생기는 저항
    public int maxFlaps = 3;             // 플랩 단계
    public float flapLiftPerStep = 0.2f; // 플랩 한 단계당 양력 증가
    public float flapDragPerStep = 0.01f;// 플랩 한 단계당 저항 증가
    public float gearDrag = 0.015f;      // 랜딩기어를 내렸을 때 저항

    [Header("조종")]
    public float pitchPower = 0.5f;
    public float rollPower = 1.2f;
    public float yawPower = 0.3f;
    public float stability = 1.5f;    // 기수가 진행 방향을 따라가려는 힘
    public float groundSteer = 0.6f;  // 지상에서 방향 전환

    [Header("지상")]
    public float rollingFriction = 0.02f; // 바퀴 구름 저항
    public float brakeFriction = 0.3f;    // 브레이크

    [Header("현재 상태 (보기용)")]
    public float throttle;            // 0 ~ 1
    public int flaps;
    public bool gearDown = true;

    Rigidbody rb;
    FlightInput input;
    bool touching, grounded;
    float airspeed, alpha;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = 0f;
        rb.angularDamping = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        // 동체가 땅에 끌리지 않게 마찰을 없애요 (바퀴 역할은 코드가 대신해요)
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
    }

    void OnEnable() => input.Enable();
    void OnDisable() => input.Disable();

    void Update()
    {
        // 스로틀은 누르고 있는 동안 천천히 변해요 (1초에 50%)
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

        // 높이 올라갈수록 공기가 희박해져요
        float altitude = Mathf.Max(0f, transform.position.y);
        float airDensity = 1.225f * Mathf.Exp(-altitude / 8500f);
        float q = 0.5f * airDensity * speed * speed; // 동압: 속도가 빠를수록 커져요

        // 받음각: 기수 방향과 실제 날아가는 방향의 차이
        alpha = speed > 1f ? Mathf.Atan2(-localVel.y, localVel.z) * Mathf.Rad2Deg : 0f;

        // 양력 계수
        float cl = liftBase + liftPerDegree * alpha;
        float clMax = liftBase + liftPerDegree * stallAngle;
        if (alpha > stallAngle) cl = Mathf.Max(0.2f, clMax - (alpha - stallAngle) * 0.08f); // 실속
        if (alpha < -stallAngle) cl = liftBase - liftPerDegree * stallAngle;
        if (Mathf.Abs(alpha) > 90f) cl = 0f;
        cl += flaps * flapLiftPerStep;

        // 저항 계수
        float cd = dragBase + inducedDrag * cl * cl + flaps * flapDragPerStep + (gearDown ? gearDrag : 0f);

        // 양력과 저항
        if (speed > 1f)
        {
            Vector3 vdir = vel / speed;
            Vector3 liftDir = Vector3.Cross(vdir, transform.right).normalized;
            rb.AddForce(liftDir * q * wingArea * cl);
            rb.AddForce(-vdir * q * wingArea * cd);
        }

        // 엔진
        rb.AddForce(transform.forward * throttle * maxThrust);

        // 조종: 속도가 느리면 조종이 잘 안 먹혀요
        float pitch = input.Pitch.ReadValue<float>();
        float roll = input.Roll.ReadValue<float>();
        float yaw = input.Yaw.ReadValue<float>();
        float control = Mathf.Clamp01(q / 4000f);
        rb.AddRelativeTorque(new Vector3(-pitch * pitchPower, yaw * yawPower, -roll * rollPower) * control,
                             ForceMode.Acceleration);

        // 안정성: 기수가 날아가는 방향을 따라가려는 성질
        if (speed > 5f)
        {
            Vector3 axis = Vector3.Cross(transform.forward, vel / speed);
            rb.AddTorque(axis * stability * control, ForceMode.Acceleration);
        }

        // 지상: 바퀴 역할
        if (grounded)
        {
            rb.AddForce(-transform.right * localVel.x * rb.mass * 5f); // 옆으로 미끄러지지 않게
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

    // 임시 계기판 (나중에 진짜 계기판으로 바꿀 거예요)
    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 24 };
        style.normal.textColor = Color.black;
        string s = $"속도: {airspeed * 1.944f:0} kt\n" +
                   $"고도: {Mathf.Max(0f, transform.position.y) * 3.281f:0} ft\n" +
                   $"스로틀: {throttle * 100f:0}%\n" +
                   $"플랩: {flaps} / {maxFlaps}\n" +
                   $"랜딩기어: {(gearDown ? "내림" : "올림")}\n" +
                   $"받음각: {alpha:0.0}°";
        if (alpha > stallAngle && !grounded) s += "\n[실속 경고!]";
        GUI.Label(new Rect(20, 20, 500, 400), s, style);
    }
}