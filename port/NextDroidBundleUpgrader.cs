using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NextDroid
{
    /// <summary>
    /// Upgrades Unity 5.2.4f1 (format v15) UnityRaw AssetBundles in-memory for Unity 2022.3 compatibility.
    /// Specifically migrates MeshRenderer (classID 23) static batching metadata from Unity 5.2's
    /// vector&lt;uint&gt; m_SubsetIndices to Unity 5.5+/2022's StaticBatchInfo m_StaticBatchInfo
    /// { UInt16 firstSubMesh; UInt16 subMeshCount; }, restoring every static-batched scene submesh
    /// (ground, cliffs, buildings, trees, grass, indoor floors/walls/ceilings, props).
    /// </summary>
    public static class NextDroidBundleUpgrader
    {
        private struct TypeTreeNode
        {
            public ushort Version;
            public byte Level;
            public byte IsArray;
            public uint TypeOffset;
            public uint NameOffset;
            public int ByteSize;
            public int Index;
            public uint MetaFlag;
        }

        private struct ObjectEntry
        {
            public long PathID;
            public uint ByteStart;
            public uint ByteSize;
            public int TypeID;
            public ushort ClassID;
            public ushort IsDestroyed;
            public byte Stripped;
        }

        private static void PatchPsp2ToAndroidInPlace(byte[] data)
        {
            // Patch "5.2.4f1\0" followed by uint32 30 (PSP2) -> 13 (Android) for raw bundles loaded outside CriFsBinder (e.g., DLCs).
            int limit = data.Length - 12;
            for (int i = 32; i <= limit; i++)
            {
                if (data[i] == (byte)'5' && data[i + 1] == (byte)'.' && data[i + 2] == (byte)'2' &&
                    data[i + 3] == (byte)'.' && data[i + 4] == (byte)'4' && data[i + 5] == (byte)'f' &&
                    data[i + 6] == (byte)'1' && data[i + 7] == 0)
                {
                    if (data[i + 8] == 30 && data[i + 9] == 0 && data[i + 10] == 0 && data[i + 11] == 0)
                    {
                        data[i + 8] = 13; // BuildTarget.Android
                        i += 11;
                    }
                }
            }
        }

        public static byte[] UpgradeIfNeeded(byte[] raw, string pathHint)
        {
            if (raw == null || raw.Length < 64) return raw;
            // Check "UnityRaw\0"
            if (raw[0] != 'U' || raw[1] != 'n' || raw[2] != 'i' || raw[3] != 't' ||
                raw[4] != 'y' || raw[5] != 'R' || raw[6] != 'a' || raw[7] != 'w' || raw[8] != 0)
            {
                return raw;
            }

            PatchPsp2ToAndroidInPlace(raw);

            try
            {
                return UpgradeUnityRaw(raw, pathHint);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[NextDroidBundle] Upgrade fallback on '" + pathHint + "': " + ex.Message);
                return raw;
            }
        }

        private static uint ReadU32BE(byte[] b, int o)
        {
            return ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];
        }

        private static void WriteU32BE(byte[] b, int o, uint v)
        {
            b[o] = (byte)(v >> 24);
            b[o + 1] = (byte)(v >> 16);
            b[o + 2] = (byte)(v >> 8);
            b[o + 3] = (byte)(v & 0xFF);
        }

        private static uint ReadU32LE(byte[] b, int o)
        {
            return (uint)b[o] | ((uint)b[o + 1] << 8) | ((uint)b[o + 2] << 16) | ((uint)b[o + 3] << 24);
        }

        private static int ReadI32LE(byte[] b, int o) => unchecked((int)ReadU32LE(b, o));

        private static ushort ReadU16LE(byte[] b, int o)
        {
            return (ushort)(b[o] | (b[o + 1] << 8));
        }

        private static long ReadI64LE(byte[] b, int o)
        {
            uint lo = ReadU32LE(b, o);
            uint hi = ReadU32LE(b, o + 4);
            return unchecked((long)(((ulong)hi << 32) | lo));
        }

        private static void WriteU16LE(Stream s, ushort v)
        {
            s.WriteByte((byte)(v & 0xFF));
            s.WriteByte((byte)(v >> 8));
        }

        private static void WriteU32LE(Stream s, uint v)
        {
            s.WriteByte((byte)(v & 0xFF));
            s.WriteByte((byte)((v >> 8) & 0xFF));
            s.WriteByte((byte)((v >> 16) & 0xFF));
            s.WriteByte((byte)((v >> 24) & 0xFF));
        }

        private static void WriteI32LE(Stream s, int v) => WriteU32LE(s, unchecked((uint)v));

        private static void WriteI64LE(Stream s, long v)
        {
            ulong u = unchecked((ulong)v);
            WriteU32LE(s, (uint)(u & 0xFFFFFFFFUL));
            WriteU32LE(s, (uint)(u >> 32));
        }

        private static void WriteU32BE(Stream s, uint v)
        {
            s.WriteByte((byte)(v >> 24));
            s.WriteByte((byte)((v >> 16) & 0xFF));
            s.WriteByte((byte)((v >> 8) & 0xFF));
            s.WriteByte((byte)(v & 0xFF));
        }

        private static int FindNull(byte[] b, int start)
        {
            for (int i = start; i < b.Length; i++)
            {
                if (b[i] == 0) return i;
            }
            return -1;
        }

        private static string ReadLocalString(byte[] strBuf, uint off)
        {
            if ((off & 0x80000000u) != 0) return null;
            int idx = (int)off;
            if (idx < 0 || idx >= strBuf.Length) return null;
            int end = FindNull(strBuf, idx);
            if (end < 0) return null;
            return Encoding.ASCII.GetString(strBuf, idx, end - idx);
        }

        private static byte[] UpgradeUnityRaw(byte[] raw, string pathHint)
        {
            int pos = FindNull(raw, 0) + 1; // after "UnityRaw\0"
            uint fmt = ReadU32BE(raw, pos);
            if (fmt != 3) return raw;
            pos += 4;
            int pEnd = FindNull(raw, pos);
            if (pEnd < 0) return raw;
            pos = pEnd + 1;
            int eEnd = FindNull(raw, pos);
            if (eEnd < 0) return raw;
            pos = eEnd + 1;

            int minStreamPos = pos;
            uint headerSize = ReadU32BE(raw, pos + 4);
            uint levelCount = ReadU32BE(raw, pos + 12);
            int levelsPos = pos + 16;
            int completeSizePos = levelsPos + (int)levelCount * 8;
            if (headerSize >= (uint)raw.Length || completeSizePos + 9 > (int)headerSize) return raw;

            // Parse subfile directory at headerSize
            int dirPos = (int)headerSize;
            uint fileCount = ReadU32BE(raw, dirPos);
            dirPos += 4;
            if (fileCount == 0 || fileCount > 256) return raw;

            var names = new string[fileCount];
            var oldOffsets = new uint[fileCount];
            var oldSizes = new uint[fileCount];
            for (int i = 0; i < fileCount; i++)
            {
                int nEnd = FindNull(raw, dirPos);
                if (nEnd < 0 || nEnd + 9 > raw.Length) return raw;
                names[i] = Encoding.ASCII.GetString(raw, dirPos, nEnd - dirPos);
                dirPos = nEnd + 1;
                oldOffsets[i] = ReadU32BE(raw, dirPos);
                oldSizes[i] = ReadU32BE(raw, dirPos + 4);
                dirPos += 8;
            }
            int dirEndRel = dirPos - (int)headerSize;

            // Try upgrading each subfile
            var subfiles = new byte[fileCount][];
            bool anyChanged = false;
            int totalStaticBatched = 0;
            int totalMeshRenderers = 0;
            for (int i = 0; i < fileCount; i++)
            {
                int absOff = (int)headerSize + (int)oldOffsets[i];
                int sz = (int)oldSizes[i];
                if (absOff < 0 || sz < 0 || absOff + sz > raw.Length) return raw;
                byte[] slice = new byte[sz];
                Buffer.BlockCopy(raw, absOff, slice, 0, sz);

                int mrCnt, sbCnt;
                byte[] upgraded = UpgradeSerializedFileV15(slice, out mrCnt, out sbCnt);
                if (upgraded != null)
                {
                    subfiles[i] = upgraded;
                    anyChanged = true;
                    totalMeshRenderers += mrCnt;
                    totalStaticBatched += sbCnt;
                }
                else
                {
                    subfiles[i] = slice;
                }
            }

            if (!anyChanged) return raw;

            // Rebuild UnityRaw container with updated offsets and sizes
            using (var ms = new MemoryStream(raw.Length + 512))
            {
                // Copy outer header (0..headerSize)
                ms.Write(raw, 0, (int)headerSize);

                // Compute new subfile offsets relative to headerSize
                var newOffsets = new uint[fileCount];
                uint curRel = (uint)((dirEndRel + 3) & ~3);
                for (int i = 0; i < fileCount; i++)
                {
                    curRel = (curRel + 3u) & ~3u;
                    newOffsets[i] = curRel;
                    curRel += (uint)subfiles[i].Length;
                }

                // Write directory at headerSize
                WriteU32BE(ms, fileCount);
                for (int i = 0; i < fileCount; i++)
                {
                    byte[] nb = Encoding.ASCII.GetBytes(names[i]);
                    ms.Write(nb, 0, nb.Length);
                    ms.WriteByte(0);
                    WriteU32BE(ms, newOffsets[i]);
                    WriteU32BE(ms, (uint)subfiles[i].Length);
                }

                // Write each subfile at headerSize + newOffsets[i]
                for (int i = 0; i < fileCount; i++)
                {
                    int targetPos = (int)headerSize + (int)newOffsets[i];
                    while (ms.Position < targetPos) ms.WriteByte(0);
                    ms.Write(subfiles[i], 0, subfiles[i].Length);
                }

                byte[] result = ms.ToArray();
                uint totalLen = (uint)result.Length;
                uint payloadLen = totalLen - headerSize;
                WriteU32BE(result, minStreamPos, totalLen);
                for (int l = 0; l < levelCount; l++)
                {
                    WriteU32BE(result, levelsPos + l * 8, payloadLen);
                    WriteU32BE(result, levelsPos + l * 8 + 4, payloadLen);
                }
                WriteU32BE(result, completeSizePos, totalLen);

                Debug.Log(string.Format(
                    "[NextDroidBundle] Upgraded StaticBatchInfo in '{0}': {1}/{2} MeshRenderers ({3} -> {4} B)",
                    pathHint, totalStaticBatched, totalMeshRenderers, raw.Length, result.Length));
                return result;
            }
        }

        private static byte[] UpgradeSerializedFileV15(byte[] data, out int mrCount, out int staticBatchedCount)
        {
            mrCount = 0;
            staticBatchedCount = 0;
            if (data.Length < 48) return null;

            uint oldMetaSize = ReadU32BE(data, 0);
            uint oldFileSize = ReadU32BE(data, 4);
            uint version = ReadU32BE(data, 8);
            uint oldDataOffset = ReadU32BE(data, 12);
            byte endian = data[16];

            if (version != 15 || endian != 0 || oldFileSize != (uint)data.Length ||
                oldDataOffset >= (uint)data.Length || 20u + oldMetaSize > oldDataOffset)
            {
                return null;
            }

            int pos = 20;
            int vEnd = FindNull(data, pos);
            if (vEnd < 0 || vEnd - pos > 32) return null;
            string engVer = Encoding.ASCII.GetString(data, pos, vEnd - pos);
            if (!engVer.StartsWith("5.")) return null;
            pos = vEnd + 1;

            uint platform = ReadU32LE(data, pos);
            byte hasTypeTree = data[pos + 4];
            pos += 5;
            if (hasTypeTree == 0) return null;

            uint typeCount = ReadU32LE(data, pos);
            pos += 4;
            if (typeCount == 0 || typeCount > 4096) return null;

            // Parse types & check if classID == 23 has m_SubsetIndices
            int typesStart = pos;
            bool foundUpgradeTarget = false, hasGuiLayer = false;
            var newTypesStream = new MemoryStream((int)oldMetaSize + 256);

            for (int t = 0; t < typeCount; t++)
            {
                int classID = ReadI32LE(data, pos);
                if (classID == 92) hasGuiLayer = true;
                WriteI32LE(newTypesStream, classID);
                pos += 4;

                int hashLen = (classID < 0) ? 32 : 16;
                newTypesStream.Write(data, pos, hashLen);
                pos += hashLen;

                uint nodeCount = ReadU32LE(data, pos);
                uint strBufSize = ReadU32LE(data, pos + 4);
                pos += 8;

                int nodesStart = pos;
                int strStart = pos + (int)nodeCount * 24;
                int typeEnd = strStart + (int)strBufSize;
                if (typeEnd > data.Length) return null;

                if (classID == 23 && nodeCount > 4)
                {
                    var nodes = new List<TypeTreeNode>((int)nodeCount);
                    for (int ni = 0; ni < nodeCount; ni++)
                    {
                        int no = nodesStart + ni * 24;
                        nodes.Add(new TypeTreeNode
                        {
                            Version = ReadU16LE(data, no),
                            Level = data[no + 2],
                            IsArray = data[no + 3],
                            TypeOffset = ReadU32LE(data, no + 4),
                            NameOffset = ReadU32LE(data, no + 8),
                            ByteSize = ReadI32LE(data, no + 12),
                            Index = ReadI32LE(data, no + 16),
                            MetaFlag = ReadU32LE(data, no + 20)
                        });
                    }

                    byte[] oldStr = new byte[strBufSize];
                    Buffer.BlockCopy(data, strStart, oldStr, 0, (int)strBufSize);

                    int subIdx = -1;
                    for (int ni = 0; ni < nodes.Count; ni++)
                    {
                        string nm = ReadLocalString(oldStr, nodes[ni].NameOffset);
                        if (nm == "m_SubsetIndices")
                        {
                            subIdx = ni;
                            break;
                        }
                    }

                    if (subIdx >= 0)
                    {
                        // Count m_SubsetIndices subtree (node subIdx + all children with level > parentLevel)
                        byte parentLevel = nodes[subIdx].Level;
                        int endSub = subIdx + 1;
                        while (endSub < nodes.Count && nodes[endSub].Level > parentLevel)
                        {
                            endSub++;
                        }

                        // Append new strings to local string buffer
                        var strMs = new MemoryStream(oldStr.Length + 96);
                        strMs.Write(oldStr, 0, oldStr.Length);
                        uint offTypeSbi = AppendAsciiZ(strMs, "StaticBatchInfo");
                        uint offNameSbi = AppendAsciiZ(strMs, "m_StaticBatchInfo");
                        uint offTypeU16 = AppendAsciiZ(strMs, "UInt16");
                        uint offNameFirst = AppendAsciiZ(strMs, "firstSubMesh");
                        uint offNameCount = AppendAsciiZ(strMs, "subMeshCount");
                        byte[] newStr = strMs.ToArray();

                        var upgradedNodes = new List<TypeTreeNode>(nodes.Count);
                        for (int ni = 0; ni < subIdx; ni++) upgradedNodes.Add(nodes[ni]);

                        upgradedNodes.Add(new TypeTreeNode
                        {
                            Version = 1,
                            Level = parentLevel,
                            IsArray = 0,
                            TypeOffset = offTypeSbi,
                            NameOffset = offNameSbi,
                            ByteSize = 4,
                            Index = 0,
                            MetaFlag = 0
                        });
                        upgradedNodes.Add(new TypeTreeNode
                        {
                            Version = 1,
                            Level = (byte)(parentLevel + 1),
                            IsArray = 0,
                            TypeOffset = offTypeU16,
                            NameOffset = offNameFirst,
                            ByteSize = 2,
                            Index = 0,
                            MetaFlag = 0
                        });
                        upgradedNodes.Add(new TypeTreeNode
                        {
                            Version = 1,
                            Level = (byte)(parentLevel + 1),
                            IsArray = 0,
                            TypeOffset = offTypeU16,
                            NameOffset = offNameCount,
                            ByteSize = 2,
                            Index = 0,
                            MetaFlag = 0
                        });

                        for (int ni = endSub; ni < nodes.Count; ni++) upgradedNodes.Add(nodes[ni]);

                        WriteU32LE(newTypesStream, (uint)upgradedNodes.Count);
                        WriteU32LE(newTypesStream, (uint)newStr.Length);
                        for (int ni = 0; ni < upgradedNodes.Count; ni++)
                        {
                            var nd = upgradedNodes[ni];
                            WriteU16LE(newTypesStream, nd.Version);
                            newTypesStream.WriteByte(nd.Level);
                            newTypesStream.WriteByte(nd.IsArray);
                            WriteU32LE(newTypesStream, nd.TypeOffset);
                            WriteU32LE(newTypesStream, nd.NameOffset);
                            WriteI32LE(newTypesStream, nd.ByteSize);
                            WriteI32LE(newTypesStream, ni);
                            WriteU32LE(newTypesStream, nd.MetaFlag);
                        }
                        newTypesStream.Write(newStr, 0, newStr.Length);
                        foundUpgradeTarget = true;
                        pos = typeEnd;
                        continue;
                    }
                }

                // Unmodified type: copy verbatim
                WriteU32LE(newTypesStream, nodeCount);
                WriteU32LE(newTypesStream, strBufSize);
                newTypesStream.Write(data, nodesStart, typeEnd - nodesStart);
                pos = typeEnd;
            }

            if (!foundUpgradeTarget && !hasGuiLayer) return null;

            // Parse object table
            uint objCount = ReadU32LE(data, pos);
            pos += 4;
            var entries = new ObjectEntry[objCount];
            for (int i = 0; i < objCount; i++)
            {
                pos = (pos + 3) & ~3;
                entries[i] = new ObjectEntry
                {
                    PathID = ReadI64LE(data, pos),
                    ByteStart = ReadU32LE(data, pos + 8),
                    ByteSize = ReadU32LE(data, pos + 12),
                    TypeID = ReadI32LE(data, pos + 16),
                    ClassID = ReadU16LE(data, pos + 20),
                    IsDestroyed = ReadU16LE(data, pos + 22),
                    Stripped = data[pos + 24]
                };
                pos += 25;
            }

            // v15 uses path IDs, not object table indices. Remove obsolete GUI
            // layers together with the owning GameObject component references.
            var obsolete = new HashSet<long>();
            if (hasGuiLayer)
            {
                foreach (var entry in entries)
                    if (entry.ClassID == 92) obsolete.Add(entry.PathID);
                entries = Array.FindAll(entries, e => e.ClassID != 92);
                objCount = (uint)entries.Length;
            }

            int metaEnd = 20 + (int)oldMetaSize;
            int tailLen = metaEnd - pos;
            if (tailLen < 0) return null;
            byte[] metaTail = new byte[tailLen];
            Buffer.BlockCopy(data, pos, metaTail, 0, tailLen);

            // Rewrite object data blobs (converting classID 23 m_SubsetIndices -> m_StaticBatchInfo)
            var dataMs = new MemoryStream(data.Length);
            for (int i = 0; i < objCount; i++)
            {
                // Align every object to 8 bytes in the data section
                while ((dataMs.Position & 7L) != 0) dataMs.WriteByte(0);
                uint newStart = (uint)dataMs.Position;

                int srcOff = (int)oldDataOffset + (int)entries[i].ByteStart;
                int srcSz = (int)entries[i].ByteSize;
                if (srcOff < 0 || srcSz < 0 || srcOff + srcSz > data.Length) return null;

                if (entries[i].ClassID == 1 && obsolete.Count > 0 && srcSz >= 4)
                {
                    int count = ReadI32LE(data, srcOff);
                    if (count < 0 || count > (srcSz - 4) / 16) return null;
                    int dst = srcOff + 4;
                    for (int c = 0; c < count; c++)
                    {
                        int at = srcOff + 4 + 16*c;
                        if (ReadI32LE(data, at) == 92 && ReadI32LE(data, at+4) == 0 &&
                            obsolete.Contains(ReadI64LE(data, at+8))) continue;
                        if (dst != at) Buffer.BlockCopy(data, at, data, dst, 16);
                        dst += 16;
                    }
                    int end = srcOff + 4 + count*16;
                    if (dst != end)
                    {
                        WriteI32LE(dataMs, (dst-srcOff-4)/16);
                        dataMs.Write(data, srcOff+4, dst-srcOff-4);
                        dataMs.Write(data, end, srcOff+srcSz-end);
                        entries[i].ByteStart = newStart;
                        entries[i].ByteSize = (uint)(dataMs.Position-newStart);
                        continue;
                    }
                }

                if (foundUpgradeTarget && entries[i].ClassID == 23 && srcSz >= 64)
                {
                    mrCount++;
                    uint matCount = ReadU32LE(data, srcOff + 56);
                    int subOffRel = 60 + (int)matCount * 12;
                    if (matCount <= 256 && subOffRel + 4 <= srcSz)
                    {
                        uint subCount = ReadU32LE(data, srcOff + subOffRel);
                        int oldSubBytes = 4 + (int)subCount * 4;
                        if (subCount <= 1024 && subOffRel + oldSubBytes <= srcSz)
                        {
                            ushort firstSub = (subCount > 0) ? (ushort)ReadU32LE(data, srcOff + subOffRel + 4) : (ushort)0;
                            ushort subCntU16 = (ushort)subCount;
                            if (subCntU16 > 0) staticBatchedCount++;

                            dataMs.Write(data, srcOff, subOffRel);
                            WriteU16LE(dataMs, firstSub);
                            WriteU16LE(dataMs, subCntU16);
                            int afterSubRel = subOffRel + oldSubBytes;
                            dataMs.Write(data, srcOff + afterSubRel, srcSz - afterSubRel);

                            entries[i].ByteStart = newStart;
                            entries[i].ByteSize = (uint)(dataMs.Position - newStart);
                            continue;
                        }
                    }
                }

                dataMs.Write(data, srcOff, srcSz);
                entries[i].ByteStart = newStart;
                entries[i].ByteSize = (uint)srcSz;
            }

            // Assemble new metadata section
            var metaMs = new MemoryStream((int)oldMetaSize + 256);
            byte[] engBytes = Encoding.ASCII.GetBytes(engVer);
            metaMs.Write(engBytes, 0, engBytes.Length);
            metaMs.WriteByte(0);
            WriteU32LE(metaMs, platform);
            metaMs.WriteByte(1); // hasTypeTree
            WriteU32LE(metaMs, typeCount);
            byte[] newTypesBytes = newTypesStream.ToArray();
            metaMs.Write(newTypesBytes, 0, newTypesBytes.Length);
            WriteU32LE(metaMs, objCount);
            for (int i = 0; i < objCount; i++)
            {
                // NOTE: align4 in SerializedFile is relative to start of file (20 + metaMs.Position)!
                while (((20L + metaMs.Position) & 3L) != 0) metaMs.WriteByte(0);
                WriteI64LE(metaMs, entries[i].PathID);
                WriteU32LE(metaMs, entries[i].ByteStart);
                WriteU32LE(metaMs, entries[i].ByteSize);
                WriteI32LE(metaMs, entries[i].TypeID);
                WriteU16LE(metaMs, entries[i].ClassID);
                WriteU16LE(metaMs, entries[i].IsDestroyed);
                metaMs.WriteByte(entries[i].Stripped);
            }
            metaMs.Write(metaTail, 0, metaTail.Length);

            byte[] metaBytes = metaMs.ToArray();
            byte[] dataBytes = dataMs.ToArray();
            uint newMetaSize = (uint)metaBytes.Length;
            uint newDataOffset = (uint)((20 + metaBytes.Length + 15) & ~15);
            uint newFileSize = newDataOffset + (uint)dataBytes.Length;

            byte[] outFile = new byte[newFileSize];
            WriteU32BE(outFile, 0, newMetaSize);
            WriteU32BE(outFile, 4, newFileSize);
            WriteU32BE(outFile, 8, 15u);
            WriteU32BE(outFile, 12, newDataOffset);
            outFile[16] = 0;
            Buffer.BlockCopy(metaBytes, 0, outFile, 20, metaBytes.Length);
            Buffer.BlockCopy(dataBytes, 0, outFile, (int)newDataOffset, dataBytes.Length);
            return outFile;
        }

        private static uint AppendAsciiZ(MemoryStream ms, string s)
        {
            uint off = (uint)ms.Position;
            byte[] b = Encoding.ASCII.GetBytes(s);
            ms.Write(b, 0, b.Length);
            ms.WriteByte(0);
            return off;
        }
    }
}
