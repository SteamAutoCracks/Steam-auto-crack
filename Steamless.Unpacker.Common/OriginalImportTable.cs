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
    using System;
    using System.Collections.Generic;
    using API.PE;

    /// <summary>
    /// Some 2.1 stubs point the header at a copy of the import table inside `.bind`, with their own
    /// entry added. The game's entries in that copy still name the original import address tables, so
    /// they identify the original table wherever it is. A file can hold older tables too, which makes
    /// the first one that looks valid the wrong choice.
    /// </summary>
    public static class OriginalImportTable
    {
        private const int DescriptorSize = 20;

        private const int NameField = 12;

        private const int AddressTableField = 16;

        public static bool IsInside(PeImage file, BindSection bind)
        {
            return IsInside(file.ImportTable.VirtualAddress, bind);
        }

        /// <summary>
        /// Finds the table that the copy in `.bind` was made from. Returns false when no section
        /// holds the same entries in the same order, which means the file needs `.bind` to run.
        /// </summary>
        public static bool TryFind(PeImage file, BindSection bind, out PeDataDirectory table)
        {
            table = default;

            var entries = ReadGameEntries(bind, file.ImportTable.VirtualAddress);
            if (entries.Count == 0)
                return false;

            foreach (var section in file.Sections)
            {
                if (section == bind.Section || !section.HasRawData)
                    continue;

                var offset = IndexOf(file.ReadSection(section), entries);
                if (offset < 0)
                    continue;

                table = new PeDataDirectory(section.VirtualAddress + (uint)offset, (uint)((entries.Count + 1) * DescriptorSize));
                return true;
            }

            return false;
        }

        private static List<byte[]> ReadGameEntries(BindSection bind, uint tableRva)
        {
            var entries = new List<byte[]>();

            for (var offset = (long)(tableRva - bind.VirtualAddress); offset + DescriptorSize <= bind.Data.Length; offset += DescriptorSize)
            {
                var entry = bind.Data.AsSpan((int)offset, DescriptorSize).ToArray();
                if (BitConverter.ToUInt32(entry, NameField) == 0)
                    return entries;

                if (!IsInside(BitConverter.ToUInt32(entry, AddressTableField), bind))
                    entries.Add(entry);
            }

            entries.Clear();
            return entries;
        }

        private static int IndexOf(byte[] data, List<byte[]> entries)
        {
            var tableSize = (entries.Count + 1) * DescriptorSize;
            var firstName = entries[0].AsSpan(NameField, 4);

            for (var start = 0; start + tableSize <= data.Length; start++)
            {
                var next = data.AsSpan(start + NameField).IndexOf(firstName);
                if (next < 0)
                    return -1;

                start += next;
                if (start + tableSize <= data.Length && Matches(data.AsSpan(start, tableSize), entries))
                    return start;
            }

            return -1;
        }

        private static bool Matches(ReadOnlySpan<byte> table, List<byte[]> entries)
        {
            for (var x = 0; x < entries.Count; x++)
            {
                if (!SameEntry(table.Slice(x * DescriptorSize, DescriptorSize), entries[x]))
                    return false;
            }

            return BitConverter.ToUInt32(table.Slice((entries.Count * DescriptorSize) + NameField, 4)) == 0;
        }

        /// <summary>The timestamp and forwarder fields are left out, since binding can change them.</summary>
        private static bool SameEntry(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
        {
            return left[..4].SequenceEqual(right[..4]) && left[NameField..].SequenceEqual(right[NameField..]);
        }

        private static bool IsInside(uint rva, BindSection bind)
        {
            return rva >= bind.VirtualAddress && rva < bind.VirtualAddress + Math.Max(bind.VirtualSize, (ulong)bind.Data.Length);
        }
    }
}
