using UnityEngine;

// 파일 맨 위 (클래스 밖)
public enum MenuSide { Red, Blue }

public class Global_DirectionManager : MonoBehaviour
{
    // 싱글톤
    public static Global_DirectionManager Instance;

    // 맵 인덱스 
    public int SelectedMapIndex;

    // 모든 선택 상태
    public bool isIndivisual = false;

    // 클래스 안
    [Header("혼자 하기(AI 대전)")]
    public bool isSinglePlay = false;          // 혼자 하기 여부
    public MenuSide humanSide = MenuSide.Blue; // 사람이 고른 진영

    // 해당 진영을 AI가 조작하는지 (3단계 이후 각 게임에서 사용)
    public bool IsAI(MenuSide side)
    {
        return isSinglePlay && side != humanSide;
    }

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
}