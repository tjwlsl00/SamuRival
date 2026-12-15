using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

// Left/Right/ItemToggle = 축(스틱, RT), Item* = 페이스 버튼(Y X A B)
public enum PadButton { Left, Right, ItemToggle, ItemUp, ItemLeft, ItemDown, ItemRight }

public class Player : MonoBehaviour
{
    public enum TeamSide { Red, Blue }
    public TeamSide teamSide;

    public enum PlayerDirection
    {
        Attack,
        Defense
    }
    public PlayerDirection currentPlayerDirection;

    // 입력 키 참조 
    private KeyCode leftKey;
    private KeyCode rightKey;
    private int teamIndex;

    [Header("변수 참조")]
    public int sideAngle;

    // 혼자 하기(AI 대전): 이 플레이어를 AI가 조작하는지
    [HideInInspector] public bool isAI = false;

    [Header("컨트롤러 설정")]
    [SerializeField] float stickThreshold = 0.5f;
    [SerializeField] float triggerThreshold = 0.5f;
    // RT를 눌렀을 때 값이 +면 1, -면 -1, 모르면 0(양방향 반응)
    [SerializeField] int triggerSign = 0;

    [Header("컨트롤러 진동")]
    // -1이면 자동: Joystick N번 -> Gamepad.all[N-1]
    [SerializeField] int gamepadIndex = -1;
    [SerializeField, Range(0f, 1f)] float rumbleLow = 0.6f;   // 저주파(묵직한 모터)
    [SerializeField, Range(0f, 1f)] float rumbleHigh = 0.3f;  // 고주파(가벼운 모터)
    [SerializeField] float rumbleDuration = 0.3f;
    [SerializeField, Range(0f, 1f)] float stunRumbleLow = 0.4f;
    [SerializeField, Range(0f, 1f)] float stunRumbleHigh = 0.4f;
    [SerializeField] float stunRumbleDuration = 1.5f; // 기절 애니메이션 길이와 동일
    private Coroutine rumbleRoutine;

    [Header("카메라 반투명 - 디더링 (내 턴 카메라일 때)")]
    // DitherFadeLit 셰이더 파일을 연결 (비워 두면 이름으로 찾지만 빌드에서는 연결을 권장)
    [SerializeField] Shader ditherShader;
    // 남길 픽셀 비율 (0.35 ~ 0.45 = 35 ~ 45%)
    [SerializeField, Range(0.35f, 0.45f)] float cameraFadeAlpha = 0.4f;
    [SerializeField] float cameraFadeDuration = 0.3f;
    // 디더 점 크기 (1 = 가장 촘촘, 숫자가 클수록 점이 굵어짐)
    [SerializeField, Min(1f)] float ditherPixelSize = 1f;

    private class FadeMaterial
    {
        public Material mat;
        public Shader originalShader;
    }
    private List<FadeMaterial> fadeMaterials;
    private bool isDitherMode = false;
    private float currentFade = 1f; // 1 = 불투명
    private Coroutine fadeRoutine;

    // 아이템 버튼 번호 (Xbox 계열 Windows 기준: A=0, B=1, X=2, Y=3)
    // 기종/OS가 다르면 Inspector에서 번호만 바꾸세요
    [SerializeField] int buttonA = 0;
    [SerializeField] int buttonB = 1;
    [SerializeField] int buttonX = 2;
    [SerializeField] int buttonY = 3;

    // 패드 축 이름 (Input Manager 등록 이름)
    private string hAxis;
    private string rtAxis;
    private int joyNum; // Red = Joystick 2, Blue = Joystick 1 (Input Manager 설정과 동일)

    // 패드 입력 상태 (엣지 검출용, 축 입력만 해당)
    private readonly bool[] padPrev = new bool[3];
    private readonly bool[] padCurr = new bool[3];
    private float triggerRest;
    private int lastPadFrame = -1;

    void Start()
    {
        MappingInputKey();

        // 혼자 하기: 이 진영이 AI면 AI 컨트롤러를 붙임
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        if (dm != null)
        {
            MenuSide mySide = (teamSide == TeamSide.Red) ? MenuSide.Red : MenuSide.Blue;
            if (dm.IsAI(mySide))
            {
                isAI = true;
                gameObject.AddComponent<YukiHoi_AI>();
            }
        }

        // 코인(선공 결정) 화면에서는 캐릭터를 숨김 -> 카메라 전환과 함께 TurnManager가 보이게 함
        SetVisible(false);
    }

    #region 키 매핑
    private void MappingInputKey()
    {
        if (teamSide == TeamSide.Red)
        {
            leftKey = KeyCode.LeftArrow;
            rightKey = KeyCode.RightArrow;
            teamIndex = 0;

            // 혼자 하기에서는 사람이 항상 1번 패드(Blue 축)를 사용
            bool redPad = UsesRedPad();
            hAxis = redPad ? "Horizontal_Red_Pad" : "Horizontal_Blue_Pad";
            rtAxis = redPad ? "RT_Red_Pad" : "RT_Blue_Pad";
            joyNum = redPad ? 2 : 1;
        }
        else
        {
            leftKey = KeyCode.A;
            rightKey = KeyCode.D;
            teamIndex = 1;

            hAxis = "Horizontal_Blue_Pad";
            rtAxis = "RT_Blue_Pad";
            joyNum = 1;
        }

        // RT 휴식 값 기록 (시작 시 트리거를 누르지 않은 상태 기준)
        triggerRest = Input.GetAxisRaw(rtAxis);
    }
    #endregion

