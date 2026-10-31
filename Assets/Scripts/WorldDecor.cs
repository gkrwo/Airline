using UnityEngine;
using System.Collections.Generic;

// 임시 배경: 땅에 격자 무늬를 그리고 건물 블록을 흩어 놓아서 속도감을 줘요
public class WorldDecor : MonoBehaviour
{
    public int buildingCount = 1500;      // 건물 개수
    public float areaSize = 9000f;        // 건물을 흩어 놓을 범위
    public float gridCellSize = 50f;      // 격자 한 칸 크기 (m)
    public float clearSide = 300f;        // 활주로 옆으로 비워둘 거리 (m)
    public float clearEnd = 1500f;        // 활주로 앞뒤로 비워둘 거리 (m)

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
        float tiles = transform.localScale.x * 10f / gridCellSize;
        rend.material.mainTextureScale = new Vector2(tiles, tiles);

        // 2) 공항 주변은 비워두기
        var clearZones = new List<Bounds>();
        foreach (var a in FindObjectsByType<Airport>(FindObjectsSortMode.None))
        {
            var r = a.GetComponent<Renderer>();
            if (r == null) continue;
            var zone = r.bounds;
            zone.Expand(new Vector3(clearSide * 2f, 1000f, clearEnd * 2f));
            clearZones.Add(zone);
        }

        // 3) 건물 블록 흩어 놓기
        var parent = new GameObject("Buildings").transform;
        var rnd = new System.Random(12345);
        for (int i = 0; i < buildingCount; i++)
        {
            float x = (float)(rnd.NextDouble() * 2 - 1) * areaSize;
            float z = (float)(rnd.NextDouble() * 2 - 1) * areaSize;

            bool blocked = false;
            foreach (var zone in clearZones)
                if (zone.Contains(new Vector3(x, 0f, z))) { blocked = true; break; }
            if (blocked) continue;

            float w = 10f + (float)rnd.NextDouble() * 30f;
            float h = 8f + (float)rnd.NextDouble() * 60f;
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Building";
            b.transform.SetParent(parent);
            b.transform.position = new Vector3(x, h / 2f, z);
            b.transform.localScale = new Vector3(w, h, w);
            float g = 0.5f + (float)rnd.NextDouble() * 0.4f;
            g = Mathf.Round(g * 10f) / 10f; // 색을 몇 단계로 묶어서 재질을 같이 쓰기
            b.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(g, g, g * 1.05f));
        }
    }
}