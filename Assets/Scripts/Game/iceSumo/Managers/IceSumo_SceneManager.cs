using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using DG.Tweening;

public class IceSumo_SceneManager : MonoBehaviour
{
    // 스크립트 참조
    private IceSumo_RoundManager iceSumo_RoundManager;

    void Awake()
    {
        iceSumo_RoundManager = GetComponent<IceSumo_RoundManager>();
    }


    #region 씬 이동
    // ------
    // 메뉴
    // ------
    public void GoBackMenu()
    {
        Time.timeScale = 1f;

        AudioListener.pause = false;

        DOTween.KillAll();
        
        SceneManager.LoadScene("MainMenuScene");
    }

    // ------
    // 재시작
    // ------
    public void RestartScene()
    {
        Time.timeScale = 1f;

        DOTween.KillAll();

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ------
    // 다음 씬 이동(게임 종료 후)
    // ------
    public IEnumerator MoveToScene()
    {
        // 5초 대기
        yield return new WaitForSeconds(5f);

        // 데이터 초기화
        if (iceSumo_RoundManager != null)
        {
            Debug.Log("iceSumo 라운드 데이터 초기화 되었습니다.");
            iceSumo_RoundManager.ResetData();
        }

        if (!Global_DirectionManager.Instance.isIndivisual)
        {
            // 스코어 맵 이동
            SceneManager.LoadScene("Score");
        }
        else
        {
            SceneManager.LoadScene("MainMenuScene");
        }
    }
    #endregion
}