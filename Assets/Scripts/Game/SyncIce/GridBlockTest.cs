using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections;

public class GridBlockTest : MonoBehaviour
{
    [HideInInspector] public bool isGameStarted = false;

    #region 변수 및 설정 (Inspector & Private Fields)
    public enum BlockOwner { Player1_Blue, Player2_Red, Coop_Purple }

    [Header("그리드 & 속도 설정")]
    public int gridSize = 8;
    public float worldCellSize = 1.0f;
    public float fallInterval = 0.85f;
    public float coopFallMultiplier = 1.5f;
    public float initialMoveDelay = 0.2f;
    public float repeatMoveRate = 0.09f;

    [Header("제한 시간 & 클리어 기준")]
    public float totalTime = 90f;
    public float urgentThreshold = 10f;
    [Range(0f, 100f)] public float clearAccuracyThreshold = 80f;

    [Header("턴 등장 비율 (가중치)")]
    [Range(0, 100)] public int p1Weight = 25;
    [Range(0, 100)] public int p2Weight = 25;
    [Range(0, 100)] public int coopWeight = 50;

    [Header("블록 프리팹 & 스프라이트")]
    public GameObject block2DPrefab;
    public Sprite placedBlockSprite;

    [Header("3D 연동 & 연출")]
    public Transform worldOrigin3D;
    public GameObject block3DPrefab;
    public ParticleSystem clearSnowParticle;
    private CharacterSpawner characterSpawner;

    private int[,] targetBlueprint;
    private int[,] gridData;
    private GameObject[,] spawned3DBlocks;
    private RectTransform current2DBlock;
    private Image current2DImage;
    private Vector2Int currentCoord;
    private BlockOwner currentOwner;

    private Sprite defaultBlockSprite;
    private Sprite coopDiagonalSplitSprite;

    private float cellSize;
    private float remainingTime;
    private float fallTimer;
    private float moveHoldTimer;
    private int lastMoveDir;
    private float downHoldTimer;
    private bool wasDownPressed;
    private int totalTargetBlocks;
    private bool isGameFinished;

    private static int currentPatternIndex = 0;

    [Header("컨트롤러 설정")]
    [SerializeField, Range(0.2f, 0.9f)] float stickPress = 0.6f;
    [SerializeField, Range(0.05f, 0.8f)] float stickRelease = 0.35f;
    [SerializeField] int padPlaceButton = 2;

    [Header("컨트롤러 진동")]
    [SerializeField, Range(0f, 1f)] float goRumbleLow = 0.5f;
    [SerializeField, Range(0f, 1f)] float goRumbleHigh = 0.3f;
    [SerializeField] float goRumbleDuration = 0.25f;
    [SerializeField, Range(0f, 1f)] float urgentRumbleLow = 0.5f;
    [SerializeField, Range(0f, 1f)] float urgentRumbleHigh = 0.3f;
    [SerializeField] float urgentRumbleDuration = 0.25f;
    [SerializeField, Range(0f, 1f)] float conflictRumbleLow = 0.9f;
    [SerializeField, Range(0f, 1f)] float conflictRumbleHigh = 0.7f;

    private readonly string[] padHorizontalAxis = { "Horizontal_Blue_Pad", "Horizontal_Red_Pad" };
    private readonly string[] padVerticalAxis = { "Vertical_Blue_Pad", "Vertical_Red_Pad" };
    private readonly int[] padDirState = new int[2];
    private readonly bool[] padDownState = new bool[2];
    private bool conflictRumbling = false;
    private bool urgentRumbled = false;

    private readonly Color colorP1 = new Color(0.2f, 0.7f, 1f, 1f);
    private readonly Color colorP2 = new Color(1f, 0.35f, 0.35f, 1f);
    #endregion

    void Awake()
    {
        characterSpawner = GetComponent<CharacterSpawner>();
    }

    #region 1. 초기화 및 난이도 세팅
    void Start()
    {
        targetBlueprint = new int[gridSize, gridSize];
        gridData = new int[gridSize, gridSize];
        spawned3DBlocks = new GameObject[gridSize, gridSize];

        if (block2DPrefab != null)
        {
            Image prefabImg = block2DPrefab.GetComponent<Image>();
            if (prefabImg != null) defaultBlockSprite = prefabImg.sprite;
        }
        coopDiagonalSplitSprite = CreateDiagonalCoopSprite(128);

        RectTransform gridPanel = SyncIce_UIManager.Instance.gridPanel2D;
        var centerLayout = gridPanel.GetComponent<GridLayoutGroup>();
        if (centerLayout != null) Destroy(centerLayout);

        cellSize = gridPanel.rect.width / gridSize;
        SyncIce_UIManager.Instance.InitGridBackground();

        remainingTime = totalTime;
        SyncIce_UIManager.Instance.UpdateRemainingTimeUI(remainingTime, urgentThreshold);

        LoadSingleStatuePattern();
        SyncIce_UIManager.Instance.DrawAllBlueprints(targetBlueprint, gridSize);
    }

