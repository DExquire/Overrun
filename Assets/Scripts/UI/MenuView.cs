using UnityEngine;
using UnityEngine.UI;
using Overrun.Core;
using Overrun.Net;
using Overrun.Player;

namespace Overrun.UI
{
    /// <summary>Main menu: name, colour, Solo (+ AI buddies), Host, Join (IP), status line and controls.</summary>
    public class MenuView
    {
        public const string ControlsText =
            "WASD move  ·  MOUSE aim  ·  LMB shoot  ·  RMB / SPACE dodge roll\n" +
            "E (hold) revive  ·  R reload  ·  Q swap  ·  1-3 select weapon\n" +
            "ESC pause  ·  F8 cycle network lag simulation";

        readonly GameObject root;
        readonly InputField nameField;
        readonly InputField ipField;
        readonly Text status;
        readonly Text buddiesText;
        readonly Image[] swatches = new Image[PlayerManager.Palette.Length];
        int colorIndex;
        int buddies;

        public MenuView(RectTransform parent)
        {
            Image bg = UIFactory.Panel(parent, "Menu", new Color(0.03f, 0.02f, 0.06f, 0.3f), false);
            UIFactory.Stretch(bg.rectTransform);
            root = bg.gameObject;

            Text title = UIFactory.Label(root.transform, "OVERRUN", 156, TextAnchor.MiddleLeft, new Color(1f, 0.42f, 0.35f), FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(110f, -50f), new Vector2(1100f, 180f));
            Outline ol = title.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.25f, 0.05f, 0.2f, 0.95f);
            ol.effectDistance = new Vector2(4f, -4f);
            Text sub = UIFactory.Label(root.transform, "co-op arena survival for 1-4 players  ·  shoot, roll, revive, don't get overrun", 30, TextAnchor.MiddleLeft, UIFactory.Cream);
            UIFactory.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -225f), new Vector2(1400f, 50f));

            Image panel = UIFactory.Panel(root.transform, "MenuPanel", UIFactory.PanelColor);
            UIFactory.Place(panel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, -100f), new Vector2(660f, 700f));
            Transform p = panel.transform;

            Header(p, "YOUR NAME", -30f);
            string savedName = PlayerPrefs.GetString("overrun_name", "Survivor" + Random.Range(10, 99));
            nameField = UIFactory.Field(p, savedName, "your name");
            UIFactory.Place((RectTransform)nameField.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -75f), new Vector2(580f, 60f));

            Header(p, "HAT & BACKPACK COLOUR", -155f);
            colorIndex = Mathf.Clamp(PlayerPrefs.GetInt("overrun_color", Random.Range(0, PlayerManager.Palette.Length)), 0, PlayerManager.Palette.Length - 1);
            for (int i = 0; i < PlayerManager.Palette.Length; i++)
            {
                int idx = i;
                Button b = UIFactory.Btn(p, "", PlayerManager.Palette[i], () => SelectColor(idx));
                UIFactory.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-235f + i * 94f, -225f), new Vector2(74f, 56f));
                swatches[i] = b.GetComponent<Image>();
            }

            Header(p, "SOLO", -300f);
            Button solo = UIFactory.Btn(p, "PLAY SOLO", new Color(0.85f, 0.4f, 0.28f), OnSolo, 32);
            UIFactory.Place((RectTransform)solo.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-145f, -345f), new Vector2(290f, 74f));
            Button minus = UIFactory.Btn(p, "-", new Color(0.3f, 0.3f, 0.42f), () => SetBuddies(buddies - 1), 36);
            UIFactory.Place((RectTransform)minus.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(45f, -345f), new Vector2(56f, 74f));
            buddiesText = UIFactory.Label(p, "", 24, TextAnchor.MiddleCenter, UIFactory.Cream, FontStyle.Bold);
            UIFactory.Place(buddiesText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(150f, -345f), new Vector2(150f, 74f));
            Button plus = UIFactory.Btn(p, "+", new Color(0.3f, 0.3f, 0.42f), () => SetBuddies(buddies + 1), 36);
            UIFactory.Place((RectTransform)plus.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(255f, -345f), new Vector2(56f, 74f));

            Header(p, "CO-OP  (UDP port " + NetManager.DefaultPort + ")", -440f);
            Button host = UIFactory.Btn(p, "HOST GAME", new Color(0.55f, 0.3f, 0.75f), OnHost, 30);
            UIFactory.Place((RectTransform)host.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -485f), new Vector2(580f, 66f));
            ipField = UIFactory.Field(p, PlayerPrefs.GetString("overrun_ip", "127.0.0.1"), "127.0.0.1");
            UIFactory.Place((RectTransform)ipField.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-100f, -565f), new Vector2(380f, 64f));
            Button join = UIFactory.Btn(p, "JOIN", new Color(0.3f, 0.6f, 0.45f), OnJoin, 30);
            UIFactory.Place((RectTransform)join.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(195f, -565f), new Vector2(190f, 64f));

            status = UIFactory.Label(p, "", 22, TextAnchor.UpperCenter, new Color(1f, 0.75f, 0.5f));
            UIFactory.Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -642f), new Vector2(600f, 60f));

            Image help = UIFactory.Panel(root.transform, "Controls", new Color(0.07f, 0.06f, 0.11f, 0.65f));
            UIFactory.Place(help.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(760f, 330f));
            Text ht = UIFactory.Label(help.transform,
                "<b><color=#FFD27A>HOW TO PLAY</color></b>\n" +
                "Waves of grunts, runners, brutes and shooters pour out of the four gates. Stick together, " +
                "shoot red barrels for big booms, roll through attacks, grab coins / health / ammo between waves " +
                "and pick an upgrade every 3 waves. At 0 HP you're downed - a teammate holds E next to you to revive.\n\n" +
                ControlsText, 21, TextAnchor.UpperLeft, UIFactory.Cream);
            UIFactory.Stretch(ht.rectTransform, 22f);

            SelectColor(colorIndex);
            SetBuddies(Mathf.Clamp(PlayerPrefs.GetInt("overrun_buddies", 1), 0, 3));
        }

        static void Header(Transform p, string text, float y)
        {
            Text t = UIFactory.Label(p, text, 22, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.55f, 0.85f), FontStyle.Bold);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(580f, 30f));
        }

        void SetBuddies(int n)
        {
            buddies = Mathf.Clamp(n, 0, 3);
            if (buddiesText != null) buddiesText.text = buddies == 0 ? "NO BUDDIES" : buddies + (buddies == 1 ? " AI BUDDY" : " AI BUDDIES");
        }

        void SelectColor(int i)
        {
            colorIndex = i;
            for (int k = 0; k < swatches.Length; k++)
            {
                if (swatches[k] == null) continue;
                swatches[k].rectTransform.localScale = k == i ? Vector3.one * 1.15f : Vector3.one * 0.85f;
                Outline o = swatches[k].GetComponent<Outline>();
                if (o == null) o = swatches[k].gameObject.AddComponent<Outline>();
                o.effectColor = Color.white;
                o.effectDistance = new Vector2(3f, -3f);
                o.enabled = k == i;
            }
        }

        string PlayerName
        {
            get
            {
                string n = nameField.text.Trim();
                return string.IsNullOrEmpty(n) ? "Survivor" : n;
            }
        }

        Color PlayerColor => PlayerManager.Palette[colorIndex];

        void Save()
        {
            PlayerPrefs.SetString("overrun_name", PlayerName);
            PlayerPrefs.SetInt("overrun_color", colorIndex);
            PlayerPrefs.SetString("overrun_ip", ipField.text.Trim());
            PlayerPrefs.SetInt("overrun_buddies", buddies);
            PlayerPrefs.Save();
        }

        void OnSolo()
        {
            Save();
            Bootstrap.I.StartSolo(PlayerName, PlayerColor, buddies);
        }

        void OnHost()
        {
            Save();
            SetStatus("Starting host on UDP " + NetManager.DefaultPort + " ...");
            Bootstrap.I.HostGame(PlayerName, PlayerColor);
        }

        void OnJoin()
        {
            Save();
            string ip = ipField.text.Trim();
            if (string.IsNullOrEmpty(ip)) ip = "127.0.0.1";
            Bootstrap.I.JoinGame(ip, PlayerName, PlayerColor);
        }

        public void Show(string msg)
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            SetStatus(msg ?? "");
        }

        public void Hide() { root.SetActive(false); }

        public void SetStatus(string s) { if (status != null) status.text = s; }
    }
}
