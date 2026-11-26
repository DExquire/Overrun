using UnityEngine;
using UnityEngine.UI;
using Overrun.Core;
using Overrun.Net;
using Overrun.Player;
using Overrun.Weapons;
using Overrun.Rendering;

namespace Overrun.UI
{
    /// <summary>
    /// In-game HUD: HP / dodge, weapon & ammo, wave banner, coins + ping, squad list, announcements,
    /// notifications, crosshair, low-HP vignette, screen-projected name tags + revive rings, damage numbers.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        class TeamRow
        {
            public GameObject Root;
            public Image Pip;
            public Text Name, Status;
            public UIBar Hp;
        }

        class Tag
        {
            public RectTransform Root;
            public Text Name;
            public UIBar Hp;
            public Image RingBg, Bleed, Revive;
            public Text RingText;
        }

        class DmgNum
        {
            public Text T;
            public Vector3 World;
            public float Age = 99f;
            public float Scale = 1f;
            public Color C;
        }

        const int MaxRows = 8;
        const int MaxTags = 8;

        RectTransform rt;
        Text nameText, hpText, weaponName, ammoText, waveText, waveSub, coinText, netText;
        Text announce, announceSub, downedText, promptText;
        UIBar hpBar, reloadBar;
        readonly Image[] dodgePips = new Image[4];
        readonly Image[] slotBg = new Image[3];
        readonly Text[] slotText = new Text[3];
        readonly TeamRow[] rows = new TeamRow[MaxRows];
        readonly Tag[] tags = new Tag[MaxTags];
        readonly DmgNum[] nums = new DmgNum[48];
        int numNext;
        readonly Text[] feed = new Text[6];
        readonly float[] feedAge = new float[6];
        RectTransform cross;
        readonly RectTransform[] crossBars = new RectTransform[4];
        float crossKick;
        Image vignette;
        float hurt;
        float announceT = 99f;
        Color announceColor = Color.white;

