using System;
using System.Collections;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;
using VAMainMenu;

namespace VAMultiplayer
{
    [DefaultExecutionOrder(-10000)]
    public sealed class VANetworkSession : MonoBehaviour
    {
        public enum Stage { Idle, Connecting, Lobby, Loading, Playing, Disconnected }
        public static VANetworkSession Instance { get; private set; }
        public VAMultiplayerConfig Config { get; private set; }
        public VAMultiplayerMenu Menu { get; private set; }
        public VANetworkWorld World { get; private set; }
        public NetworkManager Network { get; private set; }
        public Stage State { get; private set; }
        public bool IsHost { get; private set; }
        public bool IsOnline => State != Stage.Idle;
        public bool CanStartSinglePlayer => !closing && State == Stage.Idle;
        public bool PartnerConnected { get; private set; }
        public bool MatchStarted { get; private set; }
        public bool GuestReady { get; private set; }
        public string JoinCode { get; private set; } = "";
        public string Status { get; private set; } = "Choose how to play.";
        public string Error { get; private set; } = "";
        public bool HasReconnect => !string.IsNullOrEmpty(PlayerPrefs.GetString(CodeKey)) && !string.IsNullOrEmpty(PlayerPrefs.GetString(TokenKey));
        public NetInventory GuestInventory { get; private set; } = new NetInventory();
        public NetPose GuestPose { get; set; }
        public int GuestBooks { get; set; }
        public long LastRadioSequence { get; set; }
        public bool TestMode { get; private set; }
        private const string Channel = "VA.COOP.1", PoseChannel = "VA.POSE.1";
        private const string CodeKey = "VA.Coop.Code", TokenKey = "VA.Coop.Reconnect";
        private UnityTransport transport;
        private string guestToken = "", localToken = "";
        private ulong guestId = ulong.MaxValue;
        private long outgoingSequence, lastGuestCommand;
        private double commandWindow;
        private int commandCount, operation;
        private bool readySent, localReady, intentionalShutdown, callbacksReady, wasBackground, closing;
        private float connectDeadline, nextPoseAt;
        private static bool quitting;
        public event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; quitting = false; }
        public static VANetworkSession Ensure()
        {
            if (Instance != null) return Instance;
            var root = new GameObject("VA Online Co-op");
            return root.AddComponent<VANetworkSession>();
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            Config = Resources.Load<VAMultiplayerConfig>("VAMultiplayerConfig");
            if (Config == null) { Debug.LogError("VA multiplayer configuration is missing."); enabled = false; return; }
            Menu = gameObject.AddComponent<VAMultiplayerMenu>();
            wasBackground = Application.runInBackground;
            SceneManager.sceneLoaded += SceneLoaded;
        }
        public void OpenMenu(VAMainMenuController owner) => Menu.Open(owner);
        private void Notify(string message = null)
        {
            if (message != null) Status = message;
            Changed?.Invoke();
        }
        public void SetError(string message) { Error = message; Notify(); }
        private async Task InitializeServices()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                string profile = CommandLine("-va-profile") ?? "va-player";
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
        private void CreateNetwork()
        {
            if (Network != null) return;
            transport = gameObject.AddComponent<UnityTransport>();
            transport.MaxPayloadSize = 32768;
            Network = gameObject.AddComponent<NetworkManager>();
            Network.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport, EnableSceneManagement = false,
                ConnectionApproval = true, ForceSamePrefabs = false, TickRate = 30,
                ClientConnectionBufferTimeout = 20
            };
            Network.ConnectionApprovalCallback += Approve;
            Network.OnClientConnectedCallback += Connected;
            Network.OnClientDisconnectCallback += Disconnected;
            Network.OnTransportFailure += TransportFailed;
        }
        private async Task WaitForShutdown()
        {
            if (Network == null) return;
            if (Network.IsListening) Network.Shutdown();
            for (int i = 0; i < 100 && (Network.IsListening || Network.ShutdownInProgress); i++) await Task.Delay(25);
            if (Network.IsListening || Network.ShutdownInProgress) throw new Exception("The previous connection is still closing. Please try again.");
            callbacksReady = false;
        }
        public async Task HostAsync(bool directTest = false, ushort port = 7777)
        {
            if (closing || State == Stage.Connecting || State == Stage.Lobby || MatchStarted) return;
            VAGameMode.BeginCooperative();
            int attempt = ++operation; Error = ""; State = Stage.Connecting; IsHost = true; TestMode = Debug.isDebugBuild && (directTest || CommandLine("-va-network-test") == "1");
            intentionalShutdown = true; connectDeadline = 0;
            Notify("Creating your private session...");
            try
            {
                CreateNetwork(); await WaitForShutdown();
                if (directTest) { transport.SetConnectionData("127.0.0.1", port, "127.0.0.1"); JoinCode = "LOCAL"; }
                else
                {
                    await InitializeServices();
                    var allocation = await RelayService.Instance.CreateAllocationAsync(1);
                    if (attempt != operation) return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
                    JoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                }
                if (attempt != operation) return;
                guestToken = ""; guestId = ulong.MaxValue; GuestPose = null; GuestBooks = 0; LastRadioSequence = 0;
                GuestInventory = new NetInventory(); PartnerConnected = false; GuestReady = false;
                MatchStarted = false; outgoingSequence = lastGuestCommand = 0; intentionalShutdown = false;
                Application.runInBackground = true;
                if (!Network.StartHost()) throw new Exception("The host connection could not be started.");
                RegisterMessages(); State = Stage.Lobby; Notify("Share the code with your partner.");
            }
            catch (Exception error) { if (attempt == operation) FailConnection(error); }
        }
        public async Task JoinAsync(string code, bool reconnect = false, bool directTest = false, ushort port = 7777)
        {
            if (closing || State == Stage.Connecting) return;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (!directTest && !ValidCode(code)) { SetError("Enter the join code from your host."); return; }
            VAGameMode.BeginCooperative();
            int attempt = ++operation; Error = ""; State = Stage.Connecting; IsHost = false; TestMode = Debug.isDebugBuild && (directTest || CommandLine("-va-network-test") == "1");
            connectDeadline = 0;
            JoinCode = code; localToken = reconnect ? PlayerPrefs.GetString(TokenKey, "") : "";
            if (!reconnect && PlayerPrefs.GetString(CodeKey) == code) localToken = PlayerPrefs.GetString(TokenKey, "");
            Notify(reconnect ? "Reconnecting to your partner..." : "Joining your partner...");
            try
            {
                CreateNetwork(); intentionalShutdown = true; await WaitForShutdown();
                if (directTest) transport.SetConnectionData("127.0.0.1", port);
                else
                {
                    await InitializeServices();
                    var allocation = await RelayService.Instance.JoinAllocationAsync(code);
                    if (attempt != operation) return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
                }
                if (attempt != operation) return;
                Network.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new NetHello { token = localToken }));
                MatchStarted = false; PartnerConnected = false; readySent = localReady = false;
                outgoingSequence = 0; intentionalShutdown = false; Application.runInBackground = true;
                if (!Network.StartClient()) throw new Exception("The connection could not be started.");
                RegisterMessages(); connectDeadline = Time.realtimeSinceStartup + 25;
            }
            catch (Exception error) { if (attempt == operation) FailConnection(error); }
        }
        public Task ReconnectAsync() => JoinAsync(PlayerPrefs.GetString(CodeKey, ""), true);
        private void FailConnection(Exception error)
        {
            intentionalShutdown = true; if (Network != null && Network.IsListening) Network.Shutdown();
            State = World != null ? Stage.Disconnected : Stage.Idle;
            PartnerConnected = false; Error = FriendlyError(error); Notify("Could not connect.");
            if (World != null) World.HoldForConnection(true);
        }
        private static string FriendlyError(Exception error)
        {
            string message = error.Message ?? "Connection failed.";
            if (message.IndexOf("404", StringComparison.OrdinalIgnoreCase) >= 0 || message.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
                return "That session is no longer available. Check the code and make sure the host is still playing.";
            return message.Length > 240 ? message.Substring(0, 240) : message;
        }
        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false; response.Approved = false; response.Pending = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId) { response.Approved = true; return; }
            if (PartnerConnected || guestId != ulong.MaxValue) { response.Reason = "This two-player session is full."; return; }
            if (request.Payload == null || request.Payload.Length > 512) { response.Reason = "Invalid connection request."; return; }
            NetHello hello;
            try { hello = JsonUtility.FromJson<NetHello>(Encoding.UTF8.GetString(request.Payload)); }
            catch { response.Reason = "Invalid connection request."; return; }
            if (hello == null || hello.protocol != 2) { response.Reason = "Both players need the same version of VA."; return; }
            if (!string.IsNullOrEmpty(guestToken) && hello.token != guestToken)
            { response.Reason = "This seat is reserved for the disconnected partner. Use Reconnect, or ask the host to create a new session."; return; }
            if (string.IsNullOrEmpty(guestToken)) guestToken = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            guestId = request.ClientNetworkId; response.Approved = true;
        }
        private void RegisterMessages()
        {
            if (callbacksReady || Network.CustomMessagingManager == null) return;
            callbacksReady = true;
            Network.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);
            Network.CustomMessagingManager.RegisterNamedMessageHandler(PoseChannel, ReceivePose);
        }
        private void Connected(ulong id)
        {
            RegisterMessages();
            if (IsHost)
            {
                if (id == NetworkManager.ServerClientId) return;
                if (id != guestId) { Network.DisconnectClient(id, "Session is full."); return; }
                PartnerConnected = true; GuestReady = false; lastGuestCommand = 0;
                Send(id, "welcome", new NetWelcome { token = guestToken, code = JoinCode, started = MatchStarted });
                if (World != null) World.PartnerJoined();
                Notify(MatchStarted ? "Your partner is reconnecting..." : "Partner connected. Ready when you are.");
            }
            else if (id == Network.LocalClientId) Notify("Connected. Waiting for the host...");
        }
        private void Disconnected(ulong id)
        {
            if (intentionalShutdown || quitting) return;
            if (IsHost)
            {
                if (id == NetworkManager.ServerClientId) return;
                if (id != guestId) return;
                PartnerConnected = false; GuestReady = false; guestId = ulong.MaxValue;
                if (World != null) World.PartnerLeft();
                Notify("Partner disconnected. Their place is reserved so they can reconnect.");
            }
            else
            {
                PartnerConnected = false; State = Stage.Disconnected;
                Error = string.IsNullOrEmpty(Network.DisconnectReason) ? "Connection lost. You can reconnect while the host is still playing." : Network.DisconnectReason;
                StartCoroutine(ShowConnectionLoss()); Notify("Disconnected.");
            }
        }
        private IEnumerator ShowConnectionLoss()
        {
            var intro = FindAnyObjectByType<VAIntroSequence>();
            if (intro != null) Destroy(intro.gameObject);
            yield return null; // Intro cleanup restores its own controls and canvases first.
            if (State != Stage.Disconnected) yield break;
            if (World != null) World.HoldForConnection(true);
            Menu.ShowDisconnected();
        }
        private void TransportFailed()
        {
            if (intentionalShutdown || quitting) return;
            Error = "The network connection was interrupted.";
            State = Stage.Disconnected; StartCoroutine(ShowConnectionLoss()); Notify("Disconnected.");
        }
        public void SetReady(bool ready)
        {
            if (State != Stage.Lobby || IsHost) return;
            Send(NetworkManager.ServerClientId, ready ? "ready-on" : "ready-off", new NetReply());
            GuestReady = ready; Notify(ready ? "Ready. Waiting for the host to start." : "Choose Ready when you want to begin.");
        }
        public void StartTogether()
        {
            if (!IsHost || State != Stage.Lobby || !PartnerConnected || !GuestReady) return;
            MatchStarted = true; GuestReady = false; SendGuest("start", new NetReply()); BeginGameplay(false);
        }
        private void BeginGameplay(bool reconnect)
        {
            MatchStarted = true; State = Stage.Loading; localReady = readySent = false;
            if (World != null) { World.HoldForConnection(false); World.Dispose(); World = null; }
            Time.timeScale = 1; AudioListener.pause = false;
            Menu.HideForGame(); Notify(reconnect ? "Restoring your place in the session..." : "Starting your shared adventure...");
            if (reconnect || TestMode) SceneManager.LoadSceneAsync(Config.gameplayScene);
            else VAIntroSequence.Begin(Config.intro, Config.gameplayScene);
        }
        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == Config.menuScene)
            {
                if (MatchStarted && State != Stage.Disconnected) LeaveSession(false);
                return;
            }
            if (scene.path != Config.gameplayScene || !IsOnline || !MatchStarted) return;
            World = new VANetworkWorld(this);
            World.BindScene();
            if (State == Stage.Disconnected) StartCoroutine(ShowConnectionLoss());
        }
        private void Update()
        {
            if (State == Stage.Connecting && !IsHost && connectDeadline > 0 && Time.realtimeSinceStartup > connectDeadline)
            { connectDeadline = 0; FailConnection(new Exception("The connection timed out. Check the code and try again.")); }
            if (World == null) return;
            World.Tick();
            if (State == Stage.Loading && FindAnyObjectByType<VAIntroSequence>() == null && World.Initialized)
            {
                if (!localReady)
                {
                    localReady = true; World.HoldForConnection(true);
                    if (!IsHost) { Send(NetworkManager.ServerClientId, "world-ready", new NetReply()); readySent = true; }
                }
                TryReleaseWorld();
            }
            if ((State == Stage.Playing || (State == Stage.Loading && localReady)) && Time.unscaledTime >= nextPoseAt)
            {
                nextPoseAt = Time.unscaledTime + .05f;
                NetPose pose = World.LocalPose();
                if (IsHost) { if (PartnerConnected) SendPose(guestId, pose); }
                else if (Network.IsConnectedClient) SendPose(NetworkManager.ServerClientId, pose);
            }
        }
        private void TryReleaseWorld()
        {
            if (!IsHost || !localReady || !GuestReady || !PartnerConnected || World == null) return;
            World.SendBaseline(); SendGuest("go", new NetReply());
            World.HoldForConnection(false); State = Stage.Playing; Notify("Connected to your partner.");
        }
        private void Receive(ulong sender, FastBufferReader reader)
        {
            if (reader.Length > 65500) return;
            try
            {
                reader.ReadValueSafe(out string json);
                var envelope = JsonUtility.FromJson<NetEnvelope>(json);
                if (envelope == null || envelope.data == null || envelope.kind == null || envelope.kind.Length > 32) return;
                if (IsHost)
                {
                    if (sender != guestId || !PartnerConnected) return;
                    if (Time.realtimeSinceStartupAsDouble - commandWindow > 1) { commandWindow = Time.realtimeSinceStartupAsDouble; commandCount = 0; }
                    if (++commandCount > 80 || envelope.sequence <= lastGuestCommand) return;
                    lastGuestCommand = envelope.sequence;
                    switch (envelope.kind)
                    {
                        case "ready-on": GuestReady = true; Notify("Your partner is ready. You can start the game."); break;
                        case "ready-off": GuestReady = false; Notify("Waiting for your partner to get ready."); break;
                        case "world-ready": GuestReady = true; if (World != null) { World.PartnerJoined(); World.SendBaseline(); } TryReleaseWorld(); break;
                        default: if (World != null && MatchStarted && GuestReady) World.Command(envelope); break;
                    }
                }
                else
                {
                    if (sender != NetworkManager.ServerClientId) return;
                    switch (envelope.kind)
                    {
                        case "welcome":
                            var welcome = JsonUtility.FromJson<NetWelcome>(envelope.data);
                            localToken = welcome.token; JoinCode = welcome.code; PartnerConnected = true; connectDeadline = 0;
                            PlayerPrefs.SetString(TokenKey, localToken); PlayerPrefs.SetString(CodeKey, JoinCode); PlayerPrefs.Save();
                            if (welcome.started) BeginGameplay(true);
                            else { State = Stage.Lobby; GuestReady = false; Notify("Connected. Choose Ready when you want to begin."); }
                            break;
                        case "start": BeginGameplay(false); break;
                        case "world": if (World != null) World.Apply(JsonUtility.FromJson<NetWorldSnapshot>(envelope.data)); break;
                        case "go": if (World != null && World.HasBaseline) { World.HoldForConnection(false); State = Stage.Playing; Notify("Connected to your partner."); } break;
                        case "reply": if (World != null) World.Reply(JsonUtility.FromJson<NetReply>(envelope.data)); break;
                        case "inventory": if (World != null) World.ApplyInventory(JsonUtility.FromJson<NetInventory>(envelope.data)); break;
                        case "moment": if (World != null) World.ApplyMoment(JsonUtility.FromJson<NetMoment>(envelope.data)); break;
                        case "host-left":
                            PlayerPrefs.DeleteKey(CodeKey); PlayerPrefs.DeleteKey(TokenKey); PlayerPrefs.Save();
                            Error = "The host ended this session. Ask them for a new join code.";
                            State = Stage.Disconnected; StartCoroutine(ShowConnectionLoss()); Notify("Session ended.");
                            intentionalShutdown = true; Network.Shutdown(); break;
                    }
                }
            }
            catch (Exception error) { Debug.LogWarning("VA co-op ignored an invalid message: " + error.GetType().Name); }
        }
        private void ReceivePose(ulong sender, FastBufferReader reader)
        {
            if (World == null || reader.Length > 3000 || (IsHost ? sender != guestId : sender != NetworkManager.ServerClientId)) return;
            try { reader.ReadValueSafe(out string data); World.ReceivePose(JsonUtility.FromJson<NetPose>(data)); }
            catch { /* Malformed pose packets cannot affect gameplay. */ }
        }
        private void SendPose(ulong target, NetPose pose)
        {
            if (Network == null || !Network.IsListening) return;
            string json = JsonUtility.ToJson(pose);
            using (var writer = new FastBufferWriter(Encoding.UTF8.GetByteCount(json) * 2 + 64, Allocator.Temp))
            { writer.WriteValueSafe(json); Network.CustomMessagingManager.SendNamedMessage(PoseChannel, target, writer, NetworkDelivery.UnreliableSequenced); }
        }
        public void SendGuest<T>(string kind, T data) { if (PartnerConnected) Send(guestId, kind, data); }
        public void SendHost<T>(string kind, T data) { if (!IsHost && Network != null && Network.IsConnectedClient) Send(NetworkManager.ServerClientId, kind, data); }
        private void Send<T>(ulong target, string kind, T data)
        {
            if (Network == null || !Network.IsListening || Network.CustomMessagingManager == null) return;
            string json = JsonUtility.ToJson(new NetEnvelope { kind = kind, data = JsonUtility.ToJson(data), sequence = ++outgoingSequence });
            int size = Encoding.UTF8.GetByteCount(json) * 2 + 64;
            if (size > 65000) throw new InvalidOperationException("The co-op update is too large.");
            using (var writer = new FastBufferWriter(size, Allocator.Temp))
            { writer.WriteValueSafe(json); Network.CustomMessagingManager.SendNamedMessage(Channel, target, writer, NetworkDelivery.ReliableFragmentedSequenced); }
        }
        public void LeaveSession(bool goToMenu)
        {
            if (closing) return;
            closing = true;
            ++operation;
            if (IsHost && PartnerConnected) SendGuest("host-left", new NetReply());
            intentionalShutdown = true;
            if (World != null) { World.HoldForConnection(false); World.Dispose(); World = null; }
            MatchStarted = false; PartnerConnected = false; GuestReady = false; guestId = ulong.MaxValue;
            State = Stage.Idle; Time.timeScale = 1; AudioListener.pause = false;
            StartCoroutine(ShutdownAfterFlush(goToMenu));
            Notify("Choose how to play.");
        }
        private IEnumerator ShutdownAfterFlush(bool goToMenu)
        {
            yield return new WaitForSecondsRealtime(.15f);
            if (Network != null && Network.IsListening) Network.Shutdown();
            callbacksReady = false; Application.runInBackground = wasBackground;
            closing = false;
            Notify();
            if (goToMenu) { Menu.HideForGame(); SceneManager.LoadSceneAsync(Config.menuScene); }
        }
        public void SimulateDisconnectForTest()
        {
            if (!Debug.isDebugBuild || IsHost || Network == null) return;
            Network.Shutdown();
        }
        public static string CommandLine(string key)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
            return null;
        }
        private static bool ValidCode(string code)
        {
            if (code.Length < 4 || code.Length > 12) return false;
            foreach (char c in code) if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9')) return false;
            return true;
        }
        private void OnApplicationQuit() { quitting = true; if (Network != null && Network.IsListening) Network.Shutdown(); }
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (World != null) World.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
