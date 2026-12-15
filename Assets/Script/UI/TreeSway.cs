// TreeSway.cs — tán cây đung đưa theo gió (FarmMapGenerator tự gắn vào object Canopy lúc gen cây).
// Gắn tay cũng được: kéo vào object tán cây, chỉnh amplitude/speed.
using UnityEngine;

public class TreeSway : MonoBehaviour
{
    [Tooltip("Biên độ lắc (độ)")]
    public float amplitude = 2.5f;
    [Tooltip("Tốc độ đung đưa")]
    public float speed = 1f;
    [Tooltip("Độ lệch ngang thêm (unit) — tán hơi nghiêng theo gió")]
    public float swayShift = 0.05f;

    Vector3 basePos;
    float phase;

    void Start()
    {
        basePos = transform.localPosition;
        // Pha lệch theo vị trí để cây không đung đưa đồng loạt
        phase = transform.position.x * 0.7f + transform.position.y * 1.3f;
    }

    void Update()
    {
        float s = Mathf.Sin(Time.time * speed + phase);
        transform.localRotation = Quaternion.Euler(0, 0, s * amplitude);
        transform.localPosition = basePos + new Vector3(s * swayShift, 0, 0);
    }
}
