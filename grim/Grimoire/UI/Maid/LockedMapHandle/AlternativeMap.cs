using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MaidRemake.LockedMapHandle
{
	public static class AlternativeMap
	{
		private static readonly object _lock = new object();
		private static List<string> mapList = new List<string>();

		private static int currIndex = 0;

		private static List<string> ReadMapsFromForm()
		{
			var form = LockedMapForm.Instance;
			if (form == null || form.IsDisposed)
				return new List<string>();
			if (form.InvokeRequired && form.IsHandleCreated)
			{
				try { return (List<string>)form.Invoke(new Func<List<string>>(() => form.getAlternativeMap)); }
				catch { return new List<string>(); }
			}
			return form.getAlternativeMap;
		}

		public static void Init()
		{
			var fresh = ReadMapsFromForm();
			lock (_lock)
			{
				mapList = fresh;
				currIndex = 0;
			}
		}

		public static int Count()
		{
			var fresh = ReadMapsFromForm();
			lock (_lock)
			{
				mapList = fresh;
				return mapList.Count;
			}
		}

		public static string GetNext()
		{
			lock (_lock)
			{
				if (mapList.Count == 0)
				{
					mapList = ReadMapsFromForm();
					currIndex = 0;
				}
				if (mapList.Count > 0)
				{
					if (currIndex >= mapList.Count)
						currIndex = 0;
					currIndex++;
					return mapList[currIndex - 1];
				}
				return null;
			}
		}
	}
}
