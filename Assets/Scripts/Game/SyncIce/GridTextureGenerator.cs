using UnityEngine;
using UnityEngine.UI;

public class GridTextureGenerator : MonoBehaviour
{
    [Header("격자 텍스처 설정")]
    public int textureSize = 400;   // 400 x 400 px
    public int gridCount = 8;       // 8 x 8 칸
    public int lineThickness = 4;   // 선 두께 (잘 보이도록 4px로 설정)
    public Color lineColor = Color.white; // 선 색상: 흰색
    public Color bgColor = new Color(0f, 0f, 0f, 0.25f); // 배경: 어두운 반투명 (흰선이 잘 보이도록)

    [Header("적용할 대상")]
    public Renderer target3DRenderer; // 중앙 3D Quad의 MeshRenderer
    public RawImage targetRawImage;   // UI용 RawImage (필요 시)
    public Image targetUIImage;       // UI용 Image (필요 시)

    void Start()
    {
        Texture2D gridTex = CreateGridTexture();

        // 1. 3D 오브젝트(Quad)에 투명 머티리얼 적용 (Built-in & URP 모두 호환)
        if (target3DRenderer != null)
        {
            // Sprites/Default 셰이더는 조명 영향 없이 흰색 선과 투명도를 100% 깔끔하게 출력함
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.mainTexture = gridTex;
            target3DRenderer.material = mat;
        }

        // 2. UI RawImage에 적용
        if (targetRawImage != null)
        {
            targetRawImage.texture = gridTex;
        }

        // 3. UI Image(Sprite)에 적용
        if (targetUIImage != null)
        {
            Sprite gridSprite = Sprite.Create(
                gridTex,
                new Rect(0, 0, textureSize, textureSize),
                new Vector2(0.5f, 0.5f)
            );
            targetUIImage.sprite = gridSprite;
        }
    }

    public Texture2D CreateGridTexture()
    {
        Texture2D tex = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        int cellSize = textureSize / gridCount; // 400 / 8 = 50px

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                bool isOuterBorder = (x < lineThickness || x >= textureSize - lineThickness ||
                                      y < lineThickness || y >= textureSize - lineThickness);

                int modX = x % cellSize;
                int modY = y % cellSize;
                int halfThick = lineThickness / 2;

                bool isInnerLine = (modX <= halfThick || modX >= cellSize - halfThick ||
                                    modY <= halfThick || modY >= cellSize - halfThick);

                if (isOuterBorder || isInnerLine)
                {
                    tex.SetPixel(x, y, lineColor);
                }
                else
                {
                    tex.SetPixel(x, y, bgColor);
                }
            }
        }

        tex.Apply();
        return tex;
    }
}