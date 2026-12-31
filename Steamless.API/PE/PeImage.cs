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

namespace Steamless.API.PE
{
    using Events;
    using Services;
    using System;
    using System.Collections.Generic;
    using System.IO;

    public sealed class PeImage
    {
        private const int MaxTlsCallbacks = 128;

        private readonly byte[] m_FileHeader;
        private readonly byte[] m_OptionalHeader;
        private readonly byte[] m_FileData;
        private readonly List<PeSection> m_Sections = new List<PeSection>();
        private long m_OverlayOffset = -1;

        private PeImage(string filePath, byte[] fileData, bool is64Bit, byte[] fileHeader, byte[] optionalHeader)
        {
            this.FilePath = filePath;
            this.m_FileData = fileData;
            this.Is64Bit = is64Bit;
            this.m_FileHeader = fileHeader;
            this.m_OptionalHeader = optionalHeader;
        }

        public static PeLoadResult Load(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return PeLoadResult.Failed(PeLoadFailure.FileMissing);

            byte[] data;
            try
            {
                data = File.ReadAllBytes(path);
            }
            catch (Exception)
            {
                return PeLoadResult.Failed(PeLoadFailure.Unreadable);
            }

            const int ntHeadersPrefix = PeConstants.NtSignatureSize + PeConstants.FileHeaderSize;

            if (data.Length < PeConstants.DosHeaderSize + ntHeadersPrefix)
                return PeLoadResult.Failed(PeLoadFailure.TooSmall);

            if (BitConverter.ToUInt16(data, 0) != PeConstants.DosSignature)
                return PeLoadResult.Failed(PeLoadFailure.NotDosExecutable);

            var ntOffset = BitConverter.ToInt32(data, PeConstants.NtHeadersOffsetField);

            if (ntOffset < PeConstants.DosHeaderSize || ntOffset > data.Length - ntHeadersPrefix)
                return PeLoadResult.Failed(PeLoadFailure.BadNtOffset);

            if (BitConverter.ToUInt32(data, ntOffset) != PeConstants.NtSignature)
                return PeLoadResult.Failed(PeLoadFailure.NotPortableExecutable);

            var fileHeader = new byte[PeConstants.FileHeaderSize];
            Array.Copy(data, ntOffset + PeConstants.NtSignatureSize, fileHeader, 0, fileHeader.Length);

            if (BitConverter.ToUInt16(fileHeader, 2) == 0)
                return PeLoadResult.Failed(PeLoadFailure.NoSections);

            var optionalSize = BitConverter.ToUInt16(fileHeader, 16);
            var optionalOffset = ntOffset + ntHeadersPrefix;

            if (optionalSize < 2 || optionalOffset > data.Length - optionalSize)
                return PeLoadResult.Failed(PeLoadFailure.OptionalHeaderOutsideFile);

            var magic = BitConverter.ToUInt16(data, optionalOffset);
            var is64Bit = magic == PeConstants.OptionalHeader64Magic;
            if (!is64Bit && magic != PeConstants.OptionalHeader32Magic)
                return PeLoadResult.Failed(PeLoadFailure.UnsupportedOptionalHeader);

            if (optionalSize < (is64Bit ? PeConstants.OptionalHeader64Size : PeConstants.OptionalHeader32Size))
                return PeLoadResult.Failed(PeLoadFailure.OptionalHeaderTruncated);

            var optionalHeader = new byte[optionalSize];
            Array.Copy(data, optionalOffset, optionalHeader, 0, optionalSize);

            var alignmentOffset = optionalOffset + PeConstants.SectionAlignmentOffset;
            var fileAlignment = BitConverter.ToUInt32(data, optionalOffset + PeConstants.FileAlignmentOffset);
            var sectionAlignment = BitConverter.ToUInt32(data, alignmentOffset);

            if (!IsPowerOfTwo(fileAlignment) || fileAlignment > 0x10000 ||
                !IsPowerOfTwo(sectionAlignment) || sectionAlignment > 0x100000)
                return PeLoadResult.Failed(PeLoadFailure.BadAlignment);

            var image = new PeImage(path, data, is64Bit, fileHeader, optionalHeader);

            var sectionCount = BitConverter.ToUInt16(fileHeader, 2);
            var sectionOffset = optionalOffset + optionalSize;
            if (sectionOffset + (sectionCount * PeConstants.SectionHeaderSize) > data.Length)
                return PeLoadResult.Failed(PeLoadFailure.SectionTableOutsideFile);

            var headerEnd = sectionOffset + (sectionCount * PeConstants.SectionHeaderSize);

            for (var x = 0; x < sectionCount; x++)
            {
                var header = new byte[PeConstants.SectionHeaderSize];
                Array.Copy(data, sectionOffset + (x * PeConstants.SectionHeaderSize), header, 0, header.Length);

                var section = new PeSection(header, data, BitConverter.ToUInt32(header, 20));

                if ((ulong)section.PointerToRawData + section.SizeOfRawData > (ulong)data.Length)
                    return PeLoadResult.Failed(PeLoadFailure.SectionOutsideFile);

                if (section.SizeOfRawData != 0 && section.PointerToRawData < headerEnd)
                    return PeLoadResult.Failed(PeLoadFailure.SectionOverlapsHeaders);

                image.m_Sections.Add(section);
            }

            var endOfSections = image.EndOfSectionBodies(headerEnd);
            if (endOfSections < data.Length)
                image.m_OverlayOffset = endOfSections;

            image.DosStub = BuildDosStub(data, ntOffset);
            image.ReadTlsDirectory(data);

            return PeLoadResult.Loaded(image);
        }

