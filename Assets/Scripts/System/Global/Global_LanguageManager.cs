using UnityEngine;
using System.Collections;
using UnityEngine.Localization.Settings;

public class Global_LanguageManager : MonoBehaviour
{
    // 싱글톤
    public static Global_LanguageManager Instance;

    // bool
    private bool isSwitching = false;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void OnClickChangeLanguage(string localeCode)
    {
        if (isSwitching) return;

        StartCoroutine(SwitchLanguageRoutine(localeCode));
    }

    private IEnumerator SwitchLanguageRoutine(string localeCode)
    {
        isSwitching = true;

        Debug.Log($"[Language] '{localeCode}' 언어로 전환을 시도합니다...");

        // 1. 유ニティローカライゼーションシステムの初期化が完了するまで安全に待機
        yield return LocalizationSettings.InitializationOperation;

        // 2. プロジェクト設定に対象の言語コードが登録されているか確認
        var targetLocale = LocalizationSettings.AvailableLocales.GetLocale(localeCode);

        if (targetLocale != null)
        {
            // 3. ゲームシステムで現在有効な言語をグローバルに変更
            LocalizationSettings.SelectedLocale = targetLocale;
            Debug.Log($"[Language] 전환 성공! 현재 언어: {targetLocale.LocaleName}");
        }
        else
        {
            Debug.LogError($"[Language] 에러: 프로젝트 설정에서 '{localeCode}' 언어팩을 찾을 수 없습니다. Localization 테이블 설정을 확인하세요.");
        }

        isSwitching = false;
    }
}