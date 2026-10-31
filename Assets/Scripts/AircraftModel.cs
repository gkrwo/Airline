using System.Collections.Generic;
using UnityEngine;

// 임시 비행기 모델: 기종마다 날개 위치, 엔진 수, 꼬리 모양을 다르게 만들어서
// 이름을 안 봐도 구분되게 해요. (나중에 진짜 3D 모델로 바꿀 거예요)
// 충돌은 기존 큐브(Body, Wing...)가 계속 담당하고, 큐브는 안 보이게만 해요.
public class AircraftModel : MonoBehaviour
{
    // 기종별 모양 설정 (몸통 길이 6 기준)
    class Spec
    {
        public float width = 0.57f, height = 0.57f;                // 동체 폭, 높이
        public float span = 5.5f, chord = 0.55f, sweep = 25f, wingZ = 0.1f;
        public bool highWing;                                       // 날개가 위에 붙었는지
        public float[] jetSpan = { 0.32f };                         // 제트 엔진 위치 (날개 길이 비율)
        public float jetRadius = 0.15f;
        public bool wingProps; public float propSpan = 0.3f;        // 날개 프로펠러
        public bool noseProp; public float propDia = 0.87f;         // 기수 프로펠러
        public float finHeight = 1f; public bool tTail; public float stabSpan = 2.1f;
        public float winglet;
        public bool doubleDeck, darkMask, fixedGear;
        public Color tail = Color.gray;
    }

    static Color C(float r, float g, float b) => new Color(r, g, b);

    static Spec GetSpec(string id)
    {
        switch (id)
        {
            case "C172":
                return new Spec
                {
                    width = .72f,
                    height = .87f,
                    span = 8f,
                    chord = 1f,
                    sweep = 0f,
                    wingZ = .8f,
                    highWing = true,
                    jetSpan = new float[0],
                    noseProp = true,
                    propDia = 1.3f,
                    finHeight = .6f,
                    stabSpan = 2.4f,
                    fixedGear = true,
                    tail = C(.8f, .15f, .15f)
                };
            case "ATR72":
                return new Spec
                {
                    width = .57f,
                    height = .57f,
                    span = 6f,
                    chord = .5f,
                    sweep = 3f,
                    wingZ = .35f,
                    highWing = true,
                    jetSpan = new float[0],
                    wingProps = true,
                    propSpan = .3f,
                    propDia = .87f,
                    finHeight = .8f,
                    tTail = true,
                    stabSpan = 1.6f,
                    tail = C(.1f, .5f, .9f)
                };
            case "E190":
                return new Spec
                {
                    width = .5f,
                    height = .5f,
                    span = 4.75f,
                    chord = .53f,
                    sweep = 23f,
                    wingZ = .15f,
                    jetSpan = new[] { .33f },
                    jetRadius = .13f,
                    finHeight = 1f,
                    stabSpan = 1.9f,
                    winglet = .12f,
                    tail = C(.1f, .55f, .25f)
                };
            case "B737":
                return new Spec
                {
                    width = .57f,
                    height = .57f,
                    span = 5.45f,
                    chord = .55f,
                    sweep = 25f,
                    wingZ = .1f,
                    jetSpan = new[] { .3f },
                    jetRadius = .15f,
                    finHeight = 1.1f,
                    stabSpan = 2.2f,
                    winglet = .2f,
                    tail = C(.08f, .12f, .45f)
                };
            case "A330":
                return new Spec
                {
                    width = .53f,
                    height = .53f,
                    span = 5.7f,
                    chord = .57f,
                    sweep = 30f,
                    wingZ = 0f,
                    jetSpan = new[] { .33f },
                    jetRadius = .15f,
                    finHeight = .9f,
                    stabSpan = 2.1f,
                    winglet = .12f,
                    tail = C(.45f, .1f, .55f)
                };
            case "B777":
                return new Spec
                {
                    width = .58f,
                    height = .58f,
                    span = 5.75f,
                    chord = .66f,
                    sweep = 31.6f,
                    wingZ = 0f,
                    jetSpan = new[] { .32f },
                    jetRadius = .2f,
                    finHeight = .95f,
                    stabSpan = 2.2f,
                    winglet = 0f,
                    tail = C(0f, .5f, .55f)
                };
            case "A350":
                return new Spec
                {
                    width = .535f,
                    height = .535f,
                    span = 5.8f,
                    chord = .61f,
                    sweep = 32f,
                    wingZ = 0f,
                    jetSpan = new[] { .33f },
                    jetRadius = .17f,
                    finHeight = .95f,
                    stabSpan = 2.1f,
                    winglet = .22f,
                    darkMask = true,
                    tail = C(.15f, .17f, .2f)
                };
            case "A380":
                return new Spec
                {
                    width = .59f,
                    height = .69f,
                    span = 6.6f,
                    chord = .87f,
                    sweep = 33.5f,
                    wingZ = -.1f,
                    jetSpan = new[] { .3f, .6f },
                    jetRadius = .14f,
                    finHeight = 1.05f,
                    stabSpan = 2.5f,
                    winglet = .1f,
                    doubleDeck = true,
                    tail = C(.65f, .08f, .1f)
                };
            default: return new Spec();
        }
    }

