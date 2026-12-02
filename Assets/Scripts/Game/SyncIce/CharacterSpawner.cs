using UnityEngine;

public class CharacterSpawner : MonoBehaviour
{
    [Header("스폰 설정 (캐릭터 & 스폰 위치)")]
    public GameObject[] playerPrefabs;
    public Transform[] spawnPoints;
    public Vector3 spawnScale = new Vector3(2f, 2f, 2f);

    [Header("Animator 상태(State) 이름 설정")]
    public string redClearState = "ClearRed";   // 레드 성공 상태 이름
    public string redFailState = "FailRed";     // 레드 실패 상태 이름
    public string blueClearState = "ClearBlue"; // 블루 성공 상태 이름
    public string blueFailState = "FailBlue";   // 블루 실패 상태 이름

    public bool isRedInTheWorld = false;
    public bool isBlueInTheWorld = false;
    
    private Animator redAnimator;
    private Animator blueAnimator;

    // 플레이어 스폰 
    public void SpawnPlayer()
    {
        if (playerPrefabs == null || spawnPoints == null) return;

        int index = 0;
        foreach (Transform spawnPoint in spawnPoints)
        {
            if (index < playerPrefabs.Length && playerPrefabs[index] != null && spawnPoint != null)
            {
                // 1. 소환된 오브젝트를 변수에 저장
                GameObject spawnedPlayer = Instantiate(playerPrefabs[index], spawnPoint.position, spawnPoint.rotation);

                // 2. 크기를 (2, 2, 2)로 변경
                spawnedPlayer.transform.localScale = spawnScale;
            }
            index++;
        }

        FindPlayerInWorld();
    }

    // 스폰 상태 확인 및 Animator 컴포넌트 연결
    public void FindPlayerInWorld()
    {
        GameObject redObj = GameObject.FindGameObjectWithTag("Red");
        GameObject blueObj = GameObject.FindGameObjectWithTag("Blue");

        isRedInTheWorld = (redObj != null);
        isBlueInTheWorld = (blueObj != null);

        if (isRedInTheWorld) redAnimator = redObj.GetComponentInChildren<Animator>();
        if (isBlueInTheWorld) blueAnimator = blueObj.GetComponentInChildren<Animator>();
    }

    // 소환 직후 Idle 없이 클리어/실패 애니메이션 즉시 재생
    public void PlayPlayerAnim(bool isClear)
    {
        if (redAnimator == null || blueAnimator == null)
        {
            FindPlayerInWorld();
        }

        if (redAnimator != null)
        {
            string targetRedState = isClear ? redClearState : redFailState;
            redAnimator.Play(targetRedState, 0, 0f);
        }

        if (blueAnimator != null)
        {
            string targetBlueState = isClear ? blueClearState : blueFailState;
            blueAnimator.Play(targetBlueState, 0, 0f);
        }
    }
}