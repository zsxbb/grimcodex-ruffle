using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Skua.Core.Interfaces;
using Skua.Core.Models.Servers;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptServersImpl(ScriptInterfaceImpl bot) : IScriptServers, INotifyPropertyChanged
	{
		public string LastIP { get; set; } = string.Empty;

		public string LastName { get; set; } = string.Empty;

		public List<Server> ServerList { get; } = new List<Server>();

		public List<Server> CachedServers { get; } = new List<Server>();

		public bool IsConnected => bot.Player.LoggedIn;

		public event PropertyChangedEventHandler? PropertyChanged;

		public void SetLoginInfo(string username, string password)
		{
		}

		public ValueTask<List<Server>> GetServers(bool forceUpdate = false)
		{
			return ValueTask.FromResult(ServerList);
		}

		public bool Connect(string serverName)
		{
			return false;
		}

		public bool ConnectIP(string serverIp)
		{
			return false;
		}

		public bool ConnectIP(string serverIp, int port)
		{
			return false;
		}

		public void Login(string username, string password)
		{
		}

		public void Login()
		{
		}

		public void Logout()
		{
			bot.PlayerImpl.Logout();
		}

		public bool Reconnect(string serverName, int loginDelay = 2000)
		{
			return false;
		}

		public bool Reconnect(Server server, int loginDelay = 2000)
		{
			return false;
		}

		public bool Relogin(Server server = null)
		{
			return false;
		}

		public bool Relogin(string serverName)
		{
			return false;
		}

		public bool ReloginIP(string ip)
		{
			return false;
		}

		public bool EnsureRelogin(string serverName)
		{
			return false;
		}

		public Task<bool> EnsureRelogin(CancellationToken token)
		{
			return Task.FromResult(result: false);
		}

		public Task<bool> EnsureRelogin(string serverName, CancellationToken token)
		{
			return Task.FromResult(result: false);
		}
	}
}