        public void Build()
        {
            rt = (RectTransform)transform;

            vignette = UIFactory.SpriteImage(rt, "Vignette", UIFactory.Vignette, new Color(0.8f, 0.05f, 0.08f, 0f));
            UIFactory.Stretch(vignette.rectTransform);

            // Player panel (bottom-left)
            Image pp = UIFactory.Panel(rt, "PlayerPanel", UIFactory.PanelColor);
            UIFactory.Place(pp.rectTransform, Vector2.zero, Vector2.zero, new Vector2(32f, 32f), new Vector2(480f, 132f));
            nameText = UIFactory.Label(pp.transform, "", 26, TextAnchor.MiddleLeft, UIFactory.Cream, FontStyle.Bold);
            UIFactory.Place(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(430f, 34f));
            hpBar = new UIBar(pp.transform, "HP", new Color(0f, 0f, 0f, 0.5f), new Color(0.4f, 0.9f, 0.45f), true);
            UIFactory.Place(hpBar.Root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -50f), new Vector2(436f, 34f));
            hpText = UIFactory.Label(hpBar.Root, "", 22, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            UIFactory.Stretch(hpText.rectTransform);
            Text dl = UIFactory.Label(pp.transform, "ROLL", 18, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.6f), FontStyle.Bold);
            UIFactory.Place(dl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -96f), new Vector2(80f, 24f));
            for (int i = 0; i < dodgePips.Length; i++)
            {
                dodgePips[i] = UIFactory.Panel(pp.transform, "Pip" + i, new Color(0.6f, 0.85f, 1f));
                UIFactory.Place(dodgePips[i].rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(84f + i * 46f, -100f), new Vector2(38f, 16f));
            }

            // Weapon panel (bottom-right)
            Image wp = UIFactory.Panel(rt, "WeaponPanel", UIFactory.PanelColor);
            UIFactory.Place(wp.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-32f, 32f), new Vector2(530f, 166f));
            weaponName = UIFactory.Label(wp.transform, "", 28, TextAnchor.MiddleLeft, UIFactory.Gold, FontStyle.Bold);
            UIFactory.Place(weaponName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(260f, 40f));
            ammoText = UIFactory.Label(wp.transform, "", 50, TextAnchor.MiddleRight, Color.white, FontStyle.Bold);
            UIFactory.Place(ammoText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -4f), new Vector2(280f, 60f));
            reloadBar = new UIBar(wp.transform, "Reload", new Color(0f, 0f, 0f, 0.4f), new Color(1f, 0.8f, 0.35f), false);
            UIFactory.Place(reloadBar.Root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -72f), new Vector2(486f, 12f));
            for (int i = 0; i < 3; i++)
            {
                slotBg[i] = UIFactory.Panel(wp.transform, "Slot" + i, new Color(1f, 1f, 1f, 0.08f));
                UIFactory.Place(slotBg[i].rectTransform, Vector2.zero, Vector2.zero, new Vector2(22f + i * 164f, 18f), new Vector2(154f, 50f));
                slotText[i] = UIFactory.Label(slotBg[i].transform, "", 20, TextAnchor.MiddleCenter, UIFactory.Cream, FontStyle.Bold);
                UIFactory.Stretch(slotText[i].rectTransform);
            }

            // Wave banner (top-center)
            Image wv = UIFactory.Panel(rt, "WavePanel", UIFactory.PanelColor);
            UIFactory.Place(wv.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(460f, 104f));
            waveText = UIFactory.Label(wv.transform, "", 44, TextAnchor.MiddleCenter, UIFactory.Gold, FontStyle.Bold);
            UIFactory.Place(waveText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(440f, 56f));
            waveSub = UIFactory.Label(wv.transform, "", 24, TextAnchor.MiddleCenter, UIFactory.Cream);
            UIFactory.Place(waveSub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(440f, 32f));

            // Coins + net (top-right)
            Image st = UIFactory.Panel(rt, "Stats", UIFactory.PanelColor);
            UIFactory.Place(st.rectTransform, Vector2.one, Vector2.one, new Vector2(-32f, -24f), new Vector2(320f, 104f));
            coinText = UIFactory.Label(st.transform, "", 34, TextAnchor.MiddleLeft, UIFactory.Gold, FontStyle.Bold);
            UIFactory.Place(coinText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -8f), new Vector2(290f, 46f));
            netText = UIFactory.Label(st.transform, "", 19, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.65f));
            UIFactory.Place(netText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -58f), new Vector2(290f, 40f));

            // Squad list (top-left)
            for (int i = 0; i < MaxRows; i++)
            {
                TeamRow row = new TeamRow();
                Image bg = UIFactory.Panel(rt, "Team" + i, UIFactory.PanelColor);
                UIFactory.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -24f - i * 56f), new Vector2(380f, 50f));
                row.Root = bg.gameObject;
                row.Pip = UIFactory.SpriteImage(bg.transform, "Pip", UIFactory.Circle, Color.white);
                UIFactory.Place(row.Pip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(24f, 24f));
                row.Name = UIFactory.Label(bg.transform, "", 20, TextAnchor.MiddleLeft, UIFactory.Cream, FontStyle.Bold);
                UIFactory.Place(row.Name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(46f, -2f), new Vector2(200f, 28f));
                row.Hp = new UIBar(bg.transform, "Hp", new Color(0f, 0f, 0f, 0.5f), new Color(0.4f, 0.9f, 0.45f), false);
                UIFactory.Place(row.Hp.Root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(46f, 7f), new Vector2(190f, 12f));
                row.Status = UIFactory.Label(bg.transform, "", 18, TextAnchor.MiddleRight, UIFactory.Cream, FontStyle.Bold);
                UIFactory.Place(row.Status.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(130f, 40f));
                row.Root.SetActive(false);
                rows[i] = row;
            }

            // Name tags + revive rings
            for (int i = 0; i < MaxTags; i++)
            {
                Tag t = new Tag();
                t.Root = UIFactory.Rect(rt, "Tag" + i);
                UIFactory.Place(t.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 120f));
                t.Name = UIFactory.Label(t.Root, "", 20, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                UIFactory.Place(t.Name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(220f, 28f));
                t.Hp = new UIBar(t.Root, "Hp", new Color(0f, 0f, 0f, 0.55f), new Color(0.4f, 0.9f, 0.45f), true);
                UIFactory.Place(t.Hp.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(110f, 12f));
                t.RingBg = UIFactory.SpriteImage(t.Root, "RingBg", UIFactory.Ring, new Color(0f, 0f, 0f, 0.5f));
                UIFactory.Place(t.RingBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(76f, 76f));
                t.Bleed = UIFactory.RadialFill(t.Root, "Bleed", new Color(1f, 0.3f, 0.25f, 0.95f));
                UIFactory.Place(t.Bleed.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(76f, 76f));
                t.Revive = UIFactory.RadialFill(t.Root, "Revive", new Color(0.45f, 1f, 0.55f, 1f));
                UIFactory.Place(t.Revive.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(56f, 56f));
                t.RingText = UIFactory.Label(t.Root, "", 20, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                UIFactory.Place(t.RingText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(80f, 30f));
                t.Root.gameObject.SetActive(false);
                tags[i] = t;
            }

            // Damage numbers
            for (int i = 0; i < nums.Length; i++)
            {
                DmgNum d = new DmgNum();
                d.T = UIFactory.Label(rt, "", 30, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                UIFactory.Place(d.T.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 50f));
                Outline o = d.T.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.1f, 0f, 0.1f, 0.8f);
                o.effectDistance = new Vector2(2f, -2f);
                d.T.gameObject.SetActive(false);
                nums[i] = d;
            }

            // Announcements / prompts
            announce = UIFactory.Label(rt, "", 96, TextAnchor.MiddleCenter, UIFactory.Gold, FontStyle.Bold);
            UIFactory.Place(announce.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1600f, 130f));
            Outline ao = announce.gameObject.AddComponent<Outline>();
            ao.effectColor = new Color(0.2f, 0.04f, 0.15f, 0.9f);
            ao.effectDistance = new Vector2(4f, -4f);
            announceSub = UIFactory.Label(rt, "", 32, TextAnchor.MiddleCenter, UIFactory.Cream, FontStyle.Bold);
            UIFactory.Place(announceSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1400f, 50f));
            downedText = UIFactory.Label(rt, "", 34, TextAnchor.MiddleCenter, UIFactory.Red, FontStyle.Bold);
            UIFactory.Place(downedText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(1300f, 50f));
            promptText = UIFactory.Label(rt, "", 28, TextAnchor.MiddleCenter, UIFactory.Cream, FontStyle.Bold);
            UIFactory.Place(promptText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 186f), new Vector2(1100f, 40f));

            // Notification feed (left-middle)
            for (int i = 0; i < feed.Length; i++)
            {
                feed[i] = UIFactory.Label(rt, "", 22, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);
                UIFactory.Place(feed[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -120f - i * 32f), new Vector2(800f, 30f));
                feedAge[i] = 99f;
            }

            // Crosshair
            cross = UIFactory.Rect(rt, "Crosshair");
            UIFactory.Place(cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            Image dot = UIFactory.SpriteImage(cross, "Dot", UIFactory.Circle, Color.white);
            UIFactory.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7f, 7f));
            for (int i = 0; i < 4; i++)
            {
                Image bar = UIFactory.Panel(cross, "Bar" + i, Color.white);
                bool vertical = i < 2;
                UIFactory.Place(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, vertical ? new Vector2(5f, 16f) : new Vector2(16f, 5f));
                Shadow s = bar.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.7f);
                crossBars[i] = bar.rectTransform;
            }
        }

        public void ResetSession()
        {
            for (int i = 0; i < feed.Length; i++) { feed[i].text = ""; feedAge[i] = 99f; }
            for (int i = 0; i < nums.Length; i++) { nums[i].Age = 99f; nums[i].T.gameObject.SetActive(false); }
            announceT = 99f;
            hurt = 0f;
        }

        public void Notify(string msg, Color c)
        {
            for (int i = feed.Length - 1; i > 0; i--)
            {
                feed[i].text = feed[i - 1].text;
                feed[i].color = feed[i - 1].color;
                feedAge[i] = feedAge[i - 1];
            }
            feed[0].text = msg;
            feed[0].color = c;
            feedAge[0] = 0f;
        }

        public void Announce(string big, string small, Color c)
        {
            announce.text = big;
            announceSub.text = small;
            announceColor = c;
            announceT = 0f;
        }

        public void HurtFlash(float amount) { hurt = Mathf.Clamp01(hurt + 0.35f + amount * 0.5f); }
        public void CrosshairKick(float amount) { crossKick = Mathf.Clamp01(crossKick + 0.3f + amount * 2f); }

        public void DamageNumber(Vector3 world, string text, Color c, float scale)
        {
            DmgNum d = nums[numNext];
            numNext = (numNext + 1) % nums.Length;
            d.World = world + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.2f, 0.2f));
            d.Age = 0f;
            d.Scale = scale;
            d.C = c;
            d.T.text = text;
            d.T.color = c;
            d.T.gameObject.SetActive(true);
        }

        bool ToHud(Camera cam, Vector3 world, out Vector2 lp)
        {
            lp = Vector2.zero;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return false;
            Vector2 res = Vector2.zero;
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, new Vector2(sp.x, sp.y), null, out res);
            lp = res;
            return ok;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            PlayerManager pm = PlayerManager.I;
            NetManager nm = NetManager.I;
            GameSession gs = GameSession.I;
            Camera cam = CameraRig.I != null ? CameraRig.I.Cam : null;
            PlayerAvatar me = pm != null ? pm.Local : null;
            UIManager ui = UIManager.I;

            // --- player panel
            if (me != null)
            {
                nameText.text = me.Name + (me.Stats.Picks > 0 ? "  <color=#B9A6FF><size=18>x" + me.Stats.Picks + " upgrades</size></color>" : "");
                float frac = me.MaxHp > 0f ? me.Hp / me.MaxHp : 0f;
                hpBar.Set(frac, dt);
                hpBar.SetColor(me.Downed ? UIFactory.Red : Color.Lerp(new Color(1f, 0.35f, 0.3f), new Color(0.4f, 0.9f, 0.45f), Mathf.Clamp01(frac * 1.6f)));
                hpText.text = me.Dead ? "DEAD" : (me.Downed ? "DOWNED" : Mathf.CeilToInt(me.Hp) + " / " + Mathf.RoundToInt(me.MaxHp));
                for (int i = 0; i < dodgePips.Length; i++)
                {
                    bool has = i < me.DodgeMax;
                    dodgePips[i].gameObject.SetActive(has);
                    if (!has) continue;
                    float fill = Mathf.Clamp01(me.DodgeCharges - i);
                    dodgePips[i].color = fill >= 1f ? new Color(0.6f, 0.85f, 1f, 1f) : new Color(0.6f, 0.85f, 1f, 0.15f + fill * 0.35f);
                }

                WeaponSlot cur = me.Current;
                WeaponDef d = WeaponDef.Get(cur.Type);
                weaponName.text = d.Name;
                weaponName.color = d.TracerColor;
                bool inf = me.IsInfinite(cur);
                string magCol = cur.Mag == 0 ? "#FF6655" : (cur.Mag <= d.MagSize / 4 ? "#FFC266" : "#FFFFFF");
                ammoText.text = "<color=" + magCol + ">" + cur.Mag + "</color><size=30><color=#BBBBBB> / " + (inf ? "∞" : cur.Reserve.ToString()) + "</color></size>";
                float r01 = me.Reload01;
                reloadBar.Root.gameObject.SetActive(r01 >= 0f);
                if (r01 >= 0f) reloadBar.Set(r01, dt);
                for (int i = 0; i < 3; i++)
                {
                    WeaponSlot s = me.Slots[i];
                    bool sel = i == me.CurrentSlot;
                    slotText[i].text = (i + 1) + "  " + (s.Has ? WeaponDef.Get(s.Type).Name : "-");
                    slotText[i].color = s.Has ? (sel ? Color.white : new Color(1f, 1f, 1f, 0.6f)) : new Color(1f, 1f, 1f, 0.25f);
                    slotBg[i].color = sel ? new Color(d.TracerColor.r, d.TracerColor.g, d.TracerColor.b, 0.35f) : new Color(1f, 1f, 1f, 0.08f);
                }
            }

            // --- wave banner
            if (gs != null)
            {
                switch (gs.Phase)
                {
                    case GamePhase.Warmup:
                        waveText.text = "GET READY";
                        waveSub.text = "First wave in " + Mathf.CeilToInt(gs.PhaseTimer);
                        break;
                    case GamePhase.Wave:
                        waveText.text = "WAVE " + gs.Wave;
                        waveSub.text = gs.EnemiesLeft + " enemies left";
                        break;
                    case GamePhase.Break:
                        waveText.text = "BREAK";
                        waveSub.text = (gs.UpgradeRound ? "Upgrade time! " : "") + "Wave " + (gs.Wave + 1) + " in " + Mathf.CeilToInt(gs.PhaseTimer);
                        break;
                    case GamePhase.GameOver:
                        waveText.text = "OVERRUN";
                        waveSub.text = "Reached wave " + gs.Wave;
                        break;
                    default:
                        waveText.text = "";
                        waveSub.text = "";
                        break;
                }
            }

            // --- coins + net
            if (nm != null && me != null)
            {
                PlayerInfo pi = nm.InfoOf(me.Id);
                coinText.text = "● " + (pi != null ? pi.Coins : 0) + "   <size=22><color=#FFFFFF>" + (pi != null ? pi.Kills : 0) + " kills</color></size>";
                string net;
                if (nm.Solo) net = "SOLO";
                else if (nm.IsHost) net = "HOST  ·  " + (nm.PeerCount + 1) + " players  ·  " + nm.KBpsOut.ToString("0.0") + " KB/s";
                else net = "PING " + nm.RttMs + " ms  ·  " + nm.KBpsIn.ToString("0.0") + " KB/s";
                if (nm.NetSimMode != 0) net += "\n<color=#9FD6FF>sim: " + nm.NetSimLabel + "</color>";
                netText.text = net;
            }

            // --- squad list
            int row = 0;
            if (pm != null && nm != null)
            {
                for (int i = 0; i < pm.List.Count && row < MaxRows; i++)
                {
                    PlayerAvatar a = pm.List[i];
                    if (a == null) continue;
                    TeamRow tr = rows[row++];
                    tr.Root.SetActive(true);
                    tr.Pip.color = a.Color;
                    tr.Name.text = a.Name + (a == me ? " (you)" : "");
                    tr.Hp.Set(a.MaxHp > 0f ? a.Hp / a.MaxHp : 0f, dt);
                    PlayerInfo pi = nm.InfoOf(a.Id);
                    int kills = pi != null ? pi.Kills : 0;
                    if (a.Dead) { tr.Status.text = "DEAD"; tr.Status.color = new Color(0.7f, 0.7f, 0.75f); }
                    else if (a.Downed) { tr.Status.text = "DOWN " + Mathf.CeilToInt(a.BleedOut) + "s"; tr.Status.color = UIFactory.Red; }
                    else
                    {
                        string ping = (pi != null && !pi.IsBot && a != me && !nm.Solo && pi.PingMs > 0) ? "  " + pi.PingMs + "ms" : "";
                        tr.Status.text = kills + " kills" + ping;
                        tr.Status.color = new Color(1f, 1f, 1f, 0.75f);
                    }
                }
            }
            for (int i = row; i < MaxRows; i++) if (rows[i].Root.activeSelf) rows[i].Root.SetActive(false);

            // --- name tags / revive rings / prompts
            int tag = 0;
            string prompt = "";
            if (pm != null && cam != null)
            {
                for (int i = 0; i < pm.List.Count && tag < MaxTags; i++)
                {
                    PlayerAvatar a = pm.List[i];
                    if (a == null || a.Dead) continue;
                    bool isMe = a == me;
                    if (isMe && !a.Downed) continue;
                    Vector2 lp = Vector2.zero;
                    if (!ToHud(cam, a.transform.position + Vector3.up * 2.4f, out lp)) continue;
                    Tag t = tags[tag++];
                    if (!t.Root.gameObject.activeSelf) t.Root.gameObject.SetActive(true);
                    t.Root.anchoredPosition = lp;
                    t.Name.gameObject.SetActive(!isMe);
                    t.Hp.Root.gameObject.SetActive(!isMe && !a.Downed);
                    t.Name.text = a.Name;
                    t.Name.color = Color.Lerp(a.Color, Color.white, 0.35f);
                    if (!isMe && !a.Downed) t.Hp.Set(a.MaxHp > 0f ? a.Hp / a.MaxHp : 0f, dt);
                    bool ring = a.Downed;
                    t.RingBg.gameObject.SetActive(ring);
                    t.Bleed.gameObject.SetActive(ring);
                    t.Revive.gameObject.SetActive(ring && a.ReviveProgress > 0.001f);
                    t.RingText.gameObject.SetActive(ring);
                    if (ring)
                    {
                        t.Bleed.fillAmount = Mathf.Clamp01(a.BleedOut / PlayerAvatar.BleedTime);
                        t.Revive.fillAmount = Mathf.Clamp01(a.ReviveProgress);
                        t.RingText.text = a.ReviveProgress > 0.001f ? Mathf.RoundToInt(a.ReviveProgress * 100f) + "%" : Mathf.CeilToInt(a.BleedOut).ToString();
                        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.06f;
                        t.RingBg.rectTransform.localScale = Vector3.one * pulse;
                    }
                    if (!isMe && a.Downed && me != null && me.Alive &&
                        Util.Flat(a.transform.position - me.transform.position).magnitude <= PlayerAvatar.ReviveRange + 0.6f)
                        prompt = "Hold <color=#9BFFA8>[E]</color> to revive " + a.Name;
                }
            }
            for (int i = tag; i < MaxTags; i++) if (tags[i].Root.gameObject.activeSelf) tags[i].Root.gameObject.SetActive(false);

            string downMsg = "";
            if (me != null && gs != null && gs.Phase != GamePhase.GameOver)
            {
                if (me.Dead) downMsg = "You bled out - spectating. You'll be back at the next break.";
                else if (me.Downed)
                {
                    downMsg = "YOU'RE DOWN  -  " + Mathf.CeilToInt(me.BleedOut) + "s  -  crawl to a teammate! (pistol still works)";
                    bool anyStanding = false;
                    for (int i = 0; i < pm.List.Count; i++) if (pm.List[i] != null && pm.List[i].Alive) anyStanding = true;
                    if (!anyStanding && gs.SelfReviveTokens > 0) prompt = "Hold <color=#9BFFA8>[E]</color> to use your self-revive (" + gs.SelfReviveTokens + " left)";
                }
            }
            downedText.text = downMsg;
            promptText.text = prompt;

            // --- announcements
            announceT += dt;
            float aIn = Mathf.Clamp01(announceT / 0.18f);
            float aOut = Mathf.Clamp01((2.6f - announceT) / 0.5f);
            float aa = Mathf.Min(aIn, aOut);
            announce.color = new Color(announceColor.r, announceColor.g, announceColor.b, aa);
            announceSub.color = new Color(UIFactory.Cream.r, UIFactory.Cream.g, UIFactory.Cream.b, aa);
            float pop = 1f + (1f - aIn) * 0.6f + Mathf.Max(0f, 0.12f - announceT) * 2f;
            announce.rectTransform.localScale = Vector3.one * pop;

            // --- feed
            for (int i = 0; i < feed.Length; i++)
            {
                feedAge[i] += dt;
                Color c = feed[i].color;
                c.a = Mathf.Clamp01((6f - feedAge[i]) / 1f);
                feed[i].color = c;
            }

            // --- vignette
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.6f);
            float low = 0f;
            if (me != null && me.MaxHp > 0f && !me.Dead)
            {
                float f = me.Hp / me.MaxHp;
                if (me.Downed) low = 0.55f + Mathf.Sin(Time.unscaledTime * 4f) * 0.1f;
                else if (f < 0.35f) low = (0.35f - f) / 0.35f * (0.45f + Mathf.Sin(Time.unscaledTime * 5f) * 0.12f);
            }
            vignette.color = new Color(0.8f, 0.05f, 0.08f, Mathf.Clamp01(Mathf.Max(hurt * 0.8f, low)));

            // --- crosshair
            bool showCross = ui != null && !ui.BlocksGameplay && me != null && !me.Dead;
            if (cross.gameObject.activeSelf != showCross) cross.gameObject.SetActive(showCross);
            if (showCross)
            {
                Vector2 mp = GameInput.MousePosition();
                Vector2 lp = Vector2.zero;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, mp, null, out lp)) cross.anchoredPosition = lp;
                crossKick = Mathf.MoveTowards(crossKick, 0f, dt * 5f);
                float spread = 10f + crossKick * 16f + (me.Reload01 >= 0f ? 6f : 0f);
                crossBars[0].anchoredPosition = new Vector2(0f, spread);
                crossBars[1].anchoredPosition = new Vector2(0f, -spread);
                crossBars[2].anchoredPosition = new Vector2(spread, 0f);
                crossBars[3].anchoredPosition = new Vector2(-spread, 0f);
                cross.localRotation = Quaternion.Euler(0f, 0f, me.Reload01 >= 0f ? me.Reload01 * 360f : 0f);
            }

            // --- damage numbers
            for (int i = 0; i < nums.Length; i++)
            {
                DmgNum d = nums[i];
                if (d.Age > 50f) continue;
                d.Age += dt;
                if (d.Age > 0.9f || cam == null)
                {
                    d.Age = 99f;
                    d.T.gameObject.SetActive(false);
                    continue;
                }
                Vector2 lp = Vector2.zero;
                if (!ToHud(cam, d.World + Vector3.up * (d.Age * 1.6f), out lp))
                {
                    d.T.gameObject.SetActive(false);
                    continue;
                }
                if (!d.T.gameObject.activeSelf) d.T.gameObject.SetActive(true);
                d.T.rectTransform.anchoredPosition = lp;
                float s = d.Scale * (1f + Mathf.Max(0f, 1f - d.Age * 8f) * 0.7f);
                d.T.rectTransform.localScale = Vector3.one * s;
                d.T.color = new Color(d.C.r, d.C.g, d.C.b, d.C.a * Mathf.Clamp01((0.9f - d.Age) / 0.3f));
            }
        }
    }
}
