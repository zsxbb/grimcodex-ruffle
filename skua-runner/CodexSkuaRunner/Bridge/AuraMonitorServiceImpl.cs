using System;
using Skua.Core.Interfaces.Services;
using Skua.Core.Models.Auras;

namespace CodexSkuaRunner.Bridge
{
	public sealed class AuraMonitorServiceImpl : IAuraMonitorService, IDisposable
	{
		public bool IsMonitoring { get; private set; }

		public int SubscriberCount => 0;

		public event Action<string, DateTimeOffset, float, float, SubjectType>? AuraActivated;

		public event Action<string, SubjectType>? AuraDeactivated;

		public event Action<string, float, float, SubjectType>? AuraStackChanged;

		public void EnsureMonitoring(int pollIntervalMs = 100)
		{
			IsMonitoring = true;
		}

		public void StartMonitoring(int pollIntervalMs = 100)
		{
			IsMonitoring = true;
		}

		public void StopMonitoring()
		{
			IsMonitoring = false;
		}

		public void Dispose()
		{
			StopMonitoring();
		}
	}
}
