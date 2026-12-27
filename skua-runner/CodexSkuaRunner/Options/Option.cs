using System;
using Skua.Core.Interfaces;

namespace Skua.Core.Options
{
	public class Option<T> : IOption
	{
		public string Category { get; set; } = "Options";

		public string Name { get; }

		public string DisplayName { get; }

		public string Description { get; }

		public object? DefaultValue { get; }

		public bool Transient { get; }

		public Type Type => typeof(T);

		public Option(string name, string displayName, string description, T? defaultValue = default(T?), bool transient = false)
		{
			Name = name;
			DisplayName = displayName;
			Description = description;
			DefaultValue = defaultValue;
			Transient = transient;
		}
	}
}
