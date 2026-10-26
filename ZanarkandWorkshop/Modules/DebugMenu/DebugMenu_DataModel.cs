using CommunityToolkit.Mvvm.ComponentModel;
using FFXProjectEditor.FfxLib.Memory;
using FFXProjectEditor.Services;
using System.IO;
using Xe.BinaryMapper;

namespace FFXProjectEditor.Modules.DebugMenu
{
    internal partial class DebugMenu_DataModel : ObservableObject
    {
        public Process_Service ProcService { get => Process_Service.Instance; }
        public MemoryBtl.BtlDebug LoadedBtlDebug { get; set; }

        public ushort BlitzballWins { get; set; }

        public bool RikkuAlbhedCostume { get; set; }
        public uint YojimboCompatibility { get; set; }

        public ushort LightningTotalAll { get; set; }
        public ushort LightningTotalDodged { get; set; }
        public ushort LightningRecordStreak { get; set; }

        public uint ConditionTidusOdCount { get; set; }
        public uint ConditionWakkaBattleCount { get; set; }

        public TempleSeals_Wrapper TempleSeals { get; set; }
        public AlbhedCharacters_Wrapper AlbhedCharacters { get; set; }
        public OverdriveUnlock_Wrapper TidusOdUnlock { get; set; }
        public OverdriveUnlock_Wrapper WakkaOdUnlock { get; set; }
        public OverdriveUnlock_Wrapper AuronOdUnlock { get; set; }
        public RonsoRage_Wrapper RonsoRageUnlock { get; set; }

        private readonly IDebugMemory _memory;
        private byte[] _debugSnapshot = new byte[0x28];

        public DebugMenu_DataModel() : this(new DebugProcessMemory()) { }

        internal DebugMenu_DataModel(IDebugMemory memory)
        {
            _memory = memory;
            LoadBtlDebug();
            BlitzballWins = ReadBliztballWins();
            ReadTempleSeals();
            ReadAlbhedCharacters();
            ReadOverdriveData();
            ReadOtherData();
        }

        public void LoadBtlDebug()
        {
            byte[] btlDebugBytes = ReadBtlDebug();
            using (MemoryStream stream = new MemoryStream(btlDebugBytes))
                LoadedBtlDebug = BinaryMapping.ReadObject<MemoryBtl.BtlDebug>(stream);
            _debugSnapshot = SerializeBtlDebug();
        }

        public byte[] ReadBtlDebug()
        {
            return _memory.Read<byte>(MemoryMap.ADDR_BTL_DEBUG_SETTINGS, 0x28);
        }

        public void WriteBtlDebug()
        {
            byte[] edited = SerializeBtlDebug();
            // The serialized model has zero-filled gaps. Never write those gaps
            // or unchanged flags back over live game data.
            for (int offset = 0; offset < edited.Length; offset++)
                if (edited[offset] != _debugSnapshot[offset])
                    _memory.Write<byte>(MemoryMap.ADDR_BTL_DEBUG_SETTINGS + offset, edited[offset]);
            _debugSnapshot = edited;
        }

        private byte[] SerializeBtlDebug()
        {
            using var stream = new MemoryStream();
            BinaryMapping.WriteObject(stream, LoadedBtlDebug);
            return stream.ToArray();
        }