    #region 컨트롤러 입력 (축 -> 눌린 순간)
    // 프레임당 한 번만 갱신 (ItemManager가 먼저 불러도 결과 동일)
    private void RefreshPad()
    {
        if (lastPadFrame == Time.frameCount) return;
        lastPadFrame = Time.frameCount;

        float h = Input.GetAxisRaw(hAxis);
        float delta = Input.GetAxisRaw(rtAxis) - triggerRest;

        bool rtPressed = triggerSign == 0
            ? Mathf.Abs(delta) > triggerThreshold
            : delta * triggerSign > triggerThreshold;

        SetPad(PadButton.Left, h < -stickThreshold);
        SetPad(PadButton.Right, h > stickThreshold);
        SetPad(PadButton.ItemToggle, rtPressed);
    }

    private void SetPad(PadButton b, bool value)
    {
        padPrev[(int)b] = padCurr[(int)b];
        padCurr[(int)b] = value;
    }

    // 페이스 버튼 -> KeyCode (JoystickNButton0 ~ 19가 N번 조이스틱마다 연속)
    private KeyCode PadKey(int button)
    {
        return (KeyCode)((int)KeyCode.Joystick1Button0 + 20 * (joyNum - 1) + button);
    }

    // 패드 버튼이 눌린 순간(1프레임)
    public bool PadDown(PadButton b)
    {
        switch (b)
        {
            case PadButton.ItemUp: return Input.GetKeyDown(PadKey(buttonY));
            case PadButton.ItemLeft: return Input.GetKeyDown(PadKey(buttonX));
            case PadButton.ItemDown: return Input.GetKeyDown(PadKey(buttonA));
            case PadButton.ItemRight: return Input.GetKeyDown(PadKey(buttonB));
        }

        RefreshPad();
        return padCurr[(int)b] && !padPrev[(int)b];
    }

    // 키보드 또는 패드
    public bool InputDown(KeyCode key, PadButton b)
    {
        return Input.GetKeyDown(key) || PadDown(b);
    }
    #endregion

    void Update()
    {
        // 패드 상태는 항상 갱신(Ready 아닐 때도) -> 스틱 누른 채 진입해도 오판 방지
        RefreshPad();

        // AI 진영은 사람 키 입력을 받지 않음
        if (isAI) return;

        // 게임 일시정지
        if (GameManager.Instance.isPaused) return;

        if (GameManager.Instance.currentDirection != GameManager.GameDirection.Ready) return;
        if (TurnManager.Instance.isBlueStun || TurnManager.Instance.isRedStun) return;
        if (TurnManager.Instance.isBlueStun || TurnManager.Instance.isRedStun) return;

        // 옵션 선택 가능(공격/방어)
        SelectOption();
    }

    #region 옵션 선택(공격/방어)
    public void SelectOption()
    {
        if (teamSide == TeamSide.Red && (TurnManager.Instance.isRedReady || ItemManager.Instance.isRedItemGoActive)) return;
        if (teamSide == TeamSide.Blue && (TurnManager.Instance.isBlueReady || ItemManager.Instance.isBlueItemGoActive)) return;

        if (InputDown(leftKey, PadButton.Left))
        {
            HandleInput(0);
        }
        else if (InputDown(rightKey, PadButton.Right))
        {
            HandleInput(1);
        }
    }

    private void HandleInput(int directionValue)
    {
        Debug.Log(directionValue == 0 ? "왼쪽" : "오른쪽");

        // 인풋값 전달
        TurnManager.Instance.GetPlayerOptionValue(teamIndex, directionValue);

        // 앵글 저장 
        sideAngle = directionValue;
    }

    // 혼자 하기(AI)용: 키 입력 없이 방향 선택
    public void AISelectOption(int directionValue)
    {
        if (!isAI) return;
        if (teamSide == TeamSide.Red && TurnManager.Instance.isRedReady) return;
        if (teamSide == TeamSide.Blue && TurnManager.Instance.isBlueReady) return;

        HandleInput(directionValue);
    }
    #endregion

    #region 컨트롤러 진동
    // Red 진영이 Red 패드(2번)를 쓰는지 (혼자 하기에서는 false -> 1번 패드)
    private bool UsesRedPad()
    {
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        return dm == null || dm.UsesRedPad(MenuSide.Red);
    }

    private Gamepad GetGamepad()
    {
        int playerIndex = (teamSide == TeamSide.Blue || !UsesRedPad()) ? 0 : 1;
        PadHelper.UpdateActivePad(playerIndex);
        return PadHelper.GetGamepad(playerIndex);
    }

    // 눈덩이에 맞았을 때 호출 (PlayerState.TakeDamage)
    public void Rumble()
    {
        StartRumble(rumbleLow, rumbleHigh, rumbleDuration);
    }

