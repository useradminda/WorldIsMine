using UnityEngine;

public class ShakeComponent : MonoBehaviour
{
    private Transform shakeBody;

    [Header("抖动")]
    [SerializeField] private float shakeDuration = 0.4f;
    [SerializeField] private float shakeAmount = 0.06f;
    [SerializeField] private float shakeFrequency = 20f;

    private Vector3 originalPos;

    private float shakeTime;
    private bool shakeState;

    private Vector3 shakeAxis;

    private void Awake()
    {
        shakeBody = transform;
        originalPos = shakeBody.localPosition;
    }

    public void SetShake(float shakeAmount = 0.06f)
    {
        this.shakeAmount = shakeAmount;
        shakeTime = 0f;
        shakeState = true;

        shakeAxis = new Vector3(Random.Range(0.7f, 1f), 0f, Random.Range(0.7f, 1f)).normalized;
    }

    private void Update()
    {
        if (!shakeState)
            return;

        shakeTime += Time.deltaTime;
        float t = shakeTime / shakeDuration;
        if (t >= 1f)
        {
            shakeState = false;
            shakeBody.localPosition = originalPos;
            return;
        }
        float decay = 1f - t;
        float wave = Mathf.Sin(shakeTime * shakeFrequency * Mathf.PI * 2f);
        Vector3 offset = decay * shakeAmount * wave * shakeAxis;
        shakeBody.localPosition = originalPos + offset;
    }
}

