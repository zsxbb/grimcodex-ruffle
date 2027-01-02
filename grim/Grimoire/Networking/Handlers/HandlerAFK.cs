using Grimoire.Botting;
using Grimoire.Game;
using Grimoire.UI;
using System;

namespace Grimoire.Networking.Handlers
{
    public class HandlerAFK : IXtMessageHandler
    {
        public string[] HandledCommands
        {
            get;
        } = new string[1]
        {
            "uotls"
        };

        public void Handle(XtMessage message)
        {
            //% xt % uotls % -1 % jeazt % afk:true %
            var args = message.Arguments;
            if (args == null || args.Length < 6 || args[5] != "afk:true" || args[4] != Player.Username)
                return;

            if (OptionsManager.AFK && Root.Instance.chkStartBot.Checked)
            {
                Player.Logout();
                LogForm.Instance.AppendDebug($"[{DateTime.Now:HH:mm:ss}] Logout on AFK.");
            }
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkRestartAFK.Checked && bm.chkEnable.Checked)
            {
                Player.MoveToCell(Player.Cell, Player.Pad);
                bm.ActiveBotEngine.Index = 0;
            }
        }
    }
}