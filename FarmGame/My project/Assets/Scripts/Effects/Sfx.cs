using System;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 原型音效：不用任何音频文件，开局时用代码合成几段短音（打中、捡宝石、升级、受伤、开箱、死亡）。
    /// 阶段 4 拿到正式音效素材后，可以把这里的 AudioClip 换成导入的文件。
    /// 同类声音有节流，几百只怪同时被打也不会炸耳朵。
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx instance;

        [Range(0f, 1f)] public float masterVolume = 0.5f;
        [Tooltip("同时能播放的声音数量")]
        public int voices = 12;

        const int SampleRate = 44100;

        AudioSource[] sources;
        int nextSource;
        AudioClip hitClip, deathClip, pickupClip, levelUpClip, hurtClip, chestClip;
        AudioClip dashClip, skillClip, ultimateClip, boomClip;
        float lastBoom, lastEmerge;
        AudioClip emergeClip;
        float lastHit, lastDeath, lastPickup;
        int pickupCombo;

        void Awake()
        {
            instance = this;
            sources = new AudioSource[Mathf.Max(1, voices)];
            for (int i = 0; i < sources.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                sources[i] = s;
            }

            var noise = new System.Random(12345);
            hitClip = Make("Hit", 0.07f, t =>
                ((float)noise.NextDouble() * 2f - 1f) * 0.6f * Mathf.Exp(-t * 55f) +
                Square(220f - t * 900f, t) * 0.3f * Mathf.Exp(-t * 40f));
            deathClip = Make("Death", 0.1f, t =>
                Mathf.Sin(2f * Mathf.PI * Glide(320f, 110f, t, 0.1f)) * Mathf.Exp(-t * 30f) * 0.7f);
            pickupClip = Make("Pickup", 0.09f, t =>
                Mathf.Sin(2f * Mathf.PI * 990f * t) * Mathf.Exp(-t * 35f) * 0.5f);
            levelUpClip = Make("LevelUp", 0.48f, t =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                int index = Mathf.Min(notes.Length - 1, (int)(t / 0.09f));
                float local = t - index * 0.09f;
                float decay = index == notes.Length - 1 ? Mathf.Exp(-local * 6f) : Mathf.Exp(-local * 18f);
                return Mathf.Sin(2f * Mathf.PI * notes[index] * t) * decay * 0.5f;
            });
            hurtClip = Make("Hurt", 0.18f, t =>
                Mathf.Sin(2f * Mathf.PI * Glide(180f, 70f, t, 0.18f)) * Mathf.Exp(-t * 14f) * 0.8f +
                ((float)noise.NextDouble() * 2f - 1f) * 0.25f * Mathf.Exp(-t * 30f));
            chestClip = Make("Chest", 0.6f, t =>
                (Mathf.Sin(2f * Mathf.PI * 1046.5f * t) + (t > 0.12f ? Mathf.Sin(2f * Mathf.PI * 1568f * t) : 0f))
                * Mathf.Exp(-t * 6f) * 0.35f);

            // 冲刺：一声短促的风声（噪声，越来越轻）。
            float lp = 0f;
            dashClip = Make("Dash", 0.2f, t =>
            {
                float n = (float)noise.NextDouble() * 2f - 1f;
                float cutoff = Mathf.Lerp(0.6f, 0.08f, t / 0.2f);
                lp += (n - lp) * cutoff;
                return lp * 1.6f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.2f));
            });
            // 技能：上扬的能量声。
            skillClip = Make("Skill", 0.3f, t =>
                (Mathf.Sin(2f * Mathf.PI * Glide(300f, 900f, t, 0.3f)) * 0.5f +
                 Mathf.Sin(2f * Mathf.PI * Glide(450f, 1350f, t, 0.3f)) * 0.2f) * Mathf.Exp(-t * 7f));
            // 大招：低沉的号角加闪亮的和弦。
            ultimateClip = Make("Ultimate", 0.9f, t =>
                (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.25f +
                 Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.15f * Mathf.Clamp01(t * 6f)) * Mathf.Exp(-t * 2.5f));
            // 爆炸：低频轰鸣加噪声。
            float lp2 = 0f;
            boomClip = Make("Boom", 0.5f, t =>
            {
                float n = (float)noise.NextDouble() * 2f - 1f;
                lp2 += (n - lp2) * 0.15f;
                return (lp2 * 1.8f + Mathf.Sin(2f * Mathf.PI * Glide(120f, 40f, t, 0.5f)) * 0.7f) * Mathf.Exp(-t * 7f);
            });
        }

        void BuildEmergeClip()
        {
            var noise = new System.Random(99);
            float lp = 0f;
            emergeClip = Make("Emerge", 0.35f, t =>
            {
                float n = (float)noise.NextDouble() * 2f - 1f;
                lp += (n - lp) * 0.25f;
                float crackle = noise.NextDouble() < 0.04 ? n * 0.6f : 0f;
                return (lp * 0.9f + crackle + Mathf.Sin(2f * Mathf.PI * Glide(90f, 50f, t, 0.35f)) * 0.4f)
                       * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));
            });
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ---------------- 对外接口 ----------------

        public static void Hit()
        {
            if (instance == null || Time.unscaledTime - instance.lastHit < 0.045f) return;
            instance.lastHit = Time.unscaledTime;
            instance.Play(instance.hitClip, 0.5f, UnityEngine.Random.Range(0.9f, 1.15f));
        }

        public static void Death()
        {
            if (instance == null || Time.unscaledTime - instance.lastDeath < 0.035f) return;
            instance.lastDeath = Time.unscaledTime;
            instance.Play(instance.deathClip, 0.45f, UnityEngine.Random.Range(0.85f, 1.2f));
        }

        /// <summary>连续捡宝石时音调越来越高。</summary>
        public static void Pickup()
        {
            if (instance == null) return;
            float now = Time.unscaledTime;
            if (now - instance.lastPickup < 0.025f) return;
            instance.pickupCombo = now - instance.lastPickup < 0.4f ? instance.pickupCombo + 1 : 0;
            instance.lastPickup = now;
            float pitch = 1f + Mathf.Min(instance.pickupCombo, 24) * 0.04f;
            instance.Play(instance.pickupClip, 0.35f, pitch);
        }

        public static void SetVolume(float volume)
        {
            if (instance != null) instance.masterVolume = Mathf.Clamp01(volume);
        }

        public static void LevelUp() => instance?.Play(instance.levelUpClip, 0.7f, 1f);
        public static void Hurt() => instance?.Play(instance.hurtClip, 0.8f, 1f);
        public static void Chest() => instance?.Play(instance.chestClip, 0.7f, 1f);
        public static void Dash() => instance?.Play(instance.dashClip, 0.6f, UnityEngine.Random.Range(0.95f, 1.1f));
        public static void Skill() => instance?.Play(instance.skillClip, 0.6f, 1f);
        public static void Ultimate() => instance?.Play(instance.ultimateClip, 0.8f, 1f);

        /// <summary>骷髅破土而出：低沉的土石声。同时冒出很多只时节流。</summary>
        public static void Emerge()
        {
            if (instance == null || Time.unscaledTime - instance.lastEmerge < 0.12f) return;
            instance.lastEmerge = Time.unscaledTime;
            if (instance.emergeClip == null) instance.BuildEmergeClip();
            instance.Play(instance.emergeClip, 0.35f, UnityEngine.Random.Range(0.85f, 1.15f));
        }

        public static void Boom()
        {
            if (instance == null || Time.unscaledTime - instance.lastBoom < 0.08f) return;
            instance.lastBoom = Time.unscaledTime;
            instance.Play(instance.boomClip, 0.7f, UnityEngine.Random.Range(0.85f, 1.1f));
        }

        // ---------------- 内部 ----------------

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource source = sources[nextSource];
            nextSource = (nextSource + 1) % sources.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * masterVolume);
        }

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                // 结尾 5 毫秒淡出，避免爆音。
                float fade = Mathf.Clamp01((seconds - t) / 0.005f);
                data[i] = Mathf.Clamp(wave(t) * fade, -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Square(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t) >= 0f ? 1f : -1f;

        /// <summary>频率从 from 滑到 to，返回已经走过的「相位/2π」，直接乘 2π 取 sin。</summary>
        static float Glide(float from, float to, float t, float duration)
        {
            float k = (to - from) / duration;
            return from * t + 0.5f * k * t * t;
        }
    }
}