        private long EndOfSectionBodies(long headerEnd)
        {
            var end = headerEnd;
            foreach (var section in this.m_Sections)
            {
                if (section.HasRawData)
                    end = Math.Max(end, (long)section.PointerToRawData + section.SizeOfRawData);
            }

            return end;
        }

        private static byte[] BuildDosStub(byte[] data, int ntOffset)
        {
            var size = ntOffset - PeConstants.DosHeaderSize;
            if (size <= 0)
                return Array.Empty<byte>();

            var stub = new byte[size];
            Array.Copy(data, PeConstants.DosHeaderSize, stub, 0, size);
            return stub;
        }

        private void ReadTlsDirectory(byte[] data)
        {
            var tls = this.TlsTable;
            if (tls.VirtualAddress == 0)
                return;

            var offset = this.FileOffsetFromRva(tls.VirtualAddress);
            var entrySize = this.Is64Bit ? 40 : 24;
            if (!PeHelpers.IsValidRange(data, (long)offset, entrySize))
                return;

            var cursor = (int)offset;
            var pointerSize = this.Is64Bit ? 8 : 4;

            this.TlsDirectory = new PeTlsDirectory
            {
                StartAddressOfRawData = ReadPointer(data, cursor, pointerSize),
                EndAddressOfRawData = ReadPointer(data, cursor + pointerSize, pointerSize),
                AddressOfIndex = ReadPointer(data, cursor + (pointerSize * 2), pointerSize),
                AddressOfCallBacks = ReadPointer(data, cursor + (pointerSize * 3), pointerSize),
                SizeOfZeroFill = BitConverter.ToUInt32(data, cursor + (pointerSize * 4)),
                Characteristics = BitConverter.ToUInt32(data, cursor + (pointerSize * 4) + 4)
            };

            if (this.TlsDirectory.AddressOfCallBacks == 0)
                return;

            var callbacks = this.FileOffsetFromRva(this.RvaFromVa(this.TlsDirectory.AddressOfCallBacks));

            for (var x = 0; x < MaxTlsCallbacks; x++)
            {
                var entry = (long)callbacks + (x * pointerSize);
                if (!PeHelpers.IsValidRange(data, entry, pointerSize))
                    break;

                var callback = ReadPointer(data, (int)entry, pointerSize);
                if (callback == 0)
                    break;

                this.TlsCallbacks.Add(callback);
            }
        }

        private static ulong ReadPointer(byte[] data, int offset, int pointerSize)
        {
            return pointerSize == 8
                ? BitConverter.ToUInt64(data, offset)
                : BitConverter.ToUInt32(data, offset);
        }

        public IReadOnlyList<PeSection> Sections => this.m_Sections;

        public bool HasSection(string name)
        {
            return this.FindSection(name) != null;
        }

        public PeSection FindSection(string name)
        {
            foreach (var section in this.m_Sections)
            {
                if (string.Equals(section.Name, name, StringComparison.OrdinalIgnoreCase))
                    return section;
            }

            return null;
        }

