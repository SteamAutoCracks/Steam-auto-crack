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

namespace Steamless.Unpacker.Variant10.x86.Classes
{
    using System.Runtime.InteropServices;

    [StructLayout(LayoutKind.Sequential)]
    public struct SteamStub32Var10Header
    {
        public uint GetModuleHandleA_idata;
        public uint GetProcAddress_idata;
        public uint BindFunction;
        public uint BindCodeSize;
        public uint Checksum;
        public uint AppId;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x08)]
        public byte[] SteamAppIDString;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_kernel32dll;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_user32dll;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_shell32dll;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_loadlibraryexa;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_freelibrary;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_messageboxa;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x18)]
        public byte[] str_getmodulefilenamea;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_lstrlena;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_lstrcata;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_exitprocess;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_shellexecutea;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_steamerror;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_steamdll;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x18)]
        public byte[] str_steamisappsubscribed;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_steamstartup;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] str_steamcleanup;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x20)]
        public byte[] str_failedtofindsteam;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x20)]
        public byte[] str_failedtoloadsteam;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x18)]
        public byte[] str_steamstoreurl;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x18)]
        public byte[] str_steamrunurl;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x08)]
        public byte[] str_open;
    }
}
