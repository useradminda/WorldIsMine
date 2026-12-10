using System.Collections.Generic;
using UnityEngine;

public static class UITextureFactory
{
    private static readonly Dictionary<string, Texture> textureCache = new Dictionary<string, Texture>();
    private static readonly HashSet<string> missingTextureCache = new HashSet<string>();

    public static Texture Load(string resourcePath)
    {
        string cacheKey = NormalizePath(resourcePath);
        if (string.IsNullOrEmpty(cacheKey))
        {
            return null;
        }

        if (textureCache.TryGetValue(cacheKey, out Texture cachedTexture))
        {
            return cachedTexture;
        }

        if (missingTextureCache.Contains(cacheKey))
        {
            return null;
        }

        Texture texture = Resources.Load<Texture>(cacheKey);
        if (texture == null)
        {
            missingTextureCache.Add(cacheKey);
            return null;
        }

        textureCache[cacheKey] = texture;
        return texture;
    }

    public static void Remove(string resourcePath)
    {
        string cacheKey = NormalizePath(resourcePath);
        if (string.IsNullOrEmpty(cacheKey))
        {
            return;
        }

        textureCache.Remove(cacheKey);
        missingTextureCache.Remove(cacheKey);
    }

    public static void Clear()
    {
        textureCache.Clear();
        missingTextureCache.Clear();
    }

    private static string NormalizePath(string resourcePath)
    {
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            return string.Empty;
        }

        string path = resourcePath.Replace('\\', '/').Trim();
        if (path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - 4);
        }
        return path;
    }
}
