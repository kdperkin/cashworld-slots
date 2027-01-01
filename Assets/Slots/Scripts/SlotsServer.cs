using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace CashWorld.Slots
{
    /// <summary>
    /// Talks to the CashWorld backend, the same server and points wallet as Galaxy Raid.
    ///   POST /api/auth/login     sign in (the game keeps its own sign-in, as Galaxy Raid does)
    ///   GET  /api/slots/config   bets, pay table, can this account play
    ///   POST /api/slots/spin     the server decides the spin and moves the points
    ///   GET  /api/cashier/me     balance, polled so website loads and redeems show up here
    /// </summary>
    public class SlotsServer : MonoBehaviour
    {
        public static SlotsServer Instance { get; private set; }
        public static bool Online => Instance != null && Instance.IsLoggedIn;
        public static event Action<double> BalanceUpdated;

        [Tooltip("Backend base URL, no trailing slash.")]
        public string baseUrl = "https://cashworld-backend-production.up.railway.app";

        [Tooltip("Skip the sign-in card and start the game straight away. In the WebGL build the arcade page hands us the signed-in player's token (?token=...); in the editor it starts in demo unless a test login is stored.")]
        public bool autoStart = true;

        // So the sign-in card knows, before any instance exists, whether to show itself at boot.
        public static bool AutoStart = true;

        public string AccessToken { get; private set; }
        public string Username { get; private set; }
        public double Points { get; private set; }
        public bool CanPlay { get; private set; }
        public bool IsLoggedIn => !string.IsNullOrEmpty(AccessToken);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStatic() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null || FindAnyObjectByType<GalaxySlotMachine>() == null) return;
            var go = new GameObject("SlotsServer");
            DontDestroyOnLoad(go);
            go.AddComponent<SlotsServer>();
            go.AddComponent<SlotsLogin>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            AutoStart = autoStart;
        }

        private void Start()
        {
            StartCoroutine(BootFlow());
            StartCoroutine(BalancePoll());
        }

        /// <summary>
        /// Decides how the game opens. With autoStart on, the sign-in card never appears:
        ///   - WebGL: if the arcade page passed a session token (?token=...), sign in with it → real points.
        ///   - Editor: if a test login is stored on this machine (EditorPrefs, never in the build or repo), sign in with it.
        ///   - Otherwise: the sign-in card opens. Players get no practice credits.
        /// With autoStart off, the old sign-in card drives everything, exactly as before.
        /// </summary>
        private IEnumerator BootFlow()
        {
            SlotsLogin.Visible = !autoStart;     // the card only shows when auto-start is turned off
            yield return null;                   // let the slot machine finish building its HUD first
            var machine = FindAnyObjectByType<GalaxySlotMachine>();
            if (!autoStart) yield break;

            string token = ExternalToken();
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(token))
            {
                string u = UnityEditor.EditorPrefs.GetString("CashWorldSlots.TestUser", "");
                string p = UnityEditor.EditorPrefs.GetString("CashWorldSlots.TestPass", "");
                if (u.Length > 0 && p.Length > 0)
                {
                    bool done = false, good = false;
                    Login(u, p, (ok, info) => { good = ok; done = true; });
                    while (!done) yield return null;
                    if (good) { machine?.UseServer(); yield break; }
                }
            }
