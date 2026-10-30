using UnityEngine.InputSystem;

// 조작 담당: 키보드, 게임패드 입력을 "동작"으로 바꿔주는 역할
// 나중에 폰 터치 조작도 여기에 연결할 거예요
public class FlightInput
{
    public InputAction Pitch, Roll, Yaw, Throttle, Trim;
    public InputAction FlapsDown, FlapsUp, Gear, Brake;

    public FlightInput()
    {
        // 기수: S = 올리기(+), W = 내리기(-)
        Pitch = new InputAction("Pitch", InputActionType.Value);
        Pitch.AddCompositeBinding("1DAxis")
             .With("Negative", "<Keyboard>/w")
             .With("Positive", "<Keyboard>/s");
        Pitch.AddBinding("<Gamepad>/leftStick/y").WithProcessor("invert");

        // 기울기: A = 왼쪽(-), D = 오른쪽(+)
        Roll = new InputAction("Roll", InputActionType.Value);
        Roll.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/a")
            .With("Positive", "<Keyboard>/d");
        Roll.AddBinding("<Gamepad>/leftStick/x");

        // 방향 틀기(러더): Q = 왼쪽(-), E = 오른쪽(+)
        Yaw = new InputAction("Yaw", InputActionType.Value);
        Yaw.AddCompositeBinding("1DAxis")
           .With("Negative", "<Keyboard>/q")
           .With("Positive", "<Keyboard>/e");
        Yaw.AddCompositeBinding("1DAxis")
           .With("Negative", "<Gamepad>/leftShoulder")
           .With("Positive", "<Gamepad>/rightShoulder");

        // 스로틀: Shift = 올리기(+), Ctrl = 내리기(-)
        Throttle = new InputAction("Throttle", InputActionType.Value);
        Throttle.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftCtrl")
                .With("Positive", "<Keyboard>/leftShift");
        Throttle.AddBinding("<Gamepad>/rightStick/y");

        // 트림: T = 기수 올림 쪽(+), Y = 기수 내림 쪽(-)
        Trim = new InputAction("Trim", InputActionType.Value);
        Trim.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/y")
            .With("Positive", "<Keyboard>/t");
        Trim.AddCompositeBinding("1DAxis")
            .With("Negative", "<Gamepad>/dpad/left")
            .With("Positive", "<Gamepad>/dpad/right");

        // 버튼들
        FlapsDown = new InputAction("FlapsDown", InputActionType.Button, "<Keyboard>/f");
        FlapsDown.AddBinding("<Gamepad>/dpad/down");
        FlapsUp = new InputAction("FlapsUp", InputActionType.Button, "<Keyboard>/v");
        FlapsUp.AddBinding("<Gamepad>/dpad/up");
        Gear = new InputAction("Gear", InputActionType.Button, "<Keyboard>/g");
        Gear.AddBinding("<Gamepad>/buttonNorth");
        Brake = new InputAction("Brake", InputActionType.Button, "<Keyboard>/b");
        Brake.AddBinding("<Gamepad>/buttonSouth");
    }

    InputAction[] All => new[] { Pitch, Roll, Yaw, Throttle, Trim, FlapsDown, FlapsUp, Gear, Brake };

    public void Enable() { foreach (var a in All) a.Enable(); }
    public void Disable() { foreach (var a in All) a.Disable(); }
}