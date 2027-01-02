using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Tools;
using Grimoire.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Grimoire.Botting.Commands.Combat
{
    public class CmdKill : IBotCommand
    {
        public string Monster { get; set; }
        public string KillPriority { get; set; } = "";
        public bool AntiCounter { get; set; } = false;

        private volatile bool onPause = false;

        public async Task Execute(IBotEngine instance) => await Execute(instance, CancellationToken.None);
        public async Task Execute(IBotEngine instance, CancellationToken token)
        {
            BotData.BotState = BotData.State.Combat;

            onPause = false;

            if (instance.Configuration.SkipAttack)
            {
                if (Player.HasTarget) Player.CancelTarget();
                return;
            }

            string Monster = instance.IsVar(this.Monster) ? Configuration.Tempvariable[instance.GetVar(this.Monster)] : this.Monster;

            // Wait briefly for respawn using a responsive 100 ms poll (up to 3 s max).
            await instance.WaitUntil(() => token.IsCancellationRequested || World.IsMonsterAvailable(Monster), timeout: 30, interval: 100);

            if (token.IsCancellationRequested || !instance.IsRunning || !Player.IsAlive || !Player.IsLoggedIn)
                return;

            if (instance.Configuration.WaitForAllSkills)
                await DelayCancelable(Player.AllSkillsAvailable, token);

            if (token.IsCancellationRequested || !instance.IsRunning || !Player.IsAlive || !Player.IsLoggedIn)
                return;

            bool disableAnims = OptionsManager.DisableAnimations;
            bool watch = AntiCounter;
            try
            {
                if (watch)
                {
                    OptionsManager.DisableAnimations = false;
                    Grimoire.Networking.Proxy.Instance.ReceivedFromServer += AntiCounterHandler;
                }
                Player.AttackMonster(Monster);
                _token = token;
                if (instance.Configuration.Skills.Count > 0)
                    await UseSkillsSet(instance);
                if (!token.IsCancellationRequested)
                    await instance.WaitUntil(() => token.IsCancellationRequested || (!Player.HasTarget && !onPause), timeout: 400, interval: 100);
                if (Player.HasTarget) Player.CancelTarget();
            }
            finally
            {
                if (watch)
                {
                    Grimoire.Networking.Proxy.Instance.ReceivedFromServer -= AntiCounterHandler;
                    OptionsManager.DisableAnimations = disableAnims;
                    onPause = false;
                }
            }
        }

        private CancellationToken _token;

        private static int Index = 0;

        private static string _lastBotSkill;
        private static async Task DelayCancelable(int milliseconds, CancellationToken token)
        {
            if (milliseconds <= 0 || token.IsCancellationRequested)
                return;
            try
            {
                await Task.Delay(milliseconds, token);
            }
            catch (OperationCanceledException) { }
        }

        private string[] ParseKillPriorities()
        {
            if (string.IsNullOrWhiteSpace(KillPriority))
                return Array.Empty<string>();
            string[] raw = KillPriority.Split(',');
            var list = new List<string>(raw.Length);
            foreach (string entry in raw)
            {
                string trimmed = entry.Trim();
                if (trimmed.Length > 0)
                    list.Add(trimmed);
            }
            return list.Count > 0 ? list.ToArray() : Array.Empty<string>();
        }

        private async Task UseSkillsSet(IBotEngine instance)
        {
            int ClassIndex = 0;
            bool flag = BotData.SkillSet != null && BotData.SkillSet.ContainsKey("[" + BotData.BotSkill + "]");
            if (flag)
                ClassIndex = BotData.SkillSet["[" + BotData.BotSkill + "]"] + 1;

            //skill order here won't get reset unless preset changed
            int Count = instance.Configuration.Skills.Count - 1;
            if (Index > Count)
            {
                Index = ClassIndex;
                //LogForm.Instance.AppendDebug($"Index is higher than CurrentSkillcount, Sets index as {Index}");
            }
            if (_lastBotSkill != BotData.BotSkill)
            {// Reset index only when skillset changed
                if (ClassIndex != 0)
                {
                    Index = ClassIndex;
                }
                _lastBotSkill = BotData.BotSkill;
                //LogForm.Instance.AppendDebug($"Skillset Used  : {BotData.BotSkill}");
            }

            string monsterLower = this.Monster?.ToLowerInvariant() ?? string.Empty;
            string[] priorities = ParseKillPriorities();

            // AS3 Player.HasTarget already checks target != null && dataLeaf.intHP > 0.
            while (!_token.IsCancellationRequested && !onPause && Player.IsLoggedIn && Player.HasTarget)
            {
                switch (monsterLower)
                {
                    case "escherion":
                        if (World.IsMonsterAvailable("Staff of Inversion"))
                            Player.AttackMonster("Staff of Inversion");
                        break;
                    case "commander gallaeon":
                        if (World.IsMonsterAvailable("hydra crew"))
                            Player.AttackMonster("hydra crew");
                        break;
                    case "vath":
                        if (World.IsMonsterAvailable("Stalagbite"))
                            Player.AttackMonster("Stalagbite");
                        break;
                    case "ultra avatar tyndarius":
                        if (World.IsMonsterAvailable("Ultra Fire Orb"))
                            Player.AttackMonster("Ultra Fire Orb");
                        break;
                }

                for (int pi = 0; pi < priorities.Length; pi++)
                {
                    string p = priorities[pi];
                    if (World.IsMonsterAvailable(p))
                    {
                        Player.AttackMonster(p);
                        break;
                    }
                }

                //Moved to ensure not causing crazy atk spam
                await DelayCancelable(instance.Configuration.SkillDelay, _token);
                if (_token.IsCancellationRequested || onPause)
                    return;

                Skill s = instance.Configuration.Skills[Index];
                if (s.Type == Skill.SkillType.Label)
                {
                    //Reset back when meet with another SkillLabel
                    Index = ClassIndex;
                    continue;
                }

                if (!Player.IsAlive)
                    return;

                if (!s.hasaura() && !s.waitCd)
                {
                    Index = (Index < Count) ? Index + 1 : ClassIndex;
                    continue;
                }

                if (instance.Configuration.WaitForSkill || s.waitCd)
                {
                    BotManager.Instance.OnSkillIndexChanged(Index);
                    await DelayCancelable(Player.SkillAvailable(s.Index), _token);
                    if (_token.IsCancellationRequested || onPause || !Player.IsAlive)
                        return;
                }

                s.ExecuteSkill();

                if (s.waitCd && !s.hasaura())
                    await DelayCancelable(200, _token);

                // if (_token.IsCancellationRequested || onPause || !Player.HasTarget)
                // return;

                //Reset back when reaching end of skill list index
                Index = (Index < Count) ? Index + 1 : ClassIndex;
            }
        }

        private void AntiCounterHandler(Grimoire.Networking.Message message)
        {
            if (!(message is Grimoire.Networking.JsonMessage packet) || packet.Command != "ct" ||
                !(packet.DataObject is JObject data)) return;
            try
            {
                if (data["anims"] is JArray anims)
                {
                    foreach (var anim in anims)
                    {
                        if (!(anim is JObject entry) || (entry["msg"]?.ToString()
                            .IndexOf("prepares a counter attack", StringComparison.OrdinalIgnoreCase) ?? -1) < 0) continue;
                        Player.CancelAutoAttack();
                        Player.CancelTarget();
                        onPause = true;
                        break;
                    }
                }
                if (data["a"] is JArray actions)
                    foreach (var action in actions)
                        if (action is JObject item && item["cmd"]?.ToString() == "aura--"
                            && item["aura"] is JObject aura && aura["nam"]?.ToString() == "Counter Attack")
                            onPause = false;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

        public override string ToString()
        {
            return $"Kill {Monster}";
        }
    }
}
