using Grimoire.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DarkUI.Forms;
using Grimoire.Game;
using Grimoire.Tools;
using Grimoire.Tools.Maid;

namespace MaidRemake.LockedMapHandle
{
    public partial class LockedMapForm : GrimDarkForm
    {
        public static LockedMapForm Instance { get; } = new LockedMapForm();

        public List<string> getAlternativeMap => getMaps();

        public LockedMapForm()
        {
            InitializeComponent();
        }

        private void Main_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        private List<string> getMaps()
        {
            string raw = tbLockedMapAlternative.Text ?? string.Empty;
            string[] rawLines = raw.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
            Regex rgx = new Regex("[^a-zA-Z0-9\\-\\;]");
            Random rng = new Random();

            List<string> maps = new List<string>();
            foreach (string rawLine in rawLines)
            {
                string trimmed = rawLine.Trim();
                if (trimmed.StartsWith("/join ", StringComparison.OrdinalIgnoreCase))
                    trimmed = trimmed.Substring(6).Trim();
                else if (trimmed.StartsWith("join ", StringComparison.OrdinalIgnoreCase))
                    trimmed = trimmed.Substring(5).Trim();

                string line = rgx.Replace(trimmed, string.Empty);
                if (string.IsNullOrEmpty(line))
                    continue;

                string mapName;
                string cellName = "Enter";
                string padName = "Spawn";

                string[] mapInfo = line.Split(';');
                if (string.IsNullOrEmpty(mapInfo[0]))
                    continue;

                if (mapInfo[0].Contains('-'))
                {
                    string[] tempMap = mapInfo[0].Split('-');
                    if (tempMap.Length > 1)
                    {
                        if (tempMap[1].IndexOf("e", StringComparison.OrdinalIgnoreCase) >= 0)
                            tempMap[1] = rng.Next(9999, 99999).ToString();
                        else if (tempMap[1] == "0" || tempMap[1] == string.Empty)
                            tempMap[1] = "1";
                        mapName = $"{tempMap[0]}-{tempMap[1]}";
                    }
                    else
                    {
                        mapName = tempMap[0];
                    }
                }
                else
                {
                    mapName = mapInfo[0];
                }
                if (mapInfo.Length > 1 && !string.IsNullOrEmpty(mapInfo[1]))
                    cellName = mapInfo[1];
                if (mapInfo.Length > 2 && !string.IsNullOrEmpty(mapInfo[2]))
                    padName = mapInfo[2];
                maps.Add($"{mapName};{cellName};{padName}");
            }
            return maps;
        }

        private void tbLockedMapAlternative_TextChanged(object sender, EventArgs e)
        {
            lbCounter.Text = "Number of map(s): " + getMaps().Count.ToString();
        }

        private void lblCheck_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (getMaps().Count <= 0)
                return;

            List<string> maps = getMaps();
            string formattedMap = 
                "Unspecified cell/pad will set to Spawn/Enter,\r\n" +
                "The empty line & space will be ignored, etc.\r\n" +
                "(It will goto target when you're in the same map)\r\n\r\n";
            int counter = 1;
            foreach(string map in maps)
            {
                string[] mapInfo = map.Split(';');
                formattedMap += $"({counter}) map:{mapInfo[0]}, cell:{mapInfo[1]}, pad:{mapInfo[2]}\r\n";
                counter++;
            }
            MessageBoxEx.Show(this, formattedMap, "Parsing Result");
        }

        private void lblClear_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            tbLockedMapAlternative.Text = String.Empty;
		}

		private void btnGrabMap_Click(object sender, EventArgs e)
		{
			if (Player.IsLoggedIn && !World.IsMapLoading)
			{
				string getMapInfo = $"{Player.Map}-{Flash.Call<int>("RoomNumber", new string[0])}";
				tbGrabMapResult.Text = $"{getMapInfo};{Player.Cell};{Player.Pad}";
			}
			else
			{
				tbGrabMapResult.Text = String.Empty;
			}
		}

		private void btnAddToList_Click(object sender, EventArgs e)
		{
			if (tbGrabMapResult.Text != String.Empty)
			{
				tbLockedMapAlternative.Text += tbLockedMapAlternative.Text == String.Empty ? String.Empty : "\r\n";
				tbLockedMapAlternative.Text += tbGrabMapResult.Text;
			}
		}
	}
}
