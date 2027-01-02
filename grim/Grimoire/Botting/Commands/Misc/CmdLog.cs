using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Networking;
using Grimoire.Tools;
using Grimoire.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc
{
    public class CmdLog : IBotCommand
    {
        private static readonly Regex ItemPattern = new Regex("{ITEM:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex ItemMaxPattern = new Regex("{ITEM MAX:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex RepXpPattern = new Regex("{REP XP:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex RepCurrentPattern = new Regex("{REP CURRENT:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex RepRemainingPattern = new Regex("{REP REMAINING:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex RepRequiredPattern = new Regex("{REP REQUIRED:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex RepRankPattern = new Regex("{REP RANK:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex RepTotalPattern = new Regex("{REP TOTAL:\\s*(.*?)}", RegexOptions.IgnoreCase);
        private static readonly Regex IntValuePattern = new Regex("{INT VALUE:\\s*(.*?)}", RegexOptions.IgnoreCase);

        public string Text
        {
            get;
            set;
        }

        public bool Debug
        {
            get;
            set;
        } = false;

        public bool ModMessage
        {
            get;
            set;
        } = false;

        private bool Clear
        {
            get;
            set;
        } = false;

        public Task Execute(IBotEngine instance)
        {
            string filteredText = Text ?? string.Empty;
            if (filteredText.Contains("{USERNAME}")) filteredText = filteredText.Replace("{USERNAME}", Player.Username);
            if (filteredText.Contains("{MAP}")) filteredText = filteredText.Replace("{MAP}", Player.Map);
            if (filteredText.Contains("{ROOM_ID}")) filteredText = filteredText.Replace("{ROOM_ID}", World.RoomId.ToString());
            if (filteredText.Contains("{ROOM_NUM}")) filteredText = filteredText.Replace("{ROOM_NUM}", World.RoomNumber.ToString());
            if (filteredText.Contains("{GOLD}")) filteredText = filteredText.Replace("{GOLD}", Player.Gold.ToString());
            if (filteredText.Contains("{LEVEL}")) filteredText = filteredText.Replace("{LEVEL}", Player.Level.ToString());
            if (filteredText.Contains("{CELL}")) filteredText = filteredText.Replace("{CELL}", Player.Cell);
            if (filteredText.Contains("{PAD}")) filteredText = filteredText.Replace("{PAD}", Player.Pad);
            if (filteredText.Contains("{HEALTH}")) filteredText = filteredText.Replace("{HEALTH}", Player.Health.ToString());
            if (filteredText.Contains("{MANA}")) filteredText = filteredText.Replace("{MANA}", Player.Mana.ToString());
            filteredText = filteredText.Replace("{TIME}", $"{DateTime.Now:HH:mm:ss}");
            filteredText = filteredText.Replace("{TIME: 12}", $"{DateTime.Now:hh:mm:ss tt}");
            filteredText = filteredText.Replace("{TIME: 24}", $"{DateTime.Now:HH:mm:ss}");

            filteredText = ItemPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Inventory.Items.Find((InventoryItem x) => x.Name == m.Groups[1].Value) ?? new InventoryItem()).Quantity}");

            filteredText = ItemMaxPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Inventory.Items.Find((InventoryItem x) => x.Name == m.Groups[1].Value) ?? new InventoryItem()).MaxStack}");

            filteredText = RepXpPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).Rep}/" +
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).RequiredRep}");

            filteredText = RepCurrentPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).Rep}");

            filteredText = RepRemainingPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).RemainingRep}");

            filteredText = RepRequiredPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).RequiredRep}");

            filteredText = RepRankPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).Rank}");

            filteredText = RepTotalPattern.Replace(filteredText, (Match m) =>
                $"{(Player.Factions.Find((Faction x) => x.Name == m.Groups[1].Value) ?? new Faction()).TotalRep}");

            filteredText = IntValuePattern.Replace(filteredText, (Match m) =>
                $"{Configuration.Tempvalues[m.Groups[1].Value]}");

            string[] parts = filteredText.Split('\\');
            string cleanMsg = parts[0];
            List<string> colors = parts.Skip(1).ToList();
            int colorIndex = 0;

            filteredText = Regex.Replace(cleanMsg, @">(.*?)<", match =>
            {
                string raw = match.Groups[1].Value;

                string color = colorIndex < colors.Count
                    ? colors[colorIndex++]
                    : "FFFFFF"; 

                color = color.TrimStart('#');

                return $"<font color='#{color}'>{raw}</font>";
            });

            cleanMsg = cleanMsg.Replace(">", "").Replace("<", "");

            if (Clear)
                LogForm.Instance.ClearDebug();
            else if (Debug)
                LogForm.Instance.AppendDebug(cleanMsg, doAnyway: true);
            else
                LogForm.Instance.AppendScript(cleanMsg);

            if (ModMessage)
            {
                //Flash.CallGameFunction2("chatF.pushMsg", $"moderator,{text},SERVER,,,0");
                Flash.CallGameFunction2("chatF.pushMsg", new string[] { "server", filteredText, "SERVER", "", "", "0" });
                //await Proxy.Instance.SendToClient($"%xt%moderator%-1%{text}%");
            }
            return Task.CompletedTask;
        }

        public override string ToString()
        {
            string typetxt = Debug ? "Debug" : "Script";
            string action = Text.Contains("{CLEAR}") ? "Clear" : "Log";
            return $"{action} {typetxt}: {Text}";
            //return Clear ? $"Clear {typetxt}" : $"Log {typetxt}: {Text}";
        }
    }
}