#endif
            if (!string.IsNullOrEmpty(token))
            {
                bool done = false, good = false;
                yield return StartCoroutine(TokenSignIn(token, ok => { good = ok; done = true; }));
                if (good) { machine?.UseServer(); yield break; }
            }
            machine?.UseDemo();                  // reels stay drawn behind the card; taps are blocked while it is open
            SlotsLogin.Visible = true;           // no account on hand → the regular sign-in card (no practice play)
        }

        /// <summary>In the WebGL build the arcade page carries the signed-in player's token in the URL: ...index.html?token=XXXX</summary>
        private static string ExternalToken()
        {
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url)) return null;
            int i = url.IndexOf("token=", StringComparison.Ordinal);
            if (i < 0) return null;
            i += 6;
            int j = url.IndexOf('&', i);
            string t = j < 0 ? url.Substring(i) : url.Substring(i, j - i);
            return UnityWebRequest.UnEscapeURL(t);
        }

        /// <summary>Signs in using a session token the arcade already issued, instead of a username and password.</summary>
        private IEnumerator TokenSignIn(string token, Action<bool> done)
        {
            AccessToken = token;
            using (var req = UnityWebRequest.Get(baseUrl + "/api/slots/config"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + token);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Logout(); done?.Invoke(false); yield break; }
                var cfg = JsonUtility.FromJson<ConfigResponse>(req.downloadHandler.text);
                CanPlay = cfg != null && cfg.canPlay;
            }
            using (var req = UnityWebRequest.Get(baseUrl + "/api/cashier/me"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + token);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var me = JsonUtility.FromJson<MeResponse>(req.downloadHandler.text);
                    if (me != null && me.balance >= 0) Points = me.balance;
                }
            }
            if (string.IsNullOrEmpty(Username)) Username = "PLAYER";
            if (!CanPlay) { Logout(); done?.Invoke(false); yield break; }
            BalanceUpdated?.Invoke(Points);
            done?.Invoke(true);
        }

        [Serializable] private class LoginBody { public string username; public string password; }
        [Serializable] private class LoginUser { public string username; public string role; }
        [Serializable] private class LoginWallet { public double points; }
        [Serializable] private class LoginResponse { public string accessToken; public LoginUser user; public LoginWallet wallet; }
        [Serializable] private class ConfigResponse { public bool canPlay; public bool open; }
        [Serializable] private class SpinBody { public double bet; public string spinId; }
        [Serializable] private class MeResponse { public double balance; }
        [Serializable] private class ErrorBody { public string error; public string message; }

        /// <summary>Signs in, then asks whether this account can play slots. done(ok, message).</summary>
        public void Login(string username, string password, Action<bool, string> done) => StartCoroutine(LoginRoutine(username, password, done));

        private IEnumerator LoginRoutine(string username, string password, Action<bool, string> done)
        {
            using (var req = Post("/api/auth/login", JsonUtility.ToJson(new LoginBody { username = username, password = password }), null))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { done?.Invoke(false, ErrorText(req)); yield break; }
                var res = JsonUtility.FromJson<LoginResponse>(req.downloadHandler.text);
                if (res == null || string.IsNullOrEmpty(res.accessToken)) { done?.Invoke(false, "Sign in failed."); yield break; }
                AccessToken = res.accessToken;
                Username = res.user != null ? res.user.username : username;
                Points = res.wallet != null ? res.wallet.points : 0;
            }
            using (var req = UnityWebRequest.Get(baseUrl + "/api/slots/config"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                req.timeout = 10;
                yield return req.SendWebRequest();
                var cfg = req.result == UnityWebRequest.Result.Success ? JsonUtility.FromJson<ConfigResponse>(req.downloadHandler.text) : null;
                CanPlay = cfg != null && cfg.canPlay;
            }
            if (!CanPlay) { Logout(); done?.Invoke(false, "Galaxy Fortune isn't open yet. Check back soon!"); yield break; }
            BalanceUpdated?.Invoke(Points);
            done?.Invoke(true, Username);
        }

        public void Logout() { AccessToken = null; Username = null; Points = 0; CanPlay = false; }

        /// <summary>One paid spin. The server debits the bet, decides the result and credits the win before answering.</summary>
        public void Spin(double bet, string spinId, Action<SpinResult> done) => StartCoroutine(SpinRoutine(bet, spinId, done));

        private IEnumerator SpinRoutine(double bet, string spinId, Action<SpinResult> done)
        {
            if (!IsLoggedIn) { done?.Invoke(new SpinResult { spinId = spinId, error = "Not signed in." }); yield break; }
            // a dropped connection is retried with the same spinId: the server never charges the same spin twice
            for (int attempt = 0; attempt < 3; attempt++)
            {
                using (var req = Post("/api/slots/spin", JsonUtility.ToJson(new SpinBody { bet = bet, spinId = spinId }), AccessToken))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        var res = JsonUtility.FromJson<SpinResult>(req.downloadHandler.text);
                        if (res == null || res.@base == null || res.@base.cells == null || res.@base.cells.Length != 15)
                            res = new SpinResult { spinId = spinId, error = "Bad response from the server." };
                        else Points = res.balance;
                        done?.Invoke(res);
                        yield break;
                    }
                    bool refused = req.responseCode >= 400 && req.responseCode < 500;
                    if (refused || attempt == 2)
                    {
                        if (req.responseCode == 401) Logout();
                        done?.Invoke(new SpinResult { spinId = spinId, error = ErrorText(req) });
                        yield break;
                    }
                }
                yield return new WaitForSeconds(0.6f * (attempt + 1));
            }
        }

        private IEnumerator BalancePoll()
        {
            var wait = new WaitForSeconds(6f);
            while (true)
            {
                yield return wait;
                if (!IsLoggedIn) continue;
                using (var req = UnityWebRequest.Get(baseUrl + "/api/cashier/me"))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                    req.timeout = 10;
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) continue;
                    var me = JsonUtility.FromJson<MeResponse>(req.downloadHandler.text);
                    if (me == null || me.balance < 0) continue;
                    Points = me.balance;
                    BalanceUpdated?.Invoke(Points);
                }
            }
        }

        private UnityWebRequest Post(string path, string json, string token)
        {
            var req = new UnityWebRequest(baseUrl + path, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 12,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token);
            return req;
        }

        private static string ErrorText(UnityWebRequest req)
        {
            string body = req.downloadHandler != null ? req.downloadHandler.text : null;
            if (!string.IsNullOrEmpty(body) && body.Contains("\"message\""))
            {
                var err = JsonUtility.FromJson<ErrorBody>(body);
                if (err != null && !string.IsNullOrEmpty(err.message)) return err.message;
            }
            if (!string.IsNullOrEmpty(body) && body.Contains("\"error\""))
            {
                var err = JsonUtility.FromJson<ErrorBody>(body);
                if (err != null && !string.IsNullOrEmpty(err.error)) return err.error;
            }
            return "Connection problem. Check your internet and try again.";
        }
    }
}
