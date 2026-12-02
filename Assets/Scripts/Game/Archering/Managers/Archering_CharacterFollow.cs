using UnityEngine;

public class Archering_CharacterFollow : MonoBehaviour
{
    [Header("투명도 설정")]
    [SerializeField, Range(0f, 1f)] float characterAlpha = 0.5f; // 캐릭터 투명도 (50%)

    private Vector3 baseAimOffset;
    private Quaternion baseRotation;
    private bool hasBaseAimOffset = false;
    private bool isAlphaApplied = false;

    void Awake()
    {
        ApplyCharacterAlpha(characterAlpha);
    }

    private void ApplyCharacterAlpha(float alpha)
    {
        if (isAlphaApplied) return;
        isAlphaApplied = true;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            Material[] mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null) continue;

                if (mat.HasProperty("_BaseColor"))
                {
                    Color c = mat.GetColor("_BaseColor");
                    c.a = alpha;
                    mat.SetColor("_BaseColor", c);
                }
                else if (mat.HasProperty("_Color"))
                {
                    Color c = mat.color;
                    c.a = alpha;
                    mat.color = c;
                }

                if (mat.HasProperty("_Surface"))
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = 3000;
                }
                else
                {
                    mat.SetFloat("_Mode", 3f);
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = 3000;
                }
            }
            r.materials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // 턴 시작 시 WayPoint 위치로 복귀 및 표시
    public void ResetToWayPoint(Transform wayPoint)
    {
        ApplyCharacterAlpha(characterAlpha);
        hasBaseAimOffset = false;

        if (wayPoint != null)
        {
            transform.SetPositionAndRotation(wayPoint.position, wayPoint.rotation);
            baseRotation = wayPoint.rotation;
        }

        gameObject.SetActive(true);
    }

    // 조준(Ready) 중 스톤 방향 각도(currentAngle)에 맞춰 캐릭터 위치와 시선 회전
    public void UpdateAimWithStone(Transform stone, float currentAngle)
    {
        if (stone == null || !gameObject.activeSelf) return;

        if (!hasBaseAimOffset)
        {
            baseAimOffset = transform.position - stone.position;
            baseRotation = transform.rotation;
            hasBaseAimOffset = true;
        }

        Quaternion aimRot = Quaternion.Euler(0f, -currentAngle, 0f);
        Vector3 rotatedOffset = aimRot * baseAimOffset;
        Vector3 desiredPos = stone.position + rotatedOffset;
        desiredPos.y = transform.position.y;

        transform.position = desiredPos;
        transform.rotation = aimRot * baseRotation;
    }
}