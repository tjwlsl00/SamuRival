using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;
using DG.Tweening;

public class TonTon_SceneManger : MonoBehaviour
{
    private bool isChanged = false;

    void Update()
    {
        // 맵 전환 테스트 시 활용
        if (isChanged) return;
        if (Input.GetKeyDown(KeyCode.F1))
        {
            StartMoveToScene();
        }
    }

    #region 씬 이동
    public void GoBackMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        DOTween.KillAll();
        SceneManager.LoadScene("MainMenuScene");
    }

    public void RestartScene()
    {
        Time.timeScale = 1f;
        DOTween.KillAll();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 외부(TonTon_GameManager)에서 호출할 진입 함수
    public void StartMoveToScene()
    {
        if (isChanged) return;
        isChanged = true;
        StartCoroutine(MoveToScene());
    }

    public IEnumerator MoveToScene()
    {
        // Time.timeScale의 영향을 받지 않도록 Realtime 대기
        yield return new WaitForSecondsRealtime(5f);

        Time.timeScale = 1f;
        AudioListener.pause = false;
        DOTween.KillAll();

        bool isIndividual = Global_DirectionManager.Instance != null && Global_DirectionManager.Instance.isIndivisual;

        if (!isIndividual)
        {
            Debug.Log("Score 씬으로 이동");
            SceneManager.LoadScene("Score");
        }
        else
        {
            Debug.Log("MainMenuScene 씬으로 이동");
            SceneManager.LoadScene("MainMenuScene");
        }
    }
    #endregion
}