using UnityEngine;
using Unity.Netcode;

public class GrowingSphere : MonoBehaviour
{
    [SerializeField] float maxRadius = 10f;
    [SerializeField] float growTime = 1f;
    [SerializeField] bool destroyWhenDone = true;

    float timer;

    void Start() => transform.localScale = Vector3.zero;

    void Update()
    {
        timer += Time.deltaTime;
        float t = Mathf.Clamp01(timer / growTime);


        float eased = 1f - (1f - t) * (1f - t);

        transform.localScale = Vector3.one * (maxRadius * 2f * eased);

        if (t >= 1f && destroyWhenDone)
            Destroy(gameObject);
    }
}
