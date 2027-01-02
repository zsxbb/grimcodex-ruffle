using Grimoire.Botting;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Networking;
using Grimoire.Networking.Handlers;
using Grimoire.Tools.FlashBridge;
using Grimoire.UI;
using Grimoire.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Dynamic;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Xml;
using System.Xml.Linq;

namespace Grimoire.Tools
{
    public delegate void FlashCallHandler(object flash, string function, params object[] args);

    public delegate void FlashCallHandler2(string function, params object[] args);

    public delegate void FlashErrorHandler(object flash, Exception e, string function, params object[] args);

    public class Flash
    {
        private static Flash _instance;
        public static Flash Instance => _instance ?? (_instance = new Flash());

        public static IFlashBridge Bridge;

        public static event FlashCallHandler FlashCall;

        public static event FlashCallHandler2 FlashCall2;

        public static event FlashErrorHandler FlashError;

        public static event Action<int> SwfLoadProgress;
        public static volatile int LastSwfLoadProgress = -1;
        public static event Action<Server[]> ServersLoaded;

        private static int _respawnSeq;
        private static int _areaChangeSeq;
        public static int RespawnSeq => Volatile.Read(ref _respawnSeq);
        public static int AreaChangeSeq => Volatile.Read(ref _areaChangeSeq);

        /// <summary>
        /// Sends the specified packet to the server.
        /// </summary>
        /// <param name="packet">The packet to be sent.</param>
        /// <param name="type">The type of the packet being sent (String, Json). The default is string.</param>
        /// <remarks>Be careful when using this method. Incorrect use of this method may cause you to be kicked (or banned, although very unlikely).</remarks>
        public static void SendPacket(string packet, string type = "String")
        {
            CallGameFunction2("sfc.send" + type, packet);
        }

        /// <summary>
        /// Sends the specified packet to the client (simulates a response as if the server sent the packet).
        /// </summary>
        /// <param name="packet">The packet to send.</param>
        /// <param name="type">The type of the packet. This can be xml, json or str.</param>
        public static void SendClientPacket(string packet, string type = "str")
        {
            Flash.Call("sendClientPacket", packet, type);
        }

        /// <summary>
        /// Calls the actionscript object with the given name at the given location.
        /// </summary>
        /// <param name="path">The path to the object and its function name.</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>The value of the object returned by calling the function as a serialzied JSON string.</returns>
        public static string CallGameFunction2(string path, params object[] args)
        {
            return args.Length > 0 ? Flash.Call("callGameFunction", new object[] { path }.Concat(args).ToArray()) : Flash.Call2("callGameFunction0", path);
        }

        public static string GetGameObject(string path)
        {
            return Call2("getGameObject", path);
        }

        public static string GetGameObjectStatic(string path)
        {
            return Call2("getGameObjectS", path);
        }

