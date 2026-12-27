using System;
using System.Collections.Generic;
using Skua.Core.Interfaces;
using Skua.Core.Models;

namespace CodexSkuaRunner.Runtime
{
	public sealed class StubThemeService : IThemeService
	{
		public List<object> Presets { get; } = new List<object>();

		public List<object> UserThemes { get; } = new List<object>();

		public IEnumerable<object> ColorSelectionValues { get; } = Array.Empty<object>();

		public object ColorSelectionValue { get; set; } = new object();

		public IEnumerable<object> ContrastValues { get; } = Array.Empty<object>();

		public object ContrastValue { get; set; } = new object();

		public float DesiredContrastRatio { get; set; } = 4.5f;

		public bool IsColorAdjusted { get; set; }

		public bool IsDarkTheme { get; set; } = true;

		public object? SelectedColor { get; set; }

		public ColorScheme ActiveScheme { get; set; }

		public event ThemeChangedEventHandler? ThemeChanged;

		public event SchemeChangedEventHandler? SchemeChanged;

		public void ApplyBaseTheme(bool isDark)
		{
			IsDarkTheme = isDark;
		}

		public void ChangeCustomColor(object? obj)
		{
			SelectedColor = obj;
		}

		public void ChangeScheme(ColorScheme scheme)
		{
			ActiveScheme = scheme;
		}

		public void SaveTheme(string name)
		{
		}

		public void SetCurrentTheme(object? theme)
		{
		}

		public void RemoveTheme(object? theme)
		{
		}
	}
}
