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
        public static event Action<long> BalanceUpdated;

        [Tooltip("Backend base URL, no trailing slash.")]
        public string baseUrl = "https://cashworld-backend-production.up.railway.app";

        public string AccessToken { get; private set; }
        public string Username { get; private set; }
        public long Points { get; private set; }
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
        }

        private void Start() => StartCoroutine(BalancePoll());

        [Serializable] private class LoginBody { public string username; public string password; }
        [Serializable] private class LoginUser { public string username; public string role; }
        [Serializable] private class LoginWallet { public double points; }
        [Serializable] private class LoginResponse { public string accessToken; public LoginUser user; public LoginWallet wallet; }
        [Serializable] private class ConfigResponse { public bool canPlay; public bool open; }
        [Serializable] private class SpinBody { public long bet; public string spinId; }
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
                Points = res.wallet != null ? (long)res.wallet.points : 0;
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
        public void Spin(long bet, string spinId, Action<SpinResult> done) => StartCoroutine(SpinRoutine(bet, spinId, done));

        private IEnumerator SpinRoutine(long bet, string spinId, Action<SpinResult> done)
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
                    Points = (long)me.balance;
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
