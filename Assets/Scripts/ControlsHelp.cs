using UnityEngine;
using UnityEngine.InputSystem;

// 개발용 조작법 안내 (출시할 때 이 파일만 지우면 돼요)
// H 키로 켜고 끌 수 있어요
public class ControlsHelp : MonoBehaviour
{
    public bool show = true;
    void Start() { if (Application.isMobilePlatform) show = false; }
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) show = !show;
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 20 };
        style.normal.textColor = Color.white;

        float w = 420f, h = show ? 500f : 40f;
        var box = new Rect(Screen.width - w - 10f, 10f, w, h);

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        GUI.color = Color.white;

        string s = show
            ? "[조작법]  (H: 숨기기)\n" +
              "S / W : 기수 올리기 / 내리기\n" +
              "A / D : 왼쪽 / 오른쪽 기울기\n" +
              "Q / E : 왼쪽 / 오른쪽 방향\n" +
              "Shift / Ctrl : 스로틀 올리기 / 내리기\n" +
              "F / V : 플랩 펴기 / 접기\n" +
              "G : 랜딩기어 올리기 / 내리기\n" +
              "T / Y : 트림 기수 올림 / 내림\n" +
              "B : 브레이크 (지상에서)\n" +
              "X : 스피드브레이크 펴기 / 접기\n" +
              "P : 오토파일럿,  O : 오토스로틀\n" +
              "M : 노선 선택,  Tab : 격납고\n" +
              "R : 처음부터 다시 (비행 중이면 포기)\n" +
              "L : 착륙 연습 (제주 접근)\n" +
              "우클릭 끌기 / 방향키 : 시야 돌리기\n" +
              "휠 : 확대 축소,  C : 시야 초기화"
            : "H: 조작법 보기";

        GUI.Label(new Rect(box.x + 10f, box.y + 5f, w - 20f, h), s, style);
    }
}