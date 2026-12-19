/*
 * Created by jiadong chen
 * https://jiadong-chen.medium.com/
 * 用来烘焙动作贴图。烘焙对象使用Animation组件，并且在导入时设置Rig为Legacy
 */
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using System.Linq;

/// <summary>
/// 保存需要烘焙的动画的相关数据
/// </summary>
public struct AnimData
{
    #region FIELDS

    private int _vertexCount;
    private int _mapWidth;
    private readonly List<AnimationState> _animClips;
    private readonly List<AnimationState> _horseClips;
    private string _name;

    private Animation _animation;
    private Animation _horseAnim;
    private SkinnedMeshRenderer _skin;
    private SkinnedMeshRenderer _horseSkin;
    private readonly Mesh _humanMesh;
    private readonly Mesh _horseMesh;

    public List<MeshFilter> MeshList;
    public List<AnimationState> AnimationClips => _animClips;
    public List<AnimationState> HorseAnimClips => _horseClips;
    public int MapWidth => _mapWidth;
    public string Name => _name;

    #endregion

    /// <summary>记录角色和坐骑的动画、网格及附件，计算动画图宽度。</summary>
    public AnimData(Animation anim, Animation horseAnim, SkinnedMeshRenderer smr, SkinnedMeshRenderer horseSkin, string goName, GameObject _gob)
    {
        _vertexCount = smr.sharedMesh.vertexCount;
        _mapWidth = Mathf.NextPowerOfTwo(_vertexCount);
        _animClips = new List<AnimationState>(anim.Cast<AnimationState>());
        _horseClips = horseAnim != null ? new List<AnimationState>(horseAnim.Cast<AnimationState>()) : null;
        _animation = anim;
        _horseAnim = horseAnim;
        _skin = smr;
        _horseSkin = horseSkin;
        _humanMesh = new Mesh();
        _horseMesh = horseSkin != null ? new Mesh() : null;
        _name = goName;


        MeshList = new List<MeshFilter>();
        _vertexCount = 0;
        RecursivelyPrintTransformNames(_gob.transform);
        for(int i = 0; i < MeshList.Count; i++)
        {
            _vertexCount += MeshList[i].sharedMesh.vertexCount;
        }
        _vertexCount += smr.sharedMesh.vertexCount;
        if (horseSkin != null)
            _vertexCount += _horseSkin.sharedMesh.vertexCount;
        _mapWidth = Mathf.NextPowerOfTwo(_vertexCount);
    }

    #region METHODS

    /// <summary>播放骑手动作，并确保有坐骑时能采样对应动作。</summary>
    public void AnimationPlay(string animName)
    {
        _animation.Play(animName);
        if (_horseAnim && AnimMapBaker.ManAnimToHorseDic.TryGetValue(animName, out string horseAnimName))
        {
            if (!_horseAnim.Play(horseAnimName))
                throw new System.InvalidOperationException($"坐骑缺少动作 {horseAnimName}，请检查 Animation 组件。");
        }
    }

    /// <summary>采样当前时间并生成组合网格。</summary>
    public void SampleAnimAndBakeMesh(ref Mesh m, bool needCombineTex, Rect[] rectArray)
    {
        SampleAnim();
        BakeMesh(ref m, needCombineTex, rectArray);
    }

    /// <summary>按指定时间同步采样角色和坐骑。</summary>
    private void SampleAnim()
    {
        if (_animation == null)
        {
            Debug.LogError("animation is null!!");
            return;
        }

        _animation.Sample();
        if (_horseAnim != null)
        {
            _horseAnim.Sample();
        }
    }

