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
    using API.PE;
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Where the 2.1 stub reads each value out of its decrypted payload. Every offset comes from
    /// the file, so <see cref="FitsIn"/> has to pass before any of them is used.
    /// </summary>
    public readonly struct Stub21PayloadLayout
    {
        public const int ValueCount = 8;

        private Stub21PayloadLayout(IReadOnlyList<int> values)
        {
            this.Flags = values[0];
            this.AppId = values[1];
            this.OriginalEntryPoint = values[2];
            this.CodeSectionVa = values[3];
            this.CodeSectionSize = values[4];
            this.AesKey = values[5];
            this.AesIv = values[6];
            this.StolenBlock = values[7];
        }

        public int Flags { get; }

        public int AppId { get; }

        public int OriginalEntryPoint { get; }

        public int CodeSectionVa { get; }

        public int CodeSectionSize { get; }

        public int AesKey { get; }

        public int AesIv { get; }

        public int StolenBlock { get; }

        /// <summary>Takes the values in the order the stub loads them.</summary>
        public static bool TryCreate(IReadOnlyList<int> values, out Stub21PayloadLayout layout)
        {
            layout = default;
            if (values == null || values.Count != ValueCount)
                return false;

            layout = new Stub21PayloadLayout(values);
            return true;
        }

        public bool FitsIn(byte[] payload)
        {
            if (!PeHelpers.IsValidRange(payload, this.Flags, 4) ||
                !PeHelpers.IsValidRange(payload, this.OriginalEntryPoint, 4) ||
                !PeHelpers.IsValidRange(payload, this.CodeSectionVa, 4))
                return false;

            if (!this.EncryptsCodeSection(payload))
                return true;

            return PeHelpers.IsValidRange(payload, this.CodeSectionSize, 4) &&
                   PeHelpers.IsValidRange(payload, this.AesKey, 32) &&
                   PeHelpers.IsValidRange(payload, this.AesIv, 16) &&
                   PeHelpers.IsValidRange(payload, this.StolenBlock, 16);
        }

        public bool EncryptsCodeSection(byte[] payload)
        {
            return StubDrmFlags.EncryptsCodeSectionV21(BitConverter.ToUInt32(payload, this.Flags));
        }
    }
}
