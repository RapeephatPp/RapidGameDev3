using System.Collections.Generic;
using UnityEngine;

public sealed class SunbeamSpriteContour
{
    public int texW;
    public int texH;
    public int pxMin;
    public int widthPx;
    public float vMinX;
    public float vMaxX;
    public float uvMinX;
    public float uvMaxX;
    public bool[] hasOpaque;
    public float[] topLocalY;
    public float[] bottomLocalY;
}

/// <summary>
/// Shared cached sprite alpha-contour sampler and camera frustum helper for SaloonWindowSunbeam.
/// </summary>
public static class SunbeamSpriteContourUtility
{
    private const byte AlphaThreshold = 64;

    private static readonly Dictionary<Texture2D, Color32[]> s_TexturePixelsCache = new Dictionary<Texture2D, Color32[]>();
    private static readonly Dictionary<Texture2D, Vector2Int> s_TextureSizeCache = new Dictionary<Texture2D, Vector2Int>();
    private static readonly Dictionary<Sprite, SunbeamSpriteContour> s_SpriteContourCache = new Dictionary<Sprite, SunbeamSpriteContour>();

    private static Camera s_MainCamera;
    private static float s_NextCameraFindTime = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearCachesOnDomainLoad()
    {
        s_TexturePixelsCache.Clear();
        s_TextureSizeCache.Clear();
        s_SpriteContourCache.Clear();
        s_MainCamera = null;
        s_NextCameraFindTime = -1f;
    }

    public static bool IsInCameraView(Vector3 pos, float width, float height)
    {
        if (!Application.isPlaying) return true;

        Camera cam = GetMainCamera();
        if (cam == null) return true;

        Vector3 camPos = cam.transform.position;
        float camHalfHeight = cam.orthographic ? cam.orthographicSize : 6f;
        float camHalfWidth = camHalfHeight * cam.aspect;

        const float margin = 2.0f;
        bool xOverlap = Mathf.Abs(pos.x - camPos.x) <= (camHalfWidth + width * 0.5f + margin);
        bool yOverlap = Mathf.Abs(pos.y - camPos.y) <= (camHalfHeight + height * 0.5f + margin);
        return xOverlap && yOverlap;
    }

    public static SunbeamSpriteContour GetOrBuildTopContour(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return null;

        if (s_SpriteContourCache.TryGetValue(sprite, out SunbeamSpriteContour cached))
        {
            return cached;
        }

        Vector2[] verts = sprite.vertices;
        Vector2[] uvs = sprite.uv;
        if (verts == null || uvs == null || verts.Length < 3 || verts.Length != uvs.Length)
        {
            s_SpriteContourCache[sprite] = null;
            return null;
        }

        float vMinX = float.MaxValue, vMaxX = float.MinValue;
        float vMinY = float.MaxValue, vMaxY = float.MinValue;
        float uvMinX = float.MaxValue, uvMaxX = float.MinValue;
        float uvMinY = float.MaxValue, uvMaxY = float.MinValue;

        for (int i = 0; i < verts.Length; i++)
        {
            Vector2 v = verts[i];
            Vector2 uv = uvs[i];
            if (v.x < vMinX) vMinX = v.x;
            if (v.x > vMaxX) vMaxX = v.x;
            if (v.y < vMinY) vMinY = v.y;
            if (v.y > vMaxY) vMaxY = v.y;

            if (uv.x < uvMinX) uvMinX = uv.x;
            if (uv.x > uvMaxX) uvMaxX = uv.x;
            if (uv.y < uvMinY) uvMinY = uv.y;
            if (uv.y > uvMaxY) uvMaxY = uv.y;
        }

        Color32[] pixels = GetTexturePixels(sprite.texture, out int texW, out int texH);
        if (pixels == null || pixels.Length == 0)
        {
            // Do not permanently cache null so GPU-not-ready textures can retry next frame
            return null;
        }

        int pxMin = Mathf.Clamp(Mathf.FloorToInt(uvMinX * texW + 0.001f), 0, texW - 1);
        int pxMax = Mathf.Clamp(Mathf.CeilToInt(uvMaxX * texW - 0.001f) - 1, 0, texW - 1);
        int pyMin = Mathf.Clamp(Mathf.FloorToInt(uvMinY * texH + 0.001f), 0, texH - 1);
        int pyMax = Mathf.Clamp(Mathf.CeilToInt(uvMaxY * texH - 0.001f) - 1, 0, texH - 1);

        int widthPx = Mathf.Max(1, pxMax - pxMin + 1);
        bool[] hasOpaque = new bool[widthPx];
        float[] topLocalY = new float[widthPx];
        float[] bottomLocalY = new float[widthPx];
        bool anyOpaque = false;

        float uvSpanY = Mathf.Max(1e-5f, uvMaxY - uvMinY);

        for (int x = 0; x < widthPx; x++)
        {
            int texX = Mathf.Clamp(pxMin + x, 0, texW - 1);
            int foundTopY = -1;
            int foundBotY = -1;

            for (int texY = pyMax; texY >= pyMin; texY--)
            {
                if (pixels[texY * texW + texX].a >= AlphaThreshold)
                {
                    foundTopY = texY;
                    break;
                }
            }

            if (foundTopY >= 0)
            {
                anyOpaque = true;
                for (int texY = pyMin; texY <= foundTopY; texY++)
                {
                    if (pixels[texY * texW + texX].a >= AlphaThreshold)
                    {
                        foundBotY = texY;
                        break;
                    }
                }

                hasOpaque[x] = true;
                float vTop = (foundTopY + 0.5f) / texH;
                float fracTop = (vTop - uvMinY) / uvSpanY;
                topLocalY[x] = Mathf.Lerp(vMinY, vMaxY, fracTop);

                float vBot = (foundBotY + 0.5f) / texH;
                float fracBot = (vBot - uvMinY) / uvSpanY;
                bottomLocalY[x] = Mathf.Lerp(vMinY, vMaxY, fracBot);
            }
        }

        SunbeamSpriteContour data = new SunbeamSpriteContour
        {
            texW = texW,
            texH = texH,
            pxMin = pxMin,
            widthPx = widthPx,
            vMinX = vMinX,
            vMaxX = vMaxX,
            uvMinX = uvMinX,
            uvMaxX = uvMaxX,
            hasOpaque = hasOpaque,
            topLocalY = topLocalY,
            bottomLocalY = bottomLocalY
        };

        if (anyOpaque || sprite.texture.isReadable)
        {
            s_SpriteContourCache[sprite] = data;
        }
        return data;
    }

