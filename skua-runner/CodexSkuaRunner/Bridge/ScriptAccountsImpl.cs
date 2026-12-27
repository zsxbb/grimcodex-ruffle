using System.Collections.Generic;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptAccountsImpl : IScriptAccounts
	{
		public List<string> GetTags()
		{
			return new List<string>();
		}

		public List<string> GetTags(string username)
		{
			return new List<string>();
		}

		public bool HasTag(string tag)
		{
			return false;
		}

		public bool HasTag(string username, string tag)
		{
			return false;
		}

		public bool AddTag(string tag)
		{
			return false;
		}

		public bool AddTag(string username, string tag)
		{
			return false;
		}

		public bool RemoveTag(string tag)
		{
			return false;
		}

		public bool RemoveTag(string username, string tag)
		{
			return false;
		}

		public void AddTags(params string[] tags)
		{
		}

		public bool AddTags(string username, params string[] tags)
		{
			return false;
		}

		public void RemoveTags(params string[] tags)
		{
		}

		public bool RemoveTags(string username, params string[] tags)
		{
			return false;
		}

		public void SetTags(params string[] tags)
		{
		}

		public bool SetTags(string username, params string[] tags)
		{
			return false;
		}

		public void ClearTags()
		{
		}

		public bool ClearTags(string username)
		{
			return false;
		}

		public List<ManagedAccount> GetAllAccounts()
		{
			return new List<ManagedAccount>();
		}
	}
}
