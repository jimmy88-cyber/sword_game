using UnityEngine;

public class OceanAnimator : MonoBehaviour
{
    public Vector2 scrollSpeed = new Vector2(0.055f, 0.025f);

    Material mat;

    void Start()
    {
        var r = GetComponent<Renderer>();
        if (r != null) mat = r.material;
    }

    void Update()
    {
        if (mat == null) return;
        Vector2 o = mat.GetTextureOffset("_BumpMap") + scrollSpeed * Time.deltaTime;
        o.x = Mathf.Repeat(o.x, 1f);
        o.y = Mathf.Repeat(o.y, 1f);
        mat.SetTextureOffset("_BumpMap", o);
    }
}
