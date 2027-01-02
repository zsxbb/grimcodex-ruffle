using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Grimoire.Game;
using Grimoire.Networking.Handlers;
using Grimoire.Tools;

namespace Grimoire.Networking
{
	public class Proxy
	{
		public delegate void Receive(Message message);

		public static Proxy Instance { get; } = new Proxy();

		public event Receive ReceivedFromClient;

        // Only subscription changes allocate. A callback may unsubscribe while we dispatch.
        private Receive _receivedFromServer;
        private volatile Delegate[] _serverSubscribers = Array.Empty<Delegate>();
        public event Receive ReceivedFromServer
        {
            add
            {
                lock (_handlersLock)
                {
                    _receivedFromServer += value;
                    _serverSubscribers = _receivedFromServer?.GetInvocationList() ?? Array.Empty<Delegate>();
                }
            }
            remove
            {
                lock (_handlersLock)
                {
                    _receivedFromServer -= value;
                    _serverSubscribers = _receivedFromServer?.GetInvocationList() ?? Array.Empty<Delegate>();
                }
            }
        }

		public int ListenerPort { get; set; }
		public string ServerAddress { get; private set; } = "";
		public int ServerPort { get; private set; } = 0;

		private static readonly CancellationTokenSource AppClosingToken = new CancellationTokenSource();

		private IXtMessageHandler[] _xtSnapshot;

		private IJsonMessageHandler[] _jsonSnapshot;

		private IXmlMessageHandler[] _xmlSnapshot;

		private Proxy()
		{
			this.ReceivedFromServer += this.ProcessMessage;
			this.ReceivedFromClient += this.ProcessMessage;
		}

		private readonly object _handlersLock = new object();

		public void RegisterHandler(IJsonMessageHandler handler)
		{
			if (handler == null) return;
			lock (_handlersLock)
			{
				if (!this._handlersJson.Contains(handler))
				{
					this._handlersJson.Add(handler);
					_jsonSnapshot = null;
				}
			}
		}

		public bool IsHandlerRegistered(IJsonMessageHandler handler)
		{
			lock (_handlersLock)
			{
				return _handlersJson.Contains(handler);
			}
		}

		public void RegisterHandler(IXmlMessageHandler handler)
		{
			if (handler == null) return;
			lock (_handlersLock)
			{
				if (!this._handlersXml.Contains(handler))
				{
					this._handlersXml.Add(handler);
					_xmlSnapshot = null;
				}
			}
		}

		public void RegisterHandler(IXtMessageHandler handler)
		{
			if (handler == null) return;
			lock (_handlersLock)
			{
				if (!this._handlersXt.Contains(handler))
				{
					this._handlersXt.Add(handler);
					_xtSnapshot = null;
				}
			}
		}

		public void UnregisterHandler(IJsonMessageHandler handler)
		{
			lock (_handlersLock)
			{
				if (this._handlersJson.Remove(handler)) _jsonSnapshot = null;
			}
		}

		public void UnregisterHandler(IXmlMessageHandler handler)
		{
			lock (_handlersLock)
			{
				if (this._handlersXml.Remove(handler)) _xmlSnapshot = null;
			}
		}

		public void UnregisterHandler(IXtMessageHandler handler)
		{
			lock (_handlersLock)
			{
				if (this._handlersXt.Remove(handler)) _xtSnapshot = null;
			}
		}

		public void Start()
		{
			this._listener = new TcpListener(IPAddress.Loopback, this.ListenerPort);
			this._listener.Start();
			this._listener.BeginAcceptTcpClient(new AsyncCallback(this.OnClientAccept), null);
		}

		public void Stop(bool appClosing)
		{
			if (appClosing)
				AppClosingToken.Cancel();
			this._listener?.Stop();
			GrimoireClient server = this._server;
			if (server != null)
			{
				server.Disconnect();
			}
			GrimoireClient client = this._client;
			if (client == null)
			{
				return;
			}
			client.Disconnect();
		}

		private void OnClientAccept(IAsyncResult result)
		{
			if (AppClosingToken.IsCancellationRequested) return;
			if (this._client != null)
			{
				this._client.Disconnected -= this.OnClientDisconnect;
				this._client.MessageReceived -= this.OnClientMessage;
				this._client.Disconnect();
			}
			if (this._server != null)
			{
				this._server.Disconnected -= this.OnServerDisconnect;
				this._server.MessageReceived -= this.OnServerMessage;
				this._server.Disconnect();
			}
			try
			{
				this._client = new GrimoireClient(this._listener.EndAcceptTcpClient(result));
				string address = Flash.Call<string>("RealAddress", new string[0]);
				int port = int.Parse(Flash.Call<string>("RealPort", new string[0]));
				this.ServerAddress = address;
				this.ServerPort = port;
				this._server = new GrimoireClient(address, port);
				this._client.Disconnected += this.OnClientDisconnect;
				this._server.Disconnected += this.OnServerDisconnect;
				this._client.MessageReceived += this.OnClientMessage;
				this._server.MessageReceived += this.OnServerMessage;
				this._client.Start();
				this._server.Start();
			}
			finally
			{
				this._listener.BeginAcceptTcpClient(new AsyncCallback(this.OnClientAccept), null);
			}
		}

