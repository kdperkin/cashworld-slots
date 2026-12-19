using System.Collections;
using System.Collections.Generic;
using FishShooter.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CashWorld.Slots
{
    /// <summary>One reel symbol: a 3D CashWorld character, its colour and what it pays.</summary>
    [System.Serializable]
    public class SlotSymbol
    {
        public string id;
        public string label;                       // shown under WILD / BONUS symbols
        public GameObject prefab;                  // a character prefab; only its "Model" child is used
        public Color color = Color.white;
        public int[] pays = { 1, 2, 5 };           // times the total bet, for 3 / 4 / 5 in a row (shown only; the server pays)
        public int weight = 10;                    // how often it lands
        public bool wild, bonus;
        public float yaw = 155f;                   // which way it faces on the reel
        public float size = 1.0f;                  // fine-tune per model
    }

    /// <summary>
    /// CashWorld Slots: Galaxy Fortune. A 3D slot cabinet built at run time from the CashWorld characters, effects and sounds.
    /// 5 reels x 3 rows, 10 paylines, multiplier wilds, a crab scatter and free spins with a climbing multiplier.
    /// Signed in: every spin is decided by the CashWorld server on the shared points wallet (SlotsServer).
    /// Signed out: demo play with practice credits (SlotMath, a port of the server maths).
    /// Built by CashWorld > Slots > Build Preview Scene.
    /// </summary>
    public class GalaxySlotMachine : MonoBehaviour
    {
        [Header("Symbols")]
        public List<SlotSymbol> symbols = new List<SlotSymbol>();

        [Header("Look")]
        public Texture2D backdrop;
        public string title = "CASHWORLD";
        public string subtitle = "GALAXY FORTUNE";

        [Header("Layout")]
        public float cellW = 2.3f, cellH = 2.05f;
        public const int Reels = 5, Rows = 3;

        [Header("Play")]
        [Tooltip("Practice credits for demo play (signed out).")] public long startBalance = 1000;
        public int betIndex = 0;
        [Tooltip("Demo only: spins by itself every few seconds.")] public bool previewAutoSpin;
        [Tooltip("Demo only: this spin number is redrawn until it is a 10x+ win, to show the win show. 0 = off.")] public int previewBigWinOnSpin;
        [Tooltip("Demo only: this spin number is redrawn until it triggers free spins. 0 = off.")] public int previewFreeSpinsOnSpin;

        // 10 paylines, row index per reel (0 = top, 1 = middle, 2 = bottom); the same lines the server pays
        private static int[][] Lines => SlotMath.Lines;
        // The Azure Thunder laser colour (matches the cannon bolt and the teal trim). Used to tint the CashWorld letters.
        private static readonly Color LaserBlue = new Color(0.3f, 0.9f, 1f);
        private static readonly Color[] LineColors =
        {
            new Color(1f, 0.82f, 0.25f), new Color(0.3f, 0.95f, 1f), new Color(1f, 0.35f, 0.8f), new Color(0.5f, 1f, 0.4f),
            new Color(1f, 0.55f, 0.2f), new Color(0.65f, 0.5f, 1f), new Color(0.2f, 1f, 0.75f), new Color(1f, 0.3f, 0.35f),
            new Color(0.95f, 0.95f, 0.5f), new Color(0.4f, 0.7f, 1f),
        };

        private class Cell
        {
            public Transform root, pivot;
            public Renderer tile;
            public readonly Dictionary<int, GameObject> models = new Dictionary<int, GameObject>();
            public int symbol = -1;
            public float phase;
            public bool highlight;
            public TextMeshPro label;
        }

        private class Reel
        {
            public Transform root;
            public Cell[] cells;           // cells[0] = spare above the window, cells[k + 1] = visible row k
            public float offset, speed;
            public bool spinning, landing;
        }

        private readonly Reel[] _reels = new Reel[Reels];
        private int[,] _grid = new int[Reels, Rows];
        private int[,] _wildMult = new int[Reels, Rows];
        private long _balance, _win, _demoBalance;
        private bool _busy, _online;
        private TextMeshPro _modeTag;
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>();

        /// <summary>True while a spin (and its free spins) is playing.</summary>
        public bool Busy => _busy;
        private int _spinCount;
        private float _idleTimer;
        private Camera _cam;
        private AudioSource _sfx, _loop, _ambient;
        private TextMeshPro _balanceText, _winText, _betText, _message;
        private Transform _spinButton, _betDown, _betUp;
        private readonly List<Renderer> _bulbs = new List<Renderer>();
        private readonly List<GameObject> _lineObjs = new List<GameObject>();
        private MaterialPropertyBlock _mpb;
        private Texture2D _tileTex;
        private Material _tileMat, _gold, _goldBright, _trimTeal, _trimPink, _dark, _glass;
        private int _wildIndex = -1, _bonusIndex = -1, _totalWeight;
        private Transform _banner;

        private static int[] BetLadder => SlotMath.BetLadder;
        private long Bet => BetLadder[Mathf.Clamp(betIndex, 0, BetLadder.Length - 1)];
        private float Top => Rows * cellH * 0.5f;
        private float RowY(int k) => (1 - k) * cellH;            // k = 0 top, 1 middle, 2 bottom, -1 the spare above
        private float ReelX(int r) => (r - (Reels - 1) * 0.5f) * cellW;

        // ------------------------------------------------------------------ build

        private void Start()
        {
            Application.runInBackground = true;
            _cam = Camera.main;
            _mpb = new MaterialPropertyBlock();
            _balance = _demoBalance = startBalance;
            SlotsServer.BalanceUpdated += OnServerBalance;
            for (int i = 0; i < symbols.Count; i++)
            {
                _index[symbols[i].id] = i;
                if (symbols[i].wild) _wildIndex = i;
                if (symbols[i].bonus) _bonusIndex = i;
                _totalWeight += Mathf.Max(1, symbols[i].weight);
            }
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _loop = gameObject.AddComponent<AudioSource>();
            _loop.playOnAwake = false; _loop.loop = true; _loop.volume = 0.28f;
            // the cabinet's motor hum: a quiet bed so the machine is never dead silent
            _ambient = gameObject.AddComponent<AudioSource>();
            _ambient.playOnAwake = false; _ambient.loop = true; _ambient.volume = 0.12f;
            _ambient.clip = Clip("12_Machine_Motor_Hum");
            if (_ambient.clip) _ambient.Play();

            BuildMaterials();
            BuildBackdrop();
            BuildCabinet();
            BuildReels();
            BuildDeck();
            UpdateHud();
            ShowMessage("PRESS SPIN", CasinoText.Style.Info);
        }

        private void OnDestroy() { SlotsServer.BalanceUpdated -= OnServerBalance; }

        private void OnServerBalance(long points)
        {
            if (!_online || _busy) return;   // never jump the balance in the middle of a spin's count-up
            _balance = points; UpdateHud();
        }

        /// <summary>Signed in: balance and spins come from the server.</summary>
        public void UseServer()
        {
            if (_busy) return;
            _online = true;
            _balance = SlotsServer.Instance != null ? SlotsServer.Instance.Points : 0;
            _win = 0; UpdateHud();
            ShowMessage("WELCOME " + (SlotsServer.Instance?.Username ?? "").ToUpperInvariant(), CasinoText.Style.Info);
        }

        /// <summary>Signed out: practice credits, demo maths.</summary>
        public void UseDemo()
        {
            if (_busy) return;
            _online = false;
            _balance = _demoBalance;
            _win = 0; UpdateHud();
            ShowMessage("DEMO PLAY", CasinoText.Style.Info);
        }

        private int SymbolIndex(string id) => id != null && _index.TryGetValue(id, out var i) ? i : 0;

        private void BuildMaterials()
        {
            _gold = GalaxyFx.GlowMaterial(new Color(1f, 0.74f, 0.28f), 0.35f);
            _gold.SetFloat("_Metallic", 0.75f); _gold.SetFloat("_Smoothness", 0.85f);
            _goldBright = GalaxyFx.GlowMaterial(new Color(1f, 0.78f, 0.3f), 1.1f);
            _goldBright.SetFloat("_Metallic", 0.6f); _goldBright.SetFloat("_Smoothness", 0.9f);
            _trimTeal = GalaxyFx.GlowMaterial(new Color(0.2f, 0.9f, 1f), 1.8f);
            _trimPink = GalaxyFx.GlowMaterial(new Color(1f, 0.25f, 0.75f), 1.8f);
            _dark = GalaxyFx.GlowMaterial(new Color(0.035f, 0.05f, 0.11f), 0f);
            _dark.SetFloat("_Metallic", 0.4f); _dark.SetFloat("_Smoothness", 0.7f);
            _glass = GalaxyFx.GlowMaterial(new Color(0.02f, 0.04f, 0.1f), 0.05f, 0.82f);

            // soft neon-framed tile behind every symbol
            const int N = 128;
            _tileTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = Mathf.Abs(x - (N - 1) * 0.5f) / (N * 0.5f), dy = Mathf.Abs(y - (N - 1) * 0.5f) / (N * 0.5f);
                    float r = 0.18f;   // rounded corners
                    float qx = Mathf.Max(dx - (1f - r), 0f), qy = Mathf.Max(dy - (1f - r), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx - (1f - r), dy - (1f - r)), 0f); // signed distance to the rounded box edge (<0 inside)
                    float edge = r - 0.04f;
                    float a = d > edge ? 0f : 0.16f + 0.84f * Mathf.Clamp01(1f - Mathf.Abs(d - (edge - 0.05f)) / 0.05f);
                    float glow = Mathf.Clamp01(1f - (Mathf.Sqrt(dx * dx + dy * dy) / 1.1f)) * 0.25f;
                    px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a + (d > edge ? 0f : glow)));
                }
            _tileTex.SetPixels32(px); _tileTex.Apply();
            _tileMat = RuntimeMaterials.New("GlowLitTransparent", "Universal Render Pipeline/Lit");
            _tileMat.SetTexture("_BaseMap", _tileTex);
            _tileMat.SetTexture("_EmissionMap", _tileTex);
            _tileMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.8f));
            _tileMat.EnableKeyword("_EMISSION");
        }

        private GameObject Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private TextMeshPro Text(string name, Vector3 pos, Vector2 box, string text, CasinoText.Style style, float maxSize = 10f, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = box;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; t.fontSizeMin = 0.5f; t.fontSizeMax = maxSize;
            CasinoText.Apply(t, text, style);
            return t;
        }

        private void BuildBackdrop()
        {
            if (backdrop == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Backdrop";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = new Vector3(0f, 0.5f, 16f);
            float h = 26f, w = h * backdrop.width / Mathf.Max(1f, backdrop.height);
            q.transform.localScale = new Vector3(Mathf.Max(w, 46f), Mathf.Max(h, 46f * backdrop.height / Mathf.Max(1f, backdrop.width)), 1f);
            var m = RuntimeMaterials.New("Line", "Sprites/Default");
            m.mainTexture = backdrop;
            m.color = new Color(0.62f, 0.62f, 0.72f);
            q.GetComponent<Renderer>().sharedMaterial = m;
            q.AddComponent<SlotBackdropDrift>();
        }

        private void BuildCabinet()
        {
            float W = Reels * cellW, H = Rows * cellH;
            // window back panel and soft glow behind the reels
            Box("Window", new Vector3(0f, 0f, 1.8f), new Vector3(W + 0.3f, H + 0.3f, 0.1f), _glass);
            // reel separators
            for (int r = 1; r < Reels; r++)
                Box("Separator", new Vector3(ReelX(r) - cellW * 0.5f, 0f, 0.35f), new Vector3(0.045f, H, 0.06f), _gold);
            // gold frame and neon trim
            float t = 0.32f;
            Box("FrameTop", new Vector3(0f, H * 0.5f + t * 0.5f, 0f), new Vector3(W + 2 * t, t, 0.8f), _gold);
            Box("FrameBottom", new Vector3(0f, -H * 0.5f - t * 0.5f, 0f), new Vector3(W + 2 * t, t, 0.8f), _gold);
            Box("FrameLeft", new Vector3(-W * 0.5f - t * 0.5f, 0f, 0f), new Vector3(t, H + 2 * t, 0.8f), _gold);
            Box("FrameRight", new Vector3(W * 0.5f + t * 0.5f, 0f, 0f), new Vector3(t, H + 2 * t, 0.8f), _gold);
            float n = 0.07f;
            Box("TrimTop", new Vector3(0f, H * 0.5f - n * 0.5f, -0.1f), new Vector3(W, n, 0.1f), _trimTeal);
            Box("TrimBottom", new Vector3(0f, -H * 0.5f + n * 0.5f, -0.1f), new Vector3(W, n, 0.1f), _trimTeal);
            Box("TrimLeft", new Vector3(-W * 0.5f + n * 0.5f, 0f, -0.1f), new Vector3(n, H, 0.1f), _trimTeal);
            Box("TrimRight", new Vector3(W * 0.5f - n * 0.5f, 0f, -0.1f), new Vector3(n, H, 0.1f), _trimTeal);

            // marquee on top (it also hides the reels' spare symbols above the window)
            float my = H * 0.5f + t + 1.35f;
            Box("Marquee", new Vector3(0f, my, 0.05f), new Vector3(W + 2 * t + 1.9f, 2.7f, 0.7f), _dark);
            Box("MarqueeEdgeTop", new Vector3(0f, my + 1.35f, -0.25f), new Vector3(W + 2 * t + 1.9f, 0.14f, 0.3f), _gold);
            Box("MarqueeNeon", new Vector3(0f, my - 1.1f, -0.32f), new Vector3(W * 0.82f, 0.06f, 0.06f), _trimPink);
            var ttl = Text("Title", new Vector3(0f, my + 0.3f, -0.42f), new Vector2(10.5f, 1.55f), title, CasinoText.Style.Title, 16f);
            CasinoText.ApplyAlphabet(ttl, title, CasinoText.Style.Title, 4f, LaserBlue);   // the CashWorld Cannon letters (plain font if the set isn't built)
            Text("Subtitle", new Vector3(0f, my - 0.62f, -0.42f), new Vector2(7f, 0.55f), subtitle, CasinoText.Style.Info, 6f).characterSpacing = 18f;

            // pillars with chasing bulbs
            float px = W * 0.5f + t + 0.55f, pTop = my + 1.35f, pBottom = -H * 0.5f - t - 2.9f, ph = pTop - pBottom;
            for (int s = -1; s <= 1; s += 2)
            {
                Box("Pillar", new Vector3(s * px, (pTop + pBottom) * 0.5f, 0.05f), new Vector3(0.95f, ph, 0.9f), _dark);
                Box("PillarGold", new Vector3(s * (px + 0.47f * s * s), (pTop + pBottom) * 0.5f, -0.2f), new Vector3(0.08f, ph, 0.5f), _gold);
                int count = Mathf.FloorToInt((ph - 0.6f) / 0.62f);
                for (int i = 0; i < count; i++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    b.name = "Bulb";
                    Destroy(b.GetComponent<Collider>());
                    b.transform.SetParent(transform, false);
                    b.transform.localPosition = new Vector3(s * px, pTop - 0.45f - i * 0.62f, -0.48f);
                    b.transform.localScale = Vector3.one * 0.3f;
                    var r = b.GetComponent<Renderer>();
                    r.sharedMaterial = GalaxyFx.GlowMaterial(i % 2 == 0 ? new Color(1f, 0.8f, 0.3f) : new Color(0.3f, 0.9f, 1f), 3f);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _bulbs.Add(r);
                }
            }
        }

        private void BuildReels()
        {
            for (int r = 0; r < Reels; r++)
            {
                var reel = new Reel { root = new GameObject("Reel " + (r + 1)).transform, cells = new Cell[Rows + 1] };
                reel.root.SetParent(transform, false);
                reel.root.localPosition = new Vector3(ReelX(r), 0f, 0.7f);
                for (int i = 0; i <= Rows; i++)
                {
                    var c = new Cell { root = new GameObject("Cell").transform, phase = Random.value * 10f };
                    c.root.SetParent(reel.root, false);
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    tile.name = "Tile";
                    Destroy(tile.GetComponent<Collider>());
                    tile.transform.SetParent(c.root, false);
                    tile.transform.localPosition = new Vector3(0f, 0f, 0.55f);
                    tile.transform.localScale = new Vector3(cellW * 0.94f, cellH * 0.92f, 1f);
                    c.tile = tile.GetComponent<Renderer>();
                    c.tile.sharedMaterial = _tileMat;
                    c.tile.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    c.pivot = new GameObject("Pivot").transform;
                    c.pivot.SetParent(c.root, false);
                    c.label = Text("Label", new Vector3(0f, -cellH * 0.36f, -0.6f), new Vector2(cellW * 0.8f, 0.42f), "", CasinoText.Style.Title, 3f, c.root);
                    reel.cells[i] = c;
                    SetSymbol(c, PickSymbol(r));
                    c.root.localPosition = new Vector3(0f, RowY(i - 1), 0f);
                }
                _reels[r] = reel;
            }
        }

        private void BuildDeck()
        {
            float W = Reels * cellW, H = Rows * cellH, t = 0.32f;
            float dy = -H * 0.5f - t - 1.45f;
            Box("Deck", new Vector3(0f, dy, 0.05f), new Vector3(W + 2 * t + 1.9f, 2.9f, 0.7f), _dark);
            Box("DeckEdge", new Vector3(0f, dy + 1.45f, -0.27f), new Vector3(W + 2 * t + 1.9f, 0.12f, 0.3f), _gold);
            Box("DeckNeon", new Vector3(0f, dy - 1.32f, -0.32f), new Vector3(W * 0.9f, 0.06f, 0.06f), _trimTeal);
            float z = -0.45f;
            Text("BalanceLabel", new Vector3(-4.45f, dy + 0.58f, z), new Vector2(3.2f, 0.42f), "BALANCE", CasinoText.Style.Info, 3f);
            _balanceText = Text("Balance", new Vector3(-4.45f, dy - 0.12f, z), new Vector2(3.4f, 0.9f), "", CasinoText.Style.Balance, 8f);
            _modeTag = Text("ModeTag", new Vector3(-4.45f, dy - 0.78f, z), new Vector2(3f, 0.32f), "DEMO CREDITS", CasinoText.Style.Tag, 2f);
            _modeTag.color = new Color(1f, 1f, 1f, 0.55f);
            Text("WinLabel", new Vector3(-0.85f, dy + 0.58f, z), new Vector2(3f, 0.42f), "WIN", CasinoText.Style.Info, 3f);
            _winText = Text("Win", new Vector3(-0.85f, dy - 0.12f, z), new Vector2(3.4f, 0.95f), "", CasinoText.Style.Win, 9f);
            Text("BetLabel", new Vector3(2.35f, dy + 0.58f, z), new Vector2(2.4f, 0.42f), "BET", CasinoText.Style.Info, 3f);
            _betText = Text("Bet", new Vector3(2.35f, dy - 0.12f, z), new Vector2(1.7f, 0.8f), "", CasinoText.Style.Bet, 7f);
            _betDown = RoundButton("BetDown", new Vector3(1.05f, dy - 0.12f, -0.3f), 0.72f, _trimTeal, "-", 5f);
            _betUp = RoundButton("BetUp", new Vector3(3.65f, dy - 0.12f, -0.3f), 0.72f, _trimTeal, "+", 5f);
            _spinButton = RoundButton("SpinButton", new Vector3(5.45f, dy, -0.3f), 1.95f, _goldBright, "SPIN", 9f);
            _message = Text("Message", new Vector3(0f, H * 0.5f + t + 0.05f + 0.0f, -0.6f), new Vector2(7f, 0.45f), "", CasinoText.Style.Info, 3.2f);
            _message.transform.localPosition = new Vector3(-0.85f, dy + 1.08f, -0.45f);
        }

        private Transform RoundButton(string name, Vector3 pos, float diameter, Material m, string label, float labelSize)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, 0.16f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = m;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            ring.transform.localScale = new Vector3(1.12f, 0.5f, 1.12f);
            ring.GetComponent<Renderer>().sharedMaterial = _dark;
            var t = Text(name + "Label", Vector3.zero, new Vector2(diameter * 0.8f, diameter * 0.42f), label, CasinoText.Style.Button, labelSize);
            t.transform.SetParent(go.transform, true);
            t.transform.position = go.transform.position + new Vector3(0f, 0f, -0.2f);
            t.transform.rotation = Quaternion.identity;
            t.color = name == "SpinButton" ? new Color(0.16f, 0.1f, 0.02f) : Color.white;
            return go.transform;
        }

        // ------------------------------------------------------------------ symbols

        private int PickSymbol(int reel)
        {
            int roll = Random.Range(0, _totalWeight);
            for (int i = 0; i < symbols.Count; i++)
            {
                roll -= Mathf.Max(1, symbols[i].weight);
                if (roll < 0)
                {
                    // wilds land on the middle three reels only
                    if (symbols[i].wild && (reel == 0 || reel == Reels - 1)) return PickSymbol(reel);
                    return i;
                }
            }
            return 0;
        }

        private void SetSymbol(Cell c, int s)
        {
            if (c.symbol == s) return;
            if (c.symbol >= 0 && c.models.TryGetValue(c.symbol, out var old) && old) old.SetActive(false);
            c.symbol = s;
            if (!c.models.TryGetValue(s, out var go) || !go) { go = MakeModel(s, c.pivot); c.models[s] = go; }
            go.SetActive(true);
            var def = symbols[s];
            TileColor(c, def.color, 0.75f);
            c.label.text = "";
            if (def.wild || def.bonus) CasinoText.Apply(c.label, def.label, def.wild ? CasinoText.Style.Title : CasinoText.Style.Combo);
        }

        private GameObject MakeModel(int s, Transform parent)
        {
            var def = symbols[s];
            GameObject src = null;
            if (def.prefab)
            {
                var model = def.prefab.transform.Find("Model");
                src = model ? model.gameObject : def.prefab;
            }
            GameObject go;
            if (src)
            {
                go = Instantiate(src);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = GalaxyFx.GlowMaterial(def.color, 2f);
            }
            go.name = def.id;
            // fit the model inside the cell, centred
            var holder = new GameObject(def.id + " Holder").transform;
            holder.SetParent(parent, false);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, def.yaw, 0f) * (src ? src.transform.localRotation : Quaternion.identity);
            go.transform.localScale = src ? src.transform.localScale : Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float max = Mathf.Max(b.size.x, b.size.y, b.size.z * 0.6f);
                float target = Mathf.Min(cellW, cellH) * 0.78f * def.size;
                float k = max > 0.0001f ? target / max : 1f;
                go.transform.localScale *= k;
                go.transform.position -= (b.center - holder.position) * k;
                foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return holder.gameObject;
        }

        // ------------------------------------------------------------------ play

        private void Update()
        {
            float now = Time.time;
            // idle motion: each symbol sways and breathes; winners pulse
            foreach (var reel in _reels)
            {
                if (reel == null) continue;
                foreach (var c in reel.cells)
                {
                    float sway = Mathf.Sin(now * 0.9f + c.phase) * 14f;
                    float pulse = c.highlight ? 1f + 0.14f * Mathf.Abs(Mathf.Sin(now * 5f)) : 1f;
                    float stretch = reel.spinning ? 1.3f : 1f;
                    c.pivot.localRotation = Quaternion.Euler(Mathf.Sin(now * 0.7f + c.phase) * 5f, sway + (c.highlight ? now * 120f : 0f), 0f);
                    c.pivot.localScale = new Vector3(pulse / Mathf.Sqrt(stretch), pulse * stretch, pulse);
                    c.pivot.localPosition = new Vector3(0f, Mathf.Sin(now * 1.3f + c.phase) * 0.05f, 0f);
                }
            }
            // chasing bulbs
            int step = Mathf.FloorToInt(now * (_busy ? 12f : 5f));
            for (int i = 0; i < _bulbs.Count; i++)
            {
                bool on = (i + step) % 3 == 0;
                _bulbs[i].GetPropertyBlock(_mpb);
                var baseC = i % 2 == 0 ? new Color(1f, 0.8f, 0.3f) : new Color(0.3f, 0.9f, 1f);
                _mpb.SetColor("_EmissionColor", baseC * (on ? 4.5f : 0.35f));
                _bulbs[i].SetPropertyBlock(_mpb);
            }
            HandleInput();
            if (previewAutoSpin && !_busy && !_online) { _idleTimer += Time.deltaTime; if (_idleTimer > 3.2f) { _idleTimer = 0f; SpinNow(); } }
        }

        private void HandleInput()
        {
            if (SlotsLogin.Visible && SlotsServer.Instance != null) return;   // the sign-in card is open
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) SpinNow();
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame || _cam == null) return;
            if (!Physics.Raycast(_cam.ScreenPointToRay(p.position.ReadValue()), out var hit, 200f)) return;
            var tr = hit.transform;
            if (tr == _spinButton) { Press(_spinButton); SpinNow(); }
            else if (tr == _betUp && !_busy) { Press(_betUp); betIndex = Mathf.Min(BetLadder.Length - 1, betIndex + 1); Click(); UpdateHud(); }
            else if (tr == _betDown && !_busy) { Press(_betDown); betIndex = Mathf.Max(0, betIndex - 1); Click(); UpdateHud(); }
        }

        private void Press(Transform button) => StartCoroutine(PressRoutine(button));
        private IEnumerator PressRoutine(Transform b)
        {
            var home = b.localPosition;
            b.localPosition = home + new Vector3(0f, 0f, 0.12f);
            yield return new WaitForSeconds(0.12f);
            b.localPosition = home;
        }

        /// <summary>Spin once (button, space bar, or SendMessage("SpinNow")).</summary>
        public void SpinNow() { if (!_busy) StartCoroutine(SpinRoutine()); }

        private IEnumerator SpinRoutine()
        {
            if (_online && !SlotsServer.Online) { UseDemo(); FindAnyObjectByType<SlotsLogin>()?.Open(); yield break; }
            if (_balance < Bet) { ShowMessage(_online ? "NOT ENOUGH POINTS" : "NOT ENOUGH CREDITS", CasinoText.Style.Warning); yield break; }
            _busy = true;
            _spinCount++;
            long bet = Bet, before = _balance;
            _balance -= bet; _win = 0;
            UpdateHud();
            ClearWins();
            ShowMessage("GOOD LUCK!", CasinoText.Style.Info);
            Play("01_Lever_Pull", 0.8f);
            Play("02_Lever_Release", 0.6f);

            // ask for the result while the reels are already spinning
            SpinResult res = null;
            if (_online) SlotsServer.Instance.Spin(bet, System.Guid.NewGuid().ToString("N"), r => res = r);
            else res = DemoSpin(bet, before);

            yield return StartCoroutine(RunReels(() => res != null, () => res != null && res.error == null ? res.@base : null, 0.9f));

            if (res.error != null)
            {
                // nothing was charged (or the server already answered with the real balance): put the balance back
                _balance = _online && SlotsServer.Instance != null && SlotsServer.Instance.IsLoggedIn ? SlotsServer.Instance.Points : before;
                if (!_online) _demoBalance = _balance;
                UpdateHud();
                ShowMessage(res.error.ToUpperInvariant(), CasinoText.Style.Warning);
                if (_online && !SlotsServer.Online) { _online = false; FindAnyObjectByType<SlotsLogin>()?.Open(); }
                _busy = false;
                yield break;
            }

            long shown = 0;
            yield return StartCoroutine(ShowView(res.@base, bet, shown, v => shown = v));

            if (res.free != null && res.free.Length > 0)
            {
                int total = res.@base.freeSpinsAwarded;
                yield return new WaitForSeconds(0.5f);
                ShowBanner("Effects/WinBanners/Coin_Rush");
                Play("09_Jackpot_Chime", 0.9f);
                ShowMessage(total + " FREE SPINS!", CasinoText.Style.Combo);
                yield return new WaitForSeconds(2f);
                for (int i = 0; i < res.free.Length; i++)
                {
                    var f = res.free[i];
                    ClearWins();
                    ShowMessage($"FREE SPIN {i + 1}/{total}   x{f.multiplier}", CasinoText.Style.Combo);
                    Play("05_Arcade_Button", 0.5f, 1.2f);
                    yield return StartCoroutine(RunReels(() => true, () => f, 0.55f));
                    yield return StartCoroutine(ShowView(f, bet, shown, v => shown = v));
                    if (f.addedSpins > 0)
                    {
                        total += f.addedSpins;
                        ShowMessage($"+{f.addedSpins} FREE SPINS!", CasinoText.Style.Combo);
                        Play("09_Jackpot_Chime", 0.9f);
                        yield return new WaitForSeconds(1.2f);
                    }
                }
                ShowMessage("FREE SPINS WON " + Money(shown), CasinoText.Style.Win);
                yield return new WaitForSeconds(1f);
            }

            // the whole spin's result: big-win show, then settle the balance to what the server says
            float multiple = bet > 0 ? res.win / (float)bet : 0f;
            if (multiple >= 10f)
            {
                ShowBanner("Effects/WinBanners/Big_Win_HD");
                CasinoFx.Win(new Vector3(0f, 0.3f, -2f), multiple * 3f, true, 6f);
                Play("Big_Win", 0.9f);
                Play("08_Coin_Shower", 0.8f);
                Play("09_Jackpot_Chime", 0.9f);
                ShowMessage(multiple >= 50f ? "MEGA WIN!" : multiple >= 25f ? "SUPER WIN!" : "BIG WIN!", CasinoText.Style.Win);
            }
            else if (res.win > 0) ShowMessage("WINNER!", CasinoText.Style.Win);
            else ShowMessage("SPIN AGAIN", CasinoText.Style.Info);
            if (res.limitClamped) ShowMessage("DAILY WIN CAP REACHED", CasinoText.Style.Warning);

            if (res.win > 0)
            {
                float d = Mathf.Clamp(0.6f + multiple * 0.03f, 0.6f, 3f), t = 0f;
                long from = shown;
                while (t < d) { t += Time.deltaTime; _win = (long)Mathf.Lerp(from, res.win, t / d); UpdateHud(); yield return null; }
                _win = res.win;
                Play("07_Coins_Into_Metal_Tray", 0.6f);
            }
            _balance = res.balance;
            if (!_online) _demoBalance = _balance;
            UpdateHud();
            yield return new WaitForSeconds(multiple >= 10f ? 1.6f : 0.3f);
            _busy = false;
        }

        /// <summary>Demo maths; the preview flags redraw until the wanted kind of spin turns up.</summary>
        private SpinResult DemoSpin(long bet, long before)
        {
            var r = SlotMath.Play(bet, before);
            for (int guard = 0; guard < 20000; guard++)
            {
                bool wantBig = previewBigWinOnSpin > 0 && _spinCount == previewBigWinOnSpin && r.totalMultiple < 10;
                bool wantFree = previewFreeSpinsOnSpin > 0 && _spinCount == previewFreeSpinsOnSpin && r.free.Length == 0;
                if (!wantBig && !wantFree) break;
                r = SlotMath.Play(bet, before);
            }
            return r;
        }

        /// <summary>Spins every reel until ready() and the minimum time, then stops them left to right on view().</summary>
        private IEnumerator RunReels(System.Func<bool> ready, System.Func<SpinView> view, float minTime)
        {
            _loop.clip = Clip("03_Slot_Reels");
            if (_loop.clip) _loop.Play();
            for (int r = 0; r < Reels; r++) { _reels[r].spinning = true; _reels[r].speed = 0f; }
            float t = 0f;
            var stopAt = new float[Reels];
            bool planned = false;
            int landed = 0;
            while (landed < Reels)
            {
                t += Time.deltaTime;
                if (!planned && t >= minTime && ready())
                {
                    planned = true;
                    var v = view();
                    int bonusSoFar = 0;
                    for (int r = 0; r < Reels; r++)
                    {
                        for (int k = 0; k < Rows; k++)
                        {
                            int i = r * Rows + k;
                            _grid[r, k] = v != null ? SymbolIndex(v.cells[i]) : PickSymbol(r);
                            _wildMult[r, k] = v != null && v.wildMults != null ? Mathf.Max(1, v.wildMults[i]) : 1;
                        }
                        stopAt[r] = t + r * 0.28f + (bonusSoFar >= 2 ? 0.9f : 0f);   // tease the last reels when two crabs are showing
                        for (int k = 0; k < Rows; k++) if (_grid[r, k] == _bonusIndex) bonusSoFar++;
                    }
                }
                for (int r = 0; r < Reels; r++)
                {
                    var reel = _reels[r];
                    if (!reel.spinning) continue;
                    reel.speed = Mathf.MoveTowards(reel.speed, 30f, 90f * Time.deltaTime);
                    Scroll(reel, r, reel.speed * Time.deltaTime);
                    if (planned && t >= stopAt[r]) { reel.spinning = false; StartCoroutine(Land(reel, r)); landed++; }
                }
                yield return null;
            }
            while (System.Array.Exists(_reels, x => x.landing)) yield return null;
            _loop.Stop();
        }

        private void Scroll(Reel reel, int r, float delta)
        {
            int n = Rows + 1;
            reel.offset = (reel.offset + delta) % (n * cellH);
            for (int i = 0; i < n; i++)
            {
                var c = reel.cells[i];
                float y = RowY(-1) - ((i * cellH + reel.offset) % (n * cellH));
                if (y > c.root.localPosition.y + 0.01f) { SetSymbol(c, PickSymbol(r)); WildLabel(c, 1); }   // wrapped to the top: new symbol
                c.root.localPosition = new Vector3(0f, y, 0f);
                SetTileAlpha(c, 0.25f);
            }
        }

        private IEnumerator Land(Reel reel, int r)
        {
            reel.landing = true;
            reel.offset = 0f;
            for (int k = 0; k < Rows; k++) { SetSymbol(reel.cells[k + 1], _grid[r, k]); WildLabel(reel.cells[k + 1], _wildMult[r, k]); }
            SetSymbol(reel.cells[0], PickSymbol(r)); WildLabel(reel.cells[0], 1);
            float d = 0.32f, t = 0f, drop = cellH * 0.9f;
            while (t < d)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / d);
                float back = 1f + 2.2f * Mathf.Pow(u - 1f, 3f) + 1.2f * Mathf.Pow(u - 1f, 2f);   // ease out with a small overshoot
                for (int i = 0; i <= Rows; i++)
                    reel.cells[i].root.localPosition = new Vector3(0f, RowY(i - 1) + drop * (1f - back), 0f);
                yield return null;
            }
            for (int i = 0; i <= Rows; i++)
            {
                reel.cells[i].root.localPosition = new Vector3(0f, RowY(i - 1), 0f);
                SetTileAlpha(reel.cells[i], 0.75f);
            }
            Play("10_Metal_Clank", 0.45f, 0.9f + r * 0.05f);
            for (int k = 0; k < Rows; k++) if (_wildMult[r, k] > 1) Play("09_Jackpot_Chime", 0.35f, 1.3f);
            reel.landing = false;
        }

        /// <summary>Wilds show their multiplier under the model: WILD, WILD x2, x3, x5.</summary>
        private void WildLabel(Cell c, int mult)
        {
            if (c.symbol != _wildIndex) return;
            string text = mult > 1 ? "WILD x" + mult : symbols[c.symbol].label;
            CasinoText.Apply(c.label, text, mult > 1 ? CasinoText.Style.Combo : CasinoText.Style.Title);
        }

        private void SetTileAlpha(Cell c, float a)
        {
            TileColor(c, symbols[Mathf.Max(0, c.symbol)].color, a);
        }

        private void TileColor(Cell c, Color color, float a)
        {
            c.tile.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", new Color(color.r, color.g, color.b, a));
            _mpb.SetColor("_EmissionColor", color * (a * 1.5f));
            c.tile.SetPropertyBlock(_mpb);
        }

        // ------------------------------------------------------------------ wins

        /// <summary>Shows one spin's winning lines and crabs (as decided by the server) and counts its win onto the meter.</summary>
        private IEnumerator ShowView(SpinView v, long bet, long shownBefore, System.Action<long> setShown)
        {
            long shown = shownBefore;
            if (v.lines != null)
                foreach (var w in v.lines)
                {
                    var pts = new List<Vector3>();
                    for (int r = 0; r < Reels; r++)
                    {
                        var cell = _reels[r].cells[Lines[w.line][r] + 1];
                        pts.Add(cell.root.position + new Vector3(0f, 0f, -0.9f));
                        if (r < w.count) cell.highlight = true;
                    }
                    DrawLine(pts, LineColors[w.line % LineColors.Length]);
                    int mr = Mathf.Min(2, w.count - 1);
                    var mid = _reels[mr].cells[Lines[w.line][mr] + 1].root.position;
                    CasinoFx.Win(mid + new Vector3(0f, 0f, -1.2f), w.win / (float)Mathf.Max(1, bet) * 10f, false, 1.6f);
                    Play("11_Arcade_Win_Jingle", 0.7f);
                    if (w.multiplier > 1) ShowMessage($"WILD x{w.multiplier}!  {Money(w.win)}", CasinoText.Style.Combo);
                    shown += w.win; _win = shown; UpdateHud();
                    yield return new WaitForSeconds(0.45f);
                }
            if (v.crabs >= 3)
            {
                for (int r = 0; r < Reels; r++) for (int k = 0; k < Rows; k++) if (_grid[r, k] == _bonusIndex) _reels[r].cells[k + 1].highlight = true;
                Play("09_Jackpot_Chime", 0.9f);
                shown += v.scatterWin; _win = shown; UpdateHud();
                yield return new WaitForSeconds(0.6f);
            }
            setShown(shown);
        }

        private void DrawLine(List<Vector3> pts, Color color)
        {
            var go = new GameObject("Payline");
            go.transform.SetParent(transform, true);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            lr.widthMultiplier = 0.13f;
            lr.numCornerVertices = 4; lr.numCapVertices = 4;
            lr.sharedMaterial = GalaxyFx.LineMaterial(color);
            lr.startColor = lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lineObjs.Add(go);
        }

        private void ClearWins()
        {
            foreach (var go in _lineObjs) if (go) Destroy(go);
            _lineObjs.Clear();
            foreach (var reel in _reels) foreach (var c in reel.cells) c.highlight = false;
            if (_banner) Destroy(_banner.gameObject);
        }

        private void ShowBanner(string resource)
        {
            var tex = Resources.Load<Texture2D>(resource);
            if (tex == null) return;
            if (_banner) Destroy(_banner.gameObject);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "WinBanner";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = new Vector3(0f, 0.2f, -2.6f);
            var m = RuntimeMaterials.New("Line", "Sprites/Default");
            m.mainTexture = tex;
            q.GetComponent<Renderer>().sharedMaterial = m;
            _banner = q.transform;
            StartCoroutine(BannerRoutine(q.transform, 7.5f * tex.width / Mathf.Max(1f, tex.height), 7.5f));
        }

        private IEnumerator BannerRoutine(Transform b, float w, float h)
        {
            float t = 0f;
            while (b && t < 2.6f)
            {
                t += Time.deltaTime;
                float s = t < 0.35f ? Mathf.SmoothStep(0.2f, 1.08f, t / 0.35f) : t < 0.5f ? Mathf.Lerp(1.08f, 1f, (t - 0.35f) / 0.15f) : 1f;
                float fade = t > 2.1f ? 1f - (t - 2.1f) / 0.5f : 1f;
                b.localScale = new Vector3(w * 0.55f * s, h * 0.55f * s, 1f);
                var r = b.GetComponent<Renderer>();
                if (r) r.sharedMaterial.color = new Color(1f, 1f, 1f, fade);
                yield return null;
            }
            if (b) Destroy(b.gameObject);
        }

        // ------------------------------------------------------------------ hud & sound

        private static string Money(long v) => v.ToString("N0");

        private void UpdateHud()
        {
            if (_balanceText) CasinoText.Apply(_balanceText, Money(_balance), CasinoText.Style.Balance);
            if (_winText) CasinoText.ApplyAlphabet(_winText, _win > 0 ? Money(_win) : "-", CasinoText.Style.Win, 3f, LaserBlue);
            if (_betText) CasinoText.Apply(_betText, Money(Bet), CasinoText.Style.Bet);
            if (_modeTag) _modeTag.text = _online ? "POINTS" : "DEMO CREDITS";
        }

        private void ShowMessage(string text, CasinoText.Style style)
        {
            if (_message) CasinoText.ApplyAlphabet(_message, text, style, 2f, LaserBlue);   // CashWorld Cannon letters
        }

        private static AudioClip Clip(string name) => Resources.Load<AudioClip>("Audio/SlotPack/" + name);
        private void Play(string name, float volume, float pitch = 1f)
        {
            var c = Clip(name);
            if (c == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(c, volume);
        }
        private void Click() => Play("05_Arcade_Button", 0.6f);
    }

    /// <summary>Slow drift and breathing on the backdrop so the scene never feels frozen.</summary>
    public class SlotBackdropDrift : MonoBehaviour
    {
        private Vector3 _home, _scale;
        private void Start() { _home = transform.localPosition; _scale = transform.localScale; }
        private void Update()
        {
            float t = Time.time;
            transform.localPosition = _home + new Vector3(Mathf.Sin(t * 0.05f) * 0.8f, Mathf.Sin(t * 0.07f) * 0.4f, 0f);
            transform.localScale = _scale * (1.02f + Mathf.Sin(t * 0.09f) * 0.02f);
        }
    }
}
