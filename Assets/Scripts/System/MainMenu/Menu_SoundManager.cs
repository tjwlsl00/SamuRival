using UnityEngine;

public class Menu_SoundManager : MonoBehaviour
{
    private AudioSource audioSource;
    [SerializeField] AudioClip BtnClip;
    [SerializeField] AudioClip ReadyClip;
    [SerializeField] AudioClip RedVoicClip;
    [SerializeField] AudioClip BlueVoicClip;
    [SerializeField] AudioClip[] GameNameClips;
    [SerializeField] AudioClip TitleVoiceClip;                  // 타이틀 애니메이션 시작 시 흘릴 음성
    [SerializeField, Range(0f, 1f)] float titleVoiceVolume = 1f;
    [SerializeField] AudioClip CharSelectVoiceClip;             // 싱글플레이 캐릭터 선택 패널이 열릴 때 흘릴 음성
    [SerializeField, Range(0f, 1f)] float charSelectVoiceVolume = 1f;
    private bool isBluePlayed = false;
    private bool isRedPlayed = false;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void Start()
    {
        // 메인 메뉴 씬이 로드되면 타이틀 음성 재생
        PlayTitleVoiceClip();
    }

    public void PlayReadyClip(int PlayerNum)
    {
        bool isAlreadyPlayed = (PlayerNum == 0) ? isRedPlayed : isBluePlayed;

        if (isAlreadyPlayed) return;

        if (audioSource != null)
        {
            // 기본적인 레디음 
            audioSource.PlayOneShot(ReadyClip);

            switch (PlayerNum)
            {
                case 0:
                    if (RedVoicClip != null)
                        audioSource.PlayOneShot(RedVoicClip);
                    isRedPlayed = true;
                    break;
                case 1:
                    if (BlueVoicClip != null)
                        audioSource.PlayOneShot(BlueVoicClip);
                    isBluePlayed = true;
                    break;
            }
        }
    }

    public void PlayBtnClip()
    {
        if (audioSource != null && BtnClip != null)
        {
            audioSource.PlayOneShot(BtnClip, 0.5f);
        }
    }

    // 타이틀 애니메이션 시작 음성
    public void PlayTitleVoiceClip()
    {
        if (audioSource != null && TitleVoiceClip != null)
        {
            audioSource.PlayOneShot(TitleVoiceClip, titleVoiceVolume);
        }
    }

    // 캐릭터 선택 패널 오픈 음성 (플레이할 캐릭터를 선택해)
    public void PlayCharSelectVoiceClip()
    {
        if (audioSource != null && CharSelectVoiceClip != null)
        {
            audioSource.PlayOneShot(CharSelectVoiceClip, charSelectVoiceVolume);
        }
    }

    public void PlayGameNameClip(int currentIndex)
    {
        if (GameNameClips == null || currentIndex < 0 || currentIndex >= GameNameClips.Length)
            return;

        if (audioSource != null && GameNameClips[currentIndex] != null)
        {
            audioSource.PlayOneShot(GameNameClips[currentIndex], 0.7f);
        }
    }
}