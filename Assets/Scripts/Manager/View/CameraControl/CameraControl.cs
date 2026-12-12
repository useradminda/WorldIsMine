using UnityEngine;
using ZTools;

public class CameraControl : MonoSingleton<CameraControl>
{
    public Transform CameraRig;
    public Camera MainCamera;

    [SerializeField]
    private float minRigZ = -140;
    [SerializeField]
    private float maxRigZ = 140;
    private float curRigZ = 0;
    private float tarRigZ = 0;

    [SerializeField]
    private float rigXSpeed = 1f;
    [SerializeField]
    private float minRigX = -40;
    private float curMinRigX = 0;
    [SerializeField]
    private float maxRigX = 40;
    private float curMaxRigX = 0;
    private float curRigX = 0;
    private float tarRigX = 0;

    [Header("横向拖动")]
    [SerializeField]
    private float rigZSpeed = 0.5f;
    [SerializeField]
    private bool invertHorizontalDrag = false;

    private bool isDragging;
    private Vector2 lastPointerPosition;

    public float ZoomSpeed = 1;
    private float curDis;
    private float tarDis;
    [SerializeField]
    private float maxForwardDis = 50;
    private Vector3 oriCameraPos;

    private void Awake()
    {
        curDis = 0;
        tarDis = 0;
        oriCameraPos = MainCamera.transform.localPosition;

        curRigX = 0;
        curRigZ = 0;
        tarRigX = 0;
        tarRigZ = 0;
    }

    private void Update()
    {
        HandleDrag();
        HandleZoom();
    }

    /// <summary>按设计宽高比计算相机视口，避免拉伸窗口后镜头穿帮。</summary>
    private void LockDesignViewport()
    {
        if (MainCamera == null || Screen.height <= 0)
        {
            return;
        }

        const float designAspect = 900f / 1600f;
        float windowAspect = (float)Screen.width / Screen.height;
        Rect viewport = new Rect(0f, 0f, 1f, 1f);
        if (windowAspect > designAspect)
        {
            float width = designAspect / windowAspect;
            viewport = new Rect((1f - width) * 0.5f, 0f, width, 1f);
        }
        else if (windowAspect < designAspect)
        {
            float height = windowAspect / designAspect;
            viewport = new Rect(0f, (1f - height) * 0.5f, 1f, height);
        }

        MainCamera.rect = viewport;
    }

    private void HandleDrag()
    {

        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                isDragging = true;
                lastPointerPosition = touch.position;
            }
            else if (isDragging && (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary))
            {
                ApplyHorizontalDrag(touch.position - lastPointerPosition);
                lastPointerPosition = touch.position;
            }
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                isDragging = false;
            }
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            isDragging = true;
            lastPointerPosition = Input.mousePosition;
        }
        else if (isDragging && Input.GetMouseButton(0))
        {
            ApplyHorizontalDrag((Vector2)Input.mousePosition - lastPointerPosition);
            ApplyVDrag((Vector2)Input.mousePosition - lastPointerPosition);
            lastPointerPosition = Input.mousePosition;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isDragging = false;
        }
    }

    private void ApplyHorizontalDrag(Vector2 screenDelta)
    {
        if (CameraRig == null || Mathf.Abs(screenDelta.x) < 0.001f)
            return;

        float direction = invertHorizontalDrag ? 1f : -1f;
        tarRigZ = CameraRig.transform.position.z + screenDelta.x * rigZSpeed * direction;
        tarRigZ = Mathf.Clamp(tarRigZ, Mathf.Min(minRigZ, maxRigZ), Mathf.Max(minRigZ, maxRigZ));

        CameraRig.transform.position = new Vector3(CameraRig.position.x, 0, tarRigZ);
    }

    private void ApplyVDrag(Vector2 screenDelta)
    {
        if (CameraRig == null || Mathf.Abs(screenDelta.y) < 0.001f)
            return;

        tarRigX = CameraRig.transform.position.x + screenDelta.y * rigXSpeed;
        curMinRigX = minRigX * curDis / (maxForwardDis - 0);
        curMaxRigX = maxRigX * curDis / (maxForwardDis - 0);
        tarRigX = Mathf.Clamp(tarRigX, Mathf.Min(curMinRigX, curMaxRigX), Mathf.Max(curMinRigX, curMaxRigX));

        CameraRig.transform.position = new Vector3(tarRigX, 0, CameraRig.position.z);
    }

     private void HandleZoom()
    {
        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) < 0.001f)
            return;
        float delta = wheel * 10;
        tarDis += delta;
        if (tarDis > maxForwardDis)
            tarDis = maxForwardDis;
        if (tarDis < 0)
            tarDis = 0;

    }

    /// <summary>同步镜头推拉，并把取景锁在 900×1600。</summary>
    private void LateUpdate()
    {
        lateUpdateZoom();
        LockDesignViewport();
    }

    private void lateUpdateZoom()
    {
        curDis = Mathf.Lerp(curDis, tarDis, Time.deltaTime * ZoomSpeed);
        MainCamera.transform.localPosition = oriCameraPos + MainCamera.transform.forward.normalized * curDis;
        if(Mathf.Abs(tarDis - curDis) > 0.001f)
        {
            curMinRigX = minRigX * curDis / (maxForwardDis - 0);
            curMaxRigX = maxRigX * curDis / (maxForwardDis - 0);
            tarRigX = Mathf.Clamp(tarRigX, Mathf.Min(curMinRigX, curMaxRigX), Mathf.Max(curMinRigX, curMaxRigX));
            CameraRig.transform.position = Vector3.Lerp(CameraRig.transform.position, new Vector3(tarRigX, 0, CameraRig.transform.position.z), Time.deltaTime * ZoomSpeed);
        }
    }

    private void lateUpdateRigPos()
    {
        CameraRig.transform.position = Vector3.Lerp(CameraRig.transform.position, new Vector3(tarRigX, 0, tarRigZ), Time.deltaTime);
    }

}