    AirplaneController plane;
    AircraftData builtFor;
    bool built, fixedGear;
    Transform root, gear;
    readonly List<Transform> propHubs = new List<Transform>();
    Material baseMat;
    readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

    void Start() { plane = GetComponent<AirplaneController>(); }

    void Update()
    {
        if (plane == null) return;
        if (!built || plane.aircraft != builtFor) Build(plane.aircraft); // 기종이 바뀌면 다시 만들기

        if (gear != null) gear.gameObject.SetActive(plane.gearDown || fixedGear);
        float spin = (600f + 2000f * plane.throttle) * Time.deltaTime;
        foreach (var h in propHubs) h.Rotate(0f, 0f, spin, Space.Self);
    }

    void Build(AircraftData a)
    {
        built = true;
        builtFor = a;
        var s = GetSpec(a != null ? a.name : "");
        fixedGear = s.fixedGear;

        // 기존 큐브는 숨기기 (충돌은 그대로 유지)
        foreach (var n in new[] { "Body", "Wing", "TailWing", "TailFin" })
        {
            var t = transform.Find(n);
            if (t == null) continue;
            var r = t.GetComponent<MeshRenderer>();
            if (r == null) continue;
            if (baseMat == null) baseMat = r.sharedMaterial;
            r.enabled = false;
        }

        if (root != null) Destroy(root.gameObject);
        propHubs.Clear();
        root = new GameObject("Model").transform;
        root.SetParent(transform, false);
        gear = new GameObject("Gear").transform;
        gear.SetParent(root, false);

        Material white = Mat(C(.95f, .95f, .97f)), grey = Mat(C(.72f, .74f, .77f)),
                 dark = Mat(C(.06f, .07f, .1f)), metal = Mat(C(.45f, .47f, .5f)), tail = Mat(s.tail);

        const float L = 6f, cy = 1f;
        float w = s.width, h = s.height;
        float noseLen = 0.13f * L, tailLen = 0.22f * L;
        float front = L / 2f - noseLen, back = -L / 2f + tailLen;

        // 동체: 원통 + 둥근 기수 + 가늘어지는 꼬리
        Part(PrimitiveType.Cylinder, "Fuselage", new Vector3(0, cy, (front + back) / 2f), Quaternion.Euler(90, 0, 0),
             new Vector3(w, (front - back) / 2f, h), white);
        Part(PrimitiveType.Sphere, "Nose", new Vector3(0, cy, front), Quaternion.identity, new Vector3(w, h, 2f * noseLen), white);
        Part(PrimitiveType.Sphere, "TailCone", new Vector3(0, cy + h * 0.07f, back), Quaternion.identity,
             new Vector3(w * 0.95f, h * 0.85f, 2f * tailLen), white);

        // 조종석 창문
        if (s.darkMask)
            Part(PrimitiveType.Sphere, "Cockpit", new Vector3(0, cy + h * 0.25f, front + noseLen * 0.35f), Quaternion.identity,
                 new Vector3(w * 0.9f, h * 0.5f, noseLen * 1.1f), dark);
        else
            Part(PrimitiveType.Sphere, "Cockpit", new Vector3(0, cy + h * 0.28f, front + noseLen * 0.35f), Quaternion.identity,
                 new Vector3(w * 0.8f, h * 0.45f, noseLen * 0.9f), dark);

        // 객실 창문 줄 (A380은 2층이라 두 줄)
        if (s.doubleDeck)
        {
            Stripe(-0.08f, back + 0.1f, front - 0.05f, w, h, cy, dark);
            Stripe(0.28f, back + 0.3f, front - 0.1f, w, h, cy, dark);
        }
        else Stripe(0.1f, back + 0.1f, front - 0.05f, w, h, cy, dark);

        // 주날개
        float wy = s.highWing ? cy + h * 0.45f : cy - h * 0.25f;
        float dihedral = s.highWing ? 1f : 5f;
        var wingRoot = new Vector3(0, wy, s.wingZ);
        WingPair("Wing", wingRoot, s.span, s.chord, 0.07f, s.sweep, dihedral, grey);

        // 윙렛
        if (s.winglet > 0f)
            foreach (bool right in new[] { true, false })
            {
                Vector3 tip = wingRoot + WingDir(s.sweep, dihedral, right) * (s.span / 2f);
                Part(PrimitiveType.Cube, "Winglet", tip + Vector3.up * (s.winglet / 2f),
                     Quaternion.Euler(0, right ? s.sweep : -s.sweep, right ? -10f : 10f),
                     new Vector3(0.03f, s.winglet, s.chord * 0.5f), tail);
            }

        // 제트 엔진
        foreach (float f in s.jetSpan)
            foreach (bool right in new[] { true, false })
            {
                Vector3 p = wingRoot + WingDir(s.sweep, dihedral, right) * (f * s.span / 2f);
                float r = s.jetRadius, len = r * 5f;
                Vector3 c = p + new Vector3(0, -r * 0.7f, s.chord * 0.45f);
                Part(PrimitiveType.Cylinder, "Engine", c, Quaternion.Euler(90, 0, 0), new Vector3(2f * r, len / 2f, 2f * r), metal);
                Part(PrimitiveType.Cylinder, "Intake", c + new Vector3(0, 0, len / 2f + 0.005f), Quaternion.Euler(90, 0, 0),
                     new Vector3(2f * r * 0.85f, 0.01f, 2f * r * 0.85f), dark);
            }

        // 프로펠러
        if (s.wingProps)
            foreach (bool right in new[] { true, false })
            {
                Vector3 p = wingRoot + WingDir(s.sweep, dihedral, right) * (s.propSpan * s.span / 2f);
                float nl = 0.75f, nr = 0.07f;
                Vector3 c = p + new Vector3(0, -0.04f, s.chord * 0.2f);
                Part(PrimitiveType.Cylinder, "Nacelle", c, Quaternion.Euler(90, 0, 0), new Vector3(2f * nr, nl / 2f, 2.4f * nr), white);
                Propeller(c + new Vector3(0, 0, nl / 2f + 0.02f), s.propDia, dark, white);
            }
        if (s.noseProp) Propeller(new Vector3(0, cy, L / 2f + 0.03f), s.propDia, dark, white);

        // 꼬리날개
        float topY = cy + h * 0.45f;
        float finRootZ = back - tailLen * 0.3f;
        bool small = s.wingProps || s.noseProp;
        float finSweep = small ? 25f : 38f;
        float tilt = Mathf.Sin(finSweep * Mathf.Deg2Rad);
        Part(PrimitiveType.Cube, "Fin", new Vector3(0, topY + s.finHeight * 0.45f, finRootZ - tilt * s.finHeight * 0.45f),
             Quaternion.Euler(-finSweep, 0, 0), new Vector3(0.05f, s.finHeight, s.finHeight * 0.9f), tail);

        Vector3 stabRoot = s.tTail
            ? new Vector3(0, topY + s.finHeight * 0.92f, finRootZ - tilt * s.finHeight * 0.92f)
            : new Vector3(0, cy + h * 0.1f, back - tailLen * 0.35f);
        WingPair("Stab", stabRoot, s.stabSpan, s.finHeight * 0.45f, 0.04f, small ? 5f : 32f, s.tTail ? 0f : 4f, s.tTail ? tail : grey);

        // 랜딩기어 (충돌 상자 바닥 = 땅 높이 0.5)
        float groundY = 0.5f, wr = 0.07f, bottom = cy - h * 0.5f;
        if (s.highWing)
        {
            float mx = s.noseProp ? 0.55f : w * 0.5f + 0.02f;
            float mz = s.wingZ - (s.noseProp ? 0.35f : 0.15f);
            Leg(mx, mz, bottom + 0.05f);
            Leg(-mx, mz, bottom + 0.05f);
        }
        else
        {
            float mx = w * 0.55f + 0.1f;
            float mz = s.wingZ - mx * Mathf.Tan(s.sweep * Mathf.Deg2Rad) - s.chord * 0.1f;
            Leg(mx, mz, wy - 0.03f);
            Leg(-mx, mz, wy - 0.03f);
        }
        Leg(0f, s.noseProp ? L / 2f - 0.6f : front - 0.15f, bottom + 0.05f);

        void Leg(float x, float z, float top)
        {
            float len = Mathf.Max(0.02f, top - (groundY + wr));
            Part(PrimitiveType.Cylinder, "Leg", new Vector3(x, groundY + wr + len / 2f, z), Quaternion.identity,
                 new Vector3(0.035f, len / 2f, 0.035f), metal, gear);
            Part(PrimitiveType.Cylinder, "Wheel", new Vector3(x, groundY + wr, z), Quaternion.Euler(0, 0, 90),
                 new Vector3(2f * wr, 0.03f, 2f * wr), dark, gear);
        }
    }

