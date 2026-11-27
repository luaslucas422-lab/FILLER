#if PHOTON_UNITY_NETWORKING
using System;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Filler.Core;
using Filler.Gameplay;
using Filler.Modes;
using Filler.Network;
using Filler.Safety;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.UI
{
    /// <summary>
    /// Wrist watch menu on the left wrist.
    ///  - The watch face is always there: round timer, mode, tickets, and a NOISE meter (how loud you are right now).
    ///  - Turn your palm toward your face, or press Y, to pop the full menu open. Poke buttons with your right index finger.
    /// Pages: HOME / PLAY / CODE / HOST / SHOP / SETTINGS / SAFETY. Everything is built in code.
    /// </summary>
    public class WristMenu : MonoBehaviour
    {
        public Transform wrist;          // left hand follower
        public Transform head;
        public Material panelMaterial;
        public Vector3 watchOffset = new(0f, 0.035f, -0.05f);
        public Vector3 panelOffset = new(0f, 0.11f, 0.02f);
        [Tooltip("World height of one line of text. Tweak if text looks too big/small.")]
        public float textHeight = 0.011f;

        enum Page { Home, Play, Code, Host, Shop, Settings, Safety }
        Page page = Page.Home;
        int listPage;
        string typedCode = "";

        Transform watchRoot, panelRoot, pageRoot;
        TextMesh watchText, headerText;
        Transform noiseBar;
        bool menuOpen, pinnedOpen;
        float palmTime;
        readonly EdgeButton yButton = new();
        Font font;

        const float W = 0.26f, H = 0.2f;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildWatch();
            BuildPanel();
            ShowPage(Page.Home);
            panelRoot.gameObject.SetActive(false);
            TicketWallet.Changed += Refresh;
            LocalSettings.Changed += Refresh;
        }

        void OnDestroy()
        {
            TicketWallet.Changed -= Refresh;
            LocalSettings.Changed -= Refresh;
        }

        void Refresh() { if (menuOpen) ShowPage(page); }

        // ---------------- building blocks ----------------

        GameObject Quad(Transform parent, Vector3 pos, Vector2 size, Color color, string name = "quad")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 0.004f);
            var r = go.GetComponent<Renderer>();
            if (panelMaterial) r.sharedMaterial = panelMaterial;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            r.SetPropertyBlock(mpb);
            return go;
        }

        TextMesh Text(Transform parent, Vector3 pos, string s, float lines = 1f, TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null)
        {
            var go = new GameObject("text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos + new Vector3(0, 0, -0.004f);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.fontSize = 64;
            tm.characterSize = textHeight * lines * 10f / 64f;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color ?? new Color(1f, 0.92f, 0.8f);
            tm.text = s;
            return tm;
        }

        WristButton Button(Vector2 pos, Vector2 size, string label, Action action, bool highlighted = false)
        {
            var go = Quad(pageRoot, new Vector3(pos.x, pos.y, -0.006f), size, Color.gray, "btn_" + label);
            var b = go.AddComponent<WristButton>();
            b.face = go.GetComponent<Renderer>();
            if (highlighted) b.idle = new Color(0.35f, 0.15f, 0.2f);
            b.onPress = action;
            // label lives on a sibling so the cube's scale doesn't squash it
            b.label = Text(pageRoot, new Vector3(pos.x, pos.y, -0.006f), label, 0.85f);
            return b;
        }

        void BuildWatch()
        {
            watchRoot = new GameObject("WatchFace").transform;
            watchRoot.SetParent(wrist, false);
            watchRoot.localPosition = watchOffset;
            watchRoot.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Quad(watchRoot, Vector3.zero, new Vector2(0.07f, 0.05f), new Color(0.05f, 0.04f, 0.05f), "watch");
            watchText = Text(watchRoot, new Vector3(0, 0.006f, 0), "", 0.55f);
            Quad(watchRoot, new Vector3(0, -0.019f, -0.003f), new Vector2(0.06f, 0.006f), new Color(0.15f, 0.15f, 0.15f), "noiseBg");
            noiseBar = Quad(watchRoot, new Vector3(-0.03f, -0.019f, -0.005f), new Vector2(0.001f, 0.006f), Color.green, "noise").transform;
        }

        void BuildPanel()
        {
            panelRoot = new GameObject("WristPanel").transform;
            panelRoot.SetParent(wrist, false);
            panelRoot.localPosition = panelOffset;
            Quad(panelRoot, Vector3.zero, new Vector2(W, H), new Color(0.07f, 0.05f, 0.07f), "panel");
            headerText = Text(panelRoot, new Vector3(0, H * 0.5f - 0.016f, 0), "FILLER", 1.2f, TextAnchor.MiddleCenter, new Color(1f, 0.4f, 0.5f));
            pageRoot = new GameObject("Page").transform;
            pageRoot.SetParent(panelRoot, false);
        }

        // ---------------- open / close ----------------

        void Update()
        {
            UpdateWatch();

            if (yButton.Down(XRInput.Secondary(Hand.Left))) pinnedOpen = !pinnedOpen;

            bool palmToFace = false;
            if (head && wrist)
            {
                // palm faces the head: the hand's "up" points at the face (left controller palm is roughly +x, tune if needed)
                Vector3 toHead = (head.position - wrist.position).normalized;
                palmToFace = Vector3.Dot(wrist.right, toHead) > 0.6f && Vector3.Distance(head.position, wrist.position) < 0.6f;
            }
            palmTime = palmToFace ? palmTime + Time.deltaTime : 0f;

            bool open = pinnedOpen || palmTime > 0.35f;
            if (open != menuOpen)
            {
                menuOpen = open;
                panelRoot.gameObject.SetActive(open);
                if (open) ShowPage(page);
            }

            if (menuOpen && head)
                panelRoot.rotation = Quaternion.LookRotation(panelRoot.position - head.position, Vector3.up);
        }

        void UpdateWatch()
        {
            var rm = RoundManager.Instance;
            string line1 = PhotonNetwork.InRoom ? ModeInfo.Name(NetworkBootstrap.CurrentMode) : (NetworkBootstrap.Instance ? NetworkBootstrap.Instance.Status : "OFFLINE");
            string line2 = "";
            if (rm && PhotonNetwork.InRoom)
            {
                int s = Mathf.CeilToInt(rm.SecondsLeft);
                line2 = rm.Phase switch
                {
                    RoundPhase.Waiting => "WAITING",
                    RoundPhase.Countdown => "START " + s,
                    RoundPhase.Playing => (s / 60) + ":" + (s % 60).ToString("00"),
                    _ => "RESULTS"
                };
            }
            watchText.text = line1 + "\n" + line2 + "  " + TicketWallet.Tickets + "T";

            float level = Mathf.Clamp01(VoiceNoise.CurrentLevel * 4f);
            float w = Mathf.Max(0.001f, 0.06f * level);
            noiseBar.localScale = new Vector3(w, 0.006f, 0.004f);
            noiseBar.localPosition = new Vector3(-0.03f + w * 0.5f, -0.019f, -0.005f);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", Color.Lerp(Color.green, Color.red, level));
            noiseBar.GetComponent<Renderer>().SetPropertyBlock(mpb);
        }

        // ---------------- pages ----------------

        void ShowPage(Page p)
        {
            if (p != page) listPage = 0;
            page = p;
            for (int i = pageRoot.childCount - 1; i >= 0; i--) Destroy(pageRoot.GetChild(i).gameObject);

            switch (p)
            {
                case Page.Home: HomePage(); break;
                case Page.Play: PlayPage(); break;
                case Page.Code: CodePage(); break;
                case Page.Host: HostPage(); break;
                case Page.Shop: ShopPage(); break;
                case Page.Settings: SettingsPage(); break;
                case Page.Safety: SafetyPage(); break;
            }
        }

        static readonly Vector2 Big = new(0.11f, 0.034f);
        static readonly Vector2 Small = new(0.05f, 0.028f);

        void Back() => Button(new Vector2(-W * 0.5f + 0.03f, H * 0.5f - 0.016f), new Vector2(0.045f, 0.022f), "BACK", () => ShowPage(Page.Home));

        void HomePage()
        {
            headerText.text = "FILLER";
            var net = NetworkBootstrap.Instance;
            string status = net ? net.Status : "";
            if (net && net.IsPrivate) status = "PRIVATE ROOM " + net.RoomCode;
            Text(pageRoot, new Vector3(0, 0.055f, 0), status + "\n" + TicketWallet.Tickets + " TICKETS", 0.8f);
            Button(new Vector2(-0.06f, 0.005f), Big, "PLAY", () => ShowPage(Page.Play), true);
            Button(new Vector2(0.06f, 0.005f), Big, "SHOP", () => ShowPage(Page.Shop));
            Button(new Vector2(-0.06f, -0.045f), Big, "SETTINGS", () => ShowPage(Page.Settings));
            Button(new Vector2(0.06f, -0.045f), Big, "SAFETY", () => ShowPage(Page.Safety));
            Text(pageRoot, new Vector3(0, -0.08f, 0), "Y = PIN MENU   A = FLASHLIGHT", 0.6f, TextAnchor.MiddleCenter, new Color(0.7f, 0.6f, 0.6f));
        }

        void PlayPage()
        {
            headerText.text = "PLAY";
            Back();
            var modes = (GameModeId[])Enum.GetValues(typeof(GameModeId));
            for (int i = 0; i < modes.Length; i++)
            {
                var m = modes[i];
                float x = i % 2 == 0 ? -0.06f : 0.06f;
                float y = 0.04f - (i / 2) * 0.045f;
                bool current = PhotonNetwork.InRoom && NetworkBootstrap.CurrentMode == m && !(NetworkBootstrap.Instance && NetworkBootstrap.Instance.IsPrivate);
                Button(new Vector2(x, y), Big, ModeInfo.Name(m), () =>
                {
                    NetworkBootstrap.Instance?.PlayPublic(m);
                    Toast.Show("JOINING " + ModeInfo.Name(m));
                    ShowPage(Page.Home);
                }, current);
            }
            Button(new Vector2(-0.06f, -0.06f), Big, "PRIVATE CODE", () => ShowPage(Page.Code));
            if (RoundManager.Instance && RoundManager.Instance.CanHostControl)
                Button(new Vector2(0.06f, -0.06f), Big, "HOST OPTIONS", () => ShowPage(Page.Host), true);
        }

        void CodePage()
        {
            headerText.text = "ROOM CODE";
            Back();
            Text(pageRoot, new Vector3(0, 0.05f, 0), typedCode.Length > 0 ? typedCode : "----", 1.4f, TextAnchor.MiddleCenter, Color.yellow);
            for (int d = 0; d <= 9; d++)
            {
                int digit = d;
                int col = d % 5, row = d / 5;
                Button(new Vector2(-0.1f + col * 0.05f, 0.012f - row * 0.034f), Small, d.ToString(), () =>
                {
                    if (typedCode.Length < 4) typedCode += digit;
                    ShowPage(Page.Code);
                });
            }
            Button(new Vector2(-0.085f, -0.075f), new Vector2(0.07f, 0.028f), "DELETE", () =>
            {
                if (typedCode.Length > 0) typedCode = typedCode.Substring(0, typedCode.Length - 1);
                ShowPage(Page.Code);
            });
            Button(new Vector2(0f, -0.075f), new Vector2(0.07f, 0.028f), "JOIN", () =>
            {
                if (typedCode.Length != 4) { Toast.Show("CODES ARE 4 DIGITS"); return; }
                NetworkBootstrap.Instance?.JoinPrivate(typedCode, NetworkBootstrap.CurrentMode);
                Toast.Show("JOINING ROOM " + typedCode);
                ShowPage(Page.Home);
            }, true);
            Button(new Vector2(0.085f, -0.075f), new Vector2(0.07f, 0.028f), "NEW ROOM", () =>
            {
                string code = NetworkBootstrap.Instance ? NetworkBootstrap.Instance.CreatePrivate(NetworkBootstrap.CurrentMode) : "";
                Toast.Show("YOUR ROOM CODE\n" + code, 6f);
                typedCode = "";
                ShowPage(Page.Home);
            });
        }

        void HostPage()
        {
            headerText.text = "HOST OPTIONS";
            Back();
            var rm = RoundManager.Instance;
            var modes = (GameModeId[])Enum.GetValues(typeof(GameModeId));
            for (int i = 0; i < modes.Length; i++)
            {
                var m = modes[i];
                Button(new Vector2(i % 2 == 0 ? -0.06f : 0.06f, 0.04f - (i / 2) * 0.042f), Big, ModeInfo.Name(m), () =>
                {
                    rm?.HostSetMode(m);
                    ShowPage(Page.Host);
                }, NetworkBootstrap.CurrentMode == m);
            }
            bool lantern = RoundManager.RoomBool(Props.Lantern);
            Button(new Vector2(0f, -0.055f), new Vector2(0.2f, 0.034f), "ROOM NIGHT LIGHT: " + (lantern ? "ON" : "OFF"), () =>
            {
                rm?.HostSetLantern(!lantern);
                ShowPage(Page.Host);
            }, lantern);
            Text(pageRoot, new Vector3(0, -0.083f, 0), "Night light: brighter + slower Filler for everyone", 0.5f);
        }

        void ShopPage()
        {
            headerText.text = "TICKET BOOTH  " + TicketWallet.Tickets + "T";
            Back();
            var items = CosmeticCatalog.All;
            const int per = 4;
            int pages = Mathf.CeilToInt(items.Count / (float)per);
            listPage = Mathf.Clamp(listPage, 0, pages - 1);
            for (int i = 0; i < per; i++)
            {
                int idx = listPage * per + i;
                if (idx >= items.Count) break;
                var c = items[idx];
                float y = 0.05f - i * 0.033f;
                bool owned = TicketWallet.IsOwned(c.id);
                bool equipped = c.slot == CosmeticSlot.Hat ? TicketWallet.EquippedHat == c.id : TicketWallet.EquippedSkin == c.id;
                Text(pageRoot, new Vector3(-0.115f, y, 0), c.name + (owned ? "" : "  " + c.price + "T"), 0.7f, TextAnchor.MiddleLeft);
                string label = equipped ? (c.slot == CosmeticSlot.Hat ? "TAKE OFF" : "WEARING") : owned ? "WEAR" : "BUY";
                Button(new Vector2(0.085f, y), new Vector2(0.065f, 0.026f), label, () => ShopAction(c), equipped);
            }
            Button(new Vector2(-0.06f, -0.08f), Small, "<", () => { listPage = (listPage - 1 + pages) % pages; ShowPage(Page.Shop); });
            Text(pageRoot, new Vector3(0, -0.08f, 0), (listPage + 1) + "/" + pages, 0.7f);
            Button(new Vector2(0.06f, -0.08f), Small, ">", () => { listPage = (listPage + 1) % pages; ShowPage(Page.Shop); });
        }

        void ShopAction(CosmeticDef c)
        {
            if (!TicketWallet.IsOwned(c.id))
            {
                if (!TicketWallet.TrySpend(c.price)) { Toast.Show("NOT ENOUGH TICKETS"); return; }
                TicketWallet.Unlock(c.id);
            }
            if (c.slot == CosmeticSlot.Hat)
                TicketWallet.EquippedHat = TicketWallet.EquippedHat == c.id ? "" : c.id;
            else
                TicketWallet.EquippedSkin = c.id;

            if (PhotonNetwork.InRoom)
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Props.Hat, TicketWallet.EquippedHat }, { Props.Skin, TicketWallet.EquippedSkin } });
            ShowPage(Page.Shop);
        }

        void SettingsPage()
        {
            headerText.text = "SETTINGS";
            Back();
            Button(new Vector2(-0.06f, 0.045f), Big, "MIC: " + (LocalSettings.MicOn ? "ON" : "OFF"), () => LocalSettings.MicOn = !LocalSettings.MicOn, LocalSettings.MicOn);
            Button(new Vector2(0.06f, 0.045f), Big, "NIGHT LIGHT: " + (LocalSettings.NightLight ? "ON" : "OFF"), () => LocalSettings.NightLight = !LocalSettings.NightLight, LocalSettings.NightLight);
            Button(new Vector2(-0.06f, 0.0f), Big, "SNAP TURN: " + (LocalSettings.SnapTurn ? "ON" : "OFF"), () => LocalSettings.SnapTurn = !LocalSettings.SnapTurn, LocalSettings.SnapTurn);
            Button(new Vector2(0.03f, 0.0f), Small, "VOL -", () => LocalSettings.Volume -= 0.1f);
            Button(new Vector2(0.09f, 0.0f), Small, "VOL +", () => LocalSettings.Volume += 0.1f);
            Text(pageRoot, new Vector3(0, -0.04f, 0), "VOLUME " + Mathf.RoundToInt(LocalSettings.Volume * 100) + "%\nNAME: " + LocalSettings.PlayerName, 0.75f);
            Text(pageRoot, new Vector3(0, -0.078f, 0), "Night Light = brighter park, no jumpscares", 0.5f, TextAnchor.MiddleCenter, new Color(0.7f, 0.6f, 0.6f));
        }

        void SafetyPage()
        {
            headerText.text = "SAFETY";
            Back();
            var others = new List<NetworkPlayer>();
            foreach (var p in NetworkPlayer.All) if (!p.photonView.IsMine) others.Add(p);
            if (others.Count == 0)
            {
                Text(pageRoot, new Vector3(0, 0.02f, 0), "NOBODY ELSE HERE", 0.9f);
                return;
            }
            const int per = 4;
            int pages = Mathf.CeilToInt(others.Count / (float)per);
            listPage = Mathf.Clamp(listPage, 0, pages - 1);
            for (int i = 0; i < per; i++)
            {
                int idx = listPage * per + i;
                if (idx >= others.Count) break;
                var p = others[idx];
                float y = 0.05f - i * 0.033f;
                Text(pageRoot, new Vector3(-0.115f, y, 0), p.Owner != null ? p.Owner.NickName : "?", 0.7f, TextAnchor.MiddleLeft);
                bool muted = PlayerSafety.IsMuted(p);
                Button(new Vector2(0.035f, y), new Vector2(0.05f, 0.026f), muted ? "UNMUTE" : "MUTE", () => { PlayerSafety.ToggleMute(p); ShowPage(Page.Safety); }, muted);
                Button(new Vector2(0.095f, y), new Vector2(0.05f, 0.026f), "REPORT", () =>
                {
                    PlayerSafety.Report(p, "reported from wrist menu");
                    Toast.Show("REPORTED + MUTED\n" + (p.Owner != null ? p.Owner.NickName : ""));
                    ShowPage(Page.Safety);
                });
            }
            if (pages > 1)
            {
                Button(new Vector2(-0.06f, -0.08f), Small, "<", () => { listPage = (listPage - 1 + pages) % pages; ShowPage(Page.Safety); });
                Button(new Vector2(0.06f, -0.08f), Small, ">", () => { listPage = (listPage + 1) % pages; ShowPage(Page.Safety); });
            }
        }
    }
}
#endif
