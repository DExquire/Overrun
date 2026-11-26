using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Overrun.Core;
using Overrun.Net;

namespace Overrun.UI
{
    /// <summary>Builds the canvas + EventSystem and switches between menu, HUD, pause, upgrade picker and game over.</summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager I { get; private set; }
        public static bool Paused { get; private set; }

        public Canvas Canvas { get; private set; }

        RectTransform root;
        MenuView menu;
        HudView hud;
        GameObject pausePanel;
        UpgradePickerView picker;
        GameOverView gameOver;
        bool inGame;

        public bool InGame => inGame;
        public bool BlocksGameplay => Paused || (picker != null && picker.Visible) || (gameOver != null && gameOver.Visible);

        void Awake() { I = this; }

        public void Build()
        {
            GameObject cgo = new GameObject("UI Canvas");
            Canvas = cgo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            CanvasScaler sc = cgo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)cgo.transform;

            if (EventSystem.current == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                UnityEngine.InputSystem.UI.InputSystemUIInputModule m = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                m.AssignDefaultActions();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            RectTransform hudRt = UIFactory.Rect(root, "HUD");
            UIFactory.Stretch(hudRt);
            hud = hudRt.gameObject.AddComponent<HudView>();
            hud.Build();

            picker = new UpgradePickerView(root);
            gameOver = new GameOverView(root);
            pausePanel = BuildPause();
            menu = new MenuView(root);
        }

        GameObject BuildPause()
        {
            Image dim = UIFactory.Panel(root, "Pause", new Color(0.02f, 0.02f, 0.05f, 0.65f), false);
            dim.raycastTarget = true;
            UIFactory.Stretch(dim.rectTransform);
            Image panel = UIFactory.Panel(dim.transform, "PausePanel", UIFactory.PanelColor);
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 660f));
            Text title = UIFactory.Label(panel.transform, "PAUSED", 64, TextAnchor.MiddleCenter, UIFactory.Gold, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(560f, 80f));
            Text sub = UIFactory.Label(panel.transform, "The horde doesn't wait - the game keeps running!", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(560f, 40f));

            Button resume = UIFactory.Btn(panel.transform, "RESUME", new Color(0.25f, 0.55f, 0.45f), () => SetPaused(false));
            UIFactory.Place((RectTransform)resume.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(440f, 76f));
            Button leave = UIFactory.Btn(panel.transform, "LEAVE TO MENU", new Color(0.65f, 0.35f, 0.25f), () =>
            {
                SetPaused(false);
                if (Bootstrap.I != null) Bootstrap.I.EndSession("You left the session");
            });
            UIFactory.Place((RectTransform)leave.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(440f, 76f));
            Button quit = UIFactory.Btn(panel.transform, "QUIT GAME", new Color(0.35f, 0.3f, 0.4f), () => Application.Quit());
            UIFactory.Place((RectTransform)quit.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(440f, 76f));

            Text help = UIFactory.Label(panel.transform, MenuView.ControlsText, 20, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.75f));
            UIFactory.Place(help.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(560f, 180f));
            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        public void SetPaused(bool p)
        {
            Paused = p && inGame;
            if (pausePanel != null) pausePanel.SetActive(Paused);
        }

        public void ShowMenu(string status)
        {
            inGame = false;
            Paused = false;
            if (pausePanel != null) pausePanel.SetActive(false);
            if (picker != null) picker.Hide();
            if (gameOver != null) gameOver.Hide();
            if (hud != null) hud.gameObject.SetActive(false);
            if (menu != null) menu.Show(status);
        }

        public void ShowGame()
        {
            inGame = true;
            Paused = false;
            if (menu != null) menu.Hide();
            if (picker != null) picker.Hide();
            if (gameOver != null) gameOver.Hide();
            if (hud != null)
            {
                hud.gameObject.SetActive(true);
                hud.ResetSession();
            }
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        public void SetMenuStatus(string s) { if (menu != null) menu.SetStatus(s); }

        public void Notify(string msg, Color c) { if (hud != null && inGame) hud.Notify(msg, c); }
        public void Announce(string big, string small, Color c) { if (hud != null && inGame) hud.Announce(big, small, c); }
        public void HurtFlash(float amount) { if (hud != null && inGame) hud.HurtFlash(amount); }
        public void CrosshairKick(float amount) { if (hud != null && inGame) hud.CrosshairKick(amount); }

        public void DamageNumber(Vector3 world, int amount, Color c, float scale, string prefix = "", string suffix = "")
        {
            if (hud != null && inGame) hud.DamageNumber(world, prefix + amount + suffix, c, scale);
        }

        public void ShowUpgradePicker() { if (picker != null && inGame) picker.Show(); }
        public void HideUpgradePicker() { if (picker != null) picker.Hide(); }
        public void ResolveUpgradePicker() { if (picker != null) picker.AutoPick(); }
        public void ShowGameOver() { if (gameOver != null && inGame) { SetPaused(false); gameOver.Show(); } }
        public void HideGameOver() { if (gameOver != null) gameOver.Hide(); }

        void Update()
        {
            if (!inGame)
            {
                if (!Cursor.visible) Cursor.visible = true;
                return;
            }
            if (GameInput.GetKeyDown(GKey.Escape) && (gameOver == null || !gameOver.Visible)) SetPaused(!Paused);
            if (picker != null) picker.Tick(Time.unscaledDeltaTime);
            if (gameOver != null) gameOver.Tick();
            bool showCursor = BlocksGameplay;
            if (Cursor.visible != showCursor) Cursor.visible = showCursor;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        }
    }
}
