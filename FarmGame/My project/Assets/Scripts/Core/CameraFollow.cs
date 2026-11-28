using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 斜俯视跟随镜头。阶段 1 先用这个简单版本，之后可以换成 Cinemachine。
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 16f, -11f);
        [Tooltip("数值越大跟得越紧")]
        public float smooth = 8f;

        void Start()
        {
            transform.rotation = Quaternion.LookRotation(-offset);
            if (target != null) transform.position = target.position + offset;
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            float t = 1f - Mathf.Exp(-smooth * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
        }
    }
}