		private void OnClientDisconnect()
		{
			GrimoireClient server = this._server;
			if (server == null)
			{
				return;
			}
			server.Disconnect();
		}

		private void OnServerDisconnect()
		{
			GrimoireClient client = this._client;
			if (client == null)
			{
				return;
			}
			client.Disconnect();
		}

		public void OnClientMessage(string message)
		{
			if (AppClosingToken.IsCancellationRequested) return;
			ReceivedFromClient?.Invoke(this.CreateMessage(message));

			/*Receive receivedFromClient = this.ReceivedFromClient;
			if (receivedFromClient != null)
			{
				receivedFromClient(message2);
			}
			if (message2.Send)
			{
				SendToServer(message2.ToString());
			}*/
		}

		public void OnServerMessage(string message)
		{
			DispatchServerMessage(message);
		}

		public Message DispatchServerMessage(string message)
		{
			if (AppClosingToken.IsCancellationRequested) return null;
			Message parsed = this.CreateMessage(message?.TrimStart());
            foreach (Receive subscriber in _serverSubscribers)
            {
                try { subscriber(parsed); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            }
			return parsed;
		}

		private void ProcessMessage(Message message)
		{
			try
			{
				switch (message)
				{
					case XtMessage xtMessage:
						IXtMessageHandler[] xtSnapshot;
						lock (_handlersLock)
						{
							xtSnapshot = _xtSnapshot ?? (_xtSnapshot = _handlersXt.ToArray());
						}
						foreach (IXtMessageHandler item in xtSnapshot)
						{
							try
							{
								if (item.HandledCommands != null && item.HandledCommands.Contains(xtMessage.Command))
									item.Handle(xtMessage);
							}
							catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
						}
						break;

					case JsonMessage jsonMessage:
						IJsonMessageHandler[] jsonSnapshot;
						lock (_handlersLock)
						{
							jsonSnapshot = _jsonSnapshot ?? (_jsonSnapshot = _handlersJson.ToArray());
						}
						foreach (IJsonMessageHandler item in jsonSnapshot)
						{
							try
							{
								if (item.HandledCommands != null && item.HandledCommands.Contains(jsonMessage.Command))
									item.Handle(jsonMessage);
							}
							catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
						}
						break;

					case XmlMessage xmlMessage:
						IXmlMessageHandler[] xmlSnapshot;
						lock (_handlersLock)
						{
							xmlSnapshot = _xmlSnapshot ?? (_xmlSnapshot = _handlersXml.ToArray());
						}
						foreach (IXmlMessageHandler item in xmlSnapshot)
						{
							try
							{
								if (item.HandledCommands != null && item.HandledCommands.Contains(xmlMessage.Command))
									item.Handle(xmlMessage);
							}
							catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
						}
						break;
				}
			}
			catch
			{

			}
		}

		private Message CreateMessage(string raw)
		{
			if (raw != null && raw.Length > 0)
			{
				char c = raw[0];
				if (c == '%')
				{
					return new XtMessage(raw);
				}
				if (c == '<')
				{
					return new XmlMessage(raw);
				}
				if (c == '{')
				{
					return new JsonMessage(raw);
				}
			}
			return null;
		}

		public Task SendToServer(string data)
		{
			bool json = data.StartsWith("{");
			Flash.SendPacket(data, json ? "Json" : "String");
			return Task.CompletedTask;
		}

		public async Task SendToServer(byte[] data)
		{
			await this._server.WriteTask(data);
		}

		public Task SendToClient(string data)
		{
			bool json = data.StartsWith("{");
			Flash.SendClientPacket(data, json ? "json" : "str");
			return Task.CompletedTask;
		}

		public async Task SendToClient(byte[] data)
		{
			await this._client.WriteTask(data);
		}

		private GrimoireClient _client;

		private GrimoireClient _server;

		private TcpListener _listener;

		private readonly List<IJsonMessageHandler> _handlersJson = new List<IJsonMessageHandler>
		{			
			new HandlerCosmetics(),
			new HandlerDropItem(),
			new HandlerGetDrop(),
			new HandlerGetQuests(),
			new HandlerQuestComplete(),
			new HandlerLoadShop()
		};

		private readonly List<IXtMessageHandler> _handlersXt = new List<IXtMessageHandler>
		{
			new HandlerAFK(),
			new HandlerChat(),
			new HandlerXtJoin(),
			new HandlerWarnings()
		};

		private readonly List<IXmlMessageHandler> _handlersXml = new List<IXmlMessageHandler>();
	}
}