    Sprite CreateDiagonalCoopSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color pixelCol = (x < y) ? colorP1 : colorP2;
                tex.SetPixel(x, y, pixelCol);
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    public void StartGameAfterCountdown()
    {
        isGameStarted = true;
        SpawnNew2DBlock();
    }

    void LoadSingleStatuePattern()
    {
        int[][,] patterns = new int[][,]
        {
            new int[,] {
                { 0, 0, 1, 1, 1, 1, 0, 0 },
                { 0, 1, 1, 1, 1, 1, 1, 0 },
                { 0, 1, 0, 1, 1, 0, 1, 0 },
                { 0, 1, 1, 1, 1, 1, 1, 0 },
                { 0, 0, 1, 1, 1, 1, 0, 0 },
                { 1, 1, 1, 1, 1, 1, 1, 1 },
                { 0, 1, 1, 1, 1, 1, 1, 0 },
                { 0, 1, 1, 0, 0, 1, 1, 0 }
            },
            new int[,] {
                { 0, 0, 0, 1, 1, 0, 0, 0 },
                { 0, 1, 0, 1, 1, 0, 1, 0 },
                { 0, 0, 1, 0, 0, 1, 0, 0 },
                { 1, 1, 0, 1, 1, 0, 1, 1 },
                { 1, 1, 0, 1, 1, 0, 1, 1 },
                { 0, 0, 1, 0, 0, 1, 0, 0 },
                { 0, 1, 0, 1, 1, 0, 1, 0 },
                { 0, 0, 0, 1, 1, 0, 0, 0 }
            },
            new int[,] {
                { 0, 1, 0, 0, 0, 1, 0, 0 },
                { 0, 1, 1, 1, 1, 1, 0, 0 },
                { 0, 1, 0, 1, 0, 1, 0, 1 },
                { 0, 1, 1, 1, 1, 1, 0, 1 },
                { 0, 0, 1, 1, 1, 0, 1, 1 },
                { 0, 1, 1, 1, 1, 1, 1, 0 },
                { 0, 1, 1, 1, 1, 1, 0, 0 },
                { 0, 1, 0, 1, 0, 1, 0, 0 }
            }
        };

        int safeIndex = Mathf.Abs(currentPatternIndex) % patterns.Length;
        int[,] selectedPattern = patterns[safeIndex];

        totalTargetBlocks = 0;
        for (int row = 0; row < gridSize; row++)
        {
            int y = (gridSize - 1) - row;
            for (int x = 0; x < gridSize; x++)
            {
                targetBlueprint[x, y] = selectedPattern[row, x];
                if (targetBlueprint[x, y] == 1) totalTargetBlocks++;
            }
        }
    }
    #endregion

    #region 2. 블록 생성 및 배치 확정
    void SetupBlockRect(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.sizeDelta = new Vector2(cellSize, cellSize);
    }

    void SpawnNew2DBlock()
    {
        if (isGameFinished) return;

        SetConflictRumble(false);

        int totalWeight = p1Weight + p2Weight + coopWeight;
        int randValue = Random.Range(0, totalWeight);

        if (randValue < p1Weight) currentOwner = BlockOwner.Player1_Blue;
        else if (randValue < p1Weight + p2Weight) currentOwner = BlockOwner.Player2_Red;
        else currentOwner = BlockOwner.Coop_Purple;

        SyncIce_UIManager.Instance.UpdateCharacterTurnVisual(currentOwner);

        currentCoord = new Vector2Int(3, gridSize - 1);
        fallTimer = 0f;
        lastMoveDir = 0;
        downHoldTimer = 0f;
        wasDownPressed = false;

        GameObject obj2D = Instantiate(block2DPrefab, SyncIce_UIManager.Instance.gridPanel2D);
        current2DBlock = obj2D.GetComponent<RectTransform>();
        current2DImage = obj2D.GetComponent<Image>();

        if (current2DImage != null)
        {
            current2DImage.sprite = (currentOwner == BlockOwner.Coop_Purple)
                ? coopDiagonalSplitSprite
                : defaultBlockSprite;
        }

        SetupBlockRect(current2DBlock);
        current2DBlock.SetAsLastSibling();
        Update2DBlockPosition();
    }

    void LockCurrentBlock()
    {
        SetConflictRumble(false);
        SyncIce_SoundManager.Instance?.PlayBlockPlace();

        gridData[currentCoord.x, currentCoord.y] = 1;

        bool isCorrectPlace = (targetBlueprint[currentCoord.x, currentCoord.y] == 1);

        if (isCorrectPlace)
        {
            SyncIce_UIManager.Instance?.MarkBlueprintCellMatched(currentCoord.x, currentCoord.y);
        }
        SyncIce_UIManager.Instance?.PlayPlaceExpression(currentOwner, isCorrectPlace);

        if (current2DImage != null)
        {
            if (placedBlockSprite != null)
            {
                current2DImage.sprite = placedBlockSprite;
                current2DImage.color = Color.white;
            }
            else
            {
                current2DImage.sprite = defaultBlockSprite;
                current2DImage.color = new Color(0.95f, 0.98f, 1f, 1f);
            }
        }

        if (current2DBlock != null) StartCoroutine(PlayPlaceBounceEffect(current2DBlock));

        if (worldOrigin3D != null && block3DPrefab != null)
        {
            GameObject obj3D = Instantiate(block3DPrefab, worldOrigin3D);
            obj3D.transform.localPosition = new Vector3(currentCoord.x * worldCellSize, currentCoord.y * worldCellSize, 0f);
            spawned3DBlocks[currentCoord.x, currentCoord.y] = obj3D;
            StartCoroutine(PlayPlaceBounceEffect(obj3D.transform));
        }

        current2DBlock = null;

        if (IsBlueprintCompleted())
        {
            TriggerGameFinish();
            return;
        }

        SpawnNew2DBlock();
    }

    bool IsBlueprintCompleted()
    {
        for (int y = 0; y < gridSize; y++)
            for (int x = 0; x < gridSize; x++)
                if (targetBlueprint[x, y] != gridData[x, y]) return false;
        return true;
    }

    IEnumerator PlayPlaceBounceEffect(Transform target)
    {
        if (target == null) yield break;
        Vector3 normalScale = Vector3.one;
        Vector3 popScale = Vector3.one * 1.25f;
        float duration = 0.16f;
        float t = 0f;
        while (t < 1f)
        {
            if (target == null) yield break;
            t += Time.deltaTime / (duration * 0.4f);
            target.localScale = Vector3.Lerp(normalScale, popScale, t);
            yield return null;
        }
        t = 0f;
        while (t < 1f)
        {
            if (target == null) yield break;
            t += Time.deltaTime / (duration * 0.6f);
            target.localScale = Vector3.Lerp(popScale, normalScale, t);
            yield return null;
        }
        if (target != null) target.localScale = normalScale;
    }
    #endregion

    #region 컨트롤러 입력 / 진동
    int GetPlayerJoyNum(int playerIndex)
    {
        if (Global_Master.Instance != null)
        {
            int realNum = Global_Master.Instance.GetRealJoystickNumber(playerIndex);
            if (realNum != -1) return realNum;
        }
        return playerIndex + 1;
    }

    void PollPadStick()
    {
        for (int i = 0; i < 2; i++)
        {
            float h = Input.GetAxisRaw(padHorizontalAxis[i]);
            float v = Input.GetAxisRaw(padVerticalAxis[i]);
            int s = padDirState[i];
            if (s == 0)
            {
                if (h <= -stickPress) s = -1;
                else if (h >= stickPress) s = 1;
            }
            else if (s == -1)
            {
                if (h > -stickRelease) s = 0;
            }
            else
            {
                if (h < stickRelease) s = 0;
            }
            padDirState[i] = s;
            if (!padDownState[i]) padDownState[i] = v <= -stickPress;
            else padDownState[i] = v < -stickRelease;
        }
    }

    KeyCode PadKey(int joyNum, int button)
    {
        return (KeyCode)((int)KeyCode.Joystick1Button0 + 20 * (joyNum - 1) + button);
    }

    bool IsPlaceButtonDown()
    {
        int p1Joy = GetPlayerJoyNum(0);
        int p2Joy = GetPlayerJoyNum(1);
        bool p1Down = Input.GetKeyDown(PadKey(p1Joy, padPlaceButton));
        bool p2Down = Input.GetKeyDown(PadKey(p2Joy, padPlaceButton));
        switch (currentOwner)
        {
            case BlockOwner.Player1_Blue: return p1Down;
            case BlockOwner.Player2_Red: return p2Down;
            case BlockOwner.Coop_Purple: return p1Down || p2Down;
            default: return false;
        }
    }

    bool IsPlaceButtonHeld()
    {
        int p1Joy = GetPlayerJoyNum(0);
        int p2Joy = GetPlayerJoyNum(1);
        bool p1Held = Input.GetKey(PadKey(p1Joy, padPlaceButton));
        bool p2Held = Input.GetKey(PadKey(p2Joy, padPlaceButton));
        switch (currentOwner)
        {
            case BlockOwner.Player1_Blue: return p1Held;
            case BlockOwner.Player2_Red: return p2Held;
            case BlockOwner.Coop_Purple: return p1Held || p2Held;
            default: return false;
        }
    }

    Gamepad GetGamepad(int player)
    {
        PadHelper.UpdateActivePad(player);
        return PadHelper.GetGamepad(player);
    }

    public void RumbleGo() => PlayCueRumble(goRumbleLow, goRumbleHigh, goRumbleDuration);

    void PlayCueRumble(float low, float high, float duration)
    {
        for (int i = 0; i < 2; i++)
        {
            Gamepad pad = GetGamepad(i);
            if (pad != null) StartCoroutine(CueRumbleRoutine(pad, low, high, duration));
        }
    }

    IEnumerator CueRumbleRoutine(Gamepad pad, float low, float high, float duration)
    {
        pad.SetMotorSpeeds(low, high);
        yield return new WaitForSecondsRealtime(duration);
        if (!conflictRumbling) pad.SetMotorSpeeds(0f, 0f);
    }

    void SetConflictRumble(bool on)
    {
        SyncIce_UIManager.Instance?.SetConflictExpression(on);

        if (on)
        {
            if (!conflictRumbling)
            {
                SyncIce_SoundManager.Instance?.PlayConflictWarning();
            }
            for (int i = 0; i < 2; i++)
            {
                Gamepad pad = GetGamepad(i);
                if (pad != null) pad.SetMotorSpeeds(conflictRumbleLow, conflictRumbleHigh);
            }
            conflictRumbling = true;
        }
        else if (conflictRumbling)
        {
            conflictRumbling = false;
            for (int i = 0; i < 2; i++)
            {
                Gamepad pad = GetGamepad(i);
                if (pad != null) pad.SetMotorSpeeds(0f, 0f);
            }
        }
    }

    void OnDisable()
    {
        for (int i = 0; i < 2; i++)
        {
            Gamepad pad = GetGamepad(i);
            if (pad != null) pad.ResetHaptics();
        }
        conflictRumbling = false;
    }
    #endregion

    #region 3. 실시간 입력 및 이동 제어
    void Update()
    {
        if (!isGameStarted || isGameFinished || Time.timeScale == 0f)
        {
            SetConflictRumble(false);
            return;
        }
        PollPadStick();

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            SyncIce_UIManager.Instance.UpdateRemainingTimeUI(remainingTime, urgentThreshold);
            TriggerGameFinish();
            return;
        }
        SyncIce_UIManager.Instance.UpdateRemainingTimeUI(remainingTime, urgentThreshold);
        if (!urgentRumbled && remainingTime <= urgentThreshold)
        {
            urgentRumbled = true;
            PlayCueRumble(urgentRumbleLow, urgentRumbleHigh, urgentRumbleDuration);
        }

        if (current2DBlock == null) return;

        int p1KeyDir = Input.GetKey(KeyCode.A) ? -1 : (Input.GetKey(KeyCode.D) ? 1 : 0);
        int p2KeyDir = Input.GetKey(KeyCode.LeftArrow) ? -1 : (Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
        int p1Dir = p1KeyDir != 0 ? p1KeyDir : padDirState[0];
        int p2Dir = p2KeyDir != 0 ? p2KeyDir : padDirState[1];

        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow))
        {
            Debug.Log($"owner={currentOwner}, p1Key={p1KeyDir}, p2Key={p2KeyDir}, x={currentCoord.x}, obj={name}");
        }

        HandleTurnMovement(p1Dir, p2Dir);

        bool p1Down = Input.GetKey(KeyCode.S) || padDownState[0];
        bool p2Down = Input.GetKey(KeyCode.DownArrow) || padDownState[1];
        HandleTurnDownMovement(p1Down, p2Down);

        if (current2DBlock == null) return;

        if (Input.GetKeyDown(KeyCode.Space) || IsPlaceButtonDown())
        {
            if (gridData[currentCoord.x, currentCoord.y] == 0) LockCurrentBlock();
            return;
        }

        float currentFallInterval = (currentOwner == BlockOwner.Coop_Purple)
            ? fallInterval * coopFallMultiplier
            : fallInterval;

        fallTimer += Time.deltaTime;
        if (fallTimer >= currentFallInterval)
        {
            fallTimer = 0f;
            MoveDownOneStep();
        }
        SyncIce_UIManager.Instance.UpdateSpaceKeyVisual(Input.GetKey(KeyCode.Space) || IsPlaceButtonHeld());
    }

    void HandleTurnDownMovement(bool p1Down, bool p2Down)
    {
        bool isDownActive = (currentOwner == BlockOwner.Player1_Blue) ? p1Down :
        (currentOwner == BlockOwner.Player2_Red ? p2Down : (p1Down && p2Down));
        if (isDownActive)
        {
            if (!wasDownPressed)
            {
                fallTimer = 0f;
                MoveDownOneStep();
                downHoldTimer = initialMoveDelay;
                wasDownPressed = true;
            }
            else if ((downHoldTimer -= Time.deltaTime) <= 0f)
            {
                fallTimer = 0f;
                MoveDownOneStep();
                downHoldTimer = repeatMoveRate;
            }
        }
        else
        {
            wasDownPressed = false;
            downHoldTimer = 0f;
        }
    }

    void HandleTurnMovement(int p1Dir, int p2Dir)
    {
        bool isConflict = currentOwner == BlockOwner.Coop_Purple && p1Dir != 0 && p2Dir != 0 && p1Dir != p2Dir;
        SetConflictRumble(isConflict);

        if (currentOwner == BlockOwner.Player1_Blue) ProcessSingleMove(p1Dir);
        else if (currentOwner == BlockOwner.Player2_Red) ProcessSingleMove(p2Dir);
        else
        {
            if (p1Dir != 0 && p2Dir != 0 && p1Dir != p2Dir)
            {
                lastMoveDir = 0;
                moveHoldTimer = 0f;
                float shakeX = Mathf.Sin(Time.time * 80f) * 7f;
                current2DBlock.anchoredPosition = new Vector2(currentCoord.x * cellSize + shakeX, currentCoord.y * cellSize);
                if (current2DImage != null) current2DImage.color = Color.yellow;
            }
            else if (p1Dir != 0 && p1Dir == p2Dir) ProcessSingleMove(p1Dir);
            else
            {
                lastMoveDir = 0;
                moveHoldTimer = 0f;
                Update2DBlockPosition();
            }
        }
    }

    void ProcessSingleMove(int dir)
    {
        if (dir != 0)
        {
            if (dir != lastMoveDir)
            {
                TryMoveHorizontal(dir);
                moveHoldTimer = initialMoveDelay;
                lastMoveDir = dir;
            }
            else if ((moveHoldTimer -= Time.deltaTime) <= 0f)
            {
                TryMoveHorizontal(dir);
                moveHoldTimer = repeatMoveRate;
            }
        }
        else
        {
            lastMoveDir = 0;
            moveHoldTimer = 0f;
            Update2DBlockPosition();
        }
    }

    void TryMoveHorizontal(int dir)
    {
        int nextX = currentCoord.x + dir;
        if (nextX >= 0 && nextX < gridSize)
        {
            currentCoord.x = nextX;
            Update2DBlockPosition();
            SyncIce_SoundManager.Instance?.PlayBlockMove();
        }
    }

    void MoveDownOneStep()
    {
        if (currentCoord.y > 0)
        {
            currentCoord.y -= 1;
            Update2DBlockPosition();
            SyncIce_SoundManager.Instance?.PlayBlockMove();
        }
        else
        {
            if (gridData[currentCoord.x, currentCoord.y] == 0) LockCurrentBlock();
            else
            {
                Destroy(current2DBlock.gameObject);
                SpawnNew2DBlock();
            }
        }
    }

    void Update2DBlockPosition()
    {
        current2DBlock.anchoredPosition = new Vector2(currentCoord.x * cellSize, currentCoord.y * cellSize);
        if (current2DImage != null)
        {
            Color baseCol = currentOwner == BlockOwner.Player1_Blue ? colorP1 :
                           (currentOwner == BlockOwner.Player2_Red ? colorP2 : Color.white);
            if (gridData[currentCoord.x, currentCoord.y] == 1) baseCol.a = 0.45f;
            current2DImage.color = baseCol;
        }
    }
    #endregion

    #region 4. 게임 종료 및 3D 판정 연출
    void TriggerGameFinish()
    {
        if (isGameFinished) return;
        isGameFinished = true;
        SetConflictRumble(false);
        if (current2DBlock != null) Destroy(current2DBlock.gameObject);
        StartCoroutine(FinishAndScoreRoutine());
    }

    IEnumerator FinishAndScoreRoutine()
    {
        yield return StartCoroutine(SyncIce_UIManager.Instance.PlayFinishNoticeRoutine(remainingTime <= 0f));

        SyncIce_UIManager.Instance.SwitchToEndUI();

        int matched = 0;
        int wrongPlaced = 0;
        for (int y = 0; y < gridSize; y++)
        {
            for (int x = 0; x < gridSize; x++)
            {
                if (targetBlueprint[x, y] == 1 && gridData[x, y] == 1) matched++;
                else if (targetBlueprint[x, y] == 0 && gridData[x, y] == 1) wrongPlaced++;
            }
        }
        float rawScore = Mathf.Max(0, matched - wrongPlaced);
        float targetAccuracy = (rawScore / totalTargetBlocks) * 100f;
        bool isClear = targetAccuracy >= clearAccuracyThreshold;
        bool isFinal = (currentPatternIndex % 3) == 2;

        yield return StartCoroutine(SyncIce_UIManager.Instance.PlayScoreCountUpRoutine(targetAccuracy, isClear, isFinal));
        if (isClear && clearSnowParticle != null)
        {
            clearSnowParticle.Play();
        }
        StartCoroutine(Evaluate3DBlocksVisualRoutine(isClear));

        if (characterSpawner != null)
        {
            characterSpawner.SpawnPlayer();
            characterSpawner.PlayPlayerAnim(isClear);
        }
        yield return new WaitForSeconds(0.7f);
        SyncIce_UIManager.Instance.ShowResultButtonPanel();
    }

    IEnumerator Evaluate3DBlocksVisualRoutine(bool isClear)
    {
        bool hasPlayedCollapseSound = false;
        for (int y = 0; y < gridSize; y++)
        {
            for (int x = 0; x < gridSize; x++)
            {
                GameObject blockObj = spawned3DBlocks[x, y];
                if (blockObj == null) continue;
                Renderer rend = blockObj.GetComponentInChildren<Renderer>();
                if (isClear && targetBlueprint[x, y] == 1)
                {
                    if (rend != null) rend.material.color = new Color(1f, 0.88f, 0.35f, 1f);
                    StartCoroutine(PlayPlaceBounceEffect(blockObj.transform));
                }
                else
                {
                    if (!hasPlayedCollapseSound)
                    {
                        hasPlayedCollapseSound = true;
                        SyncIce_SoundManager.Instance?.PlayBlockCollapse();
                    }
                    if (rend != null) rend.material.color = new Color(1f, 0.25f, 0.25f, 1f);
                    if (blockObj.GetComponentInChildren<Collider>() == null)
                    {
                        blockObj.AddComponent<BoxCollider>();
                    }
                    Rigidbody rb = blockObj.GetComponent<Rigidbody>();
                    if (rb == null) rb = blockObj.AddComponent<Rigidbody>();
                    rb.isKinematic = false;
                    rb.useGravity = true;
                    Vector3 randomPush = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(0.5f, 2f), Random.Range(-2f, 2f));
                    rb.AddForce(randomPush, ForceMode.Impulse);
                    rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.Impulse);
                }
            }
            yield return new WaitForSeconds(0.04f);
        }
    }

    public void OnClickNextStage()
    {
        currentPatternIndex++;
        if (SyncIce_SceneManager.Instance != null) SyncIce_SceneManager.Instance.RestartScene();
        else UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    public void OnClickRetry()
    {
        if (SyncIce_SceneManager.Instance != null) SyncIce_SceneManager.Instance.RestartScene();
        else UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    public void OnClickQuit()
    {
        currentPatternIndex = 0;
        if (SyncIce_SceneManager.Instance != null) SyncIce_SceneManager.Instance.GoMenuScene();
        else UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenuScene");
    }
    #endregion
}