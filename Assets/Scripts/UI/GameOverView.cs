using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Overrun.Core;
using Overrun.Net;

namespace Overrun.UI
{
    /// <summary>Game over / stats screen: wave reached, kills + coins per player, Restart (host) / Menu.</summary>
    public class GameOverView
    {
        readonly GameObject root;
        readonly RectTransform panel;
        readonly Text sub;
        readonly Text table;
        readonly Text waitText;
        readonly GameObject restartBtn;
        readonly List<PlayerInfo> sorted = new List<PlayerInfo>();
        float shownAt;

        public bool Visible => root != null && root.activeSelf;

        public GameOverView(RectTransform parent)
        {
            Image dim = UIFactory.Panel(parent, "GameOver", new Color(0.05f, 0.01f, 0.04f, 0.72f), false);
            dim.raycastTarget = true;
            UIFactory.Stretch(dim.rectTransform);
            root = dim.gameObject;

            Image p = UIFactory.Panel(root.transform, "GameOverPanel", UIFactory.PanelColor);
            panel = p.rectTransform;
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 720f));

            Text title = UIFactory.Label(p.transform, "OVERRUN!", 110, TextAnchor.MiddleCenter, UIFactory.Red, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(780f, 130f));
            Outline o = title.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.2f, 0.02f, 0.08f, 0.95f);
            o.effectDistance = new Vector2(4f, -4f);
            sub = UIFactory.Label(p.transform, "", 32, TextAnchor.MiddleCenter, UIFactory.Cream, FontStyle.Bold);
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(760f, 50f));

            Image tbg = UIFactory.Panel(p.transform, "Table", new Color(1f, 1f, 1f, 0.06f));
            UIFactory.Place(tbg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(720f, 300f));
            table = UIFactory.Label(tbg.transform, "", 28, TextAnchor.UpperLeft, UIFactory.Cream);
            UIFactory.Stretch(table.rectTransform, 20f);

            Button restart = UIFactory.Btn(p.transform, "RESTART", new Color(0.3f, 0.6f, 0.45f), () =>
            {
                if (GameSession.I != null) GameSession.I.HostRestart();
            }, 32);
            UIFactory.Place((RectTransform)restart.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-180f, 40f), new Vector2(320f, 84f));
            restartBtn = restart.gameObject;
            waitText = UIFactory.Label(p.transform, "Waiting for the host to restart...", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
            UIFactory.Place(waitText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-180f, 40f), new Vector2(340f, 84f));
            Button menu = UIFactory.Btn(p.transform, "MAIN MENU", new Color(0.55f, 0.3f, 0.3f), () =>
            {
                if (Bootstrap.I != null) Bootstrap.I.EndSession(null);
            }, 32);
            UIFactory.Place((RectTransform)menu.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(180f, 40f), new Vector2(320f, 84f));

            root.SetActive(false);
        }

        public void Show()
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            shownAt = Time.unscaledTime;
            bool host = NetManager.I != null && NetManager.I.IsHost;
            restartBtn.SetActive(host);
            waitText.gameObject.SetActive(!host);
            Refresh();
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        void Refresh()
        {
            int wave = GameSession.I != null ? GameSession.I.Wave : 0;
            sub.text = "Your squad was overrun on wave " + wave;
            sorted.Clear();
            if (NetManager.I != null) sorted.AddRange(NetManager.I.Players.Values);
            sorted.Sort((a, b) => b.Kills.CompareTo(a.Kills));
            string s = "<b><color=#FFD27A>PLAYER                              KILLS      COINS</color></b>\n";
            for (int i = 0; i < sorted.Count; i++)
            {
                PlayerInfo pi = sorted[i];
                string name = pi.Name.Length > 18 ? pi.Name.Substring(0, 18) : pi.Name;
                string mvp = i == 0 && pi.Kills > 0 ? "  <color=#FFD27A>MVP</color>" : "";
                s += "<color=#" + ColorUtility.ToHtmlStringRGB(pi.Color) + ">●</color> " + name.PadRight(22) +
                     pi.Kills.ToString().PadLeft(6) + "      " + pi.Coins.ToString().PadLeft(5) + mvp + "\n";
            }
            table.text = s;
        }

        public void Tick()
        {
            if (!Visible) return;
            float t = Time.unscaledTime - shownAt;
            float k = Mathf.Clamp01(t / 0.35f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, 1f - (1f - k) * (1f - k));
            if (Mathf.Repeat(t, 1f) < Time.unscaledDeltaTime * 1.5f) Refresh();
        }
    }
}
