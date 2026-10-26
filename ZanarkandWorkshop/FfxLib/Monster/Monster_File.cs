using System.IO;
using Xe.BinaryMapper;
using System;
using System.Linq;
using FFXProjectEditor.FfxLib.Common;
using static FFXProjectEditor.FfxLib.Monster.Monster_Structs;

namespace FFXProjectEditor.FfxLib.Monster
{
    public class Monster_File
    {
        public byte[] AiFile {  get; set; }
        public byte[] WorkerFile {  get; set; }
        public Monster_StatSheet StatSheetFile {  get; set; }
        public byte[] UnkFile {  get; set; }
        public Monster_Loot LootFile {  get; set; }
        public byte[] AudioFile {  get; set; }
        public byte[] TextFile {  get; set; }
        public byte[]? OriginalBytes { get; private set; }
        private byte[]? _statSource, _statCanonical, _lootSource, _lootCanonical;
        private int _payloadStart = 0x34, _declaredSize;

        public static Monster_File Read(byte[] fileByte)
        {
            Monster_File file = new();
            file.OriginalBytes = (byte[])fileByte.Clone();

            byte[] statSheetByteFile = [];
            byte[] lootByteFile = [];
            using (MemoryStream stream = new MemoryStream(fileByte))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                MonsterHeaderFile header = BinaryMapping.ReadObject<MonsterHeaderFile>(stream);
                file._declaredSize = header.FileSize;
                int[] pointers = new[] { header.AiFilePointer, header.WorkerFilePointer, header.StatSheetPointer,
                    header.SpoilsFilePointer, header.LootFilePointer, header.AudioFilePointer, header.TextFilePointer };
                if (pointers.Any(p => p < 0 || p > header.FileSize) ||
                    !pointers.Where(p => p > 0).SequenceEqual(pointers.Where(p => p > 0).OrderBy(p => p)))
                    throw new InvalidDataException("Unsupported monster section order; no data was changed.");
                file._payloadStart = new[] { header.AiFilePointer, header.WorkerFilePointer, header.StatSheetPointer,
                    header.SpoilsFilePointer, header.LootFilePointer, header.AudioFilePointer, header.TextFilePointer }
                    .Where(p => p > 0).DefaultIfEmpty(0x34).Min();
                if (file._payloadStart < 0x24 || header.FileSize > fileByte.Length || header.FileSize < file._payloadStart)
                    throw new InvalidDataException("Unsupported monster package boundaries; no data was changed.");

                int currentEofIndex = header.FileSize;

                if (header.TextFilePointer > 0)
                {
                    stream.Position = header.TextFilePointer;
                    file.TextFile = reader.ReadBytes(currentEofIndex - header.TextFilePointer);
                    currentEofIndex = header.TextFilePointer;
                }

                if (header.AudioFilePointer > 0)
                {
                    stream.Position = header.AudioFilePointer;
                    file.AudioFile = reader.ReadBytes(currentEofIndex - header.AudioFilePointer);
                    currentEofIndex = header.AudioFilePointer;
                }

                if (header.LootFilePointer > 0)
                {
                    stream.Position = header.LootFilePointer;
                    lootByteFile = reader.ReadBytes(currentEofIndex - header.LootFilePointer);
                    currentEofIndex = header.LootFilePointer;
                }

                if (header.SpoilsFilePointer > 0)
                {
                    stream.Position = header.SpoilsFilePointer;
                    file.UnkFile = reader.ReadBytes(currentEofIndex - header.SpoilsFilePointer);
                    currentEofIndex = header.SpoilsFilePointer;
                }

                if (header.StatSheetPointer > 0)
                {
                    stream.Position = header.StatSheetPointer;
                    statSheetByteFile = reader.ReadBytes(currentEofIndex - header.StatSheetPointer);
                    currentEofIndex = header.StatSheetPointer;
                }

                if (header.WorkerFilePointer > 0)
                {
                    stream.Position = header.WorkerFilePointer;
                    file.WorkerFile = reader.ReadBytes(currentEofIndex - header.WorkerFilePointer);
                    currentEofIndex = header.WorkerFilePointer;
                }

                if (header.AiFilePointer > 0)
                {
                    stream.Position = header.AiFilePointer;
                    file.AiFile = reader.ReadBytes(currentEofIndex - header.AiFilePointer);
                }
            }

