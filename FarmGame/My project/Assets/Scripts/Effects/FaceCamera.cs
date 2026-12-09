using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>永远正对主镜头的小方片（魂晶、法球用）；spin 是绕自身法线慢慢转的速度（度/秒）。</summary>
    public class FaceCamera : MonoBehaviour
    {
        public float spin;
        float angle;
        static Transform cam;

        void OnEnable() => angle = Random.Range(0f, 360f);

        void LateUpdate()
        {
            if (cam == null)
            {
                if (Camera.main == null) return;
                cam = Camera.main.transform;
            }
            angle += spin * Time.deltaTime;
            transform.rotation = cam.rotation * Quaternion.Euler(0f, 0f, angle);
        }
    }
}
