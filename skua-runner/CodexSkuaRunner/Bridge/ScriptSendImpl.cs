using System;
using System.Threading;
using System.Threading.Tasks;
using CodexSkuaRunner.Ipc;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptSendImpl(IpcClient ipc, ScriptInterfaceImpl bot) : IScriptSend
	{
		public void Packet(string packet, string type = "String")
		{
			if (string.IsNullOrEmpty(packet) || !packet.Contains("%uopref%", StringComparison.OrdinalIgnoreCase))
			{
				ipc.TrySendFireAndForget("send.packet", new { packet, type });
			}
		}

		public void ClientPacket(string packet, string type = "str")
		{
			ipc.TrySendFireAndForget("send.clientPacket", new { packet, type });
		}

		public void ClientEvent(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%event%-1%{message}%{sentBy}%");
		}

		public void ClientGuild(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%guild%-1%{message}%{sentBy}%");
		}

		public void ClientModerator(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%moderator%-1%{message}%{sentBy}%");
		}

		public void ClientServer(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%server%-1%{message}%{sentBy}%");
		}

		public void ClientWarning(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%warning%-1%{message}%{sentBy}%");
		}

		public void ClientWhisper(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%whisper%-1%{message}%{sentBy}%");
		}

		public void ClientZone(string message, string sentBy = "Skua")
		{
			ClientPacket($"%xt%zone%-1%{message}%{sentBy}%");
		}

		public void Whisper(string name, string message)
		{
			Packet($"%xt%zm%whisper%{bot.Map.RoomID}%{message}%{name}%");
		}

		public async Task ClientPacketSpam(string packet, string type, int delay, CancellationToken token)
		{
			while (!token.IsCancellationRequested && !bot.ShouldExit)
			{
				ClientPacket(packet, type);
				await Task.Delay(Math.Max(50, delay), token).ConfigureAwait(continueOnCapturedContext: false);
			}
		}

		public async Task PacketSpam(string packet, string type, int delay, CancellationToken token)
		{
			while (!token.IsCancellationRequested && !bot.ShouldExit)
			{
				Packet(packet, type);
				await Task.Delay(Math.Max(50, delay), token).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
	}
}