        public T GetGameObject<T>(string path, T def = default)
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(GetGameObject(path));
            }
            catch
            {
                return def;
            }
        }

        public static string CallGameFunction(string path, params object[] args)
        {
            return args.Length > 0 ? Call("callGameFunction", new object[] { path }.Concat(args).ToArray()) : Call<string>("callGameFunction0", path);
        }

        public static void SetGameObject(string path, object value)
        {
            if (Bridge != null)
                Bridge.CallFunctionFireAndForget("setGameObject", path, value);
        }

        public static string Call2(string function, params object[] args)
        {
            return Call<string>(function, args);
        }

        public static string Call(string function, params object[] args)
        {
            return Call<string>(function, args);
        }

        public static T Call<T>(string function, params object[] args)
        {
            try
            {
                object o = Call(function, typeof(T), args);
                if (o != null)
                    return (T)o;
                return default;
            }
            catch
            {
                return default;
            }
        }

        private static string InvokeFlashCall(string request)
        {
            return Bridge?.CallFunctionXml(request) ?? string.Empty;
        }

        public static object Call(string function, Type type, params object[] args)
        {
            try
            {
                if (Bridge == null)
                    return default;
                string result = Bridge.CallFunctionJson(function, args);
                if (string.IsNullOrEmpty(result)) return default;
                var token = JToken.Parse(result);
                if (token.Type == JTokenType.Null || token.Type == JTokenType.Undefined) return default;
                var value = token is JValue scalar ? scalar.Value : token.ToString(Newtonsoft.Json.Formatting.None);
                return Convert.ChangeType(value, type);
            }
            catch (Exception e)
            {
                FlashError?.Invoke(Bridge, e, function, args);
                return default;
            }
        }

        public static T Call<T>(string function, params string[] args)
        {
            if (Bridge == null)
                return default;
            object[] objArgs = args == null ? new object[0] : args.Cast<object>().ToArray();
            string rawJson = Bridge.CallFunctionJson(function, objArgs);
            if (!string.IsNullOrEmpty(rawJson))
            {
                try
                {
                    JToken token = JToken.Parse(rawJson);
                    if (token == null || token.Type == JTokenType.Null || token.Type == JTokenType.Undefined)
                        return default;

                    if (token.Type == JTokenType.String)
                    {
                        string inner = token.Value<string>();
                        if (string.IsNullOrEmpty(inner))
                            return typeof(T) == typeof(string) ? (T)(object)(inner ?? string.Empty) : default;

                        if (typeof(T) == typeof(string))
                        {
                            if (inner.Length >= 2 && inner[0] == '"' && inner[inner.Length - 1] == '"')
                            {
                                string unquoted = TryDeserialize<string>(inner);
                                if (unquoted != null)
                                    return (T)(object)unquoted;
                            }
                            return (T)(object)inner;
                        }

                        return TryDeserialize<T>(inner);
                    }

                    if (typeof(T) == typeof(string))
                        return (T)(object)token.ToString();

                    return TryDeserialize<T>(rawJson);
                }
                catch { }
            }

            return default;
        }

        public static void Call(string function, params string[] args)
        {
            if (Bridge == null || string.IsNullOrEmpty(function))
                return;
            object[] objArgs = args == null ? new object[0] : args.Cast<object>().ToArray();
            Bridge.CallFunctionFireAndForget(function, objArgs);
        }

        private static string BuildRequest(string method, params string[] args)
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.Append("<invoke name=\"" + method + "\" returntype=\"xml\">");
            if (args != null && args.Length != 0)
            {
                stringBuilder.Append("<arguments>");
                foreach (string str in args)
                {
                    stringBuilder.Append("<string>" + str + "</string>");
                }
                stringBuilder.Append("</arguments>");
            }
            stringBuilder.Append("</invoke>");
            return stringBuilder.ToString();
        }

        private static readonly JsonSerializerSettings ResilientJsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            SerializationBinder = GrimoireSerializationBinder.Instance,
            Converters = new List<JsonConverter> { new LenientIntConverter() },
            Error = (sender, args) => { args.ErrorContext.Handled = true; }
        };

        private static string DecodeFlashXmlResponse(string rawXml)
        {
            try
            {
                if (string.IsNullOrEmpty(rawXml))
                    return string.Empty;
                XElement el = XElement.Parse(rawXml);
                if (el.Name.LocalName == "string")
                    return el.Value ?? string.Empty;
                return HttpUtility.HtmlDecode(el.FirstNode?.ToString() ?? string.Empty);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string GetResponse(string request)
        {
            return DecodeFlashXmlResponse(InvokeFlashCall(request));
        }

        private static T TryDeserialize<T>(string str)
        {
            try
            {
                if (string.IsNullOrEmpty(str))
                    return default;
                return JsonConvert.DeserializeObject<T>(str, ResilientJsonSettings);
            }
            catch
            {
                return default;
            }
        }

        public static string ToFlashXml(object o)
        {
            switch (o)
            {
                case null:
                    return "<null/>";

                case bool _:
                    return $"<{o.ToString().ToLower()}/>";

                case double _:
                case float _:
                case long _:
                case int _:
                    return $"<number>{o}</number>";

                case ExpandoObject _:
                    StringBuilder sb = new StringBuilder().Append("<object>");
                    foreach (KeyValuePair<string, object> kvp in o as IDictionary<string, object>)
                        sb.Append($"<property id=\"{kvp.Key}\">{ToFlashXml(kvp.Value)}</property>");
                    return sb.Append("</object>").ToString();

                default:
                    if (o is Array)
                    {
                        StringBuilder _sb = new StringBuilder().Append("<array>");
                        int k = 0;
                        foreach (object el in o as Array)
                            _sb.Append($"<property id=\"{k++}\">{ToFlashXml(el)}</property>");
                        return _sb.Append("</array>").ToString();
                    }
                    return $"<string>{SecurityElement.Escape(o.ToString())}</string>";
            }
        }

        private static string ModifyServerList(string response)
        {
            if (response.StartsWith("{\"login\"") && response.EndsWith("]}"))
            {
                return ServersFromJson(response);
            }
            if (response.StartsWith("<login") && response.EndsWith("</login>"))
            {
                return ServersFromXml(response);
            }
            return response;
        }

        private static string ServersFromJson(String json)
        {
            JObject packet = (JObject)JObject.Parse(json);
            JObject login = (JObject)packet["login"];
            JArray servers = (JArray)packet["servers"];
            Server[] array = new Server[servers.Count];

            login["iUpg"] = 10;
            login["iUpgDays"] = 999;

            for (int i = 0; i < servers.Count; i++)
            {
                JObject server = (JObject)servers[i];
                array[i] = new Server
                {
                    IsChatRestricted = server.GetValue("iChat")?.ToString() == "0",
                    PlayerCount = int.Parse(server.GetValue("iCount")?.ToString()),
                    IsMemberOnly = server.GetValue("bUpg")?.ToString() == "1",
                    IsOnline = server.GetValue("bOnline")?.ToString() == "1",
                    Name = server.GetValue("sName")?.ToString(),
                    Port = int.Parse(server.GetValue("iPort")?.ToString())
                };
                server["RealAddress"] = server["sIP"];
                server["RealPort"] = server["iPort"].ToString();
                server["sIP"] = "127.0.0.1";
                server["iPort"] = Proxy.Instance.ListenerPort;
            }
            NotifyServersLoaded(array);
            return packet.ToString(Newtonsoft.Json.Formatting.None);
        }

        private static string ServersFromXml(String xml)
        {
            XmlDocument xmlDocument = new XmlDocument();
            xmlDocument.LoadXml(xml);
            XmlElement xmlElement = xmlDocument["login"];

            xmlElement.Attributes["iUpg"].Value = "1";
            xmlElement.Attributes["iUpgDays"].Value = "999";

            Server[] array = new Server[xmlElement.ChildNodes.Count];
            for (int i = 0; i < xmlElement.ChildNodes.Count; i++)
            {
                XmlElement xmlElement2 = (XmlElement)xmlElement.ChildNodes[i];
                XmlAttribute xmlAttribute = xmlElement2.Attributes["sIP"];
                if (xmlAttribute == null)
                {
                    return xml;
                }
                XmlAttribute xmlAttribute2 = xmlElement2.Attributes["iPort"];
                xmlElement2.Attributes.Append(xmlDocument.CreateAttribute("RealAddress")).Value = xmlAttribute.Value;
                xmlElement2.Attributes.Append(xmlDocument.CreateAttribute("RealPort")).Value = xmlAttribute2.Value;
                xmlElement2.Attributes["iPort"].Value = Proxy.Instance.ListenerPort.ToString();
                xmlAttribute.Value = "127.0.0.1";
                array[i] = new Server
                {
                    IsChatRestricted = xmlElement2.Attributes["iChat"].Value == "0",
                    PlayerCount = int.Parse(xmlElement2.Attributes["iCount"].Value),
                    IsMemberOnly = xmlElement2.Attributes["bUpg"].Value == "1",
                    IsOnline = xmlElement2.Attributes["bOnline"].Value == "1",
                    Name = xmlElement2.Attributes["sName"].Value,
                    Port = int.Parse(xmlElement2.Attributes["iPort"].Value)
                };
            }
            NotifyServersLoaded(array);
            return xmlDocument.OuterXml;
        }

        private static void NotifyServersLoaded(Server[] array)
        {
            if (array == null || array.Length == 0)
                return;

            Server[] snapshot = (Server[])array.Clone();
            Root root = Root.Instance;
            if (root != null && root.IsHandleCreated && !root.IsDisposed)
            {
                try
                {
                    root.BeginInvoke(new Action(() =>
                    {
                        if (root.IsDisposed)
                            return;

                        try { ServersLoaded?.Invoke(snapshot); } catch { }
                        try { BotManager.Instance.OnServersLoaded(snapshot); } catch { }
                        try { PacketInterceptor.Instance.OnServersLoaded(snapshot); } catch { }
                    }));
                    return;
                }
                catch { }
            }

            try { ServersLoaded?.Invoke(snapshot); } catch { }
        }

        public static object FromFlashXml(XElement el)
        {
            switch (el.Name.ToString())
            {
                case "number":
                    return int.TryParse(el.Value, out int i) ? i : float.TryParse(el.Value, out float f) ? f : 0;
                case "true":
                    return true;
                case "false":
                    return false;
                case "null":
                    return null;
                case "array":
                    return el.Elements().Select(e => FromFlashXml(e)).ToArray();
                case "object":
                    dynamic d = new ExpandoObject();
                    el.Elements().ForEach(e => d[e.Attribute("id").Value] = FromFlashXml(e.Elements().First()));
                    return d;
                default:
                    return el.Value;
            }
        }

        public static string HandleExternalCall(string name, object[] args)
        {
            if (name == null)
                return null;

            switch (name)
            {
                case "debug":
                    Console.WriteLine($"SWFDebug: {args[0]}");
                    if (ClientConfig.GetValue(ClientConfig.C_LOG_DEBUG_SWF) == "true")
                        LogForm.Instance.AppendDebug($"SWFDebug: {args[0]}");
                    break;
                case "openWebsite":
                    // Ruffle handles AQW's native flash.net.navigateToURL() via --open-url-mode allow.
                    // Skipping grimoire.swf's legacy ActiveX openWebsite hook prevents opening duplicate tabs.
                    if (string.Equals(Bridge?.EngineName, "ruffle", StringComparison.OrdinalIgnoreCase))
                        break;
                    if (args != null && args.Length > 0 && args[0] is string url && !string.IsNullOrWhiteSpace(url))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = url,
                            UseShellExecute = true
                        });
                    }
                    break;

                case "connection":
                    switch (args[0].ToString())
                    {
                        case "OnConnection":
                            Root.Instance.HideCharSelect();
                            if (int.TryParse(ClientConfig.GetValue(ClientConfig.C_FPS), out int fps) && fps > 0)
                                Flash.Call("SetFPS", fps);
                            PacketTamperer.EnableSfcDebug();
                            break;
                        case "OnConnectionLost":
                            BypassMapForm.IsActive = false;
                            Root.Instance.LoadCharSelect();
                            break;
                    }
                    break;

                case "progress":
                    if (int.TryParse(args[0]?.ToString(), out int pct))
                    {
                        LastSwfLoadProgress = pct;
                        SwfLoadProgress?.Invoke(pct);
                        if (pct >= 100)
                        {
                            CodexInterface.CodexInterfaceManager.NotifyGameSwfLoaded();
                        }
                    }
                    break;

                case "modifyServers":
                    return ModifyServerList(args[0].ToString().Trim());

                case "getServers":
                case "getServers2":
                    JObject packet = (JObject)JObject.Parse(args[0].ToString());
                    JObject login = (JObject)packet["login"];
                    JArray servers = (JArray)packet["servers"];
                    Server[] array = new Server[servers.Count];
                    for (int i = 0; i < servers.Count; i++)
                    {
                        JObject server = (JObject)servers[i];
                        array[i] = new Server
                        {
                            IsChatRestricted = server.GetValue("iChat")?.ToString() == "0",
                            PlayerCount = int.TryParse(server.GetValue("iCount")?.ToString(), out int cnt) ? cnt : 0,
                            IsMemberOnly = server.GetValue("bUpg")?.ToString() == "1",
                            IsOnline = server.GetValue("bOnline")?.ToString() == "1",
                            Name = server.GetValue("sName")?.ToString(),
                            Port = int.TryParse(server.GetValue("iPort")?.ToString(), out int prt) ? prt : 5588,
                            Ip = server.GetValue("sIP")?.ToString()
                        };
                        server["sIP"] = server["sIP"];
                        server["iPort"] = server["iPort"].ToString();
                    }
                    NotifyServersLoaded(array);
                    break;

                case "packetFromClient":
                    args[0] = TryDecompressBase64(args[0]?.ToString() ?? "");
                    Proxy.Instance.OnClientMessage(args[0].ToString());
                    args[0] = ProcessPacketFromClient((string)args[0]);
                    FlashCall?.Invoke(Bridge, name, args[0]);
                    break;

                case "serverPacketV2":
                case "packetFromServer":
                    bool unified = name == "serverPacketV2";
                    name = "packetFromServer";
                    string serverRaw = TryDecompressBase64(args[0]?.ToString() ?? "");
                    Message serverMsg = Proxy.Instance.DispatchServerMessage(serverRaw);
                    if (OptionsManager.HidePlayers
                        && serverMsg is XtMessage serverXt
                        && (serverXt.Command == "retrieveUserData" || serverXt.Command == "retrieveUserDatas"))
                    {
                        OptionsManager.NotifyPlayersChanged();
                    }
                    if (unified && serverMsg is JsonMessage jsonPacket && jsonPacket.DataObject is JObject dataObject)
                    {
                        try { ProcessExtensionData(dataObject); }
                        catch (Exception ex) { Debug.WriteLine(ex); }
                    }
                    args[0] = ProcessPacketFromServer(serverRaw, serverMsg as JsonMessage);
                    FlashCall2?.Invoke(name, args[0]);
                    FlashCall?.Invoke(Bridge, name, args[0]);
                    break;

                case "pext":
                    args[0] = ProcessPext((string)args[0]);
                    FlashCall2?.Invoke(name, args[0]);
                    FlashCall?.Invoke(Bridge, name, args[0]);
                    break;

                case "codexVoice":
                    return CodexInterface.CodexInterfaceManager.HandleVoiceCall(args);
            }

            return null;
        }
		
		static async Task delayedTask(int delay, bool refresh = false)
		{
			try
			{
				await Task.Delay(delay).ConfigureAwait(false);
				if (refresh)
					World.refreshMonsters();
				OptionsManager.SetProvokeMonsters();
			}
			catch { }
		}

        private static string ProcessPacketFromClient(string packet)
        {
            if (packet.Contains(":"))
                packet = packet.Remove(0, packet.IndexOf(':') + 1);
            packet = packet.Trim(new char[] { ' ', '[', ']' });

            switch (packet.Split('%')[3])
            {
                case "moveToCell":
                    OptionsManager.NotifyCellChanged();
                    if (OptionsManager.RespawnProvoke)
                        _ = delayedTask(80, true);
                    if (OptionsManager.WalkSpeed != 8)
                        OptionsManager.SetWalkSpeed();
                    break;

                /*case "afk":
					if (OptionsManager.AFK && packet.Split('%')[5] == "true" && Root.Instance.chkStartBot.Checked)
					{
						LogForm.Instance.AppendDebug($"[{DateTime.Now:HH:mm:ss}] Logout on AFK.");
						Player.Logout();
					}
					break;*/
                case "resPlayerTimed":
                    Interlocked.Increment(ref _respawnSeq);
                    //Ensure remove all auras when respawn (aura might stuck when received packet loss)
                    Flash.Call("ResetAura", new string[0]);
                    break;

                case "getMapItem":
                    int itemId = int.Parse(packet.Split('%')[5]);
                    if (Player.recentMapItem.TryGetValue(itemId, out var itemName) && itemName?.Equals("blank") == false)
                        break;
                    if (!_activeMapItemTasks.TryAdd(itemId, 0))
                        break;

                    Task.Run(async () =>
                    {
                        using (var cts = new CancellationTokenSource())
                        {

                            var handler = new MapItemHandler(cts, itemId);
                            Proxy.Instance.RegisterHandler(handler);
                            bool timeout = false;
                            try
                            {
                                await Task.Delay(2000, cts.Token);
                                timeout = true;
                            }
                            finally
                            {
                                if (timeout)
                                    LogForm.Instance.devDebug("[MapItemHandler] Nothing came out");
                                Proxy.Instance.UnregisterHandler(handler);
                                _activeMapItemTasks.TryRemove(itemId, out _);
                            }
                        }
                    });
                    break;

                case "firstJoin":
                    Player.initLogin();
                    PacketTamperer.EnableSfcDebug();
                    OptionsManager.NotifyAreaChanged();
                    break;
            }
            //Console.WriteLine($"client: {packet}");
            return packet;
        }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte> _activeMapItemTasks =
            new System.Collections.Concurrent.ConcurrentDictionary<int, byte>();

        public static string TryDecompressBase64(string input)
        {
            if (string.IsNullOrWhiteSpace(input) || input.Length < 4)
                return input;

            try
            {
                string trimmed = input.Trim();
                if (!trimmed.StartsWith("%") && !trimmed.StartsWith("<") && !trimmed.StartsWith("{"))
                {
                    if (trimmed.Length % 4 == 0)
                    {
                        byte[] bytes = Convert.FromBase64String(trimmed);
                        if (bytes != null && bytes.Length >= 2)
                        {
                            // Check GZip magic header (0x1F, 0x8B)
                            if (bytes[0] == 0x1F && bytes[1] == 0x8B)
                            {
                                return DocConvert.Unzip(bytes);
                            }
                            // Or plain UTF-8 text encoded in base64
                            string utf8 = Encoding.UTF8.GetString(bytes);
                            if (utf8.StartsWith("%") || utf8.StartsWith("<") || utf8.StartsWith("{"))
                            {
                                return utf8;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Return original input if not base64 or decompress fails
            }
            return input;
        }

        private static string ProcessPacketFromServer(string packet, JsonMessage preParsed = null)
        {
            if (string.IsNullOrEmpty(packet))
                return packet;

            try
            {
                JObject ptext = preParsed?.Object as JObject;
                if (ptext == null && preParsed == null)
                {
                    string trimmed = packet.TrimStart();
                    if (trimmed.StartsWith("{"))
                        ptext = JObject.Parse(trimmed);
                }

                if (ptext != null)
                {
                    JObject bigObject = ptext["b"]?["o"] as JObject;
                    if (bigObject != null)
                    {
                        JArray actions = bigObject["a"] as JArray;
                        if (actions != null)
                        {
                            foreach (JObject action in actions.Cast<JObject>())
                            {
                                string cmd = (string)action["cmd"];
                                string tInf = (string)action["tInf"];
                                if (cmd == "aura-" && action["aura"]?["nam"] != null)
                                {
                                    string name = (string)(action["aura"]?["nam"]);
                                    if (tInf == $"p:{Player.UserID}")
                                    {
                                        AuraManager.SelfAura.RemoveAura(name);
                                    }
                                    else if (tInf != null && tInf.StartsWith("m:"))
                                    {
                                        if (int.TryParse(tInf.Replace("m:", ""), out int targetId))
                                            AuraManager.EnemyAura(targetId).RemoveAura(name);
                                    }
                                }

                                JArray arr_auras = (JArray)action["auras"];
                                if (arr_auras == null)
                                    continue;
                                foreach (JObject aura in arr_auras)
                                {
                                    string name = (string)aura["nam"];
                                    if (cmd == "aura+")
                                    {
                                        double value = aura["val"]?.Value<double>() ?? 1;
                                        int duration = aura["dur"]?.Value<int>() ?? 0;

                                        if (tInf == $"p:{Player.UserID}")
                                        {
                                            if (((bool?)aura["isNew"] ?? false) || value != 1)
                                                AuraManager.SelfAura.ApplyAura(name, value, duration);
                                            else AuraManager.SelfAura.AuraIncrement(name);
                                        }
                                        else if (tInf != null && tInf.StartsWith("m:"))
                                        {
                                            if (int.TryParse(tInf.Replace("m:", ""), out int targetId))
                                            {
                                                if (((bool?)aura["isNew"] ?? false) || value != 1)
                                                    AuraManager.EnemyAura(targetId).ApplyAura(name, value, duration);
                                                else
                                                    AuraManager.EnemyAura(targetId).AuraIncrement(name);
                                            }
                                        }
                                    }

                                    string msg = (string)(aura?["msgOn"]);
                                    if (string.IsNullOrEmpty(msg))
                                        continue;
                                    Configuration.AddAuraMessage(msg);
                                    Configuration.AnimationTriggered = true;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogForm.Instance.devDebug($"[ProcessPacketFromServer Error] {ex.Message}");
            }

            return packet;
        }

        public static void setPreVars()
        {
            Configuration.Tempvariable["UID"] = Call<int>("UserID", new object[0]).ToString();
            Configuration.Tempvariable["Username"] = Call<string>("GetUsername", new string[0]);
            string[] nameColor = ClientConfig.GetValue(ClientConfig.C_NAME_COLOR).Split(',');
            bool ismember = Call<bool>("IsMember", new string[0]);
            if (ismember && nameColor.Length > 1 && nameColor[1] != "0")
            {
                Call("ChangeColorName", nameColor[1]);
            }
            else if (nameColor[0] != "0")
            {
                Call("ChangeColorName", nameColor[0]);
            }
            //if (nameColor != "0") Call("ChangeColorName", nameColor[0]);
        }

        private static readonly string[] HandledPextCommands =
        {
            "\"initUserDatas\"",
            "\"loadInventoryBig\"",
            "\"moveToArea\"",
            "\"clearAuras\"",
            "\"mtls\"",
            "\"sAct\""
        };

        private static bool ContainsHandledPextCommand(string text)
        {
            if (text.IndexOf("\"json\"", StringComparison.Ordinal) < 0)
                return false;
            for (int i = 0; i < HandledPextCommands.Length; i++)
            {
                if (text.IndexOf(HandledPextCommands[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        public static string ProcessPext(string text)
        {
            // Fast pre-filter: skip JSON/dynamic deserialization for 90%+ of high-frequency combat/movement pext events
            if (string.IsNullOrEmpty(text) || !ContainsHandledPextCommand(text))
                return text;

            JObject packet = JObject.Parse(text);
            JToken p = packet["params"];
            if (p == null)
                return text;
            string type = (string)p["type"];
            JObject data = p["dataObj"] as JObject;
            if (type == "json" && data != null) ProcessExtensionData(data);
            return text;
        }

        private static void ProcessExtensionData(JObject data)
        {
                string cmd = (string)data["cmd"];
                switch (cmd)
                {
                    case "initUserDatas":
                        Flash.setPreVars();
                        var initialized = BotManager.ExistingInstance;
                        initialized?.PostUi(initialized.ApplyWalkSpeedIfEnabled);
                        break;

                    case "loadInventoryBig":
                        Player.Bank.GetBank();
                        break;

                    case "moveToArea":
                        Interlocked.Increment(ref _areaChangeSeq);
                        World.realmap = data["areaName"]?.ToString() ?? string.Empty;
                        var manager = BotManager.ExistingInstance;
                        manager?.PostUi(manager.ApplyWalkSpeedIfEnabled);
                        if (manager != null && manager.IsHandleCreated && !manager.IsDisposed)
                        {
                            var area = (JObject)data.DeepClone();
                            manager.BeginInvoke((Action)(() =>
                            {
                                if (!manager.IsDisposed && manager.chkMapSpoofer.Checked)
                                    World.spoofMap(data: area);
                            }));
                        }

                        AuraManager.SelfAura.Update();
                        AuraManager.resetMonsterAura();
                        CodexSkillForm.NotifyAreaChanged();
                        CodexEnrageForm.NotifyAreaChanged();
                        OptionsManager.NotifyAreaChanged();
                        break;

                    case "clearAuras":
                        AuraManager.SelfAura.ClearAllAura();
                        break;

                    case "mtls":
                        int MonID = data["id"]?.Value<int>() ?? 0;
                        JObject json = data["o"] as JObject;
                        int intSG = json?["intSG"]?.Value<int>() ?? -1;
                        if (json != null && intSG == -1)
                        {
                            OptionsManager.NotifyMonstersChanged();
                            if (OptionsManager.RespawnProvoke && World.AvailableMonsters(false).Any(x => x.MonMapID == MonID))
                            {
                                _ = delayedTask(50);
                            }
                        }
                        break;

                    case "sAct":
                        if (OptionsManager.InfiniteRange)
                            OptionsManager.SetInfiniteRange();
                        break;

                }
        }

        public static void HandleDropItemData(JObject data)
        {
            try
            {
                JObject items = (JObject)data?["items"];
                if (items != null)
                {
                    var dict = items.ToObject<Dictionary<int, InventoryItem>>();
                    if (dict != null)
                    {
                        foreach (var kvp in dict)
                        {
                            InventoryItem item = kvp.Value;
                            if (item == null) continue;
                            World.OnItemDropped(item);

                            if (BotManager.Instance.ActiveBotEngine.IsRunning)
                            {
                                Configuration configuration = BotManager.Instance.ActiveBotEngine.Configuration;
                                List<string> whiteList = configuration.Drops ?? new List<string>();
                                bool isWhitelisted = whiteList.Any(w =>
                                    w.EqualsIgnoreCase(item.Name) ||
                                    (int.TryParse(w, out int wId) && wId == item.Id));
                                if (configuration.EnableRejection && !isWhitelisted)
                                {
                                    if (item.IsAcItem)
                                    {
                                        LogForm.Instance.devDebug($"[DropProtection] Preserved AC drop: {item.Name} ({item.Id})");
                                    }
                                    else if (!string.IsNullOrEmpty(item.Name))
                                    {
                                        Call("RejectDrop", new string[2] { item.Name.ToLower(), item.Id.ToString() });
                                    }
                                }
                            }
                            else if (Player.isRejectingAllDrop && !item.IsAcItem && !string.IsNullOrEmpty(item.Name))
                            {
                                Call("RejectDrop", new string[2] { item.Name.ToLower(), item.Id.ToString() });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogForm.Instance.devDebug($"[HandleDropItem Error] {ex.Message}");
            }
        }

        public static void HandleGetDropData(JObject data)
        {
            try
            {
                if (data == null) return;
                string bSuccess = data["bSuccess"]?.ToString();
                if (bSuccess == "1" || string.Equals(bSuccess, "true", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(data["ItemID"]?.ToString(), out int itemId))
                    {
                        World.DropStack.Remove(itemId);
                    }

                    if (data["items"] is JObject itemsObj)
                    {
                        foreach (var prop in itemsObj.Properties())
                        {
                            if (int.TryParse(prop.Name, out int propId))
                                World.DropStack.Remove(propId);
                        }
                    }

                    if (data["sName"] != null)
                    {
                        World.DropStack.Remove(data["sName"].ToString());
                    }

                    Player.Inventory?.InvalidateCache();
                }
            }
            catch (Exception ex)
            {
                LogForm.Instance.devDebug($"[HandleGetDrop Error] {ex.Message}");
            }
        }
    }
}