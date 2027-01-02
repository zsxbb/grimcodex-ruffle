using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grimoire.Game;
using Grimoire.Networking;
using Grimoire.UI;
using NAudio.Wave;
using Concentus.Enums;
using Concentus.Structs;

namespace Grimoire.Tools
{
    public class VoiceChatManager
    {
        private static readonly Lazy<VoiceChatManager> Shared =
            new Lazy<VoiceChatManager>(() => new VoiceChatManager(), true);
        public static VoiceChatManager Instance => Shared.Value;

        public static readonly string DefaultEncryptedServer = "MAEaV2xAEgoRNQoOEQxfHkFXLBsLQy4WSgwc";
        public string serverUrl = DecryptString(DefaultEncryptedServer);
        public bool useWebSocket = true;

        public static string DecryptString(string base64)
        {
            try
            {
                byte[] data = Convert.FromBase64String(base64);
                byte[] key = Encoding.UTF8.GetBytes("GrimCodexVoice2026");
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = (byte)(data[i] ^ key[i % key.Length]);
                }
                return Encoding.UTF8.GetString(data);
            }
            catch
            {
                return "";
            }
        }

        private readonly object voiceGate = new object();
        private volatile ClientWebSocket wsClient;
        private Task updateLoop;
        private bool SocketOpen => wsClient?.State == WebSocketState.Open;
        private readonly SemaphoreSlim wsSendLock = new SemaphoreSlim(1, 1);
        private int _pendingWsControlSends = 0;
        private int _statusDesiredSeq = 0;
        private int _statusSentSeq = 0;
        private long _lastStatusAttemptTicks = 0;
        private readonly object wsGate = new object();
        private readonly object micGate = new object();
        private CancellationTokenSource wsCts;
        private Task wsLoop;
        private CancellationToken VoiceToken
        {
            get { lock (wsGate) return wsCts?.Token ?? new CancellationToken(true); }
        }
        private volatile bool isWsRunning = false;
        public volatile bool isWsConnected = false;
        private volatile bool wsServerSupportsStatus = false;
        public string lastWsError = "None";

        // Network configurations (Legacy Raw UDP/TCP)
        public string signalingServerIP = DecryptIP("nlthojthhbthjc");
        public int signalingServerPort = 7030;
        public int localPort = 5055;
        public string myPublicIP = "";

