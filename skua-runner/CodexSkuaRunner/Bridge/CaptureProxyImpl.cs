using System.Collections.Generic;
using System.ComponentModel;
using System.Net;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class CaptureProxyImpl : ICaptureProxy, INotifyPropertyChanged
	{
		public IPEndPoint? Destination { get; set; }

		public List<IInterceptor> Interceptors { get; } = new List<IInterceptor>();

		public bool Running => false;

		public event PropertyChangedEventHandler? PropertyChanged;

		public void Start()
		{
		}

		public void Stop()
		{
		}
	}
}
