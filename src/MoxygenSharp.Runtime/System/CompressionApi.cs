using global::System.Buffers.Binary;
using global::System.IO;
using global::System.IO.Compression;

namespace Apex.System;

public static partial class Compression
{
    public enum Level { DEFAULT_LEVEL, NO_COMPRESSION, BEST_SPEED, BEST_COMPRESSION }
    public enum Method { STORED, DEFLATED }

    public class ZipException : Exception
    {
        public ZipException() { }
        public ZipException(string message) : base(message) { }
        public ZipException(global::System.Exception inner) : base(inner) { }
        public ZipException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public partial class ZipEntry
    {
        private readonly string name, comment;
        private readonly long compressed, uncompressed;
        private readonly Method method;
        private readonly Datetime modified;
        private readonly byte[] content;

        internal ZipEntry(string name, string comment, long compressed, long uncompressed, Method method, Datetime modified, byte[] content)
        {
            this.content = content;
            this.name = name; this.comment = comment; this.compressed = compressed;
            this.uncompressed = uncompressed; this.method = method; this.modified = modified;
        }

        public string getName() => name;

        public string MxName() => getName();
        public string getComment() => comment;
        public long getCompressedSize() => compressed;
        public long getUncompressedSize() => uncompressed;
        public Method getMethod() => method;
        public Datetime getLastModifiedTime() => modified;
        public Blob getContent() => new(content);
    }

    public partial class ZipWriter
    {
        private readonly global::System.Collections.Generic.List<(string Name, byte[] Data)> entries = new();
        private Level level = Level.BEST_SPEED;
        private Method method = Method.DEFLATED;

        public ZipEntry addEntry(string entryName, Blob data)
        {
            var bytes = Bytes(entryName, data);
            if (entries.Any(e => e.Name == entryName)) throw new ZipException($"Duplicate entry \"{entryName}\" specified");
            entries.Add((entryName, bytes));
            return wide24DAdded[entryName] = new ZipEntry(entryName, null, -1, bytes.Length, method, Datetime.now(), bytes);
        }

        public void removeEntry(string entryName)
        {
            if (entries.RemoveAll(e => e.Name == entryName) == 0) throw new ZipException($"Entry \"{entryName}\" not found");
        }

        public List<ZipEntry> getEntries() => new(entries.Select(e => wide24DAdded[e.Name]));
        public Level getLevel() => level;
        public void setLevel(Level level) => this.level = level;
        public Method getMethod() => method;
        public void setMethod(Method method) => this.method = method;

        public Blob getArchive()
        {
            var compression = method == Method.STORED ? CompressionLevel.NoCompression : level switch
            {
                Level.NO_COMPRESSION => CompressionLevel.NoCompression,
                Level.BEST_SPEED => CompressionLevel.Fastest,
                Level.BEST_COMPRESSION => CompressionLevel.SmallestSize,
                _ => CompressionLevel.Optimal
            };
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (var (name, data) in entries)
                {
                    using var target = zip.CreateEntry(name, compression).Open();
                    target.Write(data, 0, data.Length);
                }
            }

            return new Blob(stream.ToArray());
        }
    }

    public class ZipReader
    {
        private readonly global::System.Collections.Generic.List<ZipEntry> entries = new();
        private readonly Dictionary<string, (ZipEntry Entry, byte[] Data)> byName = new(StringComparer.Ordinal);

        public ZipReader(Blob data)
        {
            if (data == null) throw new ZipException("Could not load Zip Error reading Zip content from SeekableInMemoryByteChannel");
            var bytes = data.bytes();
            try
            {
                using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
                var methods = Methods(bytes);
                var i = 0;
                foreach (var e in zip.Entries)
                {
                    using var source = e.Open();
                    using var copy = new MemoryStream();
                    source.CopyTo(copy);
                    var method = i < methods.Count ? methods[i] : Method.DEFLATED;
                    i++;
                    var entry = new ZipEntry(e.FullName, e.Comment ?? "", e.CompressedLength, e.Length, method, new Datetime(e.LastWriteTime.UtcDateTime), copy.ToArray());
                    entries.Add(entry);
                    byName[e.FullName] = (entry, copy.ToArray());
                }
            }
            catch (global::System.Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
            {
                throw new ZipException("Could not load Zip Error reading Zip content from SeekableInMemoryByteChannel", ex);
            }
        }

        // Compression methods from the central directory, which ZipArchiveEntry does not expose.
        private static global::System.Collections.Generic.List<Method> Methods(byte[] b)
        {
            var result = new global::System.Collections.Generic.List<Method>();
            var end = b.Length - 22;
            while (end >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(end)) != 0x06054b50) end--;
            if (end < 0) return result;
            var at = (long)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(end + 16));
            while (at + 46 <= b.Length && BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)at)) == 0x02014b50)
            {
                var h = b.AsSpan((int)at);
                result.Add(BinaryPrimitives.ReadUInt16LittleEndian(h[10..]) == 0 ? Method.STORED : Method.DEFLATED);
                at += 46 + BinaryPrimitives.ReadUInt16LittleEndian(h[28..]) + BinaryPrimitives.ReadUInt16LittleEndian(h[30..]) + BinaryPrimitives.ReadUInt16LittleEndian(h[32..]);
            }

            return result;
        }

        public List<ZipEntry> getEntries() => new(entries);

        // Salesforce returns a list whose contains and indexOf never find an entry.
        public List<string> getEntryNames() => new(entries.Select(e => e.getName())) { OpaqueSearch = true };

        public Map<string, ZipEntry> getEntriesMap()
        {
            var map = new Map<string, ZipEntry>();
            foreach (var e in entries) map.put(e.getName(), e);
            return map;
        }

        public ZipEntry getEntry(string name) => name != null && byName.TryGetValue(name, out var e) ? e.Entry : null;

        public Blob extract(string name) =>
            name != null && byName.TryGetValue(name, out var e) ? new Blob(e.Data) : throw new NullPointerException(ApexExceptions.NullMessage);

        public Blob extract(ZipEntry entry) => extract(entry?.getName());
    }
}
