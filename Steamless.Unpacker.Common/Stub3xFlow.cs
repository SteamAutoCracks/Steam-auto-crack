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

    /// <summary>
    /// How a stub declares its payload size. The 3.x headers round the size up to the AES block
    /// size; the 2.1 header declares the exact byte count and expects it word aligned.
    /// </summary>
    public enum PayloadSizing
    {
        Block,
        Declared,
    }

    public static class Stub3xFlow
    {
        public static bool TryDecryptPayload(
            PeImage file,
            ulong payloadRva,
            uint payloadSizeValue,
            uint xorKey,
            PayloadSizing sizing,
            SteamlessOptions options,
            LoggingService logService,
            out byte[] payload)
        {
            payload = new byte[0];

            var payloadSize = sizing == PayloadSizing.Block
                ? (payloadSizeValue + 0x0F) & 0xFFFFFFF0
                : payloadSizeValue;

            if (payloadSize == 0)
                return true;

            if ((payloadSize & 3) != 0)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Payload size is not a multiple of 4, so it cannot be decoded.", LogMessageType.Error));
                return false;
            }

            var payloadOffset = file.FileOffsetFromRva(payloadRva);

            if (!file.TryRead(payloadOffset, payloadSize, out var window))
                return false;

            logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Payload found.", LogMessageType.Debug));

            var data = window.ToArray();
            StubCrypto.Xor(ref data, payloadSize, xorKey);

            if (options.DumpPayloadToDisk)
                StubDump.TryWrite(file.FilePath + ".payload", data, "payload", logService);

            payload = data;
            return true;
        }

        public static bool TryDecryptDrmp(
            PeImage file,
            ulong drmpOffset,
            uint drmpSizeDeclared,
            uint[] encryptionKeys,
            SteamlessOptions options,
            LoggingService logService,
            out byte[] drmp)
        {
            drmp = null;

            try
            {
                if (drmpOffset >= (ulong)file.Length)
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> SteamDRMP.dll offset is outside the file.", LogMessageType.Error));
                    return false;
                }

                var size = Math.Min((long)drmpSizeDeclared, (long)file.Length - (long)drmpOffset);
                size = StubCrypto.AlignToXteaBlocks(size);

                if (!file.TryRead(drmpOffset, size, out var window))
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> SteamDRMP.dll offset is outside the file.", LogMessageType.Error));
                    return false;
                }

                var data = window.ToArray();

                StubCrypto.DecryptDrmp(ref data, (uint)size, encryptionKeys);

                if (options.DumpSteamDrmpToDisk)
                {
                    StubDump.TryWrite(file.FilePath + ".SteamDRMP.dll", data, "SteamDRMP.dll", logService);
                }

                drmp = data;
                return true;
            }
            catch (Exception)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Could not decrypt the SteamDRMP.dll data.", LogMessageType.Error));
                return false;
            }
        }

        /// <summary>
        /// Removes `.bind` and picks the encrypted code section out of what is left. Returns true
        /// with a null section when the caller says the section is not encrypted. The section can have
        /// no data in the file, as when a protector under SteamStub moved the code elsewhere.
        /// </summary>
        public static bool TryRemoveBindAndFindCodeSection(
            PeImage file,
            BindSection bindSection,
            SteamlessOptions options,
            bool encrypted,
            ulong codeSectionRva,
            LoggingService logService,
            out PeSection codeSection)
        {
            codeSection = null;

            if (!bindSection.Remove(file, options, logService))
                return false;

            if (!encrypted)
                return true;

            codeSection = file.FindSectionAtRva(codeSectionRva);
            if (codeSection != null)
                return true;

            logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Could not find the encrypted code section.", LogMessageType.Error));
            return false;
        }

        public static bool TryDecryptCodeSection(
            PeImage file,
            PeSection codeSection,
            bool encrypted,
            ulong encryptedSize,
            byte[] aesKey,
            byte[] aesIv,
            byte[] stolenBlock,
            LoggingService logService)
        {
            if (!encrypted)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Code section is not encrypted.", LogMessageType.Debug));
                return true;
            }

            logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> {codeSection.Name} is the main code section.", LogMessageType.Debug));
            logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> {codeSection.Name} section is encrypted.", LogMessageType.Debug));

            if (!codeSection.HasRawData)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> {codeSection.Name} section is empty, so there is nothing to decrypt.", LogMessageType.Debug));
                return true;
            }

            var sectionData = file.ReadSection(codeSection);
            var sectionOffset = file.FileOffsetFromRva(codeSection.VirtualAddress);

            if (!CodeSectionDecryptor.TryDecrypt(file, stolenBlock, sectionOffset, encryptedSize, sectionData, aesKey, aesIv, logService))
                return false;

            file.ReplaceSection(codeSection, sectionData);
            return true;
        }
    }
}
