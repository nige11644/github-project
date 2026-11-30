using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 一局的状态：战斗中 / 升级选择中（暂停）/ 失败 / 胜利。负责计时、暂停和重开。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Playing, LevelUp, GameOver, Victory }

        public static GameManager Instance { get; private set; }

        /// <summary>按 R 重开时触发，各系统在这里把自己重置。</summary>
        public static event Action Restarted;

        public Transform Player { get; set; }
        public PlayerHealth PlayerHealth { get; set; }

        public State Current { get; private set; } = State.Playing;
        public bool IsPlaying => Current == State.Playing;
        public float ElapsedTime { get; private set; }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void OnEnable() => EnemyManager.BossDefeated += OnVictory;
        void OnDisable() => EnemyManager.BossDefeated -= OnVictory;

        void Update()
        {
            if (Current == State.Playing)
            {
                ElapsedTime += Time.deltaTime;
                return;
            }

            if (Current != State.GameOver && Current != State.Victory) return;

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool restart = (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                        || (gamepad != null && gamepad.startButton.wasPressedThisFrame);
            if (restart) Restart();
        }

        /// <summary>升级时暂停游戏，弹出三选一。</summary>
        public void EnterLevelUp()
        {
            if (Current != State.Playing) return;
            Current = State.LevelUp;
            Time.timeScale = 0f;
        }

        public void ExitLevelUp()
        {
            if (Current != State.LevelUp) return;
            Current = State.Playing;
            Time.timeScale = 1f;
        }

        void OnVictory()
        {
            if (Current != State.Playing) return;
            Current = State.Victory;
            Time.timeScale = 1f;
        }

        public void OnPlayerDied()
        {
            if (Current != State.Playing) return;
            Current = State.GameOver;
            Time.timeScale = 1f;
        }

        void Restart()
        {
            ElapsedTime = 0f;
            Current = State.Playing;
            Time.timeScale = 1f;
            Restarted?.Invoke();
        }
    }
}
