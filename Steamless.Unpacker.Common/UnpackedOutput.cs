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
    using System.IO;
    using API.Events;
    using API.Model;
    using API.PE;
    using API.Services;

    public static class UnpackedOutput
    {
        /// <summary>
        /// Puts `.unpacked` before the extension: `Game.exe` becomes `Game.unpacked.exe` and
        /// `Game.bin` becomes `Game.unpacked.bin`.
        /// </summary>
        public static string PathFor(string inputPath)
        {
            var extension = Path.GetExtension(inputPath);
            return inputPath[..^extension.Length] + ".unpacked" + extension;
        }

        public static bool Write(
            PeImage file,
            uint entryPoint,
            SteamlessOptions options,
            LoggingService logService)
        {
            if (options.ZeroDosStubData && file.DosStub.Length > 0)
                file.DosStub = new byte[file.DosStub.Length];

            file.RebuildSections(!options.DontRealignSections);
            file.AddressOfEntryPoint = entryPoint;

            var path = UnpackedOutput.PathFor(file.FilePath);
            if (!file.Save(path, options.RecalculateFileChecksum, realignSections: !options.DontRealignSections))
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs(" --> Could not write the unpacked file.", LogMessageType.Error));
                return false;
            }

            logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> Saved unpacked file: {path}", LogMessageType.Success));
            return true;
        }
    }
}
