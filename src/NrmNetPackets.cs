using System;
using Celeste.Mod.CelesteNet;
using Celeste.Mod.CelesteNet.DataTypes;

namespace NRM.Net
{
    internal static class NrmProtocolConstants
    {
        public const byte CurrentProtocolVersion = 1;
        public const int MaxSharedEmotes = NrmEmoteConfig.MaxEmotes;
        public const int MaxEmoteLength = 160;
    }

    /// <summary>
    /// Paquete silencioso para anunciar la presencia de NRM y la cantidad de emotes a otros clientes NRM.
    /// </summary>
    public sealed class DataNrmHello : DataType<DataNrmHello>
    {
        static DataNrmHello()
        {
            DataID = "NRM/Hello";
            DataSource = "NRM";
        }

        public DataPlayerInfo Player;
        public byte ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion;
        public ushort EmoteCount;
        public bool IsReply;

        public override DataFlags DataFlags => DataFlags.None;

        public override bool FilterHandle(DataContext ctx)
        {
            return Player != null && ProtocolVersion == NrmProtocolConstants.CurrentProtocolVersion;
        }

        public override MetaType[] GenerateMeta(DataContext ctx)
        {
            return new MetaType[]
            {
                new MetaPlayerUpdate(Player)
            };
        }

        public override void FixupMeta(DataContext ctx)
        {
            Player = Get<MetaPlayerUpdate>(ctx);
        }

        protected override void Read(CelesteNetBinaryReader reader)
        {
            ProtocolVersion = reader.ReadByte();
            EmoteCount = reader.ReadUInt16();
            IsReply = reader.ReadBoolean();
        }

        protected override void Write(CelesteNetBinaryWriter writer)
        {
            writer.Write(ProtocolVersion);
            writer.Write(EmoteCount);
            writer.Write(IsReply);
        }
    }

    /// <summary>
    /// Solicitud silenciosa P2P para pedir la lista de emotes de otro jugador con NRM.
    /// </summary>
    public sealed class DataNrmEmoteRequest : DataType<DataNrmEmoteRequest>
    {
        static DataNrmEmoteRequest()
        {
            DataID = "NRM/EmoteReq";
            DataSource = "NRM";
        }

        public DataPlayerInfo Player;
        public byte ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion;
        public uint TargetPlayerId;
        public ushort RequestId;

        public override DataFlags DataFlags => DataFlags.None;

        public override bool FilterHandle(DataContext ctx)
        {
            return Player != null && ProtocolVersion == NrmProtocolConstants.CurrentProtocolVersion;
        }

        public override MetaType[] GenerateMeta(DataContext ctx)
        {
            return new MetaType[]
            {
                new MetaPlayerUpdate(Player)
            };
        }

        public override void FixupMeta(DataContext ctx)
        {
            Player = Get<MetaPlayerUpdate>(ctx);
        }

        protected override void Read(CelesteNetBinaryReader reader)
        {
            ProtocolVersion = reader.ReadByte();
            TargetPlayerId = reader.ReadUInt32();
            RequestId = reader.ReadUInt16();
        }

        protected override void Write(CelesteNetBinaryWriter writer)
        {
            writer.Write(ProtocolVersion);
            writer.Write(TargetPlayerId);
            writer.Write(RequestId);
        }
    }

    /// <summary>
    /// Respuesta silenciosa P2P con los emotes de la rueda del jugador destino.
    /// </summary>
    public sealed class DataNrmEmoteList : DataType<DataNrmEmoteList>
    {
        static DataNrmEmoteList()
        {
            DataID = "NRM/EmoteList";
            DataSource = "NRM";
        }

        public DataPlayerInfo Player;
        public byte ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion;
        public uint TargetPlayerId;
        public ushort RequestId;
        public string[] Emotes = Array.Empty<string>();

        public override DataFlags DataFlags => DataFlags.None;

        public override bool FilterHandle(DataContext ctx)
        {
            return Player != null && ProtocolVersion == NrmProtocolConstants.CurrentProtocolVersion;
        }

