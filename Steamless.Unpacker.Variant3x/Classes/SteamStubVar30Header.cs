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

namespace Steamless.Unpacker.Variant3x.Classes
{
    using Common;
    using System.Runtime.InteropServices;

    [StructLayout(LayoutKind.Sequential)]
    public struct SteamStubVar30Header
    {
        public uint XorKey;
        public uint Signature;
        public ulong ImageBase;
        public uint AddressOfEntryPoint;
        public uint BindSectionOffset;
        public uint Unknown0000;
        public uint OriginalEntryPoint;
        public uint Unknown0001;
        public uint PayloadSize;
        public uint DRMPDllOffset;
        public uint DRMPDllSize;
        public uint SteamAppId;
        public uint Flags;
        public uint BindSectionVirtualSize;
        public uint Unknown0002;
        public uint CodeSectionVirtualAddress;
        public uint CodeSectionRawSize;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x20)]
        public byte[] AES_Key;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] AES_IV;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x10)]
        public byte[] CodeSectionStolenData;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 0x04)]
        public uint[] DrmpXteaKeys;

        public uint HasTlsCallback;
        public uint Unknown0004;
        public uint Unknown0005;
        public uint Unknown0006;
        public uint Unknown0007;
        public uint Unknown0008;
        public uint GetModuleHandleA_RVA;
        public uint GetModuleHandleW_RVA;
        public uint LoadLibraryA_RVA;
        public uint LoadLibraryW_RVA;
        public uint GetProcAddress_RVA;
        public uint Unknown0009;
        public uint Unknown0010;
        public uint Unknown0011;

        public Stub3xHeader ToStub3xHeader()
        {
            return new Stub3xHeader
            {
                Signature = this.Signature,
                Flags = this.Flags,
                OriginalEntryPoint = this.OriginalEntryPoint,
                BindSectionOffset = this.BindSectionOffset,
                PayloadSize = this.PayloadSize,
                DRMPDllOffset = this.DRMPDllOffset,
                DRMPDllSize = this.DRMPDllSize,
                XorKey = this.XorKey,
                CodeSectionVirtualAddress = this.CodeSectionVirtualAddress,
                CodeSectionRawSize = this.CodeSectionRawSize,
                AES_Key = this.AES_Key,
                AES_IV = this.AES_IV,
                CodeSectionStolenData = this.CodeSectionStolenData,
                DrmpXteaKeys = this.DrmpXteaKeys,
                RepairsTlsCallback = this.HasTlsCallback == 1,
            };
        }
    }
}
