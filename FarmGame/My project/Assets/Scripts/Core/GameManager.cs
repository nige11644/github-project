using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 一局的状态：战斗中 / 失败。负责计时、重开和临时 HUD。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Playing, GameOver }

        public static GameManager Instance { get; private set; }

        /// <summary>按 R 重开时触发，各系统在这里把自己重置。</summary>
        public static event Action Restarted;

        public Transform Player { get; set; }
        public PlayerHealth PlayerHealth { get; set; }

        public State Current { get; private set; } = State.Playing;
        public bool IsPlaying => Current == State.Playing;
        public float ElapsedTime { get; private set; }

        GUIStyle hudStyle;
        GUIStyle bigStyle;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (IsPlaying)
            {
                ElapsedTime += Time.deltaTime;
                return;
            }

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool restart = (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                        || (gamepad != null && gamepad.startButton.wasPressedThisFrame);
            if (restart) Restart();
        }

        public void OnPlayerDied()
        {
            if (!IsPlaying) return;
            Current = State.GameOver;
        }

        void Restart()
        {
            ElapsedTime = 0f;
            Current = State.Playing;
            Restarted?.Invoke();
        }

        // 阶段 1 的临时界面，阶段 2 会换成正式 HUD。
        void OnGUI()
        {
            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 22 };
                hudStyle.normal.textColor = Color.white;
                bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter };
                bigStyle.normal.textColor = Color.white;
            }

            int minutes = (int)(ElapsedTime / 60f);
            int seconds = (int)(ElapsedTime % 60f);
            float hp = PlayerHealth != null ? PlayerHealth.Current : 0f;
            float maxHp = PlayerHealth != null ? PlayerHealth.maxHealth : 0f;
            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            int alive = EnemyManager.Instance != null ? EnemyManager.Instance.ActiveCount : 0;

            GUI.Label(new Rect(20, 16, 600, 32), $"生命 {hp:0}/{maxHp:0}", hudStyle);
            GUI.Label(new Rect(20, 48, 600, 32), $"时间 {minutes:00}:{seconds:00}", hudStyle);
            GUI.Label(new Rect(20, 80, 600, 32), $"击杀 {kills}   场上怪物 {alive}", hudStyle);

            if (!IsPlaying)
            {
                GUI.Label(new Rect(0, Screen.height / 2f - 60, Screen.width, 120),
                    "你倒下了！按 R 重新开始", bigStyle);
            }
        }
    }
}
