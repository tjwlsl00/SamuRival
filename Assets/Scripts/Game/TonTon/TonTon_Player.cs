using UnityEngine;
using DG.Tweening;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

public enum TonTon_TeamSide { Red, Blue };

public class TonTon_Player : MonoBehaviour
{
    public TonTon_TeamSide tonton_TeamSide;

    // 혼자 하기(AI 대전): 이 플레이어를 AI가 조작하는지
    [HideInInspector] public bool isAI = false;

    // 애니메이션
    private Animator animator;
    // 오디오 
    private AudioSource audioSource;
    [SerializeField] AudioClip CommandClip;
    [SerializeField] AudioClip WinnerClip;

    // 컨트롤러 진동
    [Header("컨트롤러 진동(커맨드 틀림)")]
    // -1이면 자동: Red = Gamepad.all[1], Blue = Gamepad.all[0] (Joystick 번호 - 1)
    [SerializeField] int gamepadIndex = -1;
    [SerializeField, Range(0f, 1f)] float wrongRumbleLow = 0.5f;
    [SerializeField, Range(0f, 1f)] float wrongRumbleHigh = 0.2f;
    [SerializeField] float wrongRumbleDuration = 0.15f;
    [SerializeField, Range(0f, 1f)] float freezeBurstLow = 0.8f;   // 얼 때 처음 강한 진동
    [SerializeField, Range(0f, 1f)] float freezeBurstHigh = 0.6f;
    [SerializeField] float freezeBurstDuration = 0.3f;
    [SerializeField, Range(0f, 1f)] float freezeHoldLow = 0.15f;   // 얼어 있는 동안 약한 떨림
    [SerializeField, Range(0f, 1f)] float freezeHoldHigh = 0.05f;
    private Coroutine rumbleRoutine;

    // 한 줄을 성공했을 때 캐릭터 위치 방식
    public enum LineClearMove
    {
        Stay,           // 처음 있던 자리에서 움직이지 않음 (기본)
        FirstWaypoint,  // 첫 번째 위치(waypoint 0)에 계속 있음
        Cycle           // 성공할 때마다 다음 위치로 이동 (기존 방식)
    }
    [Header("한 줄 성공 시 위치 / 회전")]
    [SerializeField] LineClearMove lineClearMove = LineClearMove.Stay;
    // 한 줄 성공할 때마다 waypoint의 회전값으로 캐릭터가 돎 (위치가 고정이어도 계속 순서대로 돎)
    [SerializeField] bool rotateByWaypoint = true;
    // 돌아가는 시간(초). 0이면 즉시 돎(기존 방식)
    [SerializeField] float rotateDuration = 0f;

    // 위치 이동
    [SerializeField] List<Transform> waypoints;
    // 각 지점 사이 대기 시간
    private int currentIndex = 0;

    void Awake()
    {
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();
    }

    #region 컨트롤러 진동
    private Gamepad GetGamepad()
    {
        // Blue = 0, Red = 1 (혼자 하기에서는 사람이 항상 1번 패드 = 0)
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        bool singlePlay = dm != null && dm.isSinglePlay;
        int playerIndex = (singlePlay || tonton_TeamSide == TonTon_TeamSide.Blue) ? 0 : 1;
        PadHelper.UpdateActivePad(playerIndex);
        return PadHelper.GetGamepad(playerIndex);
    }

    // 커맨드를 틀렸을 때 호출 (TonTon_CommandManager)
    public void RumbleWrong()
    {
        if (isAI) return;

        if (rumbleRoutine != null) StopCoroutine(rumbleRoutine);
        rumbleRoutine = StartCoroutine(RumbleRoutine(wrongRumbleLow, wrongRumbleHigh, wrongRumbleDuration));
    }

    // 얼었을 때 호출: 처음에 강하게 한 번, 이후 얼어 있는 동안 약하게 떨림
    public void RumbleFreeze(float totalDuration)
    {
        if (isAI) return;

        if (rumbleRoutine != null) StopCoroutine(rumbleRoutine);
        rumbleRoutine = StartCoroutine(FreezeRumbleRoutine(totalDuration));
    }

