using AmongUs.GameOptions;
using AmongUs.InnerNet.GameDataMessages;
using AmongUs.QuickChat;
using System;
using AmongUsServer;
using Hazel;
using InnerNet;
using UnityEngine;

namespace HydraMenu.network
{
	internal class BatchedMessage
	{
		public readonly MessageWriter writer;
		public readonly int targetClientId;
		public bool skipLocalHandling = false;
		public int msgCount = 0;

		public BatchedMessage(int targetClientId = (int)OwnerIds.Everyone)
		{
			writer = MessageWriter.Get(SendOption.Reliable);
			this.targetClientId = targetClientId;

			WriteGameDataHeader();
		}

		public BatchedMessage(SendOption sendOption, int targetClientId = (int)OwnerIds.Everyone)
		{
			writer = MessageWriter.Get(sendOption);
			this.targetClientId = targetClientId;

			WriteGameDataHeader();
		}

		private bool IsGlobal
		{
			get { return !skipLocalHandling && targetClientId == (int)OwnerIds.Everyone; }
		}

		private bool AmTarget
		{
			get { return !skipLocalHandling && AmongUsClient.Instance != null && targetClientId == AmongUsClient.Instance.ClientId; }
		}

		private void WriteGameDataHeader()
		{
			if(targetClientId == (int)OwnerIds.Everyone)
			{
				writer.StartMessage(InnerNet.Tags.GameData);
				writer.Write(AmongUsClient.Instance.GameId);
			}
			else
			{
				writer.StartMessage(InnerNet.Tags.GameDataTo);
				writer.Write(AmongUsClient.Instance.GameId);
				writer.WritePacked(targetClientId);
			}
		}

		public void QueueDataFlag(InnerNetObject netObj)
		{
			writer.StartMessage((byte)GameDataTypes.DataFlag);
			writer.WritePacked(netObj.NetId);
			netObj.Serialize(writer, false);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueDataFlag(uint netId, MessageWriter msg)
		{
			writer.StartMessage((byte)GameDataTypes.DataFlag);
			writer.WritePacked(netId);
			writer.Write(msg, false);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueSpawn(InnerNetObject netObject, int ownerId = (int)OwnerIds.Host, SpawnFlags flags = SpawnFlags.None)
		{
			SpawnGameDataMessage spawn = AmongUsClient.Instance.CreateSpawnMessage(netObject, ownerId, flags);
			spawn.Serialize(writer);

			msgCount++;
		}

		public void QueueDespawn(InnerNetObject netObject)
		{
			// Keep a copy of the net object's net ID
			// AmongUsClient::RemoveNetObject will result in the net object's net ID being set to uint.MaxValue
			uint netId = netObject.NetId;

			if(IsGlobal || AmTarget)
			{
				Object.Destroy(netObject.gameObject);
				AmongUsClient.Instance.RemoveNetObject(netObject);
				if(AmTarget) return;
			}

			QueueDespawn(netId);
		}

		public void QueueDespawn(uint netId)
		{
			writer.StartMessage((byte)GameDataTypes.DespawnFlag);
			writer.WritePacked(netId);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueClientReady(int clientId)
		{
			ClientData client = AmongUsClient.Instance.FindClientById(clientId);
			QueueClientReady(client);
		}

		public void QueueClientReady(ClientData client)
		{
			if(IsGlobal || AmTarget)
			{
				client.IsReady = true;
				if(AmTarget) return;
			}

			writer.StartMessage((byte)GameDataTypes.ReadyFlag);
			writer.WritePacked(client.Id);
			writer.EndMessage();

			msgCount++;
		}

		public void QueuePlayAnimation(PlayerControl source, TaskTypes taskId)
		{
			if(IsGlobal || AmTarget)
			{
				source.PlayAnimation((byte)taskId);
				if(AmTarget) return;
			}

			writer.StartMessage((byte)GameDataTypes.RpcFlag);
			writer.WritePacked(source.NetId);
			writer.Write((byte)RpcCalls.PlayAnimation);
			writer.Write((byte)taskId);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueCompleteTask(PlayerControl source, uint taskIndex)
		{
			if(IsGlobal || AmTarget)
			{
				source.CompleteTask(taskIndex);
				if(AmTarget) return;
			}

			writer.StartMessage((byte)GameDataTypes.RpcFlag);
			writer.WritePacked(source.NetId);
			writer.Write((byte)RpcCalls.CompleteTask);
			writer.WritePacked(taskIndex);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueSetName(PlayerControl source, string name)
		{
			if(IsGlobal || AmTarget)
			{
				source.SetName(name);
				if(AmTarget) return;
			}

			writer.StartMessage((byte)GameDataTypes.RpcFlag);
			writer.WritePacked(source.NetId);
			writer.Write((byte)RpcCalls.SetName);
			writer.Write(source.NetId);
			writer.Write(name);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueSetColor(PlayerControl source, byte color)
		{
			if(IsGlobal || AmTarget)
			{
				source.SetColor(color);
				if(AmTarget) return;
			}

			writer.StartMessage((byte)GameDataTypes.RpcFlag);
			writer.WritePacked(source.NetId);
			writer.Write((byte)RpcCalls.SetColor);
			writer.Write(source.Data.NetId);
			writer.Write(color);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueMurderPlayer(PlayerControl source, PlayerControl target, MurderResultFlags result)
		{
			if(IsGlobal || AmTarget)
			{
				source.MurderPlayer(target, result);
				if(AmTarget) return;
			}

			writer.StartMessage((byte)GameDataTypes.RpcFlag);
			writer.WritePacked(source.NetId);
			writer.Write((byte)RpcCalls.MurderPlayer);
			writer.WritePacked(target.NetId);
			writer.Write((int)result);
			writer.EndMessage();

			msgCount++;
		}

		public void QueueSendChat(PlayerControl source, string text
