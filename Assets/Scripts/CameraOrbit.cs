using UnityEngine;
using UnityEngine.InputSystem;

// 시야 조절: 비행기 주위를 돌면서 보기, 확대/축소
// (나중에 폰에서는 화면 드래그와 두 손가락 확대로 바꿀 거예요)
public class CameraOrbit : MonoBehaviour
{
    public float defaultYaw = 0f;        // 기본 좌우 각도 (0 = 비행기 바로 뒤)
    public float defaultPitch = 12f;     // 기본 위아래 각도
    public float defaultDistance = 12f;  // 기본 거리 (비행기 크기 기준)
    public float minDistance = 3f;
    public float maxDistance = 40f;
    public float mouseSpeed = 0.2f;      // 마우스 회전 감도
    public float keySpeed = 90f;         // 방향키 회전 속도 (초당 각도)

    float yaw, pitch, distance;

    void Start() { ResetView(); }

    void ResetView()
    {
        yaw = defaultYaw;
        pitch = defaultPitch;
        distance = defaultDistance;
    }

    void LateUpdate()
    {
        var mouse = Mouse.current;
        var kb = Keyboard.current;

        // 마우스 오른쪽 버튼 + 끌기: 돌려보기
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 d = mouse.delta.ReadValue();
            yaw += d.x * mouseSpeed;
            pitch -= d.y * mouseSpeed;
        }

        // 마우스 휠: 확대 / 축소
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f) distance *= 1f - Mathf.Sign(scroll) * 0.1f;
        }

        // 방향키: 돌려보기, C: 원래 시야
        if (kb != null)
        {
            if (kb.leftArrowKey.isPressed) yaw -= keySpeed * Time.unscaledDeltaTime;
            if (kb.rightArrowKey.isPressed) yaw += keySpeed * Time.unscaledDeltaTime;
            if (kb.upArrowKey.isPressed) pitch += keySpeed * Time.unscaledDeltaTime;
            if (kb.downArrowKey.isPressed) pitch -= keySpeed * Time.unscaledDeltaTime;
            if (kb.cKey.wasPressedThisFrame) ResetView();
        }

        pitch = Mathf.Clamp(pitch, -30f, 80f);
        distance = Mathf.Clamp(distance, minDistance, maxDistance);

        // 비행기 기준으로 카메라 위치 계산 (카메라는 Airplane의 자식이라 비행기를 따라다녀요)
        Vector3 target = new Vector3(0f, 1.5f, 0f);
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.localPosition = target + rot * new Vector3(0f, 0f, -distance);
        transform.localRotation = Quaternion.LookRotation(target - transform.localPosition, Vector3.up);
    }
}