        private static string DecryptIP(string obfuscated)
        {
            char[] chars = obfuscated.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                chars[i] = (char)(chars[i] ^ 90);
            }
            return new string(chars);
        }
        
        public bool useExternalSignaling = true;
        public volatile bool voiceEnabled = false;
        public bool isMuted = false;
        public bool isDeafened = false;
        public bool isLoopback = false;
        public bool noiseSuppression = true;
        public float voiceVolume = 1.0f;
        public float voiceBoost = 1.0f;
        public int selectedMicIndex = 0;

        // DSP Noise Suppression state (Krisp-style HPF + adaptive noise floor + voice-band soft gate)
        private float nsHpPrevInL = 0f, nsHpPrevOutL = 0f;
        private float nsHpPrevInR = 0f, nsHpPrevOutR = 0f;
        private float nsLpState = 0f, nsBpHpPrevIn = 0f, nsBpHpPrevOut = 0f;
        private float nsNoiseFloor = 0.008f;
        private float nsCurrentGain = 0.04f;
        private int nsHoldFrames = 0;
        private DateTime lastSelfSpoke = DateTime.MinValue;

        private bool cachedIsLoggedIn = false;
        private string cachedUsername = "";

        // Status variables
        public volatile string connectionStatus = "Disconnected";
        public int udpPacketsSent = 0;
        public int udpPacketsReceived = 0;
        public string lastUdpError = "None";
        public string lastTcpError = "None";
        public string lastStunError = "None";
        public float micLevel = 0f;

        // UDP socket and endpoints
        private volatile UdpClient udpClient;
        private IPEndPoint publicEP;
        private IPEndPoint signalingServerEP;

        // Thread control
        public volatile bool isRunning = false;

        // TCP signaling state
        private TcpClient tcpClient;
        private NetworkStream tcpStream;
        private readonly object tcpLock = new object();
        private volatile bool isTcpRunning = false;
        private volatile bool isTcpConnected = false;

        // Audio codecs
        private OpusEncoder encoder;
        private OpusDecoder loopbackDecoder;
        private int sampleRate = 48000;
        private int channels = 2; // Stereo (2 channels)
        private int micChannels = 2;
        private int frameSize = 960; // 20ms at 48000Hz per channel

        // Mic input
        private WaveInEvent waveIn;
        private List<short> recordBuffer = new List<short>();

        // Audio output (loopback)
        private BufferedWaveProvider loopbackProvider;
        private WaveOutEvent loopbackOut;

        // Reusable microphone and local loopback buffers for Stereo (960 * 2 = 1920 samples)
        private short[] micSamplesBuffer = new short[1920];
        private short[] micFrameBuffer = new short[1920];
        private byte[] localCompBuffer = new byte[2048];
        private short[] localLoopbackOutBuffer = new short[1920];
        private byte[] localLoopbackByteBuffer = new byte[3840];
        private byte[] sendPacketBuffer = new byte[4096];
        private byte[] cachedUsernameBytes;
        private string lastUsernameForCache = "";

        private byte[] GetCachedUsernameBytes()
        {
            string currentUsername = cachedUsername;
            if (currentUsername != lastUsernameForCache || cachedUsernameBytes == null)
            {
                lastUsernameForCache = currentUsername;
                cachedUsernameBytes = Encoding.UTF8.GetBytes(currentUsername);
            }
            return cachedUsernameBytes;
        }

        // Peer mapping
        private Dictionary<string, RemotePeer> activePeers = new Dictionary<string, RemotePeer>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> peerCells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly object peersLock = new object();

        public string CurrentCell => lastCellName;

        public string GetPeerCell(string username)
        {
            lock (peersLock)
            {
                return peerCells.TryGetValue(username, out string cell) ? cell : null;
            }
        }

        // Background update loop (off UI thread to avoid blocking WinForms/render frame pacing)
        private CancellationTokenSource updateLoopCts;
        private int lastAreaChangeSeq = -1;
        private int locationPollCounter = 0;
        private float presenceBroadcastTimer = 0f;
        private float keepAliveTimer = 0f;
        private string lastServerName = "";
        private string lastMapName = "";
        private string lastCellName = "";

        public event Action VoiceStateChanged;

        public void ClearAllPeerBuffers()
        {
            lock (peersLock)
            {
                foreach (var peer in activePeers.Values)
                {
                    peer.ClearAudioBuffer();
                }
            }
        }

        private static string CleanFlashString(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim().Trim('"').Trim();
            if (s.Equals("null", StringComparison.OrdinalIgnoreCase) || s.Equals("undefined", StringComparison.OrdinalIgnoreCase))
                return "";
            return s;
        }

        private string GetCurrentGameServer()
        {
            string server = "";
            try
            {
                server = CleanFlashString(Flash.GetGameObject("objServerInfo.sName"));
            }
            catch { }

            if (string.IsNullOrEmpty(server))
            {
                server = CleanFlashString(Proxy.Instance?.ServerAddress);
            }
            if (string.IsNullOrEmpty(server))
            {
                try
                {
                    server = CleanFlashString(Flash.Call<string>("RealAddress", new string[0]));
                }
                catch { }
            }
            return server;
        }

        private string GetCurrentMapRoom()
        {
            string area = "";
            try
            {
                area = CleanFlashString(Flash.GetGameObject("world.strAreaName"));
            }
            catch { }
            if (string.IsNullOrEmpty(area))
            {
                area = CleanFlashString(Player.Map);
            }
            return area;
        }

        private VoiceChatManager()
        {
            // Initialize Opus Encoder/Decoder for loopback (Stereo)
            encoder = new OpusEncoder(sampleRate, channels, OpusApplication.OPUS_APPLICATION_VOIP);
            try { encoder.SignalType = OpusSignal.OPUS_SIGNAL_VOICE; } catch { }
            loopbackDecoder = new OpusDecoder(sampleRate, channels);
            
            // Load saved volume, boost, and noise suppression settings
            try
            {
                string savedVol = Botting.Config.Instance?.Get("CodexVoice_Volume");
                if (!string.IsNullOrEmpty(savedVol) && float.TryParse(savedVol, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                {
                    voiceVolume = Math.Max(0f, Math.Min(3.0f, v));
                }
                string savedBoost = Botting.Config.Instance?.Get("CodexVoice_Boost");
                if (!string.IsNullOrEmpty(savedBoost) && float.TryParse(savedBoost, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float b))
                {
                    voiceBoost = Math.Max(0f, Math.Min(3.0f, b));
                }
                string savedNs = Botting.Config.Instance?.Get("CodexVoice_NoiseSuppress");
                if (!string.IsNullOrEmpty(savedNs))
                {
                    noiseSuppression = savedNs == "1" || savedNs.Equals("true", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch {}

            // Default endpoint for VPS signaling
            try
            {
                signalingServerEP = new IPEndPoint(IPAddress.Parse(signalingServerIP), signalingServerPort);
            }
            catch {}
        }

        internal void ApplyRequestedState()
        {
            lock (voiceGate)
            {
                if (voiceEnabled && !isRunning) StartVoiceCore();
                else if (!voiceEnabled && isRunning) StopVoiceCore();
            }
        }

        public void StartVoice()
        {
            lock (voiceGate) StartVoiceCore();
        }

        private void StartVoiceCore()
        {
            if (isRunning) StopVoiceCore();

            try
            {
                cachedIsLoggedIn = Player.IsLoggedIn;
                cachedUsername = Player.Username ?? "";
            }
            catch
            {
                cachedIsLoggedIn = false;
                cachedUsername = "";
            }
            
            isRunning = true;
            connectionStatus = "Initializing...";

            if (useWebSocket)
            {
                lock (wsGate)
                {
                    if (!isRunning || wsCts != null) return;
                    isWsRunning = true;
                    wsCts = new CancellationTokenSource();
                    var token = wsCts.Token;
                    wsLoop = Task.Run(() => WebSocketRunLoopAsync(token));
                }

                StartMicrophone();
                if (isLoopback)
                {
                    StartLoopbackAudio();
                }
                StartUpdateLoop();
                return;
            }
            
            // Start UDP Socket
            try
            {
                udpClient = new UdpClient(0); // Bind to dynamic local port
                localPort = ((IPEndPoint)udpClient.Client.LocalEndPoint).Port;
                udpClient.Client.ReceiveTimeout = 1000;
                udpClient.Client.SendTimeout = 1000;
            }
            catch (Exception ex)
            {
                udpClient?.Dispose();
                udpClient = null;
                connectionStatus = "UDP Init Failed: " + ex.Message;
                isRunning = false;
                return;
            }

            // Register proxy packet interceptor
            Proxy.Instance.ReceivedFromServer += OnReceivedFromServer;

            // DNS and STUN can finish after a restart. Publish only to the owning socket.
            var owner = udpClient;
            var boundPort = localPort;
            Task.Run(() =>
            {
                IPEndPoint endpoint = null;
                IPEndPoint signaling = null;
                try
                {
                    if (useExternalSignaling)
                    {
                        var ip = Array.Find(Dns.GetHostAddresses(signalingServerIP),
                            address => address.AddressFamily == AddressFamily.InterNetwork);
                        signaling = new IPEndPoint(ip ?? IPAddress.Loopback, signalingServerPort);
                    }
                    if (udpClient != owner) return;
                    endpoint = GetPublicIPWithSocket(owner);
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                lock (voiceGate)
                {
                    if (!isRunning || udpClient != owner) return;
                    publicEP = endpoint ?? new IPEndPoint(IPAddress.Loopback, boundPort);
                    myPublicIP = publicEP.Address.ToString();
                    signalingServerEP = signaling;
                    connectionStatus = "Ready";
                    _ = Task.Run(() => ReceiveLoop(owner));
                    if (useExternalSignaling) StartTcpSignaling(owner);
                    else BroadcastPresence(true);
                    StartMicrophone();
                    if (isLoopback) StartLoopbackAudio();
                    StartUpdateLoop();
                }
            });
        }

        public void StopVoice()
        {
            lock (voiceGate) StopVoiceCore();
        }

        private void StopVoiceCore()
        {
            if (!isRunning) return;

            isRunning = false;

            CancellationTokenSource source;
            Task loop;
            ClientWebSocket socket;
            lock (wsGate)
            {
                isWsRunning = false;
                isWsConnected = false;
                source = wsCts;
                wsCts = null;
                loop = wsLoop;
                wsLoop = null;
                socket = wsClient;
                wsClient = null;
                connectionStatus = "Disconnected";
            }
            if (source != null)
            {
                try { source.Cancel(); } catch (AggregateException ex) { Console.WriteLine(ex.Message); }
                _ = (loop ?? Task.CompletedTask).ContinueWith(t => source.Dispose(), TaskScheduler.Default);
            }
            try { socket?.Abort(); } catch (ObjectDisposedException) { }

            // Stop updates
            StopUpdateLoop();

            // Broadcast offline status
            try
            {
                BroadcastPresence(false);
            }
            catch {}

            // Unsubscribe proxy event
            try
            {
                Proxy.Instance.ReceivedFromServer -= OnReceivedFromServer;
            }
            catch {}

            // Stop TCP signaling
            StopTcpSignaling();

            // Stop Microphone
            StopMicrophone();

            // Stop Loopback Output
            StopLoopbackAudio();

            // Dispose UDP Client
            if (udpClient != null)
            {
                try { udpClient.Close(); } catch {}
                udpClient = null;
            }

            // Dispose Peers
            lock (peersLock)
            {
                foreach (var peer in activePeers.Values)
                {
                    peer.Dispose();
                }
                activePeers.Clear();
            }
        }

        private void StartUpdateLoop()
        {
            StopUpdateLoop();
            lastAreaChangeSeq = Flash.AreaChangeSeq;
            locationPollCounter = 0;
            updateLoopCts = new CancellationTokenSource();
            var ct = updateLoopCts.Token;
            updateLoop = Task.Run(async () =>
            {
                while (!ct.IsCancellationRequested && isRunning)
                {
                    try
                    {
                        OnUpdateTick(ct);
                    }
                    catch { }

                    try
                    {
                        await Task.Delay(1000, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }, ct);
        }

        private void StopUpdateLoop()
        {
            var source = updateLoopCts;
            var loop = updateLoop;
            updateLoopCts = null;
            updateLoop = null;
            if (source == null) return;
            source.Cancel();
            _ = (loop ?? Task.CompletedTask).ContinueWith(t => source.Dispose(), TaskScheduler.Default);
        }

        private void OnUpdateTick(CancellationToken ct)
        {
            if (!isRunning || ct.IsCancellationRequested) return;

            // Decay VU meter
            if (micLevel > 0f)
            {
                micLevel -= 0.2f;
                if (micLevel < 0f) micLevel = 0f;
            }

            if (!voiceEnabled) return;

            locationPollCounter++;
            int curAreaSeq = Flash.AreaChangeSeq;
            bool areaChanged = curAreaSeq != lastAreaChangeSeq;
            if (areaChanged) lastAreaChangeSeq = curAreaSeq;

            // Only query Flash for login/map/cell on area change, initial tick, or every 3 seconds
            // (eliminates 4 synchronous Flash FFI stalls per second on the UI thread)
            bool shouldPollFlash = areaChanged || string.IsNullOrEmpty(cachedUsername) || (locationPollCounter % 3) == 0;
            if (shouldPollFlash)
            {
                try
                {
                    var loggedIn = Player.IsLoggedIn;
                    if (ct.IsCancellationRequested) return;
                    cachedIsLoggedIn = loggedIn;
                    if (cachedIsLoggedIn && string.IsNullOrEmpty(cachedUsername))
                    {
                        cachedUsername = Player.Username ?? "";
                    }
                }
                catch { }

                // Atomic check for Server / Map-Room / Cell changes (prevents 3x redundant BroadcastPresence & Clear)
                string currentServer = GetCurrentGameServer();
                string currentMap = GetCurrentMapRoom();
                string currentCell = CleanFlashString(Player.Cell);
                if (ct.IsCancellationRequested) return;

                bool serverChanged = !string.IsNullOrEmpty(currentServer) && !currentServer.Equals(lastServerName, StringComparison.OrdinalIgnoreCase);
                bool mapChanged = !string.IsNullOrEmpty(currentMap) && !currentMap.Equals(lastMapName, StringComparison.OrdinalIgnoreCase);
                bool cellChanged = !string.IsNullOrEmpty(currentCell) && !currentCell.Equals(lastCellName, StringComparison.OrdinalIgnoreCase);

                if (serverChanged || mapChanged || cellChanged)
                {
                    if (!string.IsNullOrEmpty(currentServer)) lastServerName = currentServer;
                    if (!string.IsNullOrEmpty(currentMap)) lastMapName = currentMap;
                    if (!string.IsNullOrEmpty(currentCell)) lastCellName = currentCell;

                    Console.WriteLine($"[CodexVoice] Location changed -> {lastServerName}|{lastMapName}|{lastCellName}. Re-syncing voice...");
                    lock (peersLock)
                    {
                        foreach (var peer in activePeers.Values)
                        {
                            peer.Dispose();
                        }
                        activePeers.Clear();
                    }
                    BroadcastPresence(true);
                }
            }

            // 3. Periodic presence broadcast (every 15 seconds)
            presenceBroadcastTimer += 1.0f;
            if (presenceBroadcastTimer >= 15.0f)
            {
                presenceBroadcastTimer = 0f;
                BroadcastPresence(true);
            }

            // 4. Periodic keepalive & legacy status fallback (skipped once VPS v2.1 JSON status is active)
            keepAliveTimer += 1.0f;
            if (keepAliveTimer >= 1.0f)
            {
                keepAliveTimer = 0f;
                SendKeepAliveToPeers();
                if (!wsServerSupportsStatus && (locationPollCounter % 2) == 0)
                {
                    BroadcastVoiceStatusPacket();
                }
            }

            // 5. Update cached cells of active peers (only in P2P mode to avoid unnecessary Flash COM calls)
            if (!useExternalSignaling && !useWebSocket)
            {
                UpdatePeerCells();
            }

            // 6. Validate peers: remove peers not in the same cell or timed out
            ValidatePeers();
        }

        private void StartMicrophone()
        {
            lock (micGate)
            {
                if (!isRunning || waveIn != null) return;
                StartMicrophoneCore();
            }
        }

        private void StartMicrophoneCore()
        {
            try
            {
                if (WaveInEvent.DeviceCount == 0)
                {
                    Console.WriteLine("[CodexVoice] No microphone devices found.");
                    return;
                }
                
                try
                {
                    waveIn = new WaveInEvent();
                    waveIn.DeviceNumber = selectedMicIndex;
                    waveIn.WaveFormat = new WaveFormat(sampleRate, 16, 2);
                    waveIn.BufferMilliseconds = 20; // 20ms frame
                    waveIn.DataAvailable += OnMicrophoneDataAvailable;
                    waveIn.StartRecording();
                    micChannels = 2;
                }
                catch
                {
                    StopMicrophone();
                    // Fallback to mono recording if hardware does not support stereo capture
                    waveIn = new WaveInEvent();
                    waveIn.DeviceNumber = selectedMicIndex;
                    waveIn.WaveFormat = new WaveFormat(sampleRate, 16, 1);
                    waveIn.BufferMilliseconds = 20;
                    waveIn.DataAvailable += OnMicrophoneDataAvailable;
                    waveIn.StartRecording();
                    micChannels = 1;
                }
                
                Console.WriteLine($"[CodexVoice] Recording started using mic index: {selectedMicIndex} (Hardware Channels: {micChannels})");
            }
            catch (Exception ex)
            {
                StopMicrophone();
                Console.WriteLine("[CodexVoice] Failed to start microphone: " + ex.Message);
            }
        }

        private void StopMicrophone()
        {
            lock (micGate)
            {
                var input = waveIn;
                waveIn = null;
                if (input == null) return;
                input.DataAvailable -= OnMicrophoneDataAvailable;
                try { input.StopRecording(); } catch (Exception ex) { Console.WriteLine(ex.Message); }
                try { input.Dispose(); } catch (Exception ex) { Console.WriteLine(ex.Message); }
            }
        }

        private void OnMicrophoneDataAvailable(object sender, WaveInEventArgs e)
        {
            if (!voiceEnabled || !isRunning || isMuted || isDeafened)
            {
                micLevel = 0f;
                return;
            }

            int sampleCount = e.BytesRecorded / 2;
            if (micSamplesBuffer == null || micSamplesBuffer.Length < sampleCount)
            {
                micSamplesBuffer = new short[sampleCount];
            }
            Buffer.BlockCopy(e.Buffer, 0, micSamplesBuffer, 0, e.BytesRecorded);

            lock (recordBuffer)
            {
                if (micChannels == 1)
                {
                    // Duplicate mono samples to Stereo (L, R)
                    for (int i = 0; i < sampleCount; i++)
                    {
                        recordBuffer.Add(micSamplesBuffer[i]);
                        recordBuffer.Add(micSamplesBuffer[i]);
                    }
                }
                else
                {
                    for (int i = 0; i < sampleCount; i++)
                    {
                        recordBuffer.Add(micSamplesBuffer[i]);
                    }
                }

                int targetSamples = frameSize * channels; // 960 * 2 = 1920
                while (recordBuffer.Count >= targetSamples)
                {
                    if (micFrameBuffer == null || micFrameBuffer.Length < targetSamples)
                    {
                        micFrameBuffer = new short[targetSamples];
                    }
                    recordBuffer.CopyTo(0, micFrameBuffer, 0, targetSamples);
                    recordBuffer.RemoveRange(0, targetSamples);

                    ProcessAndSendLocalFrame(micFrameBuffer);
                }
            }
        }

        private static float SoftLimit(float x)
        {
            float abs = Math.Abs(x);
            if (abs <= 0.85f) return x;
            float excess = (abs - 0.85f) / 0.15f;
            float shaped = 0.85f + 0.15f * (float)Math.Tanh(excess);
            return x < 0f ? -shaped : shaped;
        }

        private void ProcessAndSendLocalFrame(short[] frame)
        {
            float boost = voiceBoost;
            float peak = 0f;
            int totalSamples = frameSize * channels; // 1920

            if (noiseSuppression)
            {
                // Stage 1: 85Hz High-Pass Filter (removes fan hum, desk thumps, DC offset)
                // + Measure broadband & speech-band (300Hz-3500Hz) RMS energy
                const float hpAlpha = 0.989f;
                const float bpLpAlpha = 0.31f;  // ~3500Hz LPF at 48kHz
                const float bpHpAlpha = 0.962f; // ~300Hz HPF at 48kHz

                double sumSq = 0.0;
                double bpSumSq = 0.0;

                for (int i = 0; i < totalSamples; i += 2)
                {
                    float inL = frame[i] / 32767f;
                    float inR = frame[i + 1] / 32767f;

                    float outL = hpAlpha * (nsHpPrevOutL + inL - nsHpPrevInL);
                    nsHpPrevInL = inL;
                    nsHpPrevOutL = outL;

                    float outR = hpAlpha * (nsHpPrevOutR + inR - nsHpPrevInR);
                    nsHpPrevInR = inR;
                    nsHpPrevOutR = outR;

                    float mono = 0.5f * (outL + outR);
                    sumSq += mono * mono;

                    // Speech bandpass energy
                    nsLpState += bpLpAlpha * (mono - nsLpState);
                    float bp = bpHpAlpha * (nsBpHpPrevOut + nsLpState - nsBpHpPrevIn);
                    nsBpHpPrevIn = nsLpState;
                    nsBpHpPrevOut = bp;
                    bpSumSq += bp * bp;

                    // Temporarily store HPF-cleaned sample back (pre-boost)
                    frame[i] = (short)(Math.Max(-1f, Math.Min(1f, outL)) * 32767f);
                    frame[i + 1] = (short)(Math.Max(-1f, Math.Min(1f, outR)) * 32767f);
                }

                float rms = (float)Math.Sqrt(sumSq / frameSize);
                float bpRms = (float)Math.Sqrt(bpSumSq / frameSize);

                // Stage 2: Adaptive noise floor tracking
                if (rms < nsNoiseFloor)
                {
                    nsNoiseFloor = nsNoiseFloor * 0.90f + rms * 0.10f;
                }
                else if (rms < nsNoiseFloor * 2.1f)
                {
                    nsNoiseFloor = nsNoiseFloor * 0.965f + rms * 0.035f;
                }
                if (nsNoiseFloor < 0.0025f) nsNoiseFloor = 0.0025f;
                else if (nsNoiseFloor > 0.055f) nsNoiseFloor = 0.055f;

                float snr = bpRms / Math.Max(0.002f, nsNoiseFloor);
                float targetGain;
                if (snr > 2.25f && bpRms > 0.010f)
                {
                    nsHoldFrames = 14; // ~280ms smooth hangover so syllables never chop
                    targetGain = 1.0f;
                }
                else if (nsHoldFrames > 0)
                {
                    nsHoldFrames--;
                    targetGain = 1.0f;
                }
                else if (snr > 1.35f)
                {
                    float t = (snr - 1.35f) / 0.90f;
                    targetGain = 0.03f + t * t * 0.97f;
                }
                else
                {
                    targetGain = 0.03f; // ~-30dB smooth background suppression
                }

                // Stage 3: Per-sample smooth gain + boost + soft limiter
                for (int i = 0; i < totalSamples; i += 2)
                {
                    float coeff = (targetGain > nsCurrentGain) ? 0.015f : 0.0009f;
                    nsCurrentGain += (targetGain - nsCurrentGain) * coeff;

                    float sL = SoftLimit((frame[i] / 32767f) * nsCurrentGain * boost);
                    float sR = SoftLimit((frame[i + 1] / 32767f) * nsCurrentGain * boost);

                    frame[i] = (short)(sL * 32767f);
                    frame[i + 1] = (short)(sR * 32767f);

                    float aL = Math.Abs(sL);
                    float aR = Math.Abs(sR);
                    if (aL > peak) peak = aL;
                    if (aR > peak) peak = aR;
                }
            }
            else
            {
                for (int i = 0; i < totalSamples; i++)
                {
                    float sampleVal = SoftLimit((frame[i] / 32767f) * boost);
                    frame[i] = (short)(sampleVal * 32767f);

                    float absVal = Math.Abs(sampleVal);
                    if (absVal > peak) peak = absVal;
                }
            }

            micLevel = peak;
            if (peak > 0.025f && !isMuted)
            {
                lastSelfSpoke = DateTime.UtcNow;
            }

            // Client-side DTX (Silence Skip): when noise suppression gate is fully closed and user is silent,
            // skip Opus encoding & network send to save ~70-85% upload/VPS bandwidth.
            if (noiseSuppression && !isLoopback && nsHoldFrames == 0 && nsCurrentGain <= 0.045f && peak < 0.015f)
            {
                return;
            }

            // Encode (Opus frame_size is samples per channel = 960)
            if (localCompBuffer == null)
            {
                localCompBuffer = new byte[2048];
            }
            int encLen = encoder.Encode(frame, 0, frameSize, localCompBuffer, 0, localCompBuffer.Length);

            if (encLen > 0)
            {
                // Send to peers
                SendAudioToPeers(localCompBuffer, encLen);

                // Loopback
                if (isLoopback && loopbackProvider != null)
                {
                    try
                    {
                        if (localLoopbackOutBuffer == null || localLoopbackOutBuffer.Length < totalSamples)
                        {
                            localLoopbackOutBuffer = new short[totalSamples];
                        }
                        int decodedSamples = loopbackDecoder.Decode(localCompBuffer, 0, encLen, localLoopbackOutBuffer, 0, frameSize, false);
                        if (decodedSamples > 0)
                        {
                            int byteCount = decodedSamples * channels * 2;
                            if (localLoopbackByteBuffer == null || localLoopbackByteBuffer.Length < byteCount)
                            {
                                localLoopbackByteBuffer = new byte[byteCount];
                            }
                            Buffer.BlockCopy(localLoopbackOutBuffer, 0, localLoopbackByteBuffer, 0, byteCount);
                            loopbackProvider.AddSamples(localLoopbackByteBuffer, 0, byteCount);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("[CodexVoice] Loopback decode failed: " + ex.Message);
                    }
                }
            }
        }

        private void StartLoopbackAudio()
        {
            StopLoopbackAudio();
            try
            {
                loopbackProvider = new BufferedWaveProvider(new WaveFormat(sampleRate, 16, channels));
                loopbackProvider.DiscardOnBufferOverflow = true;
                loopbackProvider.BufferDuration = TimeSpan.FromSeconds(5);

                loopbackOut = new WaveOutEvent();
                loopbackOut.Init(loopbackProvider);
                loopbackOut.Play();
            }
            catch {}
        }

        private void StopLoopbackAudio()
        {
            try
            {
                if (loopbackOut != null)
                {
                    loopbackOut.Stop();
                    loopbackOut.Dispose();
                    loopbackOut = null;
                }
                loopbackProvider = null;
            }
            catch {}
        }

        public void SetLoopback(bool enabled)
        {
            isLoopback = enabled;
            if (enabled && isRunning)
            {
                StartLoopbackAudio();
            }
            else
            {
                StopLoopbackAudio();
            }
        }

        private void SendAudioToPeers(byte[] data, int dataLen)
        {
            if (isMuted || isDeafened) return;
            if (useWebSocket)
            {
                if (!cachedIsLoggedIn || !SocketOpen) return;
                try
                {
                    byte[] nameBytes = GetCachedUsernameBytes();
                    int totalLength = 1 + nameBytes.Length + dataLen;
                    byte[] packetCopy = new byte[totalLength];
                    packetCopy[0] = (byte)nameBytes.Length;
                    Buffer.BlockCopy(nameBytes, 0, packetCopy, 1, nameBytes.Length);
                    Buffer.BlockCopy(data, 0, packetCopy, 1 + nameBytes.Length, dataLen);

                    _ = SendWebSocketBinaryAsync(packetCopy, totalLength);
                    udpPacketsSent++;
                }
                catch (Exception ex)
                {
                    lastWsError = "SendAudio: " + ex.Message;
                }
                return;
            }

            if (useExternalSignaling)
            {
                if (!cachedIsLoggedIn || signalingServerEP == null || udpClient == null) return;
                try
                {
                    byte[] nameBytes = GetCachedUsernameBytes();
                    int totalLength = 1 + nameBytes.Length + dataLen;
                    if (sendPacketBuffer == null || sendPacketBuffer.Length < totalLength)
                    {
                        sendPacketBuffer = new byte[totalLength * 2];
                    }
                    sendPacketBuffer[0] = (byte)nameBytes.Length;
                    Array.Copy(nameBytes, 0, sendPacketBuffer, 1, nameBytes.Length);
                    Array.Copy(data, 0, sendPacketBuffer, 1 + nameBytes.Length, dataLen);

                    udpClient.Send(sendPacketBuffer, totalLength, signalingServerEP);
                    udpPacketsSent++;
                }
                catch (Exception ex)
                {
                    lastUdpError = "SendAudio: " + ex.Message;
                }
                return;
            }

            lock (peersLock)
            {
                if (activePeers.Count == 0 || udpClient == null) return;

                foreach (var peer in activePeers.Values)
                {
                    if (peer.endpoint != null)
                    {
                        try
                        {
                            udpClient.Send(data, dataLen, peer.endpoint);
                            udpPacketsSent++;
                        }
                        catch (Exception ex)
                        {
                            lastUdpError = "SendAudioP2P: " + ex.Message;
                        }
                    }
                }
            }
        }

        private void SendKeepAliveToPeers()
        {
            if (useExternalSignaling)
            {
                if (!cachedIsLoggedIn || signalingServerEP == null || udpClient == null) return;
                try
                {
                    byte[] nameBytes = Encoding.UTF8.GetBytes(cachedUsername);
                    byte[] packet = new byte[1 + nameBytes.Length + 1];
                    packet[0] = (byte)nameBytes.Length;
                    Array.Copy(nameBytes, 0, packet, 1, nameBytes.Length);
                    packet[packet.Length - 1] = 0; // 1-byte keep-alive payload

                    udpClient.Send(packet, packet.Length, signalingServerEP);
                    udpPacketsSent++;
                }
                catch (Exception ex)
                {
                    lastUdpError = "SendKeepAlive: " + ex.Message;
                }
                return;
            }

            lock (peersLock)
            {
                if (activePeers.Count == 0 || udpClient == null) return;
                byte[] keepAliveData = new byte[] { 0 };
                foreach (var peer in activePeers.Values)
                {
                    if (peer.endpoint != null)
                    {
                        try
                        {
                            udpClient.Send(keepAliveData, keepAliveData.Length, peer.endpoint);
                            udpPacketsSent++;
                        }
                        catch (Exception ex)
                        {
                            lastUdpError = "SendKeepAliveP2P: " + ex.Message;
                        }
                    }
                }
            }
        }

        private void ReceiveLoop(UdpClient owner)
        {
            IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);
            while (isRunning && udpClient == owner)
            {
                try
                {
                    byte[] packet = owner.Receive(ref remoteEP);
                    if (udpClient != owner) return;
                    udpPacketsReceived++;
                    if (packet == null || packet.Length == 0) continue;
                    if (isDeafened) continue;

                    if (useExternalSignaling)
                    {
                        if (signalingServerEP != null && remoteEP.Address.Equals(signalingServerEP.Address))
                        {
                            if (packet.Length < 2) continue;
                            int nameLen = packet[0];
                            if (packet.Length < 1 + nameLen) continue;

                            string senderName = Encoding.UTF8.GetString(packet, 1, nameLen);
                            int payloadLen = packet.Length - 1 - nameLen;
                            if (payloadLen < 1) continue;

                            lock (peersLock)
                            {
                                if (!activePeers.TryGetValue(senderName, out var peer))
                                {
                                    IPEndPoint dummyEP = new IPEndPoint(IPAddress.Loopback, 0);
                                    peer = new RemotePeer(senderName, dummyEP, sampleRate, frameSize);
                                    activePeers[senderName] = peer;
                                    Console.WriteLine("[CodexVoice] Automatically mapped remote peer via VPS UDP: " + senderName);
                                }
                                peer.lastSeen = DateTime.UtcNow;

                                if (payloadLen > 1)
                                {
                                    peer.FeedAudio(packet, 1 + nameLen, payloadLen);
                                }
                            }
                        }
                    }
                    else
                    {
                        lock (peersLock)
                        {
                            foreach (var peer in activePeers.Values)
                            {
                                if (peer.endpoint.Equals(remoteEP))
                                {
                                    peer.lastSeen = DateTime.UtcNow;
                                    if (packet.Length > 4)
                                    {
                                        peer.FeedAudio(packet, 0, packet.Length);
                                    }
                                    break;
                                }
                                else if (!IsPrivateIP(remoteEP.Address) && peer.endpoint.Address.Equals(remoteEP.Address))
                                {
                                    Console.WriteLine($"[CodexVoice] Symmetric NAT detected for {peer.username}. Updating P2P port from {peer.endpoint.Port} to {remoteEP.Port}");
                                    peer.endpoint = remoteEP;
                                    peer.lastSeen = DateTime.UtcNow;
                                    if (packet.Length > 4)
                                    {
                                        peer.FeedAudio(packet, 0, packet.Length);
                                    }
                                    break;
                                }
                            }
                        }
                    }
                }
                catch (SocketException)
                {
                    // Handle close/abort socket cleanly
                }
                catch (Exception ex)
                {
                    lastUdpError = "Receive: " + ex.Message;
                    Console.WriteLine("[CodexVoice] Receive error: " + ex.Message);
                }
            }
        }

        public void BroadcastPresence(bool online)
        {
            if (useWebSocket)
            {
                if (online)
                {
                    SendWsPresenceUpdate();
                }
                return;
            }

            if (useExternalSignaling)
            {
                if (online)
                {
                    SendTcpPresenceUpdate();
                }
                else
                {
                    StopTcpSignaling();
                }
                return;
            }

            if (!Player.IsLoggedIn || publicEP == null) return;

            string msg;
            if (online)
            {
                string localIP = GetLocalIPAddress();
                string rawData = $"{publicEP.Address}:{publicEP.Port}|{localIP}:{localPort}";
                string encryptedData = EncryptData(rawData);
                msg = $"[CodexVoicePing:{encryptedData}]";
            }
            else
            {
                msg = "[CodexVoiceDisconnect]";
            }

            // Send immediately to the zone chat
            _ = Proxy.Instance.SendToServer($"%xt%zm%message%1%{msg}%zone%");
        }

        private void SendReply(string targetUser)
        {
            if (useExternalSignaling) return;

            if (!Player.IsLoggedIn || publicEP == null) return;
            
            string localIP = GetLocalIPAddress();
            string rawData = $"{publicEP.Address}:{publicEP.Port}|{localIP}:{localPort}";
            string encryptedData = EncryptData(rawData);
            string msg = $"[CodexVoiceReply:{encryptedData}]";
            
            // Whisper to target user
            _ = Proxy.Instance.SendToServer($"%xt%zm%message%1%{msg}%whisper%{targetUser}%");
        }

        public void HandleIncomingChat(string senderName, string msgText)
        {
            if (string.IsNullOrEmpty(senderName) || string.IsNullOrEmpty(msgText)) return;

            bool isVoiceSignal = msgText.Contains("[CodexVoicePing:") || 
                                 msgText.Contains("[CodexVoiceReply:") || 
                                 msgText.Contains("[CodexVoiceDisconnect]");

            if (!isVoiceSignal) return;

            if (useExternalSignaling) return;

            if (Player.IsLoggedIn && senderName.Equals(Player.Username, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // 1. Peer is pinging the entire room
            if (msgText.Contains("[CodexVoicePing:"))
            {
                if (!voiceEnabled || !isRunning) return;

                try
                {
                    // Verify they are in the same cell as us
                    World.RefreshDictionary();
                    PlayerInfo peerInfo = World.Players.FirstOrDefault(p => p.Name.Equals(senderName, StringComparison.OrdinalIgnoreCase));
                    if (peerInfo == null || peerInfo.Cell != Player.Cell)
                    {
                        return; // Discard ping if not in same cell
                    }

                    // Extract and decrypt payload
                    int startIndex = msgText.IndexOf("[CodexVoicePing:");
                    int endIndex = msgText.IndexOf("]", startIndex);
                    string encryptedData = msgText.Substring(startIndex, endIndex - startIndex).Replace("[CodexVoicePing:", "");
                    
                    string data = DecryptData(encryptedData);
                    if (string.IsNullOrEmpty(data)) return;
                    
                    string[] parts = data.Split('|');
                    if (parts.Length == 2)
                    {
                        string[] pubParts = parts[0].Split(':');
                        string[] locParts = parts[1].Split(':');

                        if (pubParts.Length == 2 && locParts.Length == 2)
                        {
                            string pubIP = pubParts[0];
                            int pubPort = int.Parse(pubParts[1]);
                            string locIP = locParts[0];
                            int locPort = int.Parse(locParts[1]);

                            IPEndPoint peerEP;
                            if (pubIP == myPublicIP && myPublicIP != "127.0.0.1" && myPublicIP != "")
                            {
                                peerEP = new IPEndPoint(IPAddress.Parse(locIP), locPort);
                            }
                            else
                            {
                                peerEP = new IPEndPoint(IPAddress.Parse(pubIP), pubPort);
                            }

                            AddOrUpdatePeer(senderName, peerEP);

                            // Reply back to let them know we are also active
                            SendReply(senderName);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[CodexVoice] Failed to parse VoicePing: " + ex.Message);
                }
            }

            // 2. Peer is replying to our ping
            if (msgText.Contains("[CodexVoiceReply:"))
            {
                if (!voiceEnabled || !isRunning) return;

                try
                {
                    // Verify they are in the same cell as us
                    World.RefreshDictionary();
                    PlayerInfo peerInfo = World.Players.FirstOrDefault(p => p.Name.Equals(senderName, StringComparison.OrdinalIgnoreCase));
                    if (peerInfo == null || peerInfo.Cell != Player.Cell)
                    {
                        return; // Discard reply if not in same cell
                    }

                    // Extract and decrypt payload
                    int startIndex = msgText.IndexOf("[CodexVoiceReply:");
                    int endIndex = msgText.IndexOf("]", startIndex);
                    string encryptedData = msgText.Substring(startIndex, endIndex - startIndex).Replace("[CodexVoiceReply:", "");
                    
                    string data = DecryptData(encryptedData);
                    if (string.IsNullOrEmpty(data)) return;
                    
                    string[] parts = data.Split('|');
                    if (parts.Length == 2)
                    {
                        string[] pubParts = parts[0].Split(':');
                        string[] locParts = parts[1].Split(':');

                        if (pubParts.Length == 2 && locParts.Length == 2)
                        {
                            string pubIP = pubParts[0];
                            int pubPort = int.Parse(pubParts[1]);
                            string locIP = locParts[0];
                            int locPort = int.Parse(locParts[1]);

                            IPEndPoint peerEP;
                            if (pubIP == myPublicIP && myPublicIP != "127.0.0.1" && myPublicIP != "")
                            {
                                peerEP = new IPEndPoint(IPAddress.Parse(locIP), locPort);
                            }
                            else
                            {
                                peerEP = new IPEndPoint(IPAddress.Parse(pubIP), pubPort);
                            }

                            AddOrUpdatePeer(senderName, peerEP);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[CodexVoice] Failed to parse VoiceReply: " + ex.Message);
                }
            }

            // 3. Peer is disconnecting
            if (msgText.Contains("[CodexVoiceDisconnect]"))
            {
                lock (peersLock)
                {
                    if (activePeers.TryGetValue(senderName, out var peer))
                    {
                        peer.Dispose();
                        activePeers.Remove(senderName);
                        Console.WriteLine("[CodexVoice] Peer disconnected manually: " + senderName);
                    }
                }
            }
        }

        private void ValidatePeers()
        {
            if (!cachedIsLoggedIn) return;

            lock (peersLock)
            {
                if (activePeers.Count == 0) return;
            }

            List<string> peersToRemove = new List<string>();
            string currentCell = lastCellName;

            lock (peersLock)
            {
                foreach (var peer in activePeers)
                {
                    if (useExternalSignaling || useWebSocket)
                    {
                        // Timeout clean-up: under VPS v2.1 (with DTX silence skip + 15s presence + explicit offline),
                        // allow 45s so silent peers never drop prematurely; keep 10s for legacy UDP/v2.0 servers.
                        double timeoutSec = (useWebSocket && wsServerSupportsStatus) ? 45.0 : 10.0;
                        if ((DateTime.UtcNow - peer.Value.lastSeen).TotalSeconds > timeoutSec)
                        {
                            peersToRemove.Add(peer.Key);
                        }
                    }
                    else
                    {
                        if (peerCells.TryGetValue(peer.Key, out string peerCell))
                        {
                            if (string.IsNullOrEmpty(peerCell) || peerCell != currentCell)
                            {
                                peersToRemove.Add(peer.Key);
                            }
                        }
                        else
                        {
                            peersToRemove.Add(peer.Key);
                        }
                    }
                }

                foreach (var name in peersToRemove)
                {
                    if (activePeers.TryGetValue(name, out var peer))
                    {
                        peer.Dispose();
                        activePeers.Remove(name);
                        peerCells.Remove(name);
                        Console.WriteLine("[CodexVoice] Peer timed out or left cell: " + name);
                    }
                }
            }
        }

        private void UpdatePeerCells()
        {
            if (!cachedIsLoggedIn) return;

            lock (peersLock)
            {
                if (activePeers.Count == 0)
                {
                    peerCells.Clear();
                    return;
                }

                // Call the reliable SWF method to refresh the player list
                World.RefreshDictionary();

                // Clear obsolete peers from cache
                var keysToRemove = peerCells.Keys.Where(k => !activePeers.ContainsKey(k)).ToList();
                foreach (var k in keysToRemove)
                {
                    peerCells.Remove(k);
                }

                foreach (var peer in activePeers.Keys)
                {
                    PlayerInfo peerInfo = World.Players.FirstOrDefault(p => p.Name.Equals(peer, StringComparison.OrdinalIgnoreCase));
                    if (peerInfo != null)
                    {
                        peerCells[peer] = peerInfo.Cell;
                    }
                    else
                    {
                        peerCells[peer] = null;
                    }
                }
            }
        }

        #region WebSocket Implementation (Cloudflare WSS)
        private async Task WebSocketRunLoopAsync(CancellationToken ct)
        {
            while (isWsRunning && !ct.IsCancellationRequested)
            {
                ClientWebSocket socket = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                    socket = new ClientWebSocket();
                    lock (wsGate)
                    {
                        if (wsCts == null || wsCts.Token != ct) break;
                        wsClient = socket;
                        connectionStatus = "Connecting...";
                    }
                    socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

                    Uri uri = new Uri(serverUrl);
                    await socket.ConnectAsync(uri, ct);
                    lock (wsGate)
                    {
                        if (wsClient != socket) break;
                        isWsConnected = true;
                        wsServerSupportsStatus = false;
                        connectionStatus = "Connected";
                        lastWsError = "None";
                    }
                    Console.WriteLine("[CodexVoice] Connected to WebSocket voice relay: " + serverUrl);

                    SendWsPresenceUpdate();

                    byte[] buffer = new byte[8192];
                    while (isWsRunning && socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
                    {
                        var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        ct.ThrowIfCancellationRequested();
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            break;
                        }

                        if (result.MessageType == WebSocketMessageType.Binary)
                        {
                            udpPacketsReceived++;

                            int count = result.Count;
                            if (count < 2) continue;
                            int nameLen = buffer[0];
                            if (count < 1 + nameLen) continue;

                            string senderName = Encoding.UTF8.GetString(buffer, 1, nameLen);
                            int payloadOffset = 1 + nameLen;
                            int payloadLen = count - payloadOffset;
                            if (payloadLen <= 0) continue;

                            // Handle 5-byte voice status control packet: [0xFE, 0x56, 0x53, 0x01, flags]
                            bool isStatusCtrl = (payloadLen == 5
                                && buffer[payloadOffset] == 0xFE
                                && buffer[payloadOffset + 1] == 0x56
                                && buffer[payloadOffset + 2] == 0x53
                                && buffer[payloadOffset + 3] == 0x01);

                            lock (peersLock)
                            {
                                if (!activePeers.TryGetValue(senderName, out var peer))
                                {
                                    peer = new RemotePeer(senderName, null, sampleRate, frameSize);
                                    activePeers[senderName] = peer;
                                    Console.WriteLine("[CodexVoice] Mapped peer via WebSocket: " + senderName);
                                }
                                peer.lastSeen = DateTime.UtcNow;

                                if (isStatusCtrl)
                                {
                                    byte flags = buffer[payloadOffset + 4];
                                    peer.isMuted = (flags & 1) != 0;
                                    peer.isDeafened = (flags & 2) != 0;
                                    if (peer.isMuted || peer.isDeafened)
                                    {
                                        peer.lastSpoke = DateTime.MinValue;
                                    }
                                    continue;
                                }

                                if (isDeafened) continue;
                                if (wsServerSupportsStatus && (peer.isMuted || peer.isDeafened))
                                {
                                    // Drop trailing in-flight audio packets after peer muted/deafened
                                    continue;
                                }
                                if (!wsServerSupportsStatus)
                                {
                                    peer.isMuted = false;
                                    peer.isDeafened = false;
                                }
                                peer.FeedAudio(buffer, payloadOffset, payloadLen);
                            }
                        }
                        else if (result.MessageType == WebSocketMessageType.Text)
                        {
                            string text = Encoding.UTF8.GetString(buffer, 0, result.Count);
                            HandleWebSocketTextMessage(text);
                        }
                    }
                }
                catch (Exception ex)
                {
                    lock (wsGate)
                    {
                        if (wsCts == null || wsCts.Token != ct || wsClient != socket) break;
                        isWsConnected = false;
                        lastWsError = ex.Message;
                        connectionStatus = "Reconnecting...";
                    }
                    Console.WriteLine($"[CodexVoice] WebSocket error: {ex.Message}. Reconnecting in 3s...");
                }
                finally
                {
                    lock (wsGate)
                    {
                        if (socket != null && wsClient == socket)
                        {
                            isWsConnected = false;
                            wsClient = null;
                        }
                    }
                    socket?.Dispose();
                }

                if (!isWsRunning || ct.IsCancellationRequested) break;
                try
                {
                    await Task.Delay(3000, ct);
                }
                catch
                {
                    break;
                }
            }
        }

        private async Task SendWebSocketBinaryAsync(byte[] buffer, int length)
        {
            var client = wsClient;
            if (client == null || client.State != WebSocketState.Open) return;
            // Prioritize control JSON packets (status/presence) over real-time lossy audio frames
            if (Volatile.Read(ref _pendingWsControlSends) > 0) return;
            if (!await wsSendLock.WaitAsync(40).ConfigureAwait(false)) return;
            try
            {
                if (wsClient == client && client.State == WebSocketState.Open)
                {
                    var baseToken = VoiceToken;
                    using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(baseToken))
                    {
                        timeoutCts.CancelAfter(2500);
                        await client.SendAsync(new ArraySegment<byte>(buffer, 0, length), WebSocketMessageType.Binary, true, timeoutCts.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex)
            {
                lock (wsGate) if (wsClient == client) lastWsError = ex.Message;
            }
            finally
            {
                wsSendLock.Release();
            }
        }

        private async Task<bool> SendWebSocketTextMessageAsync(string json, ClientWebSocket owner = null)
        {
            var client = owner ?? wsClient;
            if (client == null || client.State != WebSocketState.Open) return false;
            Interlocked.Increment(ref _pendingWsControlSends);
            bool acquired = false;
            try
            {
                acquired = await wsSendLock.WaitAsync(3000).ConfigureAwait(false);
                if (!acquired) return false;
                if (wsClient == client && client.State == WebSocketState.Open)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    var baseToken = VoiceToken;
                    using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(baseToken))
                    {
                        timeoutCts.CancelAfter(4000);
                        await client.SendAsync(new ArraySegment<byte>(bytes, 0, bytes.Length), WebSocketMessageType.Text, true, timeoutCts.Token).ConfigureAwait(false);
                    }
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                lock (wsGate) if (wsClient == client) lastWsError = ex.Message;
                Console.WriteLine("[CodexVoice] WS text send error: " + ex.Message);
                return false;
            }
            finally
            {
                if (acquired) wsSendLock.Release();
                Interlocked.Decrement(ref _pendingWsControlSends);
            }
        }

        private void HandleWebSocketTextMessage(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                var obj = Newtonsoft.Json.Linq.JObject.Parse(text);
                string action = obj["action"]?.ToString() ?? "";

                if (action == "offline")
                {
                    string username = obj["username"]?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(username))
                    {
                        lock (peersLock)
                        {
                            if (activePeers.TryGetValue(username, out var peer))
                            {
                                peer.Dispose();
                                activePeers.Remove(username);
                                Console.WriteLine("[CodexVoice] Peer offline: " + username);
                            }
                        }
                        try { VoiceStateChanged?.Invoke(); } catch { }
                    }
                }
                else if (action == "peer_status")
                {
                    wsServerSupportsStatus = true;
                    string username = obj["username"]?.ToString() ?? "";
                    if (string.IsNullOrEmpty(username) || username.Equals(cachedUsername, StringComparison.OrdinalIgnoreCase))
                        return;
                    bool muted = obj["muted"]?.ToObject<bool>() ?? false;
                    bool deafened = obj["deafened"]?.ToObject<bool>() ?? false;

                    lock (peersLock)
                    {
                        if (!activePeers.TryGetValue(username, out var peer))
                        {
                            peer = new RemotePeer(username, null, sampleRate, frameSize);
                            activePeers[username] = peer;
                        }
                        peer.lastSeen = DateTime.UtcNow;
                        peer.isMuted = muted;
                        peer.isDeafened = deafened;
                        if (muted || deafened)
                        {
                            peer.lastSpoke = DateTime.MinValue;
                            peer.ClearAudioBuffer();
                        }
                    }
                    try { VoiceStateChanged?.Invoke(); } catch { }
                }
                else if (action == "room_peers")
                {
                    wsServerSupportsStatus = true;
                    var arr = obj["peers"] as Newtonsoft.Json.Linq.JArray;
                    if (arr == null) return;

                    var validNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    lock (peersLock)
                    {
                        foreach (var item in arr)
                        {
                            string u = item["u"]?.ToString() ?? "";
                            if (string.IsNullOrEmpty(u) || u.Equals(cachedUsername, StringComparison.OrdinalIgnoreCase))
                                continue;
                            validNames.Add(u);
                            bool m = (item["m"]?.ToObject<int>() ?? 0) != 0;
                            bool d = (item["d"]?.ToObject<int>() ?? 0) != 0;

                            if (!activePeers.TryGetValue(u, out var peer))
                            {
                                peer = new RemotePeer(u, null, sampleRate, frameSize);
                                activePeers[u] = peer;
                            }
                            peer.lastSeen = DateTime.UtcNow;
                            peer.isMuted = m;
                            peer.isDeafened = d;
                            if (m || d) peer.lastSpoke = DateTime.MinValue;
                        }

                        var stale = new List<string>();
                        foreach (var kv in activePeers)
                        {
                            if (!validNames.Contains(kv.Key)) stale.Add(kv.Key);
                        }
                        foreach (var s in stale)
                        {
                            activePeers[s].Dispose();
                            activePeers.Remove(s);
                        }
                    }
                    try { VoiceStateChanged?.Invoke(); } catch { }
                }
            }
            catch { }
        }

        public void SendWsPresenceUpdate()
        {
            if (!isWsConnected || !SocketOpen || !cachedIsLoggedIn) return;
            try
            {
                string server = !string.IsNullOrEmpty(lastServerName) ? lastServerName : GetCurrentGameServer();
                string map = !string.IsNullOrEmpty(lastMapName) ? lastMapName : GetCurrentMapRoom();
                string cell = !string.IsNullOrEmpty(lastCellName) ? lastCellName : CleanFlashString(Player.Cell);
                if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(map) || string.IsNullOrEmpty(cell))
                    return;

                lastServerName = server;
                lastMapName = map;
                lastCellName = cell;

                string mStr = isMuted ? "true" : "false";
                string dStr = isDeafened ? "true" : "false";
                string json = $"{{\"action\":\"update\",\"username\":\"{cachedUsername}\",\"server\":\"{server}\",\"map\":\"{map}\",\"cell\":\"{cell}\",\"muted\":{mStr},\"deafened\":{dStr}}}";
                _ = SendWebSocketTextMessageAsync(json);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CodexVoice] Failed to send WS presence update: " + ex.Message);
            }
        }
        #endregion

        private void StartTcpSignaling(UdpClient owner)
        {
            isTcpRunning = true;
            connectionStatus = "Connecting...";
            Task.Run(() => TcpReceiveLoop(owner));
        }

        private void StopTcpSignaling()
        {
            isTcpRunning = false;
            isTcpConnected = false;
            connectionStatus = "Disconnected";
            lock (tcpLock)
            {
                if (tcpStream != null) { try { tcpStream.Close(); } catch {} tcpStream = null; }
                if (tcpClient != null) { try { tcpClient.Close(); } catch {} tcpClient = null; }
            }
        }

        private void TcpReceiveLoop(UdpClient owner)
        {
            while (isTcpRunning && udpClient == owner)
            {
                using (var client = new TcpClient())
                try
                {
                    lock (tcpLock)
                    {
                        if (!isTcpRunning || udpClient != owner) return;
                        connectionStatus = "Connecting...";
                        tcpClient = client;
                    }
                    var result = client.BeginConnect(signalingServerIP, signalingServerPort, null, null);
                    using (var wait = result.AsyncWaitHandle)
                    {
                        if (!wait.WaitOne(TimeSpan.FromSeconds(5)))
                            throw new SocketException((int)SocketError.TimedOut);
                        client.EndConnect(result);
                    }
                    var stream = client.GetStream();
                    stream.WriteTimeout = 3000;
                    lock (tcpLock)
                    {
                        if (!isTcpRunning || tcpClient != client || udpClient != owner) return;
                        tcpStream = stream;
                        isTcpConnected = true;
                        connectionStatus = "Connected";
                        lastTcpError = "None";
                    }
                    SendTcpPresenceUpdate();

                    byte[] buffer = new byte[4096];
                    StringBuilder sb = new StringBuilder();

                    while (isTcpRunning && udpClient == owner)
                    {
                        int readBytes = stream.Read(buffer, 0, buffer.Length);
                        if (udpClient != owner || !isTcpRunning) return;
                        if (readBytes <= 0) break; // Disconnected

                        string chunk = Encoding.UTF8.GetString(buffer, 0, readBytes);
                        sb.Append(chunk);

                        string content = sb.ToString();
                        int newlineIdx = content.IndexOf('\n');
                        while (newlineIdx >= 0)
                        {
                            string line = content.Substring(0, newlineIdx).Trim();
                            content = content.Substring(newlineIdx + 1);
                            sb.Clear();
                            sb.Append(content);

                            if (!string.IsNullOrEmpty(line))
                            {
                                try
                                {
                                    ProcessTcpMessage(line);
                                }
                                catch (Exception ex)
                                {
                                    Console.WriteLine("[CodexVoice] Error processing TCP message: " + ex.Message);
                                }
                            }

                            newlineIdx = content.IndexOf('\n');
                        }
                    }
                }
                catch (Exception ex)
                {
                    lock (tcpLock)
                    {
                        if (tcpClient != client || udpClient != owner) return;
                        lastTcpError = ex.Message;
                    }
                }
                finally
                {
                    lock (tcpLock)
                    {
                        if (tcpClient == client)
                        {
                            isTcpConnected = false;
                            tcpStream = null;
                            tcpClient = null;
                        }
                    }
                }

                for (int i = 0; i < 50 && isTcpRunning && udpClient == owner; i++)
                {
                    Thread.Sleep(100);
                }
            }
        }

        private void SendTcpPresenceUpdate()
        {
            if (!isTcpConnected || tcpStream == null || !cachedIsLoggedIn) return;

            try
            {
                string localIP = GetLocalIPAddress();
                string server = GetCurrentGameServer();
                string map = lastMapName ?? "";
                string cell = lastCellName ?? "";

                string json = "{" +
                    $"\"action\":\"update\"," +
                    $"\"username\":\"{cachedUsername}\"," +
                    $"\"server\":\"{server}\"," +
                    $"\"map\":\"{map}\"," +
                    $"\"cell\":\"{cell}\"," +
                    $"\"publicIP\":\"{myPublicIP}\"," +
                    $"\"publicPort\":{publicEP?.Port ?? localPort}," +
                    $"\"localIP\":\"{localIP}\"," +
                    $"\"localPort\":{localPort}" +
                    "}\n";

                byte[] data = Encoding.UTF8.GetBytes(json);
                lock (tcpLock)
                {
                    if (tcpStream != null)
                    {
                        tcpStream.Write(data, 0, data.Length);
                        tcpStream.Flush();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CodexVoice] Failed to send TCP presence update: " + ex.Message);
            }
        }

        private void ProcessTcpMessage(string line)
        {
            if (line.Contains("\"action\":\"online\""))
            {
                string username = ExtractJsonValue(line, "username");
                string pubIP = ExtractJsonValue(line, "publicIP");
                int pubPort = int.Parse(ExtractJsonValue(line, "publicPort"));
                string locIP = ExtractJsonValue(line, "localIP");
                int locPort = int.Parse(ExtractJsonValue(line, "localPort"));

                if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(pubIP)) return;

                if (cachedIsLoggedIn && username.Equals(cachedUsername, StringComparison.OrdinalIgnoreCase)) return;

                IPEndPoint peerEP;
                if (pubIP == myPublicIP && myPublicIP != "127.0.0.1" && myPublicIP != "")
                {
                    peerEP = new IPEndPoint(IPAddress.Parse(locIP), locPort);
                }
                else
                {
                    peerEP = new IPEndPoint(IPAddress.Parse(pubIP), pubPort);
                }

                AddOrUpdatePeer(username, peerEP);
            }
            else if (line.Contains("\"action\":\"offline\""))
            {
                string username = ExtractJsonValue(line, "username");
                if (string.IsNullOrEmpty(username)) return;

                lock (peersLock)
                {
                    if (activePeers.TryGetValue(username, out var peer))
                    {
                        peer.Dispose();
                        activePeers.Remove(username);
                        Console.WriteLine("[CodexVoice] Peer disconnected via server: " + username);
                    }
                }
            }
        }

        private string ExtractJsonValue(string json, string key)
        {
            string pattern = $"\"{key}\":\"";
            int idx = json.IndexOf(pattern);
            if (idx >= 0)
            {
                int start = idx + pattern.Length;
                int end = json.IndexOf('"', start);
                if (end >= 0)
                {
                    return json.Substring(start, end - start);
                }
            }
            else
            {
                pattern = $"\"{key}\":";
                idx = json.IndexOf(pattern);
                if (idx >= 0)
                {
                    int start = idx + pattern.Length;
                    int end = start;
                    while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '.' || json[end] == '-'))
                    {
                        end++;
                    }
                    if (end > start)
                    {
                        return json.Substring(start, end - start);
                    }
                }
            }
            return "";
        }

        private static IPEndPoint GetPublicIPWithSocket(UdpClient client)
        {
            string[] stunHosts = new string[]
            {
                "stun.l.google.com",
                "stun1.l.google.com",
                "stun.sipgate.net",
                "stun.voipbuster.com",
                "stun.xten.com"
            };

            foreach (var host in stunHosts)
            {
                try
                {
                    IPAddress[] ips = Dns.GetHostAddresses(host);
                    if (ips == null || ips.Length == 0) continue;
                    
                    IPAddress targetIP = null;
                    foreach (var ip in ips)
                    {
                        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        {
                            targetIP = ip;
                            break;
                        }
                    }
                    if (targetIP == null) continue;

                    IPEndPoint stunServer = new IPEndPoint(targetIP, 19302);

                    byte[] stunRequest = new byte[20];
                    stunRequest[0] = 0x00; stunRequest[1] = 0x01; // Binding Request
                    stunRequest[2] = 0x00; stunRequest[3] = 0x00; // Message Length
                    stunRequest[4] = 0x21; stunRequest[5] = 0x12; stunRequest[6] = 0xA4; stunRequest[7] = 0x42; // Magic Cookie
                    
                    int oldReceiveTimeout = client.Client.ReceiveTimeout;
                    int oldSendTimeout = client.Client.SendTimeout;
                    client.Client.ReceiveTimeout = 1500;
                    client.Client.SendTimeout = 1500;
                    
                    client.Send(stunRequest, stunRequest.Length, stunServer);
                    
                    IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);
                    byte[] stunResponse = client.Receive(ref remoteEP);
                    
                    client.Client.ReceiveTimeout = oldReceiveTimeout;
                    client.Client.SendTimeout = oldSendTimeout;
                    
                    if (stunResponse != null && stunResponse.Length >= 20 && stunResponse[0] == 0x01 && stunResponse[1] == 0x01)
                    {
                        int i = 20;
                        while (i < stunResponse.Length)
                        {
                            int type = (stunResponse[i] << 8) | stunResponse[i + 1];
                            int length = (stunResponse[i + 2] << 8) | stunResponse[i + 3];
                            if (type == 0x0001 || type == 0x0020) // MAPPED-ADDRESS or XOR-MAPPED-ADDRESS
                            {
                                int family = stunResponse[i + 5];
                                int port = (stunResponse[i + 6] << 8) | stunResponse[i + 7];
                                if (type == 0x0020)
                                {
                                    port ^= 0x2112;
                                }
                                byte[] ipBytes = new byte[4];
                                if (type == 0x0020)
                                {
                                    ipBytes[0] = (byte)(stunResponse[i + 8] ^ 0x21);
                                    ipBytes[1] = (byte)(stunResponse[i + 9] ^ 0x12);
                                    ipBytes[2] = (byte)(stunResponse[i + 10] ^ 0xA4);
                                    ipBytes[3] = (byte)(stunResponse[i + 11] ^ 0x42);
                                }
                                else
                                {
                                    ipBytes[0] = stunResponse[i + 8];
                                    ipBytes[1] = stunResponse[i + 9];
                                    ipBytes[2] = stunResponse[i + 10];
                                    ipBytes[3] = stunResponse[i + 11];
                                }
                                return new IPEndPoint(new IPAddress(ipBytes), port);
                            }
                            i += 4 + length;
                        }
                    }
                }
                catch
                {
                    // Try next STUN server
                }
            }
            return null;
        }

        private string GetLocalIPAddress()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        string ipStr = ip.ToString();
                        if (ipStr != "127.0.0.1")
                        {
                            return ipStr;
                        }
                    }
                }
            }
            catch {}
            return "127.0.0.1";
        }

        private bool IsPrivateIP(IPAddress address)
        {
            if (IPAddress.IsLoopback(address)) return true;
            string ipStr = address.ToString();
            return ipStr.StartsWith("10.") || 
                   ipStr.StartsWith("192.168.") || 
                   ipStr.StartsWith("172.") || 
                   ipStr.StartsWith("169.254.");
        }

        private string EncryptData(string plainText)
        {
            try
            {
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(plainText);
                string key = "CodexVoiceShield2026";
                for (int i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = (byte)(bytes[i] ^ key[i % key.Length]);
                }
                return Convert.ToBase64String(bytes)
                    .Replace('+', '-')
                    .Replace('/', '_')
                    .Replace("=", "");
            }
            catch
            {
                return plainText;
            }
        }

        private string DecryptData(string cipherText)
        {
            try
            {
                string base64 = cipherText.Replace('-', '+').Replace('_', '/');
                int mod = base64.Length % 4;
                if (mod > 0)
                {
                    base64 += new string('=', 4 - mod);
                }
                byte[] bytes = Convert.FromBase64String(base64);
                string key = "CodexVoiceShield2026";
                for (int i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = (byte)(bytes[i] ^ key[i % key.Length]);
                }
                return System.Text.Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return null;
            }
        }

        private void AddOrUpdatePeer(string username, IPEndPoint ep)
        {
            lock (peersLock)
            {
                if (activePeers.TryGetValue(username, out var peer))
                {
                    peer.endpoint = ep;
                }
                else
                {
                    Console.WriteLine($"[CodexVoice] Establishing voice connection to peer: {username} ({ep})");
                    activePeers[username] = new RemotePeer(username, ep, sampleRate, frameSize);
                }
            }
        }

        private void OnReceivedFromServer(Grimoire.Networking.Message message)
        {
            if (message is XtMessage xtMsg)
            {
                if (xtMsg.Command == "chatm" || xtMsg.Command == "whisper")
                {
                    string sender = "";
                    string msgText = xtMsg.Arguments[4];
                    
                    if (xtMsg.Command == "chatm")
                    {
                        string rawSender = xtMsg.Arguments[5];
                        int tilde = rawSender.IndexOf('~');
                        sender = tilde >= 0 ? rawSender.Substring(tilde + 1) : rawSender;
                    }
                    else if (xtMsg.Command == "whisper")
                    {
                        sender = xtMsg.Arguments[5];
                    }
                    
                    HandleIncomingChat(sender, msgText);
                }
            }
        }

        public void SetVoiceVolume(float volume)
        {
            voiceVolume = Math.Max(0f, Math.Min(3.0f, volume));
            try
            {
                Botting.Config.Instance?.Set("CodexVoice_Volume", voiceVolume.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch {}
        }

        public void SetVoiceBoost(float boost)
        {
            voiceBoost = Math.Max(0f, Math.Min(3.0f, boost));
            try
            {
                Botting.Config.Instance?.Set("CodexVoice_Boost", voiceBoost.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch {}
        }

        public void SetNoiseSuppression(bool enabled)
        {
            noiseSuppression = enabled;
            try
            {
                Botting.Config.Instance?.Set("CodexVoice_NoiseSuppress", enabled ? "1" : "0");
            }
            catch {}
        }

        public void SetMuted(bool muted)
        {
            isMuted = muted;
            if (muted) micLevel = 0f;
            Interlocked.Increment(ref _statusDesiredSeq);
            BroadcastVoiceStatusPacket();
            try { VoiceStateChanged?.Invoke(); } catch { }
        }

        public void SetDeafened(bool deafened)
        {
            isDeafened = deafened;
            if (deafened)
            {
                micLevel = 0f;
                ClearAllPeerBuffers();
            }
            Interlocked.Increment(ref _statusDesiredSeq);
            BroadcastVoiceStatusPacket();
            try { VoiceStateChanged?.Invoke(); } catch { }
        }

        public bool HasPendingStatusSync =>
            Volatile.Read(ref _statusSentSeq) < Volatile.Read(ref _statusDesiredSeq) &&
            (DateTime.UtcNow.Ticks - Volatile.Read(ref _lastStatusAttemptTicks)) > (TimeSpan.TicksPerMillisecond * 600);

        public void BroadcastVoiceStatusPacket()
        {
            if (!isRunning || !voiceEnabled) return;
            try
            {
                byte flags = 0;
                if (isMuted) flags |= 1;
                if (isDeafened) flags |= 2;

                if (useWebSocket)
                {
                    if (!SocketOpen) return;
                    Volatile.Write(ref _lastStatusAttemptTicks, DateTime.UtcNow.Ticks);
                    var statusSocket = wsClient;
                    string uname = !string.IsNullOrEmpty(cachedUsername) ? cachedUsername : (Player.Username ?? "");
                    string mStr = isMuted ? "true" : "false";
                    string dStr = isDeafened ? "true" : "false";
                    int targetSeq = Volatile.Read(ref _statusDesiredSeq);
                    string json = $"{{\"action\":\"status\",\"username\":\"{uname}\",\"muted\":{mStr},\"deafened\":{dStr}}}";
                    _ = Task.Run(async () =>
                    {
                        if (statusSocket == null || wsClient != statusSocket) return;
                        bool sent = await SendWebSocketTextMessageAsync(json, statusSocket).ConfigureAwait(false);
                        if (sent && wsClient == statusSocket)
                        {
                            int cur = Volatile.Read(ref _statusSentSeq);
                            if (targetSeq > cur) Volatile.Write(ref _statusSentSeq, targetSeq);
                        }
                    });

                    // Backward-compatible binary status fallback only if VPS is still on v2.0
                    if (!wsServerSupportsStatus && !string.IsNullOrEmpty(uname))
                    {
                        byte[] nameBytes = Encoding.UTF8.GetBytes(uname);
                        byte[] pkt = new byte[1 + nameBytes.Length + 5];
                        pkt[0] = (byte)nameBytes.Length;
                        Array.Copy(nameBytes, 0, pkt, 1, nameBytes.Length);
                        int off = 1 + nameBytes.Length;
                        pkt[off] = 0xFE;
                        pkt[off + 1] = 0x56;
                        pkt[off + 2] = 0x53;
                        pkt[off + 3] = 0x01;
                        pkt[off + 4] = flags;
                        _ = SendWebSocketBinaryAsync(pkt, pkt.Length);
                    }
                    return;
                }

                byte[] ctrl = new byte[5] { 0xFE, 0x56, 0x53, 0x01, flags };
                SendAudioToPeers(ctrl, 5);
            }
            catch { }
        }

        public bool IsPeerSpeaking(string username)
        {
            lock (peersLock)
            {
                if (activePeers.TryGetValue(username, out var peer))
                {
                    return !peer.isMuted && !peer.isDeafened && peer.IsSpeaking;
                }
            }
            return false;
        }

        public bool IsPeerMuted(string username)
        {
            lock (peersLock)
            {
                if (activePeers.TryGetValue(username, out var peer))
                {
                    return peer.isMuted;
                }
            }
            return false;
        }

        public bool IsPeerDeafened(string username)
        {
            lock (peersLock)
            {
                if (activePeers.TryGetValue(username, out var peer))
                {
                    return peer.isDeafened;
                }
            }
            return false;
        }

        public bool IsSelfSpeaking => !isMuted && !isDeafened && (micLevel > 0.025f || (DateTime.UtcNow - lastSelfSpoke).TotalMilliseconds < 500);

        public List<string> GetActivePeerNames()
        {
            lock (peersLock)
            {
                return new List<string>(activePeers.Keys);
            }
        }

        public void ChangeMicrophone(int newIndex)
        {
            if (WaveInEvent.DeviceCount == 0) return;
            selectedMicIndex = newIndex;
            if (voiceEnabled && isRunning)
            {
                StopMicrophone();
                StartMicrophone();
            }
        }

        public static List<string> GetMicrophoneDevices()
        {
            List<string> devices = new List<string>();
            int deviceCount = WaveInEvent.DeviceCount;
            for (int i = 0; i < deviceCount; i++)
            {
                try
                {
                    var capabilities = WaveInEvent.GetCapabilities(i);
                    devices.Add(capabilities.ProductName);
                }
                catch
                {
                    devices.Add($"Microphone {i}");
                }
            }
            return devices;
        }
    }

    // Represents a Remote Player's Voice Stream
    public class RemotePeer : IDisposable
    {
        public string username;
        public IPEndPoint endpoint;
        public DateTime lastSeen = DateTime.UtcNow;
        public DateTime lastSpoke = DateTime.MinValue;
        public bool isMuted = false;
        public bool isDeafened = false;
        public bool IsSpeaking => (DateTime.UtcNow - lastSpoke).TotalMilliseconds < 500;
        
        private OpusDecoder decoder;
        private WaveOutEvent waveOut;
        private BufferedWaveProvider waveProvider;
        private int sampleRate;
        private int frameSize;
        private List<byte> jitterBuffer = new List<byte>();
        private bool isBuffering = true;

        // Reusable arrays to prevent garbage collection pressure
        private short[] decodeBuffer;
        private short[] volAdjustedBuffer;
        private byte[] byteBuffer;

        public RemotePeer(string username, IPEndPoint endpoint, int sampleRate, int frameSize)
        {
            this.username = username;
            this.endpoint = endpoint;
            this.sampleRate = sampleRate;
            this.frameSize = frameSize;

            int channels = 2; // Stereo
            decoder = new OpusDecoder(sampleRate, channels);

            // Reusable buffers (Stereo: 960 * 2 = 1920 samples)
            int totalSamples = frameSize * channels;
            decodeBuffer = new short[totalSamples];
            volAdjustedBuffer = new short[totalSamples];
            byteBuffer = new byte[totalSamples * 2];

            waveProvider = new BufferedWaveProvider(new WaveFormat(sampleRate, 16, channels));
            waveProvider.DiscardOnBufferOverflow = true;
            // Shortened buffer duration to 1.5 seconds instead of 5 seconds to reduce drift latency
            waveProvider.BufferDuration = TimeSpan.FromSeconds(1.5);

            waveOut = new WaveOutEvent();
            waveOut.Init(waveProvider);
            waveOut.Play(); // Keep audio device running continuously
        }

        public void FeedAudio(byte[] data, int offset, int length)
        {
            try
            {
                int decodedSamples = decoder.Decode(data, offset, length, decodeBuffer, 0, frameSize, false);

                if (decodedSamples > 0)
                {
                    int totalSamples = decodedSamples * 2; // 2 channels
                    int byteCount = totalSamples * 2;

                    float peak = 0f;
                    for (int i = 0; i < totalSamples; i++)
                    {
                        float abs = Math.Abs(decodeBuffer[i] / 32767f);
                        if (abs > peak) peak = abs;
                    }
                    if (peak > 0.015f)
                    {
                        lastSpoke = DateTime.UtcNow;
                    }

                    float vol = GetSpatialVolume();
                    for (int i = 0; i < totalSamples; i++)
                    {
                        float val = (decodeBuffer[i] / 32767f) * vol;
                        float abs = Math.Abs(val);
                        if (abs > 0.85f)
                        {
                            float shaped = 0.85f + 0.15f * (float)Math.Tanh((abs - 0.85f) / 0.15f);
                            val = val < 0f ? -shaped : shaped;
                        }
                        volAdjustedBuffer[i] = (short)(val * 32767f);
                    }
                    Buffer.BlockCopy(volAdjustedBuffer, 0, byteBuffer, 0, byteCount);

                    // Rebuild jitter buffer in memory if output runs completely dry (packet starvation)
                    if (!isBuffering && waveProvider.BufferedBytes == 0)
                    {
                        isBuffering = true;
                    }

                    if (isBuffering)
                    {
                        // Ensure Capacity exists to avoid reallocation
                        if (jitterBuffer.Capacity < byteCount * 4)
                        {
                            jitterBuffer.Capacity = byteCount * 4;
                        }

                        for (int i = 0; i < byteCount; i++)
                        {
                            jitterBuffer.Add(byteBuffer[i]);
                        }

                        // Pre-buffer 4 packets before adding them to the NAudio buffer
                        if (jitterBuffer.Count >= byteCount * 4)
                        {
                            byte[] bufferedData = jitterBuffer.ToArray();
                            waveProvider.AddSamples(bufferedData, 0, bufferedData.Length);
                            jitterBuffer.Clear();
                            isBuffering = false;
                        }
                    }
                    else
                    {
                        waveProvider.AddSamples(byteBuffer, 0, byteCount);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CodexVoice] Failed to decode audio packet from {username}: {ex.Message}");
            }
        }

        private float GetSpatialVolume()
        {
            if (VoiceChatManager.Instance == null) return 0f;
            
            float masterVol = VoiceChatManager.Instance.voiceVolume;
            if (VoiceChatManager.Instance.isDeafened) return 0f;

            if (VoiceChatManager.Instance.useExternalSignaling || VoiceChatManager.Instance.useWebSocket)
            {
                // In external signaling or WebSocket relay mode, the server already routes packets only to peers
                // in the same map/cell, so we can trust that any received audio is from our cell.
                return masterVol;
            }

            string currentCell = VoiceChatManager.Instance.CurrentCell;
            string peerCell = VoiceChatManager.Instance.GetPeerCell(username);
            
            if (string.IsNullOrEmpty(peerCell) || peerCell != currentCell)
            {
                return 0f;
            }

            return masterVol;
        }

        public void ClearAudioBuffer()
        {
            try
            {
                waveProvider?.ClearBuffer();
                jitterBuffer.Clear();
                isBuffering = true;
            }
            catch { }
        }

        public void Dispose()
        {
            decoder = null;
            try
            {
                if (waveOut != null)
                {
                    waveOut.Stop();
                    waveOut.Dispose();
                    waveOut = null;
                }
                waveProvider = null;
            }
            catch {}
        }
    }
}