        public ushort ReadBliztballWins()
        {
            return _memory.Read<ushort>(MemoryMap.ADDR_BLITZ_WINS);
        }
        public void WriteBliztballWins()
        {
            _memory.Write(MemoryMap.ADDR_BLITZ_WINS, BlitzballWins);
        }
        public void WinBlitzballGame(bool wholeGame = true)
        {
            // Win by 1
            byte score = _memory.Read<byte>(MemoryMap.ADDR_BLITZ_SCORE_OPPONENT);
            score++;
            _memory.Write<byte>(MemoryMap.ADDR_BLITZ_SCORE_OWN, score);

            // Set phase to second half
            if(wholeGame)_memory.Write<byte>(MemoryMap.ADDR_BLITZ_HALF, 1);

            // Timer to 5 minutes to end phase
            int blitzDataPointer = _memory.Read<int>(MemoryMap.POINTER_BLITZ_TIMER);
            _memory.Write<ushort>(blitzDataPointer + MemoryMap.OFFSET_BLITZ_TIMER, 300, false);
        }
        public void WinChocoboRace()
        {
            int chocoboDataPointer = _memory.Read<int>(MemoryMap.POINTER_CHOCOBO_TIMER);

            ChocoboData_Wrapper chocoboData = new ChocoboData_Wrapper();
            chocoboData.bytes = _memory.Read<byte>(chocoboDataPointer + MemoryMap.OFFSET_CHOCOBO_POINTS, 4, false);

            chocoboData.BalloonsOwn = 50;
            chocoboData.HitsOwn = 0;

            _memory.Write(chocoboDataPointer + MemoryMap.OFFSET_CHOCOBO_POINTS, chocoboData.bytes, false);
        }
        public void ResetChocoboTimer()
        {
            int chocoboDataPointer = _memory.Read<int>(MemoryMap.POINTER_CHOCOBO_TIMER);
            // Reset the existing seconds byte only; an inferred int write also
            // cleared the following three bytes, whose meanings are not established.
            _memory.Write<byte>(chocoboDataPointer + MemoryMap.OFFSET_CHOCOBO_TIMER + 1, 0, false);
        }
        public void ReadOverdriveData()
        {
            ConditionTidusOdCount = _memory.Read<uint>(MemoryMap.ADDR_TIDUS_OD_COUNT);
            ConditionWakkaBattleCount = _memory.Read<uint>(MemoryMap.ADDR_WAKKA_BATTLE_COUNT);
            TidusOdUnlock = new OverdriveUnlock_Wrapper(_memory.Read<byte>(MemoryMap.ADDR_TIDUS_OD_UNLOCK));
            WakkaOdUnlock = new OverdriveUnlock_Wrapper(_memory.Read<byte>(MemoryMap.ADDR_WAKKA_OD_UNLOCK));
            AuronOdUnlock = new OverdriveUnlock_Wrapper(_memory.Read<byte>(MemoryMap.ADDR_AURON_OD_UNLOCK));
            RonsoRageUnlock = new RonsoRage_Wrapper(_memory.Read<ushort>(MemoryMap.ADDR_KHIMARI_OD_UNLOCK));
        }
        public void WriteOverdriveData()
        {
            _memory.Write(MemoryMap.ADDR_TIDUS_OD_COUNT, ConditionTidusOdCount);
            _memory.Write(MemoryMap.ADDR_WAKKA_BATTLE_COUNT, ConditionWakkaBattleCount);
            // These are three packed bytes, not four independent character fields.
            _memory.Write<byte>(MemoryMap.ADDR_TIDUS_OD_UNLOCK,
                (byte)((TidusOdUnlock.OdByte & 0x0F) | (AuronOdUnlock.OdByte & 0xF0)));
            _memory.Write<byte>(MemoryMap.ADDR_KHIMARI_OD_UNLOCK, (byte)(RonsoRageUnlock.RonsoRages & 0xFF));
            _memory.Write<byte>(MemoryMap.ADDR_WAKKA_OD_UNLOCK,
                (byte)(((RonsoRageUnlock.RonsoRages >> 8) & 0x0F) | (WakkaOdUnlock.OdByte & 0xF0)));
        }

        public void ReadOtherData()
        {
            RikkuAlbhedCostume = _memory.Read<byte>(MemoryMap.ADDR_SAVE_RIKKU_ALBHED) != 0;
            YojimboCompatibility = _memory.Read<uint>(MemoryMap.ADDR_SAVE_YOJIMBO_COMPAT);

            LightningTotalAll = _memory.Read<ushort>(MemoryMap.ADDR_LIGHT_TOTAL_ALL);
            LightningTotalDodged = _memory.Read<ushort>(MemoryMap.ADDR_LIGHT_TOTAL_DODGED);
            LightningRecordStreak = _memory.Read<ushort>(MemoryMap.ADDR_LIGHT_RECORD_STREAK);
        }
        public void WriteOtherData()
        {
            _memory.Write<byte>(MemoryMap.ADDR_SAVE_RIKKU_ALBHED, RikkuAlbhedCostume ? (byte)1 : (byte)0);
            _memory.Write(MemoryMap.ADDR_SAVE_YOJIMBO_COMPAT, YojimboCompatibility);

            _memory.Write(MemoryMap.ADDR_LIGHT_TOTAL_ALL, LightningTotalAll);
            _memory.Write(MemoryMap.ADDR_LIGHT_TOTAL_DODGED, LightningTotalDodged);
            _memory.Write(MemoryMap.ADDR_LIGHT_RECORD_STREAK, LightningRecordStreak);
        }

        public void ReadTempleSeals()
        {
            TempleSeals = TempleSeals_Wrapper.Wrap(_memory.Read<byte>(MemoryMap.ADDR_SAVE_TEMPLE_SEALS));
        }
        public void WriteTempleSeals()
        {
            byte current = _memory.Read<byte>(MemoryMap.ADDR_SAVE_TEMPLE_SEALS);
            _memory.Write<byte>(MemoryMap.ADDR_SAVE_TEMPLE_SEALS, (byte)((current & 0x80) | (TempleSeals.Unwrap() & 0x7F)));
        }
        public void ReadAlbhedCharacters()
        {
            AlbhedCharacters = new AlbhedCharacters_Wrapper();
            AlbhedCharacters.AlbhedBytes = _memory.Read<uint>(MemoryMap.ADDR_SAVE_ALBHED_CHARACTERS);
        }
        public void WriteAlbhedCharacters()
        {
            uint current = _memory.Read<uint>(MemoryMap.ADDR_SAVE_ALBHED_CHARACTERS);
            _memory.Write(MemoryMap.ADDR_SAVE_ALBHED_CHARACTERS,
                (current & 0xFC000000u) | (AlbhedCharacters.AlbhedBytes & 0x03FFFFFFu));
        }
    }
}
