using UnityEngine;

namespace VirtualWindow
{
    /// <summary>Gentle spinning and floating, so the scene feels alive.</summary>
    public class DepthAnimator : MonoBehaviour
    {
        public Vector3 spinDegreesPerSecond;
        public Vector3 floatDistance;
        public float floatSeconds = 4f;
        Vector3 start;
        Quaternion startRotation;

        void Awake() { start = transform.localPosition; startRotation = transform.localRotation; }

        void Update()
        {
            float t = Time.time;
            transform.localPosition = start + floatDistance * Mathf.Sin(t * 2 * Mathf.PI / floatSeconds);
            transform.localRotation = startRotation * Quaternion.Euler(spinDegreesPerSecond * t);
        }
    }
}
