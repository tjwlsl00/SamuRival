using UnityEngine;
using System.Collections;
using Unity.Cinemachine;

public class CameraManager : MonoBehaviour
{
    public static CameraManager Instance;

    // 카메라
    [SerializeField] CinemachineCamera vcamRed;
    [SerializeField] CinemachineCamera vcamBlue;
    [SerializeField] CinemachineCamera vcamRedWin;
    [SerializeField] CinemachineCamera vcamBlueWin;

    [Header("카메라 전환 설정")]
    // 비워 두면 씬에서 자동으로 찾음 (메인 카메라의 CinemachineBrain)
    [SerializeField] CinemachineBrain brain;
    // 공격/방어 시점 전환 (Cut = 즉시 전환, 회전 없음 / EaseInOut = 부드럽게)
    [SerializeField] CinemachineBlendDefinition.Styles turnBlendStyle = CinemachineBlendDefinition.Styles.EaseInOut;
    [SerializeField] float turnBlendTime = 0.6f;
    // 최종 승자 카메라 전환
    [SerializeField] CinemachineBlendDefinition.Styles finalBlendStyle = CinemachineBlendDefinition.Styles.EaseInOut;
    [SerializeField] float finalBlendTime = 1.2f;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (brain == null) brain = FindFirstObjectByType<CinemachineBrain>();

        // 평소(턴 전환) 블렌드 적용
        ApplyBlend(turnBlendStyle, turnBlendTime);
    }

    // 카메라끼리 전환되는 방식 설정
    private void ApplyBlend(CinemachineBlendDefinition.Styles style, float time)
    {
        if (brain == null) return;

        brain.DefaultBlend = new CinemachineBlendDefinition(style, time);
    }

    #region 카메라 시점 변경(플레이 중) / 최종 승자
    public void SwitchTurnAndCamera()
    {
        Debug.Log("카메라 전환 함수 호출됨!");

        if (TurnManager.Instance.red.currentPlayerDirection == Player.PlayerDirection.Attack)
        {
            vcamRed.Priority = 20;
            vcamBlue.Priority = 10;

            // 레드 턴 + 레드 카메라: 레드만 반투명
            TurnManager.Instance.red.SetCameraFade(true);
            TurnManager.Instance.blue.SetCameraFade(false);
        }
        else if (TurnManager.Instance.red.currentPlayerDirection == Player.PlayerDirection.Defense)
        {
            vcamRed.Priority = 10;
            vcamBlue.Priority = 20;

            // 블루 턴 + 블루 카메라: 블루만 반투명
            TurnManager.Instance.red.SetCameraFade(false);
            TurnManager.Instance.blue.SetCameraFade(true);
        }
    }

    public IEnumerator SwitchFinalCamera(int num)
    {
        Debug.Log("최종 카메라");

        yield return new WaitForSeconds(2f);

        // 승자 카메라 전환 방식 적용
        ApplyBlend(finalBlendStyle, finalBlendTime);

        // 승리/패배 연출이 보이도록 두 캐릭터 모두 원래대로
        TurnManager.Instance.red.SetCameraFade(false);
        TurnManager.Instance.blue.SetCameraFade(false);

        // 모든 카메라 우선순위 초기화
        vcamRed.Priority = 10;
        vcamBlue.Priority = 10;
        if(vcamRedWin != null) vcamRedWin.Priority = 10;
        if(vcamBlueWin != null) vcamBlueWin.Priority = 10;

        if (num == 0)
        {
            TurnManager.Instance.redAnimation.PlayWin();
            TurnManager.Instance.redAudio.PlayWinClip();

            if (vcamRedWin != null) vcamRedWin.Priority = 20;
        }
        else
        {
            TurnManager.Instance.blueAnimation.PlayWin();
            TurnManager.Instance.blueAudio.PlayWinClip();

            if (vcamBlueWin != null) vcamBlueWin.Priority = 20;
        }
    }
    #endregion
}