using System;
using System.Collections.Generic;
using UnityEngine;

public static class MeshSplitUtility
{
    private const int MaxPooledPieceCount = 256;
    private const int MaxPooledRootCount = 32;
    private const int MaxPooledBakedMeshCount = 16;
    private static readonly Stack<GameObject> PiecePool = new Stack<GameObject>();
    private static readonly Stack<GameObject> RootPool = new Stack<GameObject>();
    private static readonly Stack<Mesh> BakedMeshPool = new Stack<Mesh>();
    private static readonly Dictionary<MaterialCacheKey, Material> MaterialCache = new Dictionary<MaterialCacheKey, Material>();

    public static GameObject AcquirePiecesRoot(string objectName, Vector3 position)
    {
        GameObject root = null;
        while (RootPool.Count > 0 && root == null)
        {
            root = RootPool.Pop();
        }

        if (root == null)
        {
            root = new GameObject(objectName);
        }
        else
        {
            root.name = objectName;
        }

        root.transform.SetParent(null, false);
        root.transform.position = position;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        root.SetActive(true);
        return root;
    }

    public static void RecyclePiecesRoot(GameObject root)
    {
        if (root == null)
        {
            return;
        }

        root.transform.SetParent(null, false);
        root.SetActive(false);
        if (RootPool.Count < MaxPooledRootCount)
        {
            RootPool.Push(root);
            return;
        }

        UnityEngine.Object.Destroy(root);
    }

    public static List<MeshSplitPiece> CreatePieces(GameObject sourceRoot, Transform piecesRoot, int pieceCount, Shader shardShader, int randomSeed)
    {
        List<MeshSplitPiece> pieces = new List<MeshSplitPiece>();
        if (sourceRoot == null || piecesRoot == null || shardShader == null)
        {
            return pieces;
        }

        System.Random random = new System.Random(randomSeed);
        bool hasPrimarySource = false;
        MeshFilter[] meshFilters = sourceRoot.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < meshFilters.Length; i++)
        {
            MeshFilter meshFilter = meshFilters[i];
            MeshRenderer meshRenderer = meshFilter.GetComponent<MeshRenderer>();
            if (meshRenderer == null || meshFilter.sharedMesh == null)
            {
                continue;
            }

            CreateSourcePieces(
                meshFilter.sharedMesh,
                meshFilter.transform.localToWorldMatrix,
                meshRenderer.sharedMaterials,
                piecesRoot,
                hasPrimarySource ? 1 : pieceCount,
                shardShader,
                random,
                pieces);
            hasPrimarySource = true;
        }

