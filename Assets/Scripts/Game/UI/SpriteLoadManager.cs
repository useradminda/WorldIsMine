using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;
using ZTools;

public class SpriteLoadManager : Singleton<SpriteLoadManager>
{
    private readonly Dictionary<string, SpriteAtlas> atlasCache = new Dictionary<string, SpriteAtlas>();
    private readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

    public SpriteLoadManager()
    {
    }

    public Sprite LoadFromAtlas(string atlasPath, string spriteName)
    {
        string cacheKey = atlasPath + "/" + spriteName;
        Sprite sprite;
        if (spriteCache.TryGetValue(cacheKey, out sprite))
        {
            return sprite;
        }

        SpriteAtlas atlas = LoadAtlas(atlasPath);
        if (atlas == null)
        {
            return null;
        }

        sprite = atlas.GetSprite(spriteName);
        if (sprite != null)
        {
            spriteCache[cacheKey] = sprite;
        }

        return sprite;
    }

    public Sprite LoadSprite(string spritePath)
    {
        Sprite sprite;
        if (spriteCache.TryGetValue(spritePath, out sprite))
        {
            return sprite;
        }

        sprite = Resources.Load<Sprite>(spritePath);
        if (sprite != null)
        {
            spriteCache[spritePath] = sprite;
        }

        return sprite;
    }

    public void ClearCache()
    {
        spriteCache.Clear();
        atlasCache.Clear();
    }

    private SpriteAtlas LoadAtlas(string atlasPath)
    {
        SpriteAtlas atlas;
        if (atlasCache.TryGetValue(atlasPath, out atlas))
        {
            return atlas;
        }

        atlas = Resources.Load<SpriteAtlas>(atlasPath);
        if (atlas != null)
        {
            atlasCache[atlasPath] = atlas;
        }

        return atlas;
    }
}