    /// <summary>按骑手、坐骑和附加模型的固定顺序合并当前帧。</summary>
    private void BakeMesh(ref Mesh m, bool needCombineTex, Rect[] rectArray)
    {
        if (_skin == null)
        {
            Debug.LogError("skin is null!!");
            return;
        }

        List<CombineInstance> combineInstances = new List<CombineInstance>();
        _skin.BakeMesh(_humanMesh);
        if (needCombineTex)
        {
            _humanMesh.uv = RemapUV(_humanMesh.uv, rectArray[0]);
        }
        combineInstances.Add(new CombineInstance()
        {
            mesh = _humanMesh,
            transform = _skin.transform.localToWorldMatrix
        });

        if(_horseSkin != null)
        {
            _horseSkin.BakeMesh(_horseMesh);

            if (needCombineTex)
            {
                _horseMesh.uv = RemapUV(_horseMesh.uv, rectArray[1]);
            }

            combineInstances.Add(new CombineInstance()
            {
                mesh = _horseMesh,
                transform = _horseSkin.transform.localToWorldMatrix
            });
        }

        for (int i = 0; i < MeshList.Count;  i++)
        {
            combineInstances.Add(new CombineInstance()
            {
                mesh = MeshList[i].sharedMesh,
                transform = MeshList[i].transform.localToWorldMatrix
            });
        }

        m.CombineMeshes(combineInstances.ToArray(), true);
    }

    /// <summary>释放本次采样中复用的临时蒙皮网格。</summary>
    public void ReleaseSampleMeshes()
    {
        Object.DestroyImmediate(_humanMesh);
        Object.DestroyImmediate(_horseMesh);
    }

    /// <summary>收集参与合并的活动附件，保留层级顺序。</summary>
    public void RecursivelyPrintTransformNames(Transform parent)
    {
        if(parent.gameObject.activeInHierarchy == true && parent.GetComponent<MeshFilter>() != null)
        {
            MeshList.Add(parent.GetComponent<MeshFilter>());

        }
        foreach (Transform child in parent)
        {
            RecursivelyPrintTransformNames(child);
        }
    }

    /// <summary>
    /// UV重映射
    /// </summary>
    private static Vector2[] RemapUV(
        Vector2[] uvs,
        Rect rect)
    {
        Vector2[] result =
            new Vector2[uvs.Length];

        for (int i = 0; i < uvs.Length; i++)
        {
            result[i] = new Vector2(
                rect.x + uvs[i].x * rect.width,
                rect.y + uvs[i].y * rect.height
            );
        }

        return result;
    }

    /// <summary>查找当前骑手动作对应的坐骑动画。</summary>
    public AnimationState GetHorseAnimationState(AnimationState heroState)
    {
        if (HorseAnimClips == null)
        {
            return null;
        }
        else
        {
            if(HorseAnimClips.Count > 0)
            {
                var animName = heroState.name;
                if(AnimMapBaker.ManAnimToHorseDic.ContainsKey(animName))
                {
                    var horseAnimName = AnimMapBaker.ManAnimToHorseDic[animName];
                    for(int i = 0; i < HorseAnimClips.Count; i++)
                    {
                        if(horseAnimName == HorseAnimClips[i].name)
                        {
                            return HorseAnimClips[i];
                        }
                    }
                }
            }
        }
        return null;
    }

    #endregion


}

/// <summary>
/// 烘焙后的数据
/// </summary>
public struct BakedData
{
    #region FIELDS

    private readonly string _name;
    private readonly float _animLen;
    private readonly byte[] _rawAnimMap;
    private readonly int _animMapWidth;
    private readonly int _animMapHeight;
    public EActionType ActionType;

    private readonly Mesh _mesh;

    #endregion

    /// <summary>记录当前动作的像素数据和网格引用。</summary>
    public BakedData(EActionType actionType, string name, float animLen, Texture2D animMap, Mesh mesh)
    {
        _name = name;
        _animLen = animLen;
        _animMapHeight = animMap.height;
        _animMapWidth = animMap.width;
        _rawAnimMap = animMap.GetRawTextureData();
        _mesh = mesh;
        ActionType = actionType;
    }

