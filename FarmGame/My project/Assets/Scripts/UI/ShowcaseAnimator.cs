using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CuteSurvivors
{
    /// <summary>
    /// 选角色卡上的英雄动作：平时播待机，每隔几秒随机做一个招牌动作，做完平滑切回待机；
    /// 鼠标移上去时立刻做第一个招牌动作。直接用 PlayableGraph 两路混合做淡入淡出，不需要动画控制器。
    /// 另外让模型轻轻左右转身，不至于像钉在卡片上。用不受暂停影响的真实时间。
    /// </summary>
    public class ShowcaseAnimator : MonoBehaviour
    {
        const float Fade = 0.22f;

        Animator animator;
        AnimationClip idle;
        AnimationClip[] actions;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        int activeInput;            // 当前占主导的输入（0/1）
        float fadeT = 1f;           // 0→1 淡入进度
        AnimationClip playing;
        float playingSince, nextActionAt;
        int lastAction = -1;
        Transform pivot;            // 左右转身用的节点（模型的父节点）
        float yawSeed;

        public static ShowcaseAnimator Attach(Animator animator, Transform pivot, AnimationClip idle, AnimationClip[] actions)
        {
            if (animator == null || idle == null) return null;
            var s = animator.gameObject.AddComponent<ShowcaseAnimator>();
            s.pivot = pivot;
            s.Setup(animator, idle, actions);
            return s;
        }

        void Setup(Animator anim, AnimationClip idleClip, AnimationClip[] actionClips)
        {
            animator = anim;
            idle = idleClip;
            actions = actionClips ?? new AnimationClip[0];
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;

            graph = PlayableGraph.Create("Showcase_" + name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            AnimationPlayableOutput.Create(graph, "Showcase", animator).SetSourcePlayable(mixer);
            activeInput = 1;
            Play(idle, instant: true);
            yawSeed = Random.value * 10f;
            nextActionAt = Time.unscaledTime + Random.Range(0.8f, 2.2f);
            graph.Play();
            graph.Evaluate(0f);
            CenterOnHips();
        }

        /// <summary>
        /// 有的待机是侧身站（游侠拉弓），身体会偏离模型原点。按待机第一帧时髋部骨骼的位置，
        /// 把模型平移到转身节点正上方，人就站在舞台正中，左右转身也是绕着身体转。
        /// </summary>
        void CenterOnHips()
        {
            if (pivot == null) return;
            Transform hips = null;
            foreach (var t in animator.GetComponentsInChildren<Transform>())
                if (t.name.ToLowerInvariant().Contains("hips")) { hips = t; break; }
            if (hips == null) return;
            Vector3 local = pivot.InverseTransformPoint(hips.position);
            animator.transform.position -= pivot.TransformVector(new Vector3(local.x, 0f, local.z));
        }

        /// <summary>立刻做一个招牌动作（鼠标悬停时调用）。</summary>
        public void PlaySignature()
        {
            if (actions.Length > 0 && actions[0] != null) Play(actions[0], false);
        }

        void Play(AnimationClip clip, bool instant)
        {
            if (clip == null || !graph.IsValid()) return;
            int slot = 1 - activeInput;
            var old = mixer.GetInput(slot);
            if (old.IsValid())
            {
                graph.Disconnect(mixer, slot);
                old.Destroy();
            }
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetTime(0);
            playable.SetApplyFootIK(false);
            graph.Connect(playable, 0, mixer, slot);
            activeInput = slot;
            fadeT = instant ? 1f : 0f;
            playing = clip;
            playingSince = Time.unscaledTime;
            ApplyWeights();
        }

        void ApplyWeights()
        {
            float w = Mathf.SmoothStep(0f, 1f, fadeT);
            mixer.SetInputWeight(activeInput, w);
            mixer.SetInputWeight(1 - activeInput, 1f - w);
        }

        void Update()
        {
            if (!graph.IsValid()) return;
            float now = Time.unscaledTime;
            if (fadeT < 1f)
            {
                fadeT = Mathf.Min(1f, fadeT + Time.unscaledDeltaTime / Fade);
                ApplyWeights();
            }

            if (playing != idle)
            {
                // 招牌动作快做完了就淡回待机
                if (now - playingSince >= Mathf.Max(0.3f, playing.length - Fade)) Play(idle, false);
            }
            else if (now >= nextActionAt && actions.Length > 0)
            {
                // 随机挑一个和上一次不同的动作
                int pick = Random.Range(0, actions.Length);
                if (actions.Length > 1 && pick == lastAction) pick = (pick + 1) % actions.Length;
                lastAction = pick;
                if (actions[pick] != null) Play(actions[pick], false);
                nextActionAt = now + Random.Range(2.2f, 3.8f);
            }

            // 轻轻左右转身
            if (pivot != null) pivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(now * 0.7f + yawSeed) * 12f, 0f);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
