using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CordycepBO4AssetExporter.Core
{
    // ------------------------------------------------------------------ Images on their own (pool 9) - UI / 2D images
    // Every loaded GfxImage, for the ones no material points at (HUD / menu icons, loading screens...). Exported as a PNG in
    // texture_assets\black_ops_4 plus a BO3 image.gdf entry set up like BO3's own 2D images (1,532 stock entries: semantic
    // "2d", coreSemantic Linear4ch, no mips, mostly uncompressed). Streamed images come out of the xpaks (tools\bo4images);
    // most UI images are resident in Cordycep's memory instead and are decoded in-app (TextureDecoder).
    public sealed partial class Bo4AssetExporter
    {
        public const string ImageGdtName = "t8_images.gdt";

        // a 2D material's colour image: semantic 2d, like BO3's own UI images
        static readonly string[] Bo3TwoDSlot = { "colorMap", "2d", "Linear4ch", "uncompressed" };

        /// <summary>
        /// Image header -> the materials that use it, over the given material assets (built once per export - an image is
        /// exported with its materials, which carry its image.gdf entry).
        /// </summary>
        public Dictionary<long, List<Bo4Asset>> MaterialsByImage(IEnumerable<Bo4Asset> materials)
        {
            var d = new Dictionary<long, List<Bo4Asset>>();
            foreach (var m in materials)
            {
                List<MaterialTexture> tex;
                try { tex = ReadMaterialTextures(Read(m.Header, MaterialSize)); } catch (Exception) { continue; }
                foreach (var t in tex)
                {
                    if (t.Image == 0) continue;
                    List<Bo4Asset> l;
                    if (!d.TryGetValue(t.Image, out l)) d[t.Image] = l = new List<Bo4Asset>();
                    if (!l.Contains(m)) l.Add(m);
                }
            }
            return d;
        }

        static string DxgiName(int f)
        {
            switch (f)
            {
                case 24: return "R10G10B10A2"; case 26: return "R11G11B10F"; case 28: return "RGBA8"; case 29: return "RGBA8 sRGB";
                case 56: return "R16"; case 61: return "R8"; case 63: return "R8";
                case 71: return "BC1"; case 72: return "BC1 sRGB"; case 74: return "BC2"; case 75: return "BC2 sRGB";
                case 77: return "BC3"; case 78: return "BC3 sRGB"; case 80: return "BC4"; case 81: return "BC4"; case 83: return "BC5"; case 84: return "BC5";
                case 87: return "BGRA8"; case 91: return "BGRA8 sRGB"; case 95: return "BC6H"; case 96: return "BC6H"; case 98: return "BC7"; case 99: return "BC7 sRGB";
                default: return "DXGI " + f;
            }
        }

        string DescribeImage(Block img)
        {
            int w = img.UShort(0x68), h = img.UShort(0x6A), fmt = img.Int(0x64);
            string where = img.Ptr(0x00) != 0 || img.Ptr(0x30) != 0 ? "streamed" : img.Ptr(0x18) != 0 ? "in memory" : "not loaded";
            return string.Format("{0}x{1} {2}, {3}", w, h, DxgiName(fmt), where);
        }

        /// <summary>The PNG for an image asset (null when it can't be read: not loaded, or not streamed and not in memory).
        /// A normal map (one a material uses in a normal slot) gets its Z rebuilt like a material's export of it - BO4 keeps
        /// X/Y only, which BO3 shows as a gold normal map; anything else is written as stored.</summary>
        public ImageJob ImageAssetJob(Bo4Asset asset)
        {
            var job = ImageJobFor(asset.Header, asset.Name);
            if (job != null) job.Normal = ImageSemantics(asset.Header).Any(IsNormalSemantic);
            return job;
        }

        /// <summary>The BO4 texture slots the materials using an image put it in (from the list's materials).</summary>
        List<string> ImageSemantics(long image)
        {
            var sems = new List<string>();
            List<Bo4Asset> users;
            if (!imageUsers.TryGetValue(image, out users)) return sems;
            foreach (var u in users)
            {
                try
                {
                    foreach (var t in ReadMaterialTextures(Read(u.Header, MaterialSize)))
                        if (t.Image == image && !sems.Contains(t.Semantic)) sems.Add(t.Semantic);
                }
                catch (Exception) { } // an unreadable material: the others decide
            }
            return sems;
        }

        /// <summary>BO3 image settings for an image in a BO4 texture slot when no material export gives it an entry: the
        /// built-in slot table, else any BO3 material type's input of that name, else a normal map's; null = none known.</summary>
        static string[] ImageSlotForSemantic(string semantic)
        {
            string[] slot;
            if (Bo3MaterialSlots.TryGetValue(semantic, out slot)) return slot;
            foreach (var type in Bo3Types.Keys)
                if ((slot = Bo3TypeSlot(type, semantic)) != null) return slot;
            return IsNormalSemantic(semantic) ? Bo3MaterialSlots["normalMap"] : null;
        }

        /// <summary>A BO3 image.gdf entry for an image asset, set up like BO3's own 2D (UI) images.</summary>
        string ExportImageGdt(Bo4Asset asset)
        {
            var img = Read(asset.Header, GfxImageSize);
            string name = GdtImageName(asset.Name);
            var sb = new StringBuilder();
            sb.AppendLine("// BO4 image " + asset.Name + " (" + DescribeImage(img) + ") -> BO3 2D image; the PNG goes to " + MaterialImageFolder.Replace("\\\\", "\\") + name + ".png");
            sb.Append(GdtOpen());
            GdtEntry(sb, name, "image", TwoDImageFields(name));
            sb.Append(GdtClose());
            return sb.ToString();
        }

        /// <summary>image.gdf fields of a BO3 2D (UI) image whose PNG is texture_assets\black_ops_4\&lt;name&gt;.png.</summary>
        static List<KeyValuePair<string, string>> TwoDImageFields(string name)
        {
            var f = new List<KeyValuePair<string, string>>();
            Action<string, string> add = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
            add("arabicUnsafe", "0"); add("baseImage", MaterialImageFolder + name + ".png");
            add("clampU", "0"); add("clampV", "0"); add("colorSRGB", "0");
            add("compressionMethod", "uncompressed"); add("coreSemantic", "Linear4ch");
            add("doNotResize", "0"); add("forceStreaming", "0"); add("fromAlpha", "0"); add("germanUnsafe", "0");
            add("glossVarianceScale", "1"); add("himipStreaming", "0"); add("imageType", "Texture"); add("japaneseUnsafe", "0");
            add("legallyApproved", "0"); add("matureContent", "0"); add("mipBase", "1/1"); add("mipMode", "Average");
            add("mipNorm", "0"); add("noMipMaps", "1"); add("noPicMip", "0"); add("premulAlpha", "0"); add("semantic", "2d");
            add("streamable", "1"); add("textureAtlasColumnCount", "1"); add("textureAtlasRowCount", "1"); add("type", "image");
            return f;
        }


    }
}