    public int AnimMapWidth => _animMapWidth;

    public string Name => _name;

    public float AnimLen => _animLen;

    public byte[] RawAnimMap => _rawAnimMap;

    public int AnimMapHeight => _animMapHeight;

    public Mesh MeshData => _mesh; ////
}

/// <summary>
/// 烘焙器
/// </summary>
public class AnimMapBaker : System.IDisposable {

    #region FIELDS

    private AnimData? _animData = null;
    private Mesh _bakedMesh;
    private readonly List<BakedData> _bakedDataList = new List<BakedData>();
    private bool _needCombineTex = false;
    private Rect[] texRectArray;
    private Texture2D _temporaryAtlas;
    public int RiderVertexCount { get; private set; }
    public int MountVertexCount { get; private set; }

    public static Dictionary<string, string> ManAnimToHorseDic = new Dictionary<string, string>() {
        { "run",  "run" },
        { "wait", "wait" },
        { "die",  "die" },
        { "attack", "attack" },
        { "skill", "wait" },
        { "show", "wait" },
    };

    #endregion

    #region METHODS

    /// <summary>准备烘焙数据和图集布局，将主贴图交给导出窗口决定是否写入。</summary>
    public Texture2D SetAnimData(GameObject go, bool animationOnly = false)
    {
        var anim = go.GetComponent<Animation>();
        var mount = go.transform.Cast<Transform>().SingleOrDefault(child => child.gameObject.activeInHierarchy && IsMount(child));
        var horseAnim = mount ? mount.GetComponent<Animation>() : null;

        var horseSkin = mount ? mount.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(s => s != horseSkin);
        if (mount != null)
        {
            if (horseAnim == null || horseSkin == null)
                throw new System.InvalidOperationException("坐骑模型和动画不在同一坐骑节点下。");
            // 缺骨骼时 Unity 仍能输出网格，但受影响的马尾顶点会固定不动。
            var bones = horseSkin.bones;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null)
                    throw new System.InvalidOperationException($"坐骑 {horseSkin.name} 的 Bones[{i}] 为空，请先恢复骨骼绑定。");
            }
        }

        if(anim == null || smr == null)
        {
            throw new System.InvalidOperationException("请选择带有 Animation 和蒙皮模型的原始角色。");
        }
        RiderVertexCount = smr.sharedMesh.vertexCount;
        MountVertexCount = horseSkin == null ? 0 : horseSkin.sharedMesh.vertexCount;
        _bakedMesh = new Mesh();
        _animData = new AnimData(anim, horseAnim, smr, horseSkin, go.name, go);
        // 只更新顶点坐标时直接沿用旧网格的 UV，无需读取或重新打包主贴图。
        if (animationOnly)
            return null;
        // 完整烘焙保留精修图时，仍要按原流程计算人物和坐骑的图集区域。
        return GetBeCopyMainTex(smr, horseSkin);
    }

    /// <summary>释放未写入资源库的临时图集和网格。</summary>
    public void Dispose()
    {
        _animData?.ReleaseSampleMeshes();
        Object.DestroyImmediate(_temporaryAtlas);
        if (_bakedMesh != null && !EditorUtility.IsPersistent(_bakedMesh))
            Object.DestroyImmediate(_bakedMesh);
    }

    /// <summary>在内存中烘焙动作，校验通过后由导出窗口写入。</summary>
    public List<BakedData> Bake()
    {
        if(_animData == null)
        {
            Debug.LogError("bake data is null!!");
            return _bakedDataList;
        }

        //每一个动作都生成一个动作图
        foreach (var t in _animData.Value.AnimationClips)
        {
            if(!t.clip.legacy)
            {
                Debug.LogError(string.Format($"{t.clip.name} is not legacy!!"));
                continue;
            }

            BakePerAnimClip(t, _animData.Value.GetHorseAnimationState(t));
        }

        return _bakedDataList;
    }

    /// <summary>每个顶点对应一列，每帧对应一行，保存与目标资源相同的无多级纹理数据。</summary>
    private void BakePerAnimClip(AnimationState curAnim, AnimationState horseAnim)
    {
        float sampleTime = 0;
        int curClipFrame = Mathf.ClosestPowerOfTwo((int)(curAnim.clip.frameRate * curAnim.length));
        float perFrameTime = curAnim.length / curClipFrame;
        _animData.Value.AnimationPlay(curAnim.name);

        var animTex = new Texture2D(_animData.Value.MapWidth, curClipFrame, TextureFormat.RGBAHalf, false);
        try
        {
            for (var i = 0; i < curClipFrame; i++)
            {
                curAnim.time = sampleTime;
                if (horseAnim != null)
                    horseAnim.time = sampleTime;
                _animData.Value.SampleAnimAndBakeMesh(ref _bakedMesh, _needCombineTex, texRectArray);
                var vertices = _bakedMesh.vertices;
                for (var j = 0; j < vertices.Length; j++)
                {
                    var vertex = vertices[j];
                    animTex.SetPixel(j, i, new Color(vertex.x, vertex.y, vertex.z));
                }
                sampleTime += perFrameTime;
            }
            _bakedDataList.Add(new BakedData(GetActionTypeByAnimName(curAnim.name), curAnim.name, curAnim.clip.length, animTex, _bakedMesh));
        }
        finally
        {
            Object.DestroyImmediate(animTex);
        }
    }

    /// <summary>兼容原来的坐骑名称和原始坐骑预制体名称。</summary>
    internal static bool IsMount(Transform child)
    {
        return child.name.Contains("Horse") || child.name.StartsWith("Mount2_1", System.StringComparison.Ordinal);
    }

    /// <summary>将动画名称转换为运行时动作类型。</summary>
    public static EActionType GetActionTypeByAnimName(string animName)
    {
        // 空值直接返回None
        if (string.IsNullOrEmpty(animName))
            return EActionType.None;

        // 遍历所有枚举值
        foreach (EActionType actionType in System.Enum.GetValues(typeof(EActionType)))
        {        
            if (actionType == EActionType.None)
                continue;
            string enumStr = actionType.ToString();
            if (animName.ToLower().Contains(enumStr.ToLower()))
            {
                return actionType;
            }
        }
        return EActionType.None;
    }

    /// <summary>完整烘焙时生成角色与坐骑的合图及各自的归一化区域。</summary>
    public Texture2D GetBeCopyMainTex(SkinnedMeshRenderer smr, SkinnedMeshRenderer horseSkin)
    {
        if (horseSkin == null)
        {
            _needCombineTex = false;
            Texture2D oriTex = (Texture2D)smr.sharedMaterial.mainTexture;
            return oriTex;
        }
        _needCombineTex = smr.sharedMaterial.mainTexture != horseSkin.sharedMaterial.mainTexture ? true : false;
        if (_needCombineTex == false)
        {
            Texture2D oriTex = (Texture2D)smr.sharedMaterial.mainTexture;
            return oriTex;
        }
   
        Texture2D heroTex = (Texture2D)smr.sharedMaterial.mainTexture;
       
        Texture2D horseTex = (Texture2D)horseSkin.sharedMaterial.mainTexture;

        //int maxSize = Mathf.Max(heroTex.width, horseTex.width);
        if (_needCombineTex)
        {
            Texture2D atlas = _temporaryAtlas = new Texture2D(2048, 2048, TextureFormat.BGRA32, false, true);
            atlas.wrapMode = TextureWrapMode.Clamp;
            texRectArray = atlas.PackTextures(
                new Texture2D[]
                {
                    heroTex,
                    horseTex
                },
                4,
                2048
            );
            return atlas;
        }
        return (Texture2D)smr.sharedMaterial.mainTexture;
    }

    #endregion

}
