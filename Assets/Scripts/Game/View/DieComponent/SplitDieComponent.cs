using System.Collections.Generic;
using UnityEngine;

public class SplitDieComponent : DieBaseComponent
{
    private const int MinPieceCount = 8;
    private const int MaxPieceCount = 10;
    private const float GroundStayDuration = 1f;
    private const float ShardSpeedMin = 1.5f;
    private const float ShardSpeedMax = 4.5f;
    private const float ShardGravity = 7f;
    private const float GroundY = 0f;
    private const string SplitShaderName = "WorldIsMine/IceShatter";

    private readonly List<ShardMotion> shardMotions = new List<ShardMotion>();
    private readonly List<RendererState> hiddenRenderers = new List<RendererState>();
    private const string ShatterMaterialPath = "Effects/IceShatter";

    private GameObject piecesRoot;
    private float groundedStayElapsed;
    private float groundY;
    private bool playing;
    private bool fallbackDie;
    private float fallbackElapsed;
    private float fallbackDuration;

    protected override void EnterDieState()
    {
        groundedStayElapsed = 0f;
        playing = true;
        bool isSiegeVehicle = mUnitView.UnitLogic != null
            && mUnitView.UnitLogic.SoliderCfg != null
            && (mUnitView.UnitLogic.SoliderCfg.id == 107
                || mUnitView.UnitLogic.SoliderCfg.id == 108
                || mUnitView.UnitLogic.SoliderCfg.id == 207
                || mUnitView.UnitLogic.SoliderCfg.id == 208);
        Shader shardShader = LoadShatterShader();
        piecesRoot = MeshSplitUtility.AcquirePiecesRoot(mUnitView.name + "_IceShards", transform.position);
        groundY = GroundY;

        int pieceCount = Random.Range(MinPieceCount, MaxPieceCount + 1);
        List<MeshSplitPiece> pieces = MeshSplitUtility.CreatePieces(
            mUnitView.gameObject,
            piecesRoot.transform,
            pieceCount,
            shardShader,
            Random.Range(1, int.MaxValue));
        if (pieces.Count == 0)
        {
            PlayFallbackDie();
            return;
        }

        HideOriginalRenderers();

        Vector3 origin = transform.position;
        for (int i = 0; i < pieces.Count; i++)
        {
            MeshSplitPiece piece = pieces[i];
            Vector3 direction = piece.GameObject.transform.position - origin;
            direction += Random.insideUnitSphere * 0.45f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = Random.onUnitSphere;
            }

            direction.Normalize();
            float speed = Random.Range(ShardSpeedMin, ShardSpeedMax);
            Vector3 angularVelocity = new Vector3(
                Random.Range(-180f, 180f),
                Random.Range(-180f, 180f),
                Random.Range(-180f, 180f));
            SetShardMaterial(piece.Renderer, isSiegeVehicle);
            shardMotions.Add(new ShardMotion(piece, direction * speed, angularVelocity));
        }
    }

    /// <summary>从打包资源读取碎裂着色器。发布后 Shader.Find 找不到未被引用的着色器。</summary>
    private Shader LoadShatterShader()
    {
        Material shatterMaterial = Resources.Load<Material>(ShatterMaterialPath);
        if (shatterMaterial != null && shatterMaterial.shader != null)
        {
            return shatterMaterial.shader;
        }

        Shader shader = Shader.Find(SplitShaderName);
        if (shader != null)
        {
            return shader;
        }

        return Shader.Find("Unlit/Color");
    }

    /// <summary>切不出碎片时改为播放倒地动作，避免身体停在原地后直接消失。</summary>
    private void PlayFallbackDie()
    {
        playing = false;
        fallbackDie = true;
        fallbackElapsed = 0f;
        fallbackDuration = Mathf.Max(0.5f, mUnitView.GetDieTime());
        PlayDieActionForDuration(fallbackDuration);
    }

    protected override void UpdateDie(float dt)
    {
        if (fallbackDie)
        {
            fallbackElapsed += dt;
            if (fallbackElapsed >= fallbackDuration)
            {
                fallbackDie = false;
                CycleUnitView();
            }
            return;
        }

        if (!playing)
        {
            return;
        }

        bool allGrounded = true;
        for (int i = 0; i < shardMotions.Count; i++)
        {
            ShardMotion motion = shardMotions[i];
            if (motion.Piece.GameObject == null)
            {
                continue;
            }

            if (!motion.Grounded)
            {
                motion.Velocity += Vector3.down * ShardGravity * dt;
                motion.Piece.GameObject.transform.position += motion.Velocity * dt;
                motion.Piece.GameObject.transform.Rotate(motion.AngularVelocity * dt, Space.Self);
                Bounds bounds = motion.Piece.Renderer.bounds;
                if (bounds.min.y <= groundY)
                {
                    motion.Piece.GameObject.transform.position += Vector3.up * (groundY - bounds.min.y);
                    motion.Velocity = Vector3.zero;
                    motion.Grounded = true;
                }
            }

            if (!motion.Grounded)
            {
                allGrounded = false;
            }
        }

        if (!allGrounded)
        {
            groundedStayElapsed = 0f;
            return;
        }

        groundedStayElapsed += dt;
        if (groundedStayElapsed < GroundStayDuration)
        {
            return;
        }

        playing = false;
        CleanupPieces();
        CycleUnitView();
    }

    private void HideOriginalRenderers()
    {
        Renderer[] renderers = mUnitView.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].transform.IsChildOf(piecesRoot.transform))
            {
                continue;
            }

            hiddenRenderers.Add(new RendererState(renderers[i], renderers[i].enabled));
            renderers[i].enabled = false;
        }
    }

    private void SetShardMaterial(Renderer renderer, bool isSiegeVehicle)
    {
        MaterialPropertyBlock propertyBlock = new MaterialPropertyBlock();
        propertyBlock.SetColor("_IceTint", new Color(0.42f, 0.82f, 1f, 1f));
        propertyBlock.SetColor("_CutColor", new Color(0.8f, 0.96f, 1f, 1f));

        propertyBlock.SetFloat("_ICEState", isSiegeVehicle ? 0f : 0.7f);
        propertyBlock.SetFloat("_CutStrength", isSiegeVehicle ? 0f : 0.95f);
        renderer.SetPropertyBlock(propertyBlock);
    }

    private void CleanupPieces()
    {
        for (int i = 0; i < hiddenRenderers.Count; i++)
        {
            if (hiddenRenderers[i].Renderer != null)
            {
                hiddenRenderers[i].Renderer.enabled = hiddenRenderers[i].WasEnabled;
            }
        }
        hiddenRenderers.Clear();

        for (int i = 0; i < shardMotions.Count; i++)
        {
            MeshSplitPiece piece = shardMotions[i].Piece;
            MeshSplitUtility.RecyclePiece(piece);
        }
        shardMotions.Clear();

        if (piecesRoot != null)
        {
            MeshSplitUtility.RecyclePiecesRoot(piecesRoot);
            piecesRoot = null;
        }
    }

    private void OnDestroy()
    {
        CleanupPieces();
    }

    private void OnDisable()
    {
        playing = false;
        CleanupPieces();
    }

    private sealed class ShardMotion
    {
        public readonly MeshSplitPiece Piece;
        public Vector3 Velocity;
        public readonly Vector3 AngularVelocity;
        public bool Grounded;

        public ShardMotion(MeshSplitPiece piece, Vector3 velocity, Vector3 angularVelocity)
        {
            Piece = piece;
            Velocity = velocity;
            AngularVelocity = angularVelocity;
        }
    }

    private sealed class RendererState
    {
        public readonly Renderer Renderer;
        public readonly bool WasEnabled;

        public RendererState(Renderer renderer, bool wasEnabled)
        {
            Renderer = renderer;
            WasEnabled = wasEnabled;
        }
    }
}
