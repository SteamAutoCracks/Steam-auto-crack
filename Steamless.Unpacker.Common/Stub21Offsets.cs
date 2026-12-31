#nullable disable

/**
 * Steamless - Copyright (c) 2015 - 2024 atom0s [atom0s@live.com]
 *
 * This work is licensed under the Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International License.
 * To view a copy of this license, visit http://creativecommons.org/licenses/by-nc-nd/4.0/ or send a letter to
 * Creative Commons, PO Box 1866, Mountain View, CA 94042, USA.
 *
 * By using Steamless, you agree to the above license and its terms.
 *
 *      Attribution - You must give appropriate credit, provide a link to the license and indicate if changes were
 *                    made. You must do so in any reasonable manner, but not in any way that suggests the licensor
 *                    endorses you or your use.
 *
 *   Non-Commercial - You may not use the material (Steamless) for commercial purposes.
 *
 *   No-Derivatives - If you remix, transform, or build upon the material (Steamless), you may not distribute the
 *                    modified material. You are, however, allowed to submit the modified works back to the original
 *                    Steamless project in attempt to have it added to the original project.
 *
 * You may not apply legal terms or technological measures that legally restrict others
 * from doing anything the license permits.
 *
 * No warranties are given.
 */

namespace Steamless.Unpacker.Common
{
    using API.Events;
    using API.PE;
    using API.Services;
    using Iced.Intel;
    using System;
    using System.Collections.Generic;

    public static class Stub21Offsets
    {
        private const int AesIvSize = 16;

        private const int Count = Stub21PayloadLayout.ValueCount;

        private static readonly string[] Patterns =
        {
            "8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8D ?? ?? ?? ?? ?? 05",
            "8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B",
            "8B ?? ?? ?? ?? ?? 89 ?? ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? A3 ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? A3 ?? ?? ?? ?? 8B ?? ?? ?? ?? ?? A3 ?? ?? ?? ?? 8B"
        };

        /// <summary>
        /// Finds the eight offsets the stub reads out of the payload. Every value here is attacker
        /// controlled, so each one is bounds checked against the payload.
        /// </summary>
        public static bool TryRead(byte[] payload, byte[] drmp, LoggingService logService, out Stub21PayloadLayout layout)
        {
            layout = default;

            foreach (var pattern in Patterns)
            {
                var drmpOffset = PeHelpers.FindPattern(drmp, pattern);
                if (drmpOffset == -1)
                    continue;

                var copySize = Math.Min(1024, drmp.Length - (int)drmpOffset);
                if (copySize < 76)
                    continue;

                var block = new byte[copySize];
                Array.Copy(drmp, drmpOffset, block, 0, copySize);

                foreach (var useFallback in new[] { false, true })
                {
                    if (Stub21PayloadLayout.TryCreate(ReadAtFixedPositions(block, useFallback), out layout) && layout.FitsIn(payload))
                        return true;
                }

                if (Stub21PayloadLayout.TryCreate(ReadByDisassembly(block), out layout) && layout.FitsIn(payload))
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Extracted the offsets dynamically.", LogMessageType.Debug));
                    return true;
                }

                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Scanning the DRMP data block for an offset layout...", LogMessageType.Debug));
                if (Scan(payload, drmp, drmpOffset, logService, out layout))
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Scan found valid offsets.", LogMessageType.Debug));
                    return true;
                }

                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Pattern matched, but no valid offsets. Trying the next pattern.", LogMessageType.Debug));
            }

            return false;
        }

        private static List<int> ReadAtFixedPositions(byte[] data, bool useFallback)
        {
            var flagsOffset = 2;
            var appIdOffset = 14;
            var oepOffset = useFallback ? 25 : 26;
            var codeVaOffset = useFallback ? 36 : 38;
            var codeSizeOffset = useFallback ? 47 : 50;
            var aesKeyOffset = useFallback ? 61 : 62;
            var aesIvField = useFallback ? 72 : 67;

            var offsets = new List<int>
                {
                    BitConverter.ToInt32(data, flagsOffset),
                    BitConverter.ToInt32(data, appIdOffset),
                    BitConverter.ToInt32(data, oepOffset),
                    BitConverter.ToInt32(data, codeVaOffset),
                    BitConverter.ToInt32(data, codeSizeOffset),
                    BitConverter.ToInt32(data, aesKeyOffset)
                };

            var aesIvOffset = BitConverter.ToInt32(data, aesIvField);
            offsets.Add(aesIvOffset);
            offsets.Add(aesIvOffset + AesIvSize);

            return offsets;
        }

        /// <summary>
        /// Reads the block the way SteamDRMP.dll runs it: five loads of payload values, then a
        /// `lea` that points at the AES key and an `add` that points at the IV. The stolen block
        /// follows the IV.
        /// </summary>
        private static List<int> ReadByDisassembly(byte[] data)
        {
            var offsets = new List<int>();
            int? aesKey = null;

            try
            {
                var reader = new ByteArrayCodeReader(data);
                var decoder = Decoder.Create(32, reader);
                var endRip = decoder.IP + (uint)data.Length;

                while (decoder.IP < endRip && reader.CanReadByte)
                {
                    var instruction = decoder.Decode();

                    if (aesKey == null && instruction.Mnemonic == Mnemonic.Mov &&
                        instruction.Op0Kind == OpKind.Register && instruction.Op1Kind == OpKind.Memory &&
                        instruction.MemoryBase != Register.None)
                    {
                        offsets.Add((int)instruction.MemoryDisplacement32);
                    }

                    if (aesKey == null && instruction.Code == Code.Lea_r32_m)
                        aesKey = (int)instruction.MemoryDisplacement32;

                    if (aesKey != null && instruction.Mnemonic == Mnemonic.Add &&
                        instruction.Op0Kind == OpKind.Register && StubDisassembler.IsImmediate32(instruction.Op1Kind))
                    {
                        if (offsets.Count != Count - 3)
                            break;

                        var aesIv = (int)instruction.Immediate32;
                        offsets.Add(aesKey.Value);
                        offsets.Add(aesIv);
                        offsets.Add(aesIv + AesIvSize);
                        return offsets;
                    }
                }
            }
            catch (Exception)
            {
            }

            return new List<int>();
        }

        private static bool Scan(byte[] payload, byte[] drmp, long scanOffset, LoggingService logService, out Stub21PayloadLayout layout)
        {
            layout = default;

            var copySize = Math.Min(1024, drmp.Length - (int)scanOffset);
            if (copySize <= 0)
                return false;

            var data = new byte[copySize];
            Array.Copy(drmp, scanOffset, data, 0, copySize);

            for (var start = 0; start < data.Length - 28; start += 2)
            {
                var values = new List<int>();
                for (var j = 0; j < 6; j++)
                    values.Add(BitConverter.ToInt32(data, start + (j * 4)));

                var ivOffset = BitConverter.ToInt32(data, start + (6 * 4));
                values.Add(ivOffset);
                values.Add(ivOffset + AesIvSize);

                if (!Stub21PayloadLayout.TryCreate(values, out var candidate) || !candidate.FitsIn(payload))
                    continue;

                if (candidate.EncryptsCodeSection(payload))
                {
                    if ((long)candidate.AesKey + 32 > candidate.AesIv) continue;
                    if ((long)candidate.AesIv + 16 != candidate.StolenBlock) continue;
                }

                logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> Found a valid offset layout at byte {start}.", LogMessageType.Debug));
                layout = candidate;
                return true;
            }

            return false;
        }
    }
}
