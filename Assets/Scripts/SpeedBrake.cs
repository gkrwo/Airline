using UnityEngine;
using UnityEngine.InputSystem;

// 스피드브레이크(스포일러): X 키로 펴고 접기
// 공중: 저항을 늘려 속도를 줄이고, 양력을 조금 줄여 더 빨리 내려가게
// 지상: 양력을 거의 없애서 비행기를 땅에 붙이고, 멈추는 걸 도와줘요
[RequireComponent(typeof(AirplaneController))]
public class SpeedBrake : MonoBehaviour
{
    public float dragCoef = 0.06f;     // 펼쳤을 때 늘어나는 저항
    public float airLiftLoss = 0.1f;   // 공중에서 줄어드는 양력 (무게 대비 비율)
    public bool deployed;

    AirplaneController plane;
    Rigidbody rb;
    InputAction toggle;

    void Awake()
    {
        plane = GetComponent<AirplaneController>();
        rb = GetComponent<Rigidbody>();
        toggle = new InputAction("SpeedBrake", InputActionType.Button, "<Keyboard>/x");
        toggle.AddBinding("<Gamepad>/leftStickPress");
    }

    void OnEnable() => toggle.Enable();
    void OnDisable() => toggle.Disable();

    void Update()
    {
        if (toggle.WasPressedThisFrame()) deployed = !deployed;

        // 다시 시작하면 자동으로 접기
        var kb = Keyboard.current;
        if (kb != null && (kb.rKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame)) deployed = false;
    }

    void FixedUpdate()
    {
        if (!deployed) return;
        Vector3 vel = rb.linearVelocity;
        float speed = vel.magnitude;
        if (speed < 1f) return;

        float altitude = transform.position.y + 0.5f * transform.localScale.y;
        bool onGround = altitude < 1.5f;
        float airDensity = 1.225f * Mathf.Exp(-Mathf.Max(0f, altitude) / 8500f);
        float q = 0.5f * airDensity * speed * speed;
        float weight = rb.mass * 9.81f;

        // 저항 늘리기
        rb.AddForce(-vel / speed * q * plane.wingArea * dragCoef);

        // 양력 줄이기 (지상에서는 거의 다 없애기)
        float liftLoss = onGround ? Mathf.Min(q * plane.wingArea, weight) * 0.8f : weight * airLiftLoss;
        rb.AddForce(-transform.up * liftLoss);
    }

    void OnGUI() { if (AirplaneController.UseNewUI) return; OldGUI(); }
    void OldGUI()
    {
        if (!deployed) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
        style.normal.textColor = new Color(1f, 0.8f, 0.2f);
        GUI.Label(new Rect(20f, 360f, 400f, 40f), "스피드브레이크: 펼침", style);
    }
}