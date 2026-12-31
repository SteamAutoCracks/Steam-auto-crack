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

    /// <summary>
    /// Finds a protector applied on top of SteamStub. Its layer has to come off first. WinLicense
    /// and Themida erase the import names and restore them at run time, so skipping to the original
    /// entry point crashes the game. SecuROM takes over the entry point, which hides the stub header.
    /// </summary>
    public static class WrappingProtector
    {
        private static readonly (string Section, string Name)[] Known =
        {
            (".winlice", "WinLicense"),
            (".themida", "Themida"),
            (".securom", "SecuROM"),
        };

        /// <summary>
        /// Returns the protector's name, or null when nothing wraps the stub. Packers append their
        /// sections, so one that sits before `.bind` was applied first and SteamStub is the outer layer.
        /// </summary>
        public static string Find(PeImage file)
        {
            var bind = file.FindSection(".bind");
            if (bind == null)
                return null;

            foreach (var (sectionName, name) in Known)
            {
                var section = file.FindSection(sectionName);
                if (section != null && section.VirtualAddress > bind.VirtualAddress)
                    return name;
            }

            return null;
        }
    }
}