    public static bool TrySampleSpriteColumn(
        SunbeamSpriteContour c,
        float localX,
        bool flipX,
        bool flipY,
        out float topYLocal,
        out float bottomYLocal)
    {
        topYLocal = 0f;
        bottomYLocal = 0f;
        if (c == null) return false;

        if (flipX) localX = -localX;
        if (localX < c.vMinX || localX > c.vMaxX) return false;

        float spanX = c.vMaxX - c.vMinX;
        float fracX = spanX > 1e-5f ? (localX - c.vMinX) / spanX : 0.5f;
        float u = Mathf.Lerp(c.uvMinX, c.uvMaxX, fracX);
        int col = Mathf.Clamp(Mathf.FloorToInt(u * c.texW) - c.pxMin, 0, c.widthPx - 1);

        if (!c.hasOpaque[col]) return false;

        if (flipY)
        {
            topYLocal = -c.bottomLocalY[col];
            bottomYLocal = -c.topLocalY[col];
        }
        else
        {
            topYLocal = c.topLocalY[col];
            bottomYLocal = c.bottomLocalY[col];
        }
        return true;
    }

    private static Color32[] GetTexturePixels(Texture2D tex, out int texW, out int texH)
    {
        if (s_TexturePixelsCache.TryGetValue(tex, out Color32[] cached) && cached != null)
        {
            Vector2Int sz = s_TextureSizeCache[tex];
            texW = sz.x;
            texH = sz.y;
            return cached;
        }

        texW = tex.width;
        texH = tex.height;
        Color32[] pixels;

        if (tex.isReadable)
        {
            pixels = tex.GetPixels32();
            s_TexturePixelsCache[tex] = pixels;
            s_TextureSizeCache[tex] = new Vector2Int(texW, texH);
            return pixels;
        }
        else
        {
            RenderTexture rt = RenderTexture.GetTemporary(texW, texH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;

            Texture2D readable = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, texW, texH), 0, 0);
            readable.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            pixels = readable.GetPixels32();
            if (Application.isPlaying)
            {
                Object.Destroy(readable);
            }
            else
            {
                Object.DestroyImmediate(readable);
            }

            bool hasAnyNonZeroAlpha = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > 0)
                {
                    hasAnyNonZeroAlpha = true;
                    break;
                }
            }

            if (!hasAnyNonZeroAlpha)
            {
                return null;
            }

            s_TexturePixelsCache[tex] = pixels;
            s_TextureSizeCache[tex] = new Vector2Int(texW, texH);
            return pixels;
        }
    }

    private static Camera GetMainCamera()
    {
        float now = Time.unscaledTime;
        if (s_MainCamera == null || now >= s_NextCameraFindTime)
        {
            s_MainCamera = Camera.main;
            s_NextCameraFindTime = now + 1.0f;
        }
        return s_MainCamera;
    }
}
