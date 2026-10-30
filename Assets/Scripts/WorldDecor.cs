using UnityEngine;

// 임시 배경: 땅에 격자 무늬를 그리고 건물 블록을 흩어 놓아서 속도감을 줘요
public class WorldDecor : MonoBehaviour
{
    public int buildingCount = 400;       // 건물 개수
    public float areaSize = 2400f;        // 건물을 흩어 놓을 범위
    public float runwayClearWidth = 150f; // 활주로 주변은 비워두기

    void Start()
    {
        // 1) 격자 무늬 만들기 (잔디 느낌)
        int size = 64;
        var tex = new Texture2D(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool line = x < 2 || y < 2;
                tex.SetPixel(x, y, line ? new Color(0.35f, 0.42f, 0.32f)
                                        : new Color(0.45f, 0.55f, 0.40f));
            }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();

        var rend = GetComponent<Renderer>();
        rend.material.mainTexture = tex;
        float tiles = transform.localScale.x * 10f / 50f; // 땅 크기에 맞춰 칸 하나 = 50m
        rend.material.mainTextureScale = new Vector2(tiles, tiles);

        // 2) 건물 블록 흩어 놓기
        var parent = new GameObject("Buildings").transform;
        var rnd = new System.Random(12345); // 매번 같은 배치가 나오게
        for (int i = 0; i < buildingCount; i++)
        {
            float x = (float)(rnd.NextDouble() * 2 - 1) * areaSize;
            float z = (float)(rnd.NextDouble() * 2 - 1) * areaSize;
            if (Mathf.Abs(x) < runwayClearWidth && z > -300f && z < 3100f) continue; // 활주로 위는 비우기

            float w = 10f + (float)rnd.NextDouble() * 30f;
            float h = 8f + (float)rnd.NextDouble() * 60f;
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Building";
            b.transform.SetParent(parent);
            b.transform.position = new Vector3(x, h / 2f, z);
            b.transform.localScale = new Vector3(w, h, w);
            float g = 0.5f + (float)rnd.NextDouble() * 0.4f;
            b.GetComponent<Renderer>().material.color = new Color(g, g, g * 1.05f);
        }
    }
}