        SkinnedMeshRenderer[] skinnedRenderers = sourceRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinnedRenderers.Length; i++)
        {
            SkinnedMeshRenderer skinnedRenderer = skinnedRenderers[i];
            if (skinnedRenderer.sharedMesh == null)
            {
                continue;
            }

            Mesh bakedMesh = AcquireBakedMesh();
            bakedMesh.name = skinnedRenderer.name + "_SplitBaked";
            skinnedRenderer.BakeMesh(bakedMesh);
            CreateSourcePieces(
                bakedMesh,
                skinnedRenderer.transform.localToWorldMatrix,
                skinnedRenderer.sharedMaterials,
                piecesRoot,
                hasPrimarySource ? 1 : pieceCount,
                shardShader,
                random,
                pieces);
            hasPrimarySource = true;
            RecycleBakedMesh(bakedMesh);
        }

        return pieces;
    }

    private static Mesh AcquireBakedMesh()
    {
        Mesh mesh = null;
        while (BakedMeshPool.Count > 0 && mesh == null)
        {
            mesh = BakedMeshPool.Pop();
        }

        if (mesh == null)
        {
            mesh = new Mesh();
        }
        else
        {
            mesh.Clear();
        }

        return mesh;
    }

    private static void RecycleBakedMesh(Mesh mesh)
    {
        mesh.Clear();
        if (BakedMeshPool.Count < MaxPooledBakedMeshCount)
        {
            BakedMeshPool.Push(mesh);
            return;
        }

        UnityEngine.Object.Destroy(mesh);
    }

    private static void CreateSourcePieces(
        Mesh sourceMesh,
        Matrix4x4 localToWorld,
        Material[] sourceMaterials,
        Transform piecesRoot,
        int pieceCount,
        Shader shardShader,
        System.Random random,
        List<MeshSplitPiece> pieces)
    {
        Vector3[] sourceVertices = sourceMesh.vertices;
        int[] sourceTriangles = sourceMesh.triangles;
        if (!sourceMesh.isReadable || sourceVertices == null || sourceTriangles == null || sourceTriangles.Length < 3)
        {
            return;
        }

        Vector2[] sourceUvs = sourceMesh.uv;
        Vector3[] sourceNormals = sourceMesh.normals;
        int triangleCount = sourceTriangles.Length / 3;
        int actualPieceCount = Mathf.Clamp(pieceCount, 1, triangleCount);
        Vector3[] triangleCenters = new Vector3[triangleCount];
        for (int i = 0; i < triangleCount; i++)
        {
            int triangleOffset = i * 3;
            Vector3 a = localToWorld.MultiplyPoint3x4(sourceVertices[sourceTriangles[triangleOffset]]);
            Vector3 b = localToWorld.MultiplyPoint3x4(sourceVertices[sourceTriangles[triangleOffset + 1]]);
            Vector3 c = localToWorld.MultiplyPoint3x4(sourceVertices[sourceTriangles[triangleOffset + 2]]);
            triangleCenters[i] = (a + b + c) / 3f;
        }

        int[] seedTriangles = SelectSeedTriangles(triangleCenters, actualPieceCount, random);
        List<int>[] triangleGroups = new List<int>[actualPieceCount];
        for (int i = 0; i < actualPieceCount; i++)
        {
            triangleGroups[i] = new List<int>();
            triangleGroups[i].Add(seedTriangles[i]);
        }

        for (int i = 0; i < triangleCount; i++)
        {
            if (ContainsSeed(seedTriangles, i))
            {
                continue;
            }

            int nearestGroup = 0;
            float nearestDistance = float.MaxValue;
            for (int group = 0; group < seedTriangles.Length; group++)
            {
                float distance = (triangleCenters[i] - triangleCenters[seedTriangles[group]]).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestGroup = group;
                }
            }

            triangleGroups[nearestGroup].Add(i);
        }

        for (int group = 0; group < triangleGroups.Length; group++)
        {
            CreatePiece(
                sourceMesh,
                localToWorld,
                sourceMaterials,
                sourceVertices,
                sourceUvs,
                sourceNormals,
                sourceTriangles,
                triangleGroups[group],
                triangleCenters[seedTriangles[group]],
                piecesRoot,
                shardShader,
                pieces);
        }
    }

    private static int[] SelectSeedTriangles(Vector3[] centers, int count, System.Random random)
    {
        int[] seeds = new int[count];
        HashSet<int> selected = new HashSet<int>();
        for (int i = 0; i < count; i++)
        {
            int seed;
            do
            {
                seed = random.Next(centers.Length);
            }
            while (!selected.Add(seed));

            seeds[i] = seed;
        }

        return seeds;
    }

    private static bool ContainsSeed(int[] seeds, int triangleIndex)
    {
        for (int i = 0; i < seeds.Length; i++)
        {
            if (seeds[i] == triangleIndex)
            {
                return true;
            }
        }

        return false;
    }

    private static void CreatePiece(
        Mesh sourceMesh,
        Matrix4x4 localToWorld,
        Material[] sourceMaterials,
        Vector3[] sourceVertices,
        Vector2[] sourceUvs,
        Vector3[] sourceNormals,
        int[] sourceTriangles,
        List<int> triangleGroup,
        Vector3 worldCenter,
        Transform piecesRoot,
        Shader shardShader,
        List<MeshSplitPiece> pieces)
    {
        GameObject pieceObject = AcquirePieceObject(sourceMesh.name + "_IceShard", out MeshFilter meshFilter, out MeshRenderer meshRenderer);
        pieceObject.transform.SetParent(piecesRoot, true);
        pieceObject.transform.position = worldCenter;
        pieceObject.transform.rotation = Quaternion.identity;
        pieceObject.transform.localScale = Vector3.one;

        Mesh pieceMesh = meshFilter.sharedMesh;
        pieceMesh.Clear();
        pieceMesh.name = pieceObject.name + "_Mesh";
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        Matrix4x4 worldToPiece = pieceObject.transform.worldToLocalMatrix;
        Matrix4x4 normalMatrix = localToWorld;

        for (int i = 0; i < triangleGroup.Count; i++)
        {
            int triangleIndex = triangleGroup[i] * 3;
            for (int vertexIndex = 0; vertexIndex < 3; vertexIndex++)
            {
                int sourceIndex = sourceTriangles[triangleIndex + vertexIndex];
                Vector3 worldPosition = localToWorld.MultiplyPoint3x4(sourceVertices[sourceIndex]);
                vertices.Add(worldToPiece.MultiplyPoint3x4(worldPosition));
                Vector3 normal = sourceNormals != null && sourceNormals.Length == sourceVertices.Length
                    ? normalMatrix.MultiplyVector(sourceNormals[sourceIndex]).normalized
                    : Vector3.up;
                normals.Add(pieceObject.transform.InverseTransformDirection(normal));
                uvs.Add(sourceUvs != null && sourceUvs.Length == sourceVertices.Length ? sourceUvs[sourceIndex] : Vector2.zero);
                triangles.Add(vertices.Count - 1);
            }
        }

        pieceMesh.SetVertices(vertices);
        pieceMesh.SetNormals(normals);
        pieceMesh.SetUVs(0, uvs);
        pieceMesh.SetTriangles(triangles, 0, true);
        pieceMesh.RecalculateBounds();

        Material sourceMaterial = sourceMaterials != null && sourceMaterials.Length > 0 ? sourceMaterials[0] : null;
        Material shardMaterial = GetSharedShardMaterial(sourceMaterial, shardShader);
        meshRenderer.sharedMaterial = shardMaterial;
        pieces.Add(new MeshSplitPiece(pieceObject, meshRenderer, shardMaterial));
    }

    private static GameObject AcquirePieceObject(string objectName, out MeshFilter meshFilter, out MeshRenderer meshRenderer)
    {
        GameObject pieceObject = null;
        while (PiecePool.Count > 0 && pieceObject == null)
        {
            pieceObject = PiecePool.Pop();
        }

        if (pieceObject == null)
        {
            pieceObject = new GameObject(objectName);
            meshFilter = pieceObject.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = new Mesh();
            meshRenderer = pieceObject.AddComponent<MeshRenderer>();
        }
        else
        {
            pieceObject.name = objectName;
            meshFilter = pieceObject.GetComponent<MeshFilter>();
            meshRenderer = pieceObject.GetComponent<MeshRenderer>();
        }

        pieceObject.SetActive(true);
        return pieceObject;
    }

    public static void RecyclePiece(MeshSplitPiece piece)
    {
        if (piece == null || piece.GameObject == null)
        {
            return;
        }

        piece.Renderer.SetPropertyBlock(null);
        piece.Renderer.sharedMaterial = null;
        MeshFilter meshFilter = piece.GameObject.GetComponent<MeshFilter>();
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            meshFilter.sharedMesh.Clear();
        }

        piece.GameObject.transform.SetParent(null, false);
        piece.GameObject.SetActive(false);
        if (PiecePool.Count < MaxPooledPieceCount)
        {
            PiecePool.Push(piece.GameObject);
            return;
        }

        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            UnityEngine.Object.Destroy(meshFilter.sharedMesh);
        }
        UnityEngine.Object.Destroy(piece.GameObject);
    }

    private static Material GetSharedShardMaterial(Material sourceMaterial, Shader shardShader)
    {
        Texture sourceTexture = null;
        Texture iceTexture = null;
        Color sourceColor = Color.white;
        Color lightColor = Color.white;
        float lightScale = 1.2f;
        float halfLambertValue = 0.5f;
        if (sourceMaterial != null)
        {
            if (sourceMaterial.HasProperty("_MainTex"))
            {
                sourceTexture = sourceMaterial.GetTexture("_MainTex");
            }
            else if (sourceMaterial.HasProperty("_BaseMap"))
            {
                sourceTexture = sourceMaterial.GetTexture("_BaseMap");
            }

            if (sourceMaterial.HasProperty("_Color"))
            {
                sourceColor = sourceMaterial.GetColor("_Color");
            }

            if (sourceMaterial.HasProperty("_ICETex"))
            {
                iceTexture = sourceMaterial.GetTexture("_ICETex");
            }

            if (sourceMaterial.HasProperty("_LightColor"))
            {
                lightColor = sourceMaterial.GetColor("_LightColor");
            }

            if (sourceMaterial.HasProperty("_LightScale"))
            {
                lightScale = sourceMaterial.GetFloat("_LightScale");
            }

            if (sourceMaterial.HasProperty("_HalfLambertValue"))
            {
                halfLambertValue = sourceMaterial.GetFloat("_HalfLambertValue");
            }
        }

        MaterialCacheKey cacheKey = new MaterialCacheKey(shardShader, sourceTexture, iceTexture, sourceColor);
        if (MaterialCache.TryGetValue(cacheKey, out Material material) && material != null)
        {
            return material;
        }

        material = new Material(shardShader);

        material.enableInstancing = true;
        material.name = "IceShard_Shared_" + cacheKey.TextureId;
        if (sourceTexture != null && material.HasProperty("_MainTex"))
        {
            material.SetTexture("_MainTex", sourceTexture);
        }
        if (iceTexture != null && material.HasProperty("_ICETex"))
        {
            material.SetTexture("_ICETex", iceTexture);
        }
        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", sourceColor);
        }
        if (material.HasProperty("_LightColor"))
        {
            material.SetColor("_LightColor", lightColor);
        }
        if (material.HasProperty("_LightScale"))
        {
            material.SetFloat("_LightScale", lightScale);
        }
        if (material.HasProperty("_HalfLambertValue"))
        {
            material.SetFloat("_HalfLambertValue", halfLambertValue);
        }
        MaterialCache[cacheKey] = material;
        return material;
    }

    private readonly struct MaterialCacheKey : IEquatable<MaterialCacheKey>
    {
        public readonly int ShaderId;
        public readonly int TextureId;
        public readonly int IceTextureId;
        public readonly Color Color;

        public MaterialCacheKey(Shader shader, Texture texture, Color color)
            : this(shader, texture, null, color)
        {
        }

        public MaterialCacheKey(Shader shader, Texture texture, Texture iceTexture, Color color)
        {
            ShaderId = shader.GetInstanceID();
            TextureId = texture != null ? texture.GetInstanceID() : 0;
            IceTextureId = iceTexture != null ? iceTexture.GetInstanceID() : 0;
            Color = color;
        }

        public bool Equals(MaterialCacheKey other)
        {
            return ShaderId == other.ShaderId
                && TextureId == other.TextureId
                && IceTextureId == other.IceTextureId
                && Color.Equals(other.Color);
        }

        public override bool Equals(object obj)
        {
            return obj is MaterialCacheKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = ShaderId;
                hashCode = (hashCode * 397) ^ TextureId;
                hashCode = (hashCode * 397) ^ IceTextureId;
                hashCode = (hashCode * 397) ^ Color.GetHashCode();
                return hashCode;
            }
        }
    }
}

public sealed class MeshSplitPiece
{
    public readonly GameObject GameObject;
    public readonly Renderer Renderer;
    public readonly Material Material;

    public MeshSplitPiece(GameObject gameObject, Renderer renderer, Material material)
    {
        GameObject = gameObject;
        Renderer = renderer;
        Material = material;
    }
}