    // ---------- 모양 만들기 도우미 ----------

    static Vector3 WingDir(float sweep, float dihedral, bool right) =>
        right ? Quaternion.Euler(0, sweep, dihedral) * Vector3.right
              : Quaternion.Euler(0, -sweep, -dihedral) * Vector3.left;

    void WingPair(string name, Vector3 rootPos, float span, float chord, float thick, float sweep, float dihedral, Material m)
    {
        foreach (bool right in new[] { true, false })
        {
            var rot = right ? Quaternion.Euler(0, sweep, dihedral) : Quaternion.Euler(0, -sweep, -dihedral);
            Part(PrimitiveType.Cube, name, rootPos + WingDir(sweep, dihedral, right) * (span / 4f), rot,
                 new Vector3(span / 2f, thick, chord), m);
        }
    }

    void Stripe(float off, float z0, float z1, float w, float h, float cy, Material m)
    {
        float half = 0.5f * w * Mathf.Sqrt(Mathf.Max(0f, 1f - 4f * off * off)) + 0.012f;
        Part(PrimitiveType.Cube, "Windows", new Vector3(0, cy + off * h, (z0 + z1) / 2f), Quaternion.identity,
             new Vector3(half * 2f, h * 0.06f, z1 - z0), m);
    }

    void Propeller(Vector3 pos, float dia, Material blade, Material spinner)
    {
        var hub = new GameObject("PropHub").transform;
        hub.SetParent(root, false);
        hub.localPosition = pos;
        propHubs.Add(hub);
        for (int i = 0; i < 2; i++)
            Part(PrimitiveType.Cube, "Blade", Vector3.zero, Quaternion.Euler(0, 0, i * 90f),
                 new Vector3(dia, dia * 0.06f, 0.02f), blade, hub);
        Part(PrimitiveType.Sphere, "Spinner", Vector3.zero, Quaternion.identity, Vector3.one * dia * 0.15f, spinner, hub);
    }

    GameObject Part(PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material m, Transform parent = null)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        DestroyImmediate(g.GetComponent<Collider>()); // 모양만, 충돌은 없음
        g.transform.SetParent(parent != null ? parent : root, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    Material Mat(Color c)
    {
        if (mats.TryGetValue(c, out var m)) return m;
        m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = c;
        mats[c] = m;
        return m;
    }
}