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
    using API.Model;
    using API.PE;
    using API.Services;
    using System;

    public static class Stub21Flow
    {
        private const int AesIvSize = 16;

        /// <summary>
        /// Reads the SteamDRMP.dll pointer and size out of the payload, then decrypts the blob.
        /// Both values are attacker controlled, so they are range checked against the payload
        /// before use.
        /// </summary>
        public static bool TryDecryptDrmp(
            PeImage file,
            byte[] payload,
            uint drmpVaPayloadOffset,
            uint drmpSizePayloadOffset,
            uint xteaKeysPayloadOffset,
            SteamlessOptions options,
            LoggingService logService,
            out byte[] drmp)
        {
            drmp = null;

            try
            {
                if (!PeHelpers.IsValidRange(payload, drmpVaPayloadOffset, 4) ||
                    !PeHelpers.IsValidRange(payload, drmpSizePayloadOffset, 4) ||
                    xteaKeysPayloadOffset > payload.Length)
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> SteamDRMP offsets point outside the payload.", LogMessageType.Error));
                    return false;
                }

                var drmpVa = BitConverter.ToUInt32(payload, (int)drmpVaPayloadOffset);
                var drmpSize = BitConverter.ToUInt32(payload, (int)drmpSizePayloadOffset);

                drmpSize = (uint)StubCrypto.AlignToXteaBlocks(drmpSize);

                var drmpOffset = file.FileOffsetFromRva(file.RvaFromVa(drmpVa));
                if (drmpSize == 0 || !file.TryRead(drmpOffset, drmpSize, out _))
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> SteamDRMP.dll size is outside the file.", LogMessageType.Error));
                    return false;
                }

                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> SteamDRMP.dll found.", LogMessageType.Debug));

                var keyCount = (payload.Length - (int)xteaKeysPayloadOffset) / 4;
                var xteaKeys = new uint[keyCount];
                for (var x = 0; x < keyCount; x++)
                    xteaKeys[x] = BitConverter.ToUInt32(payload, (int)xteaKeysPayloadOffset + (x * 4));

                return Stub3xFlow.TryDecryptDrmp(file, drmpOffset, drmpSize, xteaKeys, options, logService, out drmp);
            }
            catch (Exception)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Could not decrypt the SteamDRMP.dll data.", LogMessageType.Error));
                return false;
            }
        }

        /// <summary>
        /// Removes `.bind`, picks the code section the offsets point at, and decrypts it. A stored
        /// section address of zero means the stub does not know it, and the original entry point
        /// always sits inside the code section, so that becomes the fallback.
        /// </summary>
        public static bool TryRemoveBindAndDecryptCodeSection(
            PeImage file,
            byte[] payload,
            Stub21PayloadLayout layout,
            BindSection bind,
            SteamlessOptions options,
            LoggingService logService)
        {
            if (!bind.Remove(file, options, logService))
                return false;

            PeSection codeSection;

            if (layout.CodeSectionVa != 0)
            {
                var sectionRva = file.RvaFromVa(BitConverter.ToUInt32(payload, layout.CodeSectionVa));
                codeSection = file.FindSectionAtRva(sectionRva);
                if (codeSection == null || !codeSection.HasRawData)
                    return false;
            }
            else
            {
                var originalEntry = BitConverter.ToUInt32(payload, layout.OriginalEntryPoint);
                codeSection = file.FindSectionAtRva(file.RvaFromVa(originalEntry));
                if (codeSection == null || !codeSection.HasRawData)
                    return false;

                logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> Code section VA offset was 0. Used OEP 0x{originalEntry:X8} instead.", LogMessageType.Debug));
            }

            logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> {codeSection.Name} is the main code section.", LogMessageType.Debug));

            var sectionData = file.ReadSection(codeSection);

            if (!layout.EncryptsCodeSection(payload))
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> {codeSection.Name} section is not encrypted.", LogMessageType.Debug));
                return true;
            }

            logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> {codeSection.Name} section is encrypted.", LogMessageType.Debug));

            var aesKey = new byte[32];
            Buffer.BlockCopy(payload, layout.AesKey, aesKey, 0, 32);
            var aesIv = new byte[AesIvSize];
            Buffer.BlockCopy(payload, layout.AesIv, aesIv, 0, AesIvSize);
            var stolenBlock = new byte[AesIvSize];
            Buffer.BlockCopy(payload, layout.StolenBlock, stolenBlock, 0, AesIvSize);
            var encryptedSize = BitConverter.ToUInt32(payload, layout.CodeSectionSize);

            var sectionOffset = file.FileOffsetFromRva(codeSection.VirtualAddress);

            if (!CodeSectionDecryptor.TryDecrypt(file, stolenBlock, sectionOffset, encryptedSize, sectionData, aesKey, aesIv, logService))
                return false;

            file.ReplaceSection(codeSection, sectionData);
            return true;
        }
    }
}