    // 기절했을 때 호출 (TurnManager.PlayStunTurn)
    public void RumbleStun()
    {
        StartRumble(stunRumbleLow, stunRumbleHigh, stunRumbleDuration);
    }

    private void StartRumble(float low, float high, float duration)
    {
        if (isAI) return;

        if (rumbleRoutine != null) StopCoroutine(rumbleRoutine);
        rumbleRoutine = StartCoroutine(RumbleRoutine(low, high, duration));
    }

    IEnumerator RumbleRoutine(float low, float high, float duration)
    {
        Gamepad pad = GetGamepad();
        if (pad == null) yield break;

        pad.SetMotorSpeeds(low, high);

        // 일시정지(timeScale 0)에서도 끝나도록 Realtime 사용
        yield return new WaitForSecondsRealtime(duration);

        pad.SetMotorSpeeds(0f, 0f);
        rumbleRoutine = null;
    }

    // 씬 이동, 오브젝트 비활성화 시 진동이 남지 않게 정리
    void OnDisable()
    {
        Gamepad pad = GetGamepad();
        if (pad != null) pad.ResetHaptics();
    }
    #endregion

    #region 캐릭터 표시 / 숨김
    // 숨기기 전에 켜져 있던 렌더러만 기억해서, 보일 때 그대로 복구
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();

    // false: 캐릭터 메쉬를 숨김(스크립트와 애니메이션은 계속 동작), true: 다시 보임
    public void SetVisible(bool visible)
    {
        if (!visible)
        {
            if (hiddenRenderers.Count > 0) return; // 이미 숨김

            foreach (Renderer r in GetComponentsInChildren<Renderer>(false))
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                if (!r.enabled) continue;

                r.enabled = false;
                hiddenRenderers.Add(r);
            }
        }
        else
        {
            foreach (Renderer r in hiddenRenderers)
            {
                if (r != null) r.enabled = true;
            }
            hiddenRenderers.Clear();
        }
    }
    #endregion

    #region 카메라 반투명 (디더링)
    // CameraManager에서 호출: true면 반투명, false면 원래대로
    public void SetCameraFade(bool faded)
    {
        if (fadeMaterials == null) CollectFadeMaterials();
        if (fadeMaterials.Count == 0) return;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(faded ? cameraFadeAlpha : 1f));
    }

    // 캐릭터의 메쉬 재질만 수집 (파티클, 트레일 등은 제외)
    private void CollectFadeMaterials()
    {
        fadeMaterials = new List<FadeMaterial>();

        if (ditherShader == null) ditherShader = Shader.Find("Custom/URP/DitherFadeLit");
        if (ditherShader == null)
        {
            Debug.LogWarning("DitherFadeLit 셰이더를 찾을 수 없습니다. Player의 Dither Shader에 연결해 주세요.");
            return;
        }

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;

            foreach (Material m in r.materials) // 인스턴스 복제본 (원본 에셋은 건드리지 않음)
            {
                if (m == null) continue;

                FadeMaterial fm = new FadeMaterial();
                fm.mat = m;
                fm.originalShader = m.shader;
                fadeMaterials.Add(fm);
            }
        }
    }

    IEnumerator FadeRoutine(float target)
    {
        float start = currentFade;
        float elapsed = 0f;

        while (elapsed < cameraFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / cameraFadeDuration);
            ApplyFade(Mathf.Lerp(start, target, t));
            yield return null;
        }

        ApplyFade(target);
        fadeRoutine = null;
    }

    // fade: 1 = 불투명, 그 아래는 남길 픽셀 비율
    private void ApplyFade(float fade)
    {
        currentFade = fade;

        // 완전히 불투명하면 원래 셰이더(URP Lit)로 복구
        if (fade >= 0.999f)
        {
            if (isDitherMode) RestoreOriginalShader();
            return;
        }

        if (!isDitherMode) SetDitherShader();

        foreach (FadeMaterial fm in fadeMaterials)
        {
            fm.mat.SetFloat("_Fade", fade);
            fm.mat.SetFloat("_DitherPixelSize", ditherPixelSize);
        }
    }

    // 재질의 텍스처, 색, 발광 값은 이름이 같아서 셰이더만 바꿔도 그대로 이어짐
    private void SetDitherShader()
    {
        isDitherMode = true;

        foreach (FadeMaterial fm in fadeMaterials)
        {
            fm.mat.shader = ditherShader;
        }
    }

    private void RestoreOriginalShader()
    {
        isDitherMode = false;

        foreach (FadeMaterial fm in fadeMaterials)
        {
            fm.mat.shader = fm.originalShader;
        }
    }

    // 복제한 재질 정리
    void OnDestroy()
    {
        if (fadeMaterials == null) return;

        foreach (FadeMaterial fm in fadeMaterials)
        {
            if (fm.mat != null) Destroy(fm.mat);
        }
    }
    #endregion

    // 턴 변경 
    public void ChangeDirection()
    {
        currentPlayerDirection = (currentPlayerDirection == PlayerDirection.Attack)
            ? PlayerDirection.Defense
            : PlayerDirection.Attack;
    }
}