using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using DG.Tweening;

public class Archering_SceneManager : MonoBehaviour
{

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

        if (!Global_DirectionManager.Instance.isIndivisual)
        {
            SceneManager.LoadScene("Score");
        }
        else
        {
            SceneManager.LoadScene("MainMenuScene");
        }
    }
    #endregion
}