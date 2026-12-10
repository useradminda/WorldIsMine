using System.Collections;
using UnityEngine;

public class RecycleGobComponent : MonoBehaviour
{
    private string prefabName = "";
    private float time = -1;
    private Coroutine recycleCoroutine;
    private bool isRecycling;

    public void SetRecycleGobTime(float time, string prefabName)
    {
        StopRecycleCoroutine();
        isRecycling = false;
        this.prefabName = prefabName;
        this.time = time;
        if (time > 0f)
        {
            recycleCoroutine = StartCoroutine(waitRecycle());
        }
    }

    private void OnDisable()
    {
        StopRecycleCoroutine();

        if (gameObject.activeSelf && !string.IsNullOrWhiteSpace(prefabName))
        {
            RecycleNow(false);
        }
    }

    private IEnumerator waitRecycle()
    {
        yield return new WaitForSeconds(time);
        recycleCoroutine = null;
        RecycleNow(true);
    }

    private void StopRecycleCoroutine()
    {
        if (recycleCoroutine != null)
        {
            StopCoroutine(recycleCoroutine);
            recycleCoroutine = null;
        }
    }

    private void RecycleNow(bool detachParent)
    {
        if (isRecycling || string.IsNullOrWhiteSpace(prefabName))
        {
            return;
        }

        isRecycling = true;
        if (detachParent)
        {
            transform.SetParent(null, true);
        }
        UnitViewFactory.RemoveGob(prefabName, gameObject);
        isRecycling = false;
    }
}