        public PeSection FindSectionAtRva(ulong rva)
        {
            foreach (var section in this.m_Sections)
            {
                var size = section.VirtualSize;
                if (size == 0)
                    size = section.SizeOfRawData;

                if (rva >= section.VirtualAddress && rva < section.VirtualAddress + (ulong)size)
                    return section;
            }

            return null;
        }

        public bool RemoveSection(PeSection section)
        {
            if (!this.m_Sections.Remove(section))
                return false;

            this.NumberOfSections--;
            return true;
        }

        /// <summary>
        /// Aligns every section and recomputes SizeOfImage. <see cref="Save"/> runs this itself.
        /// </summary>
        public void RebuildSections(bool realign = true)
        {
            var sectionAlignment = this.SectionAlignment;
            var fileAlignment = this.FileAlignment;

            for (var x = 0; x < this.m_Sections.Count; x++)
            {
                var section = this.m_Sections[x];

                if (realign)
                {
                    section.VirtualAddress = (uint)Align(section.VirtualAddress, sectionAlignment);
                    section.VirtualSize = (uint)Align(section.VirtualSize, sectionAlignment);
                    section.PointerToRawData = (uint)Align(section.PointerToRawData, fileAlignment);
                    section.SizeOfRawData = (uint)Align(section.SizeOfRawData, fileAlignment);
                }
            }

            if (this.m_Sections.Count == 0)
                return;

            var last = this.m_Sections[this.m_Sections.Count - 1];
            var mappedSize = last.VirtualSize == 0 ? last.SizeOfRawData : last.VirtualSize;

            this.SizeOfImage = (uint)Align(last.VirtualAddress + (ulong)mappedSize, sectionAlignment);
        }

        public bool IsLastSection(PeSection section)
        {
            return this.m_Sections.Count > 0 && this.m_Sections[this.m_Sections.Count - 1] == section;
        }

        public ulong RvaFromVa(ulong va)
        {
            return va - this.ImageBase;
        }

        public ulong FileOffsetFromRva(ulong rva)
        {
            var section = this.FindSectionAtRva(rva);
            if (section == null)
                return rva;

            return rva - section.VirtualAddress + section.PointerToRawData;
        }

        public static ulong Align(ulong value, ulong alignment)
        {
            if (alignment == 0)
                return value;

            var remainder = value % alignment;
            return remainder == 0 ? value : value + alignment - remainder;
        }

        /// <summary>The size of the file the image was read from.</summary>
        public int Length => this.m_FileData.Length;

        /// <summary>
        /// A window onto the file at a file offset, with no copy. Returns false when the range
        /// falls outside the file; a zero size at the end of the file is valid.
        /// </summary>
        public bool TryRead(ulong offset, long count, out ReadOnlyMemory<byte> bytes)
        {
            bytes = default;

            if (count < 0 || count > int.MaxValue)
                return false;

            if (!PeHelpers.IsValidRange(this.m_FileData, (long)offset, count))
                return false;

            bytes = new ReadOnlyMemory<byte>(this.m_FileData, (int)offset, (int)count);
            return true;
        }

        /// <summary>
        /// A copy of a section's body, padded to the file alignment. Changes to the copy reach the
        /// file only through <see cref="ReplaceSection"/>.
        /// </summary>
        public byte[] ReadSection(PeSection section)
        {
            this.RequireOwn(section);
            return section.Read(this.FileAlignment);
        }

        /// <summary>
        /// Stores a body for the next save and takes ownership of the array. A body larger than
        /// the section's aligned size would run into the next section, so it is rejected here
        /// rather than written as a file that parses but will not load.
        /// </summary>
        public void ReplaceSection(PeSection section, byte[] data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            this.RequireOwn(section);

            var limit = section.GetAlignedSize(this.FileAlignment);
            if ((uint)data.Length > limit)
                throw new ArgumentException($"The body is {data.Length} bytes, larger than the section's {limit} bytes.", nameof(data));

            section.Replace(data);
        }

        private void RequireOwn(PeSection section)
        {
            if (section == null)
                throw new ArgumentNullException(nameof(section));

            if (!this.m_Sections.Contains(section))
                throw new ArgumentException("The section does not belong to this image.", nameof(section));
        }

