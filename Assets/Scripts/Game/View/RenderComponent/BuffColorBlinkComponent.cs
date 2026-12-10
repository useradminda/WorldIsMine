using UnityEngine;

public class BuffColorBlinkComponent : MonoBehaviour
{
    private const float MaxBuffColorStrength = 0.4f;
    private const float BlinkCycleDuration = 1f;
    private static readonly Color BuffColor = new Color(1f, 1f, 0f, 1f);

    private RenderComponent renderComponent;
    private float elapsedTime;
    private bool isBlinking;

    private void Awake()
    {
        renderComponent = gameObject.GetOrAddComponentInChild<RenderComponent>();
    }

    private void Update()
    {
        if (!isBlinking)
        {
            return;
        }

        elapsedTime += Time.deltaTime;
        float halfCycleDuration = BlinkCycleDuration * 0.5f;
        float strength = Mathf.PingPong(elapsedTime / halfCycleDuration, MaxBuffColorStrength);
        ApplyColorStrength(strength);
    }

    public void StartBlink()
    {
        if (renderComponent == null)
        {
            renderComponent = gameObject.GetOrAddComponentInChild<RenderComponent>();
        }

        elapsedTime = 0f;
        isBlinking = true;
        enabled = true;
        renderComponent.SetPropertyBlockColor("_BuffColor", BuffColor);
        ApplyColorStrength(0f);
    }

    public void StopBlink()
    {
        isBlinking = false;
        elapsedTime = 0f;
        ResetColor();
        enabled = false;
    }

    private void OnDisable()
    {
        isBlinking = false;
        elapsedTime = 0f;
        ResetColor();
    }

    private void ApplyColorStrength(float strength)
    {
        if (renderComponent == null)
        {
            return;
        }

        renderComponent.SetPropertyBlockColor("_BuffColor", BuffColor);
        renderComponent.SetPropertyBlockFloat("_BuffColorStrength", Mathf.Clamp(strength, 0f, MaxBuffColorStrength));
    }

    private void ResetColor()
    {
        if (renderComponent == null)
        {
            return;
        }

        renderComponent.SetPropertyBlockColor("_BuffColor", Color.white);
        renderComponent.SetPropertyBlockFloat("_BuffColorStrength", 0f);
    }
}
