using UnityEngine;

public class SnowEscape_CrashEffect : MonoBehaviour
{
    // 파티클 참조
    [SerializeField] GameObject crashEffectPrefab;

    // 스크립트 참조 
    private SnowEscape_Player snowEscape_Player;

    void Awake()
    {
        snowEscape_Player = GetComponent<SnowEscape_Player>();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("tree"))
        {
            if (crashEffectPrefab == null) return;
            if (snowEscape_Player.isUlting) return;
            PlayCrashEffect(other);
        }
    }

    private void PlayCrashEffect(Collider hitCollider)
    {
        if (crashEffectPrefab == null) return;

        Vector3 spawnPosition = hitCollider.ClosestPoint(transform.position);
        Instantiate(crashEffectPrefab, spawnPosition, Quaternion.identity);
    }
}