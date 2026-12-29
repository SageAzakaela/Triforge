using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Triforge.Editor.Engine;

internal static partial class ExternalAssetImport
{
    // The API tolerates short tile arrays as empty cells. An editor import must reject truncation instead.
    private static List<string> InspectTiledMap(string path)
    {
        var notes = new List<string>();
        string text = File.ReadAllText(path);
        try
        {
            if (text.AsSpan().TrimStart().StartsWith("{"))
            {
                var root = JsonNode.Parse(text).AsObject();
                foreach (var layer in JsonLayers(root))
                {
                    string name = (string)layer["name"] ?? "unnamed", type = (string)layer["type"];
                    if (type is not ("tilelayer" or "objectgroup" or "imagelayer" or "group"))
                        notes.Add($"Layer '{name}' has unsupported type '{type}' and is skipped.");
                    if (type != "tilelayer") continue;
                    string encoding = (string)layer["encoding"] ?? "csv", compression = (string)layer["compression"] ?? "";
                    var chunks = layer["chunks"] as JsonArray;
                    foreach (var part in chunks == null ? new[] { layer } : chunks.OfType<JsonObject>())
                    {
                        int width = (int?)part["width"] ?? (int?)root["width"] ?? 0;
                        int height = (int?)part["height"] ?? (int?)root["height"] ?? 0;
                        int count = TileCount(width, height, name);
                        if (part["data"] is JsonArray data)
                        {
                            if (data.Count != count) throw new FormatException($"Layer '{name}' has {data.Count} tile values; expected {count}. The map data is incomplete or inconsistent.");
                        }
                        else CheckTileData((string)part["data"] ?? "", count, encoding, compression, name);
                    }
                }
            }
            else
            {
                using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                var root = XElement.Load(reader);
                foreach (var layer in root.Descendants("layer"))
                {
                    string name = (string)layer.Attribute("name") ?? "unnamed";
                    var data = layer.Element("data") ?? throw new FormatException($"Layer '{name}' has no tile data.");
                    string encoding = (string)data.Attribute("encoding") ?? "", compression = (string)data.Attribute("compression") ?? "";
                    var chunks = data.Elements("chunk").ToArray();
                    foreach (var part in chunks.Length == 0 ? new[] { data } : chunks)
                    {
                        var dimensions = part == data ? layer : part;
                        int width = (int?)dimensions.Attribute("width") ?? (int?)root.Attribute("width") ?? 0;
                        int height = (int?)dimensions.Attribute("height") ?? (int?)root.Attribute("height") ?? 0;
                        int count = TileCount(width, height, name);
                        if (encoding.Length == 0)
                        {
                            if (part.Elements("tile").Count() != count) throw new FormatException($"Layer '{name}' has an incomplete or inconsistent number of tile values.");
                        }
                        else CheckTileData(part.Value, count, encoding, compression, name);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is XmlException or System.Text.Json.JsonException or InvalidOperationException)
        {
            throw new FormatException("The Tiled map is damaged or is not a supported map: " + ex.Message, ex);
        }
        return notes;
    }

    private static IEnumerable<JsonObject> JsonLayers(JsonObject parent)
    {
        if (parent["layers"] is not JsonArray layers) yield break;
        foreach (var layer in layers.OfType<JsonObject>())
        {
            yield return layer;
            foreach (var child in JsonLayers(layer)) yield return child;
        }
    }

    private static int TileCount(int width, int height, string name)
    {
        if (width < 0 || height < 0 || (long)width * height > 1 << 22)
            throw new FormatException($"Layer '{name}' is too large or has invalid dimensions.");
        return width * height;
    }

    private static void CheckTileData(string data, int count, string encoding, string compression, string name)
    {
        if (encoding == "csv")
        {
            if (data.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Length != count)
                throw new FormatException($"Layer '{name}' has an incomplete or inconsistent number of tile values.");
        }
        else if (encoding == "base64")
        {
            byte[] packed = Convert.FromBase64String(data.Trim());
            if (compression.Length == 0)
            {
                if (packed.Length != (long)count * 4) throw new FormatException($"Layer '{name}' has an incomplete or inconsistent byte count.");
            }
            else
            {
                using var source = new MemoryStream(packed);
                using Stream decoded = compression switch
                {
                    "zlib" => new ZLibStream(source, CompressionMode.Decompress),
                    "gzip" => new GZipStream(source, CompressionMode.Decompress),
                    _ => throw new FormatException($"Layer '{name}' uses unsupported compression '{compression}'. Use CSV, zlib or gzip in Tiled."),
                };
                var buffer = new byte[4096]; long left = (long)count * 4;
                while (left > 0)
                {
                    int got = decoded.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
                    if (got == 0) throw new FormatException($"Layer '{name}' has truncated compressed tile data.");
                    left -= got;
                }
                if (decoded.ReadByte() != -1) throw new FormatException($"Layer '{name}' has more tile data than its dimensions permit.");
            }
        }
        else throw new FormatException($"Layer '{name}' uses unsupported encoding '{encoding}'. Use CSV or base64 in Tiled.");
    }
}