            if(statSheetByteFile.Length > 0) {
                file.StatSheetFile = Monster_StatSheet.ReadSingle(statSheetByteFile);
                file._statSource = statSheetByteFile;
                file._statCanonical = file.StatSheetFile.WriteSingle();
            }
            if (lootByteFile.Length > 0)
            {
                file.LootFile = Monster_Loot.ReadSingle(lootByteFile);
                file._lootSource = lootByteFile;
                file._lootCanonical = file.LootFile.WriteSingle();
            }

            return file;
        }

        public byte[] Write()
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                MonsterHeaderFile header = new();

                // MonsterHeaderFile is nine 32-bit values plus 16 padding bytes:
                // 0x34 bytes total. Starting payload data at 0x30 allowed the last
                // four header bytes to overwrite the first four AI bytes.
                if (OriginalBytes is not null) writer.Write(OriginalBytes.AsSpan(0, _payloadStart));
                stream.Position = _payloadStart;

                if(AiFile != null && AiFile.Length > 0)
                {
                    header.AiFilePointer = (int)stream.Position;
                    writer.Write(AiFile);
                }
                if (WorkerFile != null && WorkerFile.Length > 0)
                {
                    header.WorkerFilePointer = WorkerFile.Length == 0 ? 0 : (int)stream.Position;
                    writer.Write(WorkerFile);
                }
                if (StatSheetFile != null)
                {
                    header.StatSheetPointer = StatSheetFile == null ? 0 : (int)stream.Position;
                    byte[] stats = StatSheetFile.WriteSingle();
                    if (_statSource is not null && _statCanonical is not null)
                    {
                        stats = PreservedTextTable.Write(_statSource, 0, 0x80, 5, new[] { _statCanonical }, new[] { stats });
                        int growth = stats.Length - _statSource.Length;
                        if (growth > 0)
                        {
                            // Keep the original alignment of every following section.
                            int padded = checked(_statSource.Length + ((growth + 15) & ~15));
                            int textEnd = stats.Length;
                            Array.Resize(ref stats, padded);
                            stats.AsSpan(textEnd).Fill(0xFF);
                        }
                    }
                    writer.Write(stats);
                    // Note: Files may be aligned to 4 or 8 bytes using 0xFF
                }
                if (UnkFile != null && UnkFile.Length > 0)
                {
                    header.SpoilsFilePointer = UnkFile.Length == 0 ? 0 : (int)stream.Position;
                    writer.Write(UnkFile);
                }
                if (LootFile != null)
                {
                    header.LootFilePointer = LootFile == null ? 0 : (int)stream.Position;
                    byte[] loot = LootFile.WriteSingle();
                    if (_lootSource is not null && _lootCanonical is not null)
                    {
                        if (loot.Length != _lootCanonical.Length ||
                            Enumerable.Range(Math.Min(loot.Length, _lootSource.Length), Math.Max(0, loot.Length - _lootSource.Length))
                                .Any(i => loot[i] != _lootCanonical[i]))
                            throw new InvalidDataException("Cannot safely resize custom monster loot data.");
                        byte[] preserved = (byte[])_lootSource.Clone();
                        for (int i = 0; i < Math.Min(loot.Length, preserved.Length); i++)
                            if (loot[i] != _lootCanonical[i]) preserved[i] = loot[i];
                        loot = preserved;
                    }
                    writer.Write(loot);
                }
                if (AudioFile != null && AudioFile.Length > 0)
                {
                    header.AudioFilePointer = AudioFile.Length == 0 ? 0 : (int)stream.Position;
                    writer.Write(AudioFile);
                }
                if (TextFile != null && TextFile.Length > 0)
                {
                    header.TextFilePointer = TextFile.Length == 0 ? 0 : (int)stream.Position;
                    writer.Write(TextFile);
                }

                header.FileSize = (int)stream.Length;
                if (OriginalBytes is not null && _declaredSize < OriginalBytes.Length)
                    writer.Write(OriginalBytes.AsSpan(_declaredSize));

                stream.Position = 0;
                using var headerStream = new MemoryStream();
                BinaryMapping.WriteObject<MonsterHeaderFile>(headerStream, header);
                // Retail payloads can begin at 0x30. Never write the mapper's
                // assumed 16-byte padding over the first four bytes of AI.
                writer.Write(headerStream.ToArray().AsSpan(0, 0x24));
                if (OriginalBytes is not null)
                {
                    stream.Position = 0; writer.Write(OriginalBytes.AsSpan(0, 4));
                }

                return stream.ToArray();
            }
        }
    }
}
