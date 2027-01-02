using Grimoire.Game;
using Grimoire.Networking;
using Grimoire.Tools;
using Grimoire.Utils;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Combat
{
	public class CmdFollow : IBotCommand
	{
		public string PlayerName { get; set; }

		private string _playerName;

		public string KillPriority { get; set; } = "";

		public int MaxGotoTry { get; set; } = 5;

		public bool WaitForever { get; set; } = false;
		public bool AntiCounter { get; set; } = false;

		public async Task Execute(IBotEngine instance)
		{

			_playerName = (instance.IsVar(this.PlayerName) ? Configuration.Tempvariable[instance.GetVar(this.PlayerName)] : this.PlayerName).ToLower();
			int gotoDelay = 2000;
			int gotoTry = 0;
			int maxTry = MaxGotoTry == 0 ? 999 : MaxGotoTry;
			bool following = true;

            Proxy.Instance.ReceivedFromServer += FollowHandler;
            try
            {
				while (instance.IsRunning && Player.IsLoggedIn && (following && !WaitForever))
				{
					if (!Player.IsAlive)
					{
						await Task.Delay(1000);
						continue;
					}

					List<string> mapPlayers = World.PlayersInMap;


					if (mapPlayers == null || !mapPlayers.Exists(s => string.Equals(s, _playerName, StringComparison.OrdinalIgnoreCase)))
					{
						Player.MoveToCell("Blank");
						await instance.WaitUntil(() => Player.State.InCombat != Player.CurrentState);
						await Task.Delay(gotoDelay);
						Player.GoToPlayer(_playerName);

						gotoTry++;
						following = gotoTry < maxTry;

						if (WaitForever && !following)
						{
							gotoDelay = 10000;
						}
						else
						{
							gotoDelay = 2000;
						}
					}
					else
					{
						gotoTry = 0;

						Player.SetSpawnPoint();
						CmdKill kill = new CmdKill
						{
							Monster = "*",
							KillPriority = KillPriority,
							AntiCounter = AntiCounter
						};

						await kill.Execute(instance);
					}

					await Task.Delay(500);
				}
            }
            finally { Proxy.Instance.ReceivedFromServer -= FollowHandler; }
        }

        private void FollowHandler(Message message)
        {
            if (message == null) return;
            try
            {
                if (message is XtMessage xt && xt.Command == "uotls" && xt.Arguments.Length >= 6 &&
                    string.Equals(xt.Arguments[4], _playerName, StringComparison.OrdinalIgnoreCase))
                {
                    string cell = null, pad = null;
                    foreach (string part in xt.Arguments[5].Split(','))
                    {
                        if (part.StartsWith("strFrame:", StringComparison.Ordinal)) cell = part.Substring(9);
                        if (part.StartsWith("strPad:", StringComparison.Ordinal)) pad = part.Substring(7);
                    }
                    if (!string.IsNullOrEmpty(cell) && !string.IsNullOrEmpty(pad))
                    {
                        Player.MoveToCell(cell, pad);
                        Player.SetSpawnPoint();
                    }
                }
                if (message.Command == "exitArea" && message.RawContent.IndexOf(_playerName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Player.CancelAutoAttack();
                    Player.CancelTarget();
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

		public override string ToString()
		{
			return $"Follow kills: {PlayerName}";
		}

	}
}
