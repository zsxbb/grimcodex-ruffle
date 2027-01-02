using Grimoire.Game;
using System;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc
{
    public class CmdReturn : IBotCommand
    {
        public Task Execute(IBotEngine instance)
        {
            try
            {
                if (!instance.IsRunning || instance.CurrentConfiguration <= 0) return Task.CompletedTask;
                var scope = instance as Bot.SessionView;
                var history = scope?.History ?? Bot.Configurations;
                var positions = scope?.Positions ?? Bot.OldIndex;
                int i = --instance.CurrentConfiguration;
                Configuration oldConfig = history[i];
                int oldIndex = positions[i];
                if (oldConfig != null && oldConfig.Commands.Count > 0 && oldIndex > -1)
                {
                    instance.Configuration = oldConfig;
                    history.Remove(i);
                    positions.Remove(i);
                    instance.Index = oldIndex;
                    instance.LoadBankItems();
                    instance.LoadAllQuests();
					if (oldConfig?.Quests.Count > 0)
						instance.StartQuestList();
					BotData.BotSkill = null;
                }
            }
            catch //(Exception e)
            {
                //MessageBox.Show(e.ToString());
            }
            return Task.CompletedTask;
        }

        public override string ToString()
        {
            return "Return";
        }
    }
}