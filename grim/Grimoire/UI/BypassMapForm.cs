using System;
using System.Windows.Forms;
using System.Threading.Tasks;
using DarkUI.Forms;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Tools;
using Grimoire.Networking;

namespace Grimoire.UI
{
    public partial class BypassMapForm : GrimDarkForm
    {
        private static BypassMapForm _instance;
        public static BypassMapForm Instance => (_instance == null || _instance.IsDisposed) ? (_instance = new BypassMapForm()) : _instance;

        public static bool IsActive { get; set; }

        private BypassMapForm()
        {
            InitializeComponent();
            this.TopMost = true;
        }

        private void BypassMapForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        /// <summary>
        /// Applies the client-side storyline/map quest string bypass silently (without a popup).
        /// Returns true if at least one quest slot was patched.
        /// </summary>
        public static bool ApplyBypassSilent()
        {
            if (!Player.IsLoggedIn)
                return false;

            bool applied = false;
            string sekai = "world.myAvatar.objData.";
            for (int i = 1; i <= 7; i++)
            {
                string key = i == 1 ? "strQuests" : $"strQuests{i}";
                string raw = Flash.GetGameObject(sekai + key);
                if (string.IsNullOrEmpty(raw) || raw == "null")
                    continue;
                string ambatu = raw.Replace("\"", "");
                if (ambatu.Length > 0)
                {
                    Flash.SetGameObject(sekai + key, new String('Z', ambatu.Length));
                    applied = true;
                }
            }

            if (applied)
                IsActive = true;
            return applied;
        }

        private void btnBypassAll_Click(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn)
            {
                MessageBox.Show("Please log in first.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ApplyBypassSilent();
            IsActive = true;
            MessageBox.Show(
                "All MAP and STORYLINES have been bypassed.\n* Storylines Unlocked\n* Monsters are now visible\n\nNote: This is client-side only. If you want to restore your account's original progress, please relog.", 
                "Success",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }
    }
}
