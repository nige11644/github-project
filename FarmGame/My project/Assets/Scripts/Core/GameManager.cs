using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 一局的状态：主菜单（选角色）/ 战斗中 / 暂停 / 升级选择中 / 失败 / 胜利。负责计时、暂停和重开。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { CharacterSelect, Playing, Paused, LevelUp, GameOver, Victory, Shop }

        public static GameManager Instance { get; private set; }

        /// <summary>按 R 重开时触发，各系统在这里把自己重置。</summary>
        public static event Action Restarted;

        /// <summary>一局结束时触发，参数 true 表示胜利。用于结算金币、解锁角色。</summary>
        public static event Action<bool> RunEnded;

        public Transform Player { get; set; }
        public PlayerHealth PlayerHealth { get; set; }

        public State Current { get; private set; } = State.CharacterSelect;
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
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool pausePressed = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                             || (gamepad != null && gamepad.startButton.wasPressedThisFrame && Current != State.GameOver && Current != State.Victory);

            if (Current == State.Playing)
            {
                ElapsedTime += Time.deltaTime;
                if (pausePressed) Pause();
                return;
            }
            if (Current == State.Paused)
            {
                if (pausePressed) Resume();
                return;
            }

            if (Current != State.GameOver && Current != State.Victory) return;

            // 结算页：R / 手柄 Start 用同一个角色再来；C / 手柄 Select 回到主菜单。
            if ((keyboard != null && keyboard.rKey.wasPressedThisFrame) || (gamepad != null && gamepad.startButton.wasPressedThisFrame))
                Restart(false);
            else if ((keyboard != null && keyboard.cKey.wasPressedThisFrame) || (gamepad != null && gamepad.selectButton.wasPressedThisFrame))
                Restart(true);
        }

        /// <summary>选好角色、发好初始武器后调用，正式开始计时。</summary>
        public void BeginRun()
        {
            if (Current != State.CharacterSelect) return;
            ElapsedTime = 0f;
            Current = State.Playing;
            Time.timeScale = 1f;
        }

        public void Pause()
        {
            if (Current != State.Playing) return;
            Current = State.Paused;
            Time.timeScale = 0f;
        }

        public void Resume()
        {
            if (Current != State.Paused) return;
            Current = State.Playing;
            Time.timeScale = 1f;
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

        /// <summary>打开商店、祭坛等选择界面时暂停游戏。</summary>
        public void EnterShop()
        {
            if (Current != State.Playing) return;
            Current = State.Shop;
            Time.timeScale = 0f;
        }

        public void ExitShop()
        {
            if (Current != State.Shop) return;
            Current = State.Playing;
            Time.timeScale = 1f;
        }

        void OnVictory()
        {
            if (Current != State.Playing) return;
            Current = State.Victory;
            Time.timeScale = 1f;
            RunEnded?.Invoke(true);
        }

        public void OnPlayerDied()
        {
            if (Current != State.Playing) return;
            Current = State.GameOver;
            Time.timeScale = 1f;
            RunEnded?.Invoke(false);
        }

        /// <param name="chooseCharacter">true 回到选角界面；false 用同一个角色直接再来一局。</param>
        public void Restart(bool chooseCharacter)
        {
            ElapsedTime = 0f;
            Current = chooseCharacter ? State.CharacterSelect : State.Playing;
            Time.timeScale = 1f;
            Restarted?.Invoke();
        }
    }
}