        public override MetaType[] GenerateMeta(DataContext ctx)
        {
            return new MetaType[]
            {
                new MetaPlayerUpdate(Player)
            };
        }

        public override void FixupMeta(DataContext ctx)
        {
            Player = Get<MetaPlayerUpdate>(ctx);
        }

        protected override void Read(CelesteNetBinaryReader reader)
        {
            ProtocolVersion = reader.ReadByte();
            TargetPlayerId = reader.ReadUInt32();
            RequestId = reader.ReadUInt16();

            ushort rawCount = reader.ReadUInt16();
            int keepCount = Math.Min((int)rawCount, NrmProtocolConstants.MaxSharedEmotes);
            Emotes = keepCount > 0 ? new string[keepCount] : Array.Empty<string>();

            for (int i = 0; i < rawCount; i++)
            {
                string emote = reader.ReadNetString() ?? string.Empty;
                if (i < keepCount)
                {
                    if (emote.Length > NrmProtocolConstants.MaxEmoteLength)
                    {
                        emote = emote.Substring(0, NrmProtocolConstants.MaxEmoteLength);
                    }
                    Emotes[i] = emote;
                }
            }
        }

        protected override void Write(CelesteNetBinaryWriter writer)
        {
            writer.Write(ProtocolVersion);
            writer.Write(TargetPlayerId);
            writer.Write(RequestId);

            int count = Emotes != null ? Math.Min(Emotes.Length, NrmProtocolConstants.MaxSharedEmotes) : 0;
            writer.Write((ushort)count);
            for (int i = 0; i < count; i++)
            {
                string emote = Emotes[i] ?? string.Empty;
                if (emote.Length > NrmProtocolConstants.MaxEmoteLength)
                {
                    emote = emote.Substring(0, NrmProtocolConstants.MaxEmoteLength);
                }
                writer.WriteNetString(emote);
            }
        }
    }

    /// <summary>
    /// Paquete silencioso P2P para propagar el color elegido en emotes de texto hacia otros jugadores con NRM.
    /// </summary>
    public sealed class DataNrmEmoteColor : DataType<DataNrmEmoteColor>
    {
        static DataNrmEmoteColor()
        {
            DataID = "NRM/EmoteColor";
            DataSource = "NRM";
        }

        public DataPlayerInfo Player;
        public byte ProtocolVersion = NrmProtocolConstants.CurrentProtocolVersion;
        public string Text = string.Empty;
        public uint ColorRgb;

        public override DataFlags DataFlags => DataFlags.None;

        public override bool FilterHandle(DataContext ctx)
        {
            return Player != null &&
                   ProtocolVersion == NrmProtocolConstants.CurrentProtocolVersion &&
                   !string.IsNullOrWhiteSpace(Text);
        }

        public override MetaType[] GenerateMeta(DataContext ctx)
        {
            return new MetaType[]
            {
                new MetaPlayerUpdate(Player)
            };
        }

        public override void FixupMeta(DataContext ctx)
        {
            Player = Get<MetaPlayerUpdate>(ctx);
        }

        protected override void Read(CelesteNetBinaryReader reader)
        {
            ProtocolVersion = reader.ReadByte();
            string raw = reader.ReadNetString() ?? string.Empty;
            Text = raw.Length > NrmProtocolConstants.MaxEmoteLength
                ? raw.Substring(0, NrmProtocolConstants.MaxEmoteLength)
                : raw;
            ColorRgb = reader.ReadUInt32() & 0x00FFFFFFu;
        }

        protected override void Write(CelesteNetBinaryWriter writer)
        {
            writer.Write(ProtocolVersion);
            string raw = Text ?? string.Empty;
            if (raw.Length > NrmProtocolConstants.MaxEmoteLength)
            {
                raw = raw.Substring(0, NrmProtocolConstants.MaxEmoteLength);
            }
            writer.WriteNetString(raw);
            writer.Write(ColorRgb & 0x00FFFFFFu);
        }
    }
}
