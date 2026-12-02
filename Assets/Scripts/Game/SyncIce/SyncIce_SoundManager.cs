using UnityEngine;

public class SyncIce_SoundManager : MonoBehaviour
{
    public static SyncIce_SoundManager Instance;

    [Header("오디오 소스 (비워두면 자동 생성)")]
    public AudioSource sfxSource;
    public AudioSource urgentLoopSource;

    [Header("1. 카운트다운 효과음")]
    public AudioClip countdown5To1Clip;   // 5, 4, 3, 2, 1 연속 통파일 (1회 재생)
    public AudioClip countdownGoClip;     // GO! 단독 파일 (1회 재생)

    [Header("2. 인게임 블록 조작 효과음")]
    public AudioClip blockMoveClip;       // 블록 이동 (좌/우/아래)
    public AudioClip blockPlaceClip;      // 블록 설치 확정
    public AudioClip conflictWarningClip; // 보라색 협동 블록 방향 충돌

    [Header("3. 시간 임박 & 종료 알림 효과음")]
    public AudioClip urgentLoopClip;      // [수정] 10초 이하 진입 시 반복 재생할 '똑딱똑딱' 파일
    public AudioClip timeOverClip;        // [추가] 0초 타임오버 시 1회 재생할 '띠리링!' 파일

    [Header("4. 게임 종료 & 결과 연출 효과음")]
    public AudioClip scoreCountTickClip;  // 점수 카운트업 중 드르륵 소리
    public AudioClip stageClearClip;      // 클리어 팡파레
    public AudioClip stageFailClip;       // 실패 효과음
    public AudioClip blockCollapseClip;   // 3D 블록 오답 붕괴음

    [Header("5. UI 효과음")]
    public AudioClip uiNavClip;           // 결과 버튼 포커스 이동
    public AudioClip uiClickClip;         // 결과 버튼 결정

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

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
        }

        if (urgentLoopSource == null)
        {
            urgentLoopSource = gameObject.AddComponent<AudioSource>();
            urgentLoopSource.playOnAwake = false;
            urgentLoopSource.loop = true; // 10초 동안 무한 반복
        }

    }

    public void PlaySFX(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, volume);
    }

    // --- 외부 호출용 편의 메서드 ---
    public void PlayCountdown5To1() => PlaySFX(countdown5To1Clip, 1f);
    public void PlayCountdownGo() => PlaySFX(countdownGoClip, 1f);
    public void PlayBlockMove() => PlaySFX(blockMoveClip, 0.65f, Random.Range(0.95f, 1.05f));
    public void PlayBlockPlace() => PlaySFX(blockPlaceClip, 1f);
    public void PlayConflictWarning() => PlaySFX(conflictWarningClip, 0.85f);
    // --- 시간 임박 사운드 제어 (10초 진입 시 0.8배속으로 1회 재생) ---
    public void StartUrgentLoop()
    {
        if (urgentLoopClip == null || urgentLoopSource == null) return;
        if (urgentLoopSource.isPlaying) return;

        urgentLoopSource.clip = urgentLoopClip;
        urgentLoopSource.volume = 0.85f;
        urgentLoopSource.Play();
    }

    public void StopUrgentLoop()
    {
        if (urgentLoopSource != null && urgentLoopSource.isPlaying)
        {
            urgentLoopSource.Stop();
        }
    }

    public void PlayTimeOver() => PlaySFX(timeOverClip, 1f);

    void OnDisable()
    {
        StopUrgentLoop();
    }

    public void PlayScoreTick() => PlaySFX(scoreCountTickClip, 0.5f);
    public void PlayStageClear() => PlaySFX(stageClearClip, 1f);
    public void PlayStageFail() => PlaySFX(stageFailClip, 1f);
    public void PlayBlockCollapse() => PlaySFX(blockCollapseClip, 0.9f);
    public void PlayUINav() => PlaySFX(uiNavClip, 0.7f);
    public void PlayUIClick() => PlaySFX(uiClickClip, 1f);
}