    IEnumerator FreezeRumbleRoutine(float totalDuration)
    {
        Gamepad pad = GetGamepad();
        if (pad == null) yield break;

        float burst = Mathf.Min(freezeBurstDuration, totalDuration);

        pad.SetMotorSpeeds(freezeBurstLow, freezeBurstHigh);
        yield return new WaitForSecondsRealtime(burst);

        float remain = totalDuration - burst;
        if (remain > 0f)
        {
            pad.SetMotorSpeeds(freezeHoldLow, freezeHoldHigh);
            yield return new WaitForSecondsRealtime(remain);
        }

        pad.SetMotorSpeeds(0f, 0f);
        rumbleRoutine = null;
    }

    IEnumerator RumbleRoutine(float low, float high, float duration)
    {
        Gamepad pad = GetGamepad();
        if (pad == null) yield break;

        pad.SetMotorSpeeds(low, high);
        yield return new WaitForSecondsRealtime(duration);
        pad.SetMotorSpeeds(0f, 0f);
        rumbleRoutine = null;
    }

    // 씬 이동 / 비활성화 시 진동이 남지 않게 정리
    void OnDisable()
    {
        Gamepad pad = GetGamepad();
        if (pad != null) pad.ResetHaptics();
    }
    #endregion

    #region 애니메이션 
    public void PlayWorkAnim()
    {
        animator.SetTrigger("isWork");
    }

    private void StopWorkAnim()
    {
        // 애니메이션 강제 전환
        animator.Play("Idle", 0, 0f);

        // 혹시 모를 트리거 예약 취소 
        animator.ResetTrigger("isWork");
    }

    public void PlayVictroyAnim()
    {
        animator.SetTrigger("isVictroy");
    }

    public void PlayDefeatAnim()
    {
        animator.SetTrigger("isDefeat");
    }
    #endregion

    // 오디오
    public IEnumerator PlayWinnerClip()
    {
        yield return new WaitForSeconds(1f);
        audioSource.clip = WinnerClip;
        audioSource.Play();
    }

    public void PlayCommandClip()
    {
        audioSource.clip = CommandClip;
        audioSource.Play();
    }


    // 플레이어 위치 변경(게임 중 / 게임 끝나고)
    public void MoveToWayPoint()
    {
        if (TonTon_GameManager.Instance.tonton_GameDirection == TonTon_GameManager.TonTon_GameDirection.Start)
        {
            // 이번 성공에 해당하는 waypoint (성공할 때마다 순서대로 다음 칸)
            int waypointIndex = currentIndex;
            currentIndex = (currentIndex + 1) % waypoints.Count;

            // 위치
            switch (lineClearMove)
            {
                case LineClearMove.FirstWaypoint:
                    // 항상 첫 번째 위치에 있음
                    transform.position = waypoints[0].position;
                    break;

                case LineClearMove.Cycle:
                    // 성공할 때마다 해당 waypoint 위치로 이동 (기존 방식)
                    transform.position = waypoints[waypointIndex].position;
                    break;

                default:
                    // Stay: 위치는 그대로
                    break;
            }

            // 회전: 위치와 상관없이 waypoint의 회전값을 따라 돎
            if (rotateByWaypoint)
            {
                Quaternion targetRotation = waypoints[waypointIndex].rotation;

                if (rotateDuration > 0f)
                {
                    transform.DOKill();
                    transform.DORotateQuaternion(targetRotation, rotateDuration).SetEase(Ease.OutCubic);
                }
                else
                {
                    transform.rotation = targetRotation;
                }
            }

            // 한 줄 성공 애니메이션(망치질)
            PlayWorkAnim();
        }
        else
        {
            // 진행 중이던 회전 연출이 있으면 끝내고 종료 위치로
            transform.DOKill();

            transform.position = waypoints[3].position;
            transform.rotation = Quaternion.Euler(0, -180, 0);
            StopWorkAnim();
        }
    }
}