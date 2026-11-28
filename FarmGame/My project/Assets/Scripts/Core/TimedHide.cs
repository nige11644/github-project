using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>显示一段时间后自动隐藏，用于挥砍、落雷这类一闪而过的特效。</summary>
    public class TimedHide : MonoBehaviour
    {
        float hideAt;

        public void Show(float seconds)
        {
            gameObject.SetActive(true);
            hideAt = Time.time + seconds;
        }

        void Update()
        {
            if (Time.time >= hideAt) gameObject.SetActive(false);
        }
    }
}