        /// <summary>
        /// Writes the image to <paramref name="path"/>, including any body stored with
        /// <see cref="ReplaceSection"/>, and optionally recomputes the checksum the loader checks.
        /// The write lands in a temp file and replaces the path only when it is complete, so a
        /// failed run cannot leave a truncated result or a half-updated checksum behind.
        /// </summary>
        public bool Save(string path, bool recalculateChecksum, bool realignSections = false)
        {
            var tempPath = path + ".tmp";
            FileStream stream = null;

            try
            {
                this.RebuildSections(realignSections);

                stream = new FileStream(tempPath, FileMode.Create, FileAccess.ReadWrite);

                stream.Write(this.m_FileData, 0, PeConstants.DosHeaderSize);

                if (this.DosStub.Length > 0)
                    stream.Write(this.DosStub, 0, this.DosStub.Length);

                stream.Write(BitConverter.GetBytes(PeConstants.NtSignature), 0, 4);
                stream.Write(this.m_FileHeader, 0, this.m_FileHeader.Length);

                var optionalHeaderOffset = stream.Position;
                stream.Write(this.m_OptionalHeader, 0, this.m_OptionalHeader.Length);

                foreach (var section in this.m_Sections)
                {
                    stream.Write(section.HeaderBytes, 0, PeConstants.SectionHeaderSize);

                    var nextHeaderOffset = stream.Position;
                    stream.Position = section.PointerToRawData;

                    section.WriteTo(stream, this.FileAlignment);

                    stream.Position = nextHeaderOffset;
                }

                stream.Position = stream.Length;
                var overlayStart = stream.Position;
                this.WriteOverlay(stream);

                // The certificate entry is a file offset into the overlay, so it moves by however
                // far the overlay moved. Only the saved bytes change; the header keeps the source
                // offset so a second save computes the same value.
                var certificateTable = this.CertificateTable;
                if (this.m_OverlayOffset >= 0 && certificateTable.Size > 0 &&
                    certificateTable.VirtualAddress >= this.m_OverlayOffset &&
                    certificateTable.VirtualAddress < this.m_FileData.Length)
                {
                    var moved = overlayStart + (certificateTable.VirtualAddress - this.m_OverlayOffset);

                    stream.Position = optionalHeaderOffset + PeConstants.DataDirectoryOffset(this.Is64Bit, PeDirectory.Certificate);
                    stream.Write(BitConverter.GetBytes((uint)moved), 0, 4);
                }

                var checksumOffset = optionalHeaderOffset + PeConstants.CheckSumOffset;
                var checksum = recalculateChecksum ? PeHelpers.ComputePeChecksum(stream, checksumOffset) : 0u;

                stream.Position = checksumOffset;
                stream.Write(BitConverter.GetBytes(checksum), 0, 4);

                stream.Dispose();
                stream = null;
                File.Move(tempPath, path, true);

                return true;
            }
            catch (Exception)
            {
                stream?.Dispose();
                stream = null;

                PeImage.TryDelete(tempPath);
                return false;
            }
            finally
            {
                stream?.Dispose();
            }
        }

        /// <summary>
        /// Repoints the import table when it lived inside a removed `.bind` section. The
        /// certificate table, a file offset into the overlay, is moved by <see cref="Save"/>.
        /// This takes the first table in `.rdata`, which can be an outdated one. The bundled unpackers
        /// match the table against the copy in `.bind` instead; this stays for other plugins.
        /// </summary>
        public void RepairHeaderPointers(ulong removedVa, ulong removedSize, LoggingService logService)
        {
            if (removedSize == 0)
                return;

            var importTable = this.ImportTable;
            if (importTable.VirtualAddress >= removedVa &&
                importTable.VirtualAddress < removedVa + removedSize)
            {
                var rdata = this.FindSection(".rdata");
                if (rdata != null && rdata.HasRawData)
                {
                    var rdataData = this.ReadSection(rdata);
                    var importRva = PeImage.FindImportDescriptorInRdata(rdataData, rdata.VirtualAddress);

                    if (importRva > 0)
                    {
                        importTable.VirtualAddress = importRva;
                        this.ImportTable = importTable;

                        logService.OnAddLogMessage(null, new LogMessageEventArgs($" --> Import table now points to RVA 0x{importRva:X8}", LogMessageType.Debug));
                    }
                }
            }
        }

        private void WriteOverlay(Stream stream)
        {
            if (this.m_OverlayOffset < 0)
                return;

            stream.Write(this.m_FileData, (int)this.m_OverlayOffset, (int)(this.m_FileData.Length - this.m_OverlayOffset));
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception)
            {
            }
        }

