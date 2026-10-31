using System.Collections.Generic;
using UnityEngine;

// 재질 도우미: 폰에서도 분홍색이 안 되는 재질을 만들어줘요
// 같은 색은 하나를 같이 써서 가볍게 해요
public static class Mats
{
    static Shader lit;
    static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

    public static Material Lit(Color c)
    {
        if (cache.TryGetValue(c, out var m) && m != null) return m;
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(lit) { color = c };
        cache[c] = m;
        return m;
    }
}