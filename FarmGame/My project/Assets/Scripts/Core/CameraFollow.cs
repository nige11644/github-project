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

        static CameraFollow instance;
        float shakeAmount;
        float shakeTimeLeft;
        float shakeDuration;
        Vector3 basePosition;

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>镜头抖一下。amount 是幅度（米），duration 是持续秒数。</summary>
        public static void Shake(float amount, float duration)
        {
            if (instance == null) return;
            if (amount < instance.shakeAmount && instance.shakeTimeLeft > 0f) return;
            instance.shakeAmount = amount;
            instance.shakeDuration = Mathf.Max(0.01f, duration);
            instance.shakeTimeLeft = instance.shakeDuration;
        }

        void Start()
        {
            transform.rotation = Quaternion.LookRotation(-offset);
            if (target != null) transform.position = target.position + offset;
            basePosition = transform.position;
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            float t = 1f - Mathf.Exp(-smooth * Time.deltaTime);
            basePosition = Vector3.Lerp(basePosition, desired, t);

            Vector3 shake = Vector3.zero;
            if (shakeTimeLeft > 0f)
            {
                shakeTimeLeft -= Time.unscaledDeltaTime;
                float strength = shakeAmount * Mathf.Clamp01(shakeTimeLeft / shakeDuration);
                shake = Random.insideUnitSphere * strength;
            }
            transform.position = basePosition + shake;
        }
    }
}