        private static uint FindImportDescriptorInRdata(byte[] rdataData, uint rdataRva)
        {
            for (int offset = 0; offset < rdataData.Length - 20; offset += 4)
            {
                var nameRva = BitConverter.ToUInt32(rdataData, offset + 12);
                if (nameRva < rdataRva || nameRva >= rdataRva + rdataData.Length)
                    continue;

                var nameFileOff = nameRva - rdataRva;
                if (nameFileOff >= (uint)rdataData.Length)
                    continue;

                var dllName = System.Text.Encoding.ASCII.GetString(rdataData, (int)nameFileOff, Math.Min(64, rdataData.Length - (int)nameFileOff));
                var nullIdx = dllName.IndexOf('\0');
                if (nullIdx >= 0)
                    dllName = dllName.Substring(0, nullIdx);

                if (!dllName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    continue;

                var origRva = BitConverter.ToUInt32(rdataData, offset);
                var iatRva = BitConverter.ToUInt32(rdataData, offset + 16);
                if (origRva < rdataRva || origRva >= rdataRva + rdataData.Length)
                    continue;
                if (iatRva < rdataRva || iatRva >= rdataRva + rdataData.Length)
                    continue;

                return rdataRva + (uint)offset;
            }

            return 0;
        }

        private static bool IsPowerOfTwo(uint value)
        {
            return value != 0 && (value & (value - 1)) == 0;
        }

        private uint ReadOptionalUInt32(int offset)
        {
            return BitConverter.ToUInt32(this.m_OptionalHeader, offset);
        }

        private void WriteOptionalUInt32(int offset, uint value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, this.m_OptionalHeader, offset, 4);
        }

        public byte[] DosStub { get; set; }

        public string FilePath { get; }

        public bool Is64Bit { get; }

        public ushort NumberOfSections
        {
            get => BitConverter.ToUInt16(this.m_FileHeader, 2);
            set => Array.Copy(BitConverter.GetBytes(value), 0, this.m_FileHeader, 2, 2);
        }

        public uint AddressOfEntryPoint
        {
            get => this.ReadOptionalUInt32(PeConstants.EntryPointOffset);
            set => this.WriteOptionalUInt32(PeConstants.EntryPointOffset, value);
        }

        public uint BaseOfCode => this.ReadOptionalUInt32(PeConstants.BaseOfCodeOffset);

        public ulong ImageBase
        {
            get => this.Is64Bit
                ? BitConverter.ToUInt64(this.m_OptionalHeader, PeConstants.ImageBaseOffset64)
                : this.ReadOptionalUInt32(PeConstants.ImageBaseOffset32);
        }

        public uint SectionAlignment => this.ReadOptionalUInt32(PeConstants.SectionAlignmentOffset);

        public uint FileAlignment => this.ReadOptionalUInt32(PeConstants.FileAlignmentOffset);

        public uint SizeOfImage
        {
            get => this.ReadOptionalUInt32(PeConstants.SizeOfImageOffset);
            set => this.WriteOptionalUInt32(PeConstants.SizeOfImageOffset, value);
        }

        public PeDataDirectory ImportTable
        {
            get => this.ReadDataDirectory(PeDirectory.Import);
            set => this.WriteDataDirectory(PeDirectory.Import, value);
        }

        public PeDataDirectory CertificateTable
        {
            get => this.ReadDataDirectory(PeDirectory.Certificate);
            set => this.WriteDataDirectory(PeDirectory.Certificate, value);
        }

        public PeDataDirectory TlsTable => this.ReadDataDirectory(PeDirectory.Tls);

        public PeTlsDirectory TlsDirectory { get; private set; }

        public List<ulong> TlsCallbacks { get; } = new List<ulong>();

        private PeDataDirectory ReadDataDirectory(PeDirectory directory)
        {
            var offset = PeConstants.DataDirectoryOffset(this.Is64Bit, directory);
            return new PeDataDirectory(this.ReadOptionalUInt32(offset), this.ReadOptionalUInt32(offset + 4));
        }

        private void WriteDataDirectory(PeDirectory directory, PeDataDirectory value)
        {
            var offset = PeConstants.DataDirectoryOffset(this.Is64Bit, directory);
            this.WriteOptionalUInt32(offset, value.VirtualAddress);
            this.WriteOptionalUInt32(offset + 4, value.Size);
        }
    }
}
