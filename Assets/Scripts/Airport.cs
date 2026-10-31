using System.Collections.Generic;
using UnityEngine;

public class Airport : MonoBehaviour
{
    public string code = "AAA";
    public string airportName = "공항";

    // 지금 장면에 있는 공항(활주로) 목록 - 지도에서 써요
    public static readonly List<Airport> All = new List<Airport>();
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }
}