using UnityEngine;
using UnityEngine.InputSystem;

public static class PadHelper
{
    // 0 = Blue (1P), 1 = Red (2P)
    private static readonly Gamepad[] cachedPads = new Gamepad[2];

    /// <summary>
    /// playerIndex: 0 = Blue (1P), 1 = Red (2P)
    /// </summary>
    public static Gamepad GetGamepad(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex > 1) return null;

        // 1. 이미 입력이 감지되어 매칭된 실제 패드가 연결 중이면 최우선 반환
        if (cachedPads[playerIndex] != null && cachedPads[playerIndex].added)
        {
            return cachedPads[playerIndex];
        }

        // 2. 아직 입력 전이라면 Global_Master의 실제 조이스틱 번호(1~8) 기반 매칭 시도
        int joyNum = playerIndex + 1;
        if (Global_Master.Instance != null)
        {
            int realJoy = Global_Master.Instance.GetRealJoystickNumber(playerIndex);
            if (realJoy != -1) joyNum = realJoy;
        }

        int targetIndex = joyNum - 1;
        if (targetIndex >= 0 && targetIndex < Gamepad.all.Count)
        {
            return Gamepad.all[targetIndex];
        }

        // 3. 유령 장치로 인해 인덱스가 밀렸을 경우 범위를 벗어나지 않게 보정
        if (playerIndex < Gamepad.all.Count)
        {
            return Gamepad.all[playerIndex];
        }

        return null;
    }

    /// <summary>
    /// 플레이어가 입력(스틱/버튼/트리거)을 줄 때 호출하면 해당 패드를 플레이어에게 영구 고정
    /// </summary>
    public static void UpdateActivePad(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex > 1) return;
        int otherIndex = 1 - playerIndex;

        foreach (Gamepad pad in Gamepad.all)
        {
            if (pad == null || !pad.added) continue;
            // 상대 플레이어에게 이미 배정된 패드는 건너뜀
            if (cachedPads[otherIndex] == pad) continue;

            // 스틱 기울임, RT 트리거, 또는 페이스 버튼(A/B/X/Y) 입력이 감지되면 이 플레이어 패드로 확정
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                pad.rightTrigger.ReadValue() > 0.25f ||
                pad.buttonSouth.isPressed || pad.buttonEast.isPressed ||
                pad.buttonWest.isPressed || pad.buttonNorth.isPressed)
            {
                cachedPads[playerIndex] = pad;
                break;
            }
        }
    }

    // 게임 재시작이나 패드 재연결 시 캐시 초기화가 필요할 때 호출
    public static void ClearCache()
    {
        cachedPads[0] = null;
        cachedPads[1] = null;
    }
}