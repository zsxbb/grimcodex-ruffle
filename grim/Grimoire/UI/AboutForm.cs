using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DarkUI.Forms;
using Grimoire.Game;
using Grimoire.Tools;

namespace Grimoire.UI
{
	public partial class AboutForm : GrimDarkForm
	{
		private const string CodexReleasesUrl = "https://github.com/zsxbb/grimcodex-ruffle/releases";
		private const string GrimoireGithubUrl = "https://github.com/gitgudneo/Grimoire";
		private const string RuffleGithubUrl = "https://github.com/ruffle-rs/ruffle";
		private Image _tintedGithubIcon;
		private int _lastTintArgb;
		private bool _hasTintedIcon;

		public AboutForm()
		{
			InitializeComponent();
			this.appName.Text = $"GrimCodex Ruffle v{CodexBankManager.CURRENT_APP_VERSION}";
			this.lblVersion.Text = $"v{CodexBankManager.CURRENT_APP_VERSION} ({Program.ReleaseDate})";
			ApplyVisibleGithubIcons();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (Visible)
				ApplyVisibleGithubIcons();
		}

		private void ApplyVisibleGithubIcons()
		{
			try
			{
				Color tint = UISkinManager.TextColor;
				int argb = tint.ToArgb();
				if (_hasTintedIcon && _tintedGithubIcon != null && _lastTintArgb == argb)
					return;

				_tintedGithubIcon?.Dispose();
				_tintedGithubIcon = TintIcon(global::Properties.Resources.GitHub, tint);
				_lastTintArgb = argb;
				_hasTintedIcon = _tintedGithubIcon != null;
				if (_tintedGithubIcon != null)
				{
					pbCodexGithub.Image = _tintedGithubIcon;
					pbGrimoireGithub.Image = _tintedGithubIcon;
					pbRuffleGithub.Image = _tintedGithubIcon;
					pbsatanGithub.Image = _tintedGithubIcon;
					pbCatGithub.Image = _tintedGithubIcon;
				}
			}
			catch { }
		}

		private static Bitmap TintIcon(Image source, Color color)
		{
			if (source == null) return null;
			var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
			using (var g = Graphics.FromImage(bmp))
			using (var ia = new ImageAttributes())
			{
				float r = color.R / 255f;
				float gr = color.G / 255f;
				float b = color.B / 255f;
				var cm = new ColorMatrix(new float[][]
				{
					new float[] { 0, 0, 0, 0, 0 },
					new float[] { 0, 0, 0, 0, 0 },
					new float[] { 0, 0, 0, 0, 0 },
					new float[] { 0, 0, 0, 1, 0 },
					new float[] { r, gr, b, 0, 1 }
				});
				ia.SetColorMatrix(cm);
				g.DrawImage(source, new Rectangle(0, 0, bmp.Width, bmp.Height),
					0, 0, source.Width, source.Height, GraphicsUnit.Pixel, ia);
			}
			return bmp;
		}

		private void AboutForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
			{
				e.Cancel = true;
				Hide();
			}
		}

		private void pbFrozttGithub_Click(object sender, EventArgs e)
		{
			Process.Start("https://github.com/Froztt13/Grimlite-Li");
		}

		private void pbVicinity4519Github_Click(object sender, EventArgs e)
		{
			Process.Start("https://github.com/Vicinity4519/Grimlite-Li");
		}

        private void pictureBox1_Click(object sender, EventArgs e)
        {
        }

        private void pbBuyCoffee_Click(object sender, EventArgs e)
		{
			Process.Start("https://sociabuzz.com/sxbb/tribe");
		}

		private void lblBuyCoffee_Click(object sender, EventArgs e)
		{
			Process.Start("https://sociabuzz.com/sxbb/tribe");
		}

		private void pbCodexGithub_Click(object sender, EventArgs e)
		{
			Process.Start(CodexReleasesUrl);
		}

		private void lblCodexGithub_Click(object sender, EventArgs e)
		{
			Process.Start(CodexReleasesUrl);
		}

		private void pbGrimoireGithub_Click(object sender, EventArgs e)
		{
			Process.Start(GrimoireGithubUrl);
		}

		private void lblGrimoireGithub_Click(object sender, EventArgs e)
		{
			Process.Start(GrimoireGithubUrl);
		}

		private void pbRuffleGithub_Click(object sender, EventArgs e)
		{
			Process.Start(RuffleGithubUrl);
		}

		private void lblRuffleGithub_Click(object sender, EventArgs e)
		{
			Process.Start(RuffleGithubUrl);
		}

		private void pbCatGithub_Click(object sender, EventArgs e)
		{
			Process.Start("https://github.com/0zl");
		}

		private void pbsatanGithub_Click(object sender, EventArgs e)
		{
			Process.Start("https://github.com/wispie");
		}

		private void pbZee_Click(object sender, EventArgs e)
		{
			Process.Start("https://ko-fi.com/zeesnuts");
		}

		private void lblZee_Click(object sender, EventArgs e)
		{
			Process.Start("https://ko-fi.com/zeesnuts");
		}

		private void AboutForm_Load(object sender, EventArgs e)
		{
			bool latest = false;
			//int version = version whatever  
			if (latest)
			{
				//lblUpdate = $"Grimlite is up to date ({version})"
			}
			else
			{
				//int latestVersion = latest version or whatever
				//bool latestStatus
				//lblUpdate = $"Latest {latestVersion}, status: {latestStatus ? "Released" : "Unreleased"}"
				
				// I'll handle the Released or Unreleased with color (green = released, red = unreleased)
			}

		}

		private void btnLoadSWF_Click(object sender, EventArgs e) =>
		    _ = Grimoire.UI.UiTasks.Observe(btnLoadSWF_ClickAsync(sender, e), nameof(btnLoadSWF_Click));

		private async System.Threading.Tasks.Task btnLoadSWF_ClickAsync(object sender, EventArgs e)
		{
			bool fileExist = File.Exists(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), tbGameSWF.Text));
			if (!fileExist)
			{
				lblSwfInfo.Text = "File not found.";
				return;
			}

			btnLoadSWF.Enabled = false;
			BotManager.Instance.chkEnable.Checked = false;
			if (Player.IsLoggedIn) Player.Logout();
			Root.Instance.InitFlashMovie(tbGameSWF.Text);
			Root.Instance.LoadCharSelect();
			await Task.Delay(2000);
			btnLoadSWF.Enabled = true;
			lblSwfInfo.Text = "";
		}

		//required to checking version in some existing plugins
		public string getVersion()
		{
			return $"Version 2.3 ({Program.ReleaseDate.Replace("-", "")})";
		}

        
    }
}
