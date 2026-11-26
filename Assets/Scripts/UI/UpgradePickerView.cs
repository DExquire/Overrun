using UnityEngine;
using UnityEngine.UI;
using Overrun.Core;
using Overrun.Player;

namespace Overrun.UI
{
    /// <summary>Local per-player "pick 1 of 3" upgrade cards shown during an upgrade break.</summary>
    public class UpgradePickerView
    {
        readonly GameObject root;
        readonly RectTransform[] cards = new RectTransform[3];
        readonly Text[] icons = new Text[3];
        readonly Text[] titles = new Text[3];
        readonly Text[] descs = new Text[3];
        readonly Image[] accents = new Image[3];
        readonly UpgradeType[] choices = new UpgradeType[3];
        readonly Text timer;
        float t;
        bool picked;

        public bool Visible => root != null && root.activeSelf;

        public UpgradePickerView(RectTransform parent)
        {
            Image dim = UIFactory.Panel(parent, "UpgradePicker", new Color(0.03f, 0.02f, 0.06f, 0.55f), false);
            dim.raycastTarget = true;
            UIFactory.Stretch(dim.rectTransform);
            root = dim.gameObject;

            Text title = UIFactory.Label(root.transform, "CHOOSE AN UPGRADE", 64, TextAnchor.MiddleCenter, UIFactory.Gold, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 90f));
            Outline o = title.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.25f, 0.05f, 0.15f, 0.9f);
            o.effectDistance = new Vector2(3f, -3f);
            timer = UIFactory.Label(root.transform, "", 26, TextAnchor.MiddleCenter, UIFactory.Cream);
            UIFactory.Place(timer.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 270f), new Vector2(1000f, 40f));

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Image card = UIFactory.Panel(root.transform, "Card" + i, new Color(0.1f, 0.08f, 0.16f, 0.95f));
                card.raycastTarget = true;
                UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 400f, -20f), new Vector2(360f, 470f));
                cards[i] = card.rectTransform;
                accents[i] = UIFactory.Panel(card.transform, "Accent", Color.white);
                UIFactory.Place(accents[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(328f, 150f));
                icons[i] = UIFactory.Label(accents[i].transform, "", 64, TextAnchor.MiddleCenter, new Color(0.08f, 0.05f, 0.12f), FontStyle.Bold);
                UIFactory.Stretch(icons[i].rectTransform);
                titles[i] = UIFactory.Label(card.transform, "", 32, TextAnchor.MiddleCenter, UIFactory.Cream, FontStyle.Bold);
                UIFactory.Place(titles[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(330f, 50f));
                descs[i] = UIFactory.Label(card.transform, "", 24, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.8f));
                UIFactory.Place(descs[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(310f, 110f));
                Button b = UIFactory.Btn(card.transform, "PICK  [" + (i + 1) + "]", new Color(0.35f, 0.25f, 0.55f), () => Pick(idx), 28);
                UIFactory.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(300f, 70f));
            }
            root.SetActive(false);
        }

        public void Show()
        {
            for (int i = 0; i < 3; i++)
            {
                UpgradeType u = (UpgradeType)Random.Range(0, PlayerStats.UpgradeCount);
                int guard = 0;
                while (guard++ < 20 && ((i > 0 && choices[0] == u) || (i > 1 && choices[1] == u)))
                    u = (UpgradeType)Random.Range(0, PlayerStats.UpgradeCount);
                choices[i] = u;
                Color c = PlayerStats.ColorOf(u);
                accents[i].color = c;
                icons[i].text = PlayerStats.Icon(u);
                titles[i].text = PlayerStats.Title(u);
                titles[i].color = Color.Lerp(c, Color.white, 0.4f);
                descs[i].text = PlayerStats.Desc(u);
                cards[i].localScale = Vector3.one * 0.01f;
            }
            t = 0f;
            picked = false;
            root.SetActive(true);
            root.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        /// <summary>The break ended before the player chose: take a random card instead of losing it.</summary>
        public void AutoPick()
        {
            if (Visible && !picked) Pick(Random.Range(0, 3));
            else Hide();
        }

        void Pick(int i)
        {
            if (picked) return;
            picked = true;
            if (PlayerManager.I != null) PlayerManager.I.LocalPickUpgrade(choices[i]);
            Hide();
        }

        public void Tick(float dt)
        {
            if (!Visible) return;
            t += dt;
            for (int i = 0; i < 3; i++)
            {
                float k = Mathf.Clamp01((t - i * 0.08f) / 0.3f);
                float s = k < 1f ? Mathf.Lerp(0.01f, 1.08f, k) : 1f + Mathf.Sin(Time.unscaledTime * 2f + i) * 0.012f;
                cards[i].localScale = Vector3.one * s;
            }
            GameSession gs = GameSession.I;
            if (gs != null)
            {
                timer.text = "Next wave in " + Mathf.CeilToInt(gs.PhaseTimer) + "s  -  keys 1 / 2 / 3 also work";
                if (gs.Phase == GamePhase.GameOver || gs.Phase == GamePhase.Idle) { Hide(); return; }
                // Grace period: a reordered/stale GameState (still "Wave") can arrive right after WaveCleared.
                // The WaveStart event normally resolves the picker; this is only the lost-event fallback.
                if (gs.Phase != GamePhase.Break && !picked && t > 1f) { Pick(0); return; }
            }
            if (!UIManager.Paused)
            {
                if (GameInput.GetKeyDown(GKey.Alpha1)) Pick(0);
                else if (GameInput.GetKeyDown(GKey.Alpha2)) Pick(1);
                else if (GameInput.GetKeyDown(GKey.Alpha3)) Pick(2);
            }
        }
    }
}
