using UnityEngine;

public class IceSumo_CrashEffect : MonoBehaviour
{
    // 프리팹 연결
    [SerializeField] GameObject crashEffectPrefab;
    [SerializeField] string enemyTagName;

    private IceSumo_Player iceSumo_Player;

    void Awake()
    {
        iceSumo_Player = GetComponent<IceSumo_Player>();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (crashEffectPrefab == null) return;
        if (!collision.gameObject.CompareTag(enemyTagName)) return;
        if (!iceSumo_Player.isDashing) return;

        Rigidbody myRb = GetComponent<Rigidbody>();
        Rigidbody enemyRb = collision.gameObject.GetComponent<Rigidbody>();

        if (myRb != null && (enemyRb == null || myRb.linearVelocity.magnitude > enemyRb.linearVelocity.magnitude))
        {
            ContactPoint contact = collision.contacts[0];
            Instantiate(crashEffectPrefab, contact.point, Quaternion.LookRotation(contact.normal));
        }
    }
}