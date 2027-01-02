using Grimoire.Game;
using Grimoire.Networking;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Grimoire.Networking.Handlers.Maid
{
	public class PartyInvitationHandler : IJsonMessageHandler
	{
		public string[] HandledCommands { get; } = { "pi" };

		public void Handle(JsonMessage message) =>
		    _ = Grimoire.UI.UiTasks.Observe(HandleAsync(message), nameof(Handle));

		private async System.Threading.Tasks.Task HandleAsync(JsonMessage message)
		{
			try
			{
				string owner = message.DataObject["pid"].ToString();
				string pid = message.DataObject["pid"].ToString();

				string packet = $"%xt%zm%gp%1%pa%{pid}%";
				await Proxy.Instance.SendToServer(packet);
			}
			catch (Exception e)
			{
				Console.WriteLine("err: " + e.ToString());
			}
		}
	}
}
