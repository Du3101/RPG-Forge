using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;

namespace RpgForge.Presentation.Characters;

public sealed class FaceTextureCompositor
{
    private const int TextureSize = 64;
    private const float TintMarkerAlpha = 240.0f / 255.0f;
    private const float AlphaEpsilon = 0.03f;

    private readonly IAssetCatalog _catalog;
    private readonly string _packResourceRoot;
    private readonly Dictionary<string, ImageTexture> _cache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Image> _layerImageCache = new(StringComparer.Ordinal);

    public FaceTextureCompositor(IAssetCatalog catalog, string packResourceRoot)
    {
        _catalog = catalog;
        _packResourceRoot = packResourceRoot.TrimEnd('/');
    }

    public ImageTexture Compose(FaceConfig face, CharacterColorPalette colors)
    {
        var key = $"{face.HeadId}|{face.EyesId}|{face.EyebrowsId}|{face.MouthId}|{face.DetailId ?? ""}|{colors.SkinHex.Value}|{colors.EyesHex.Value}|{colors.HairHex.Value}";
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var skinColor = Color.FromHtml(colors.SkinHex.Value);
        var eyesColor = Color.FromHtml(colors.EyesHex.Value);
        var hairColor = Color.FromHtml(colors.HairHex.Value);

        var canvas = Image.CreateEmpty(TextureSize, TextureSize, useMipmaps: false, format: Image.Format.Rgba8);

        // 1. Base skin + subtle jaw/nose shading (alpha = 0 so shader never double-tints the composed face).
        for (var y = 0; y < TextureSize; y++)
        {
            for (var x = 0; x < TextureSize; x++)
            {
                var shade = 1.0f - (HashNoise(x / 2, y / 2, 7) * 0.06f);
                var c = new Color(skinColor.R * shade, skinColor.G * shade, skinColor.B * shade, 0.0f);

                // Subtle nose bridge shadow strictly on front face.
                if (29 <= y && y <= 34 && 31 <= x && x <= 33)
                {
                    c = new Color(c.R * 0.87f, c.G * 0.84f, c.B * 0.82f, 0.0f);
                }

                // Hair base cap on crown/back so head looks cohesive even without a rigid hair accessory.
                if (y < 14 || ((x < 20 || x > 44) && y < 38))
                {
                    var hShade = 1.0f - (HashNoise(x, y, 13) * 0.08f);
                    c = new Color(hairColor.R * hShade, hairColor.G * hShade, hairColor.B * hShade, 0.0f);
                }

                canvas.SetPixel(x, y, c);
            }
        }

        // Canonical order: eyebrows -> eyes -> mouth -> optional detail.
        BlendLayer(canvas, face.EyebrowsId, hairColor);
        BlendLayer(canvas, face.EyesId, eyesColor);
        BlendLayer(canvas, face.MouthId, Colors.White);

        if (!string.IsNullOrWhiteSpace(face.DetailId))
        {
            var detailTint = face.DetailId.Contains("beard", StringComparison.OrdinalIgnoreCase) ? hairColor : Colors.White;
            BlendLayer(canvas, face.DetailId, detailTint);
        }

        var texture = ImageTexture.CreateFromImage(canvas);
        _cache[key] = texture;
        return texture;
    }

    public void ClearCache()
    {
        _cache.Clear();
        _layerImageCache.Clear();
    }

    private void BlendLayer(Image canvas, string assetId, Color tintColor)
    {
        var img = LoadLayerImage(assetId);
        if (img is null)
        {
            return;
        }

        var maxW = Math.Min(TextureSize, img.GetWidth());
        var maxH = Math.Min(TextureSize, img.GetHeight());
        for (var y = 0; y < maxH; y++)
        {
            for (var x = 0; x < maxW; x++)
            {
                var px = img.GetPixel(x, y);
                if (px.A <= 0.05f)
                {
                    continue;
                }

                var isTinted = Math.Abs(px.A - TintMarkerAlpha) <= AlphaEpsilon;
                var finalRgb = isTinted
                    ? new Color(px.R * tintColor.R, px.G * tintColor.G, px.B * tintColor.B, 0.0f)
                    : new Color(px.R, px.G, px.B, 0.0f);
                canvas.SetPixel(x, y, finalRgb);
            }
        }
    }

    private Image? LoadLayerImage(string assetId)
    {
        if (_layerImageCache.TryGetValue(assetId, out var cached))
        {
            return cached;
        }

        var def = _catalog.FindById(assetId);
        if (def is null || string.IsNullOrWhiteSpace(def.TextureRelativePath))
        {
            return null;
        }

        var resPath = $"{_packResourceRoot}/{def.TextureRelativePath.Replace('\\', '/')}";
        var absPath = _catalog.ResolveTexturePath(assetId);

        Image? img = null;
        if (!string.IsNullOrWhiteSpace(absPath) && File.Exists(absPath))
        {
            img = Image.LoadFromFile(absPath);
        }
        else if (ResourceLoader.Exists(resPath))
        {
            var tex = GD.Load<Texture2D>(resPath);
            img = tex?.GetImage();
        }

        if (img is null)
        {
            return null;
        }

        if (img.IsCompressed())
        {
            img.Decompress();
        }

        img.Convert(Image.Format.Rgba8);
        _layerImageCache[assetId] = img;
        return img;
    }

    private static float HashNoise(int x, int y, int seed)
    {
        unchecked
        {
            var n = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xFFu) / 255.0f;
        }
    }
}
