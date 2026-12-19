using UnityEngine;

namespace CashWorld.Slots
{
    /// <summary>
    /// Galaxy Fortune sign-in card (same look as the Galaxy Raid one). Signed in: real points, server-decided spins.
    /// "Play demo" closes the card with practice credits. A corner button signs in or out at any time.
    /// </summary>
    public class SlotsLogin : MonoBehaviour
    {
        public static bool Visible { get; set; } = false;

        private string _user = "", _pass = "", _message = "";
        private bool _busy;
        private GUIStyle _box, _title, _label, _field, _button, _ghost, _small, _corner;
        private int _styleHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Visible = !SlotsServer.AutoStart; }

        public void Open() { Visible = true; _message = ""; }
        public void PlayDemo() { Visible = false; _message = ""; FindAnyObjectByType<GalaxySlotMachine>()?.UseDemo(); }

        private static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply(); return t;
        }

        private static float Scale() => Mathf.Max(1f, Mathf.Min(Screen.height / 620f, Screen.width / 1000f));

        private void Styles()
        {
            if (_box != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            float s = Scale();
            var white = new Color(0.95f, 0.97f, 1f);
            var gold = new Color(0.91f, 0.73f, 0.31f);
            var ink = new Color(0.1f, 0.07f, 0.02f);
            _box = new GUIStyle(GUI.skin.box) { normal = { background = Tex(new Color(0.02f, 0.045f, 0.085f, 0.96f)) } };
            _title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(26 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = gold } };
            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * s), fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.62f, 0.97f, 0.98f) } };
            _field = new GUIStyle(GUI.skin.textField)
            {
                fontSize = Mathf.RoundToInt(22 * s), alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(Mathf.RoundToInt(16 * s), Mathf.RoundToInt(16 * s), 0, 0),
                normal = { background = Tex(new Color(0.05f, 0.1f, 0.18f)), textColor = white },
                focused = { background = Tex(new Color(0.07f, 0.14f, 0.24f)), textColor = white },
                hover = { background = Tex(new Color(0.06f, 0.12f, 0.21f)), textColor = white },
            };
            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                normal = { background = Tex(gold), textColor = ink },
                hover = { background = Tex(new Color(1f, 0.84f, 0.42f)), textColor = ink },
                active = { background = Tex(new Color(0.79f, 0.56f, 0.16f)), textColor = ink },
            };
            _ghost = new GUIStyle(_button)
            {
                fontSize = Mathf.RoundToInt(17 * s),
                normal = { background = Tex(new Color(0.05f, 0.12f, 0.2f)), textColor = new Color(0.62f, 0.97f, 0.98f) },
                hover = { background = Tex(new Color(0.08f, 0.17f, 0.27f)), textColor = white },
                active = { background = Tex(new Color(0.04f, 0.09f, 0.15f)), textColor = white },
            };
            _small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * s), wordWrap = true, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.51f, 0.57f) } };
            _corner = new GUIStyle(_ghost) { fontSize = Mathf.RoundToInt(13 * s) };
        }

        private void OnGUI()
        {
            Styles();
            float s = Scale();

            if (!Visible)
            {
                var machine = FindAnyObjectByType<GalaxySlotMachine>();
                bool busy = machine != null && machine.Busy;
                string label = SlotsServer.Online ? "SIGN OUT  " + SlotsServer.Instance.Username : "SIGN IN";
                GUI.enabled = !busy;
                if (GUI.Button(new Rect(Screen.width - 196 * s, 10 * s, 186 * s, 34 * s), label, _corner))
                {
                    if (SlotsServer.Online) { SlotsServer.Instance.Logout(); machine?.UseDemo(); }
                    Open();
                }
                GUI.enabled = true;
                return;
            }

            float fieldH = 58 * s, gap = 10 * s, pad = 28 * s;
            float w = Mathf.Min(Screen.width * 0.9f, 560 * s);
            float h = pad + 44 * s + 26 * s + (22 * s + fieldH) * 2 + gap * 4 + 62 * s + 46 * s + 30 * s + pad;
            h = Mathf.Min(h, Screen.height * 0.96f);
            var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUI.Box(r, GUIContent.none, _box);
            GUILayout.BeginArea(new Rect(r.x + pad, r.y + pad * 0.7f, w - pad * 2, h - pad));
            GUILayout.Label("GALAXY FORTUNE", _title, GUILayout.Height(44 * s));
            GUILayout.Label("Sign in with your CashWorld account to play for points.", _label, GUILayout.Height(26 * s));
            GUILayout.Label("USERNAME", _label, GUILayout.Height(22 * s));
            _user = GUILayout.TextField(_user, 40, _field, GUILayout.Height(fieldH));
            GUILayout.Space(gap);
            GUILayout.Label("PASSWORD", _label, GUILayout.Height(22 * s));
            _pass = GUILayout.PasswordField(_pass, '*', 64, _field, GUILayout.Height(fieldH));
            GUILayout.Space(gap * 1.6f);
            GUI.enabled = !_busy;
            if (GUILayout.Button(_busy ? "SIGNING IN..." : "SIGN IN", _button, GUILayout.Height(62 * s))) SignIn();
            GUILayout.Space(gap);
            if (GUILayout.Button("PLAY DEMO (practice credits)", _ghost, GUILayout.Height(46 * s))) PlayDemo();
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(_message)) GUILayout.Label(_message, _small, GUILayout.Height(30 * s));
            GUILayout.EndArea();

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && !_busy) SignIn();
        }

        private void SignIn()
        {
            var server = SlotsServer.Instance;
            if (server == null) { _message = "Server client missing."; return; }
            if (_user.Trim().Length == 0 || _pass.Length == 0) { _message = "Enter your username and password."; return; }
            _busy = true; _message = "";
            server.Login(_user.Trim(), _pass, (ok, info) =>
            {
                _busy = false;
                if (!ok) { _message = info; return; }
                _pass = "";
                Visible = false;
                FindAnyObjectByType<GalaxySlotMachine>()?.UseServer();
            });
        }
    }
}
