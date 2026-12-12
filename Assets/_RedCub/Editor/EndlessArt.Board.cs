using UnityEditor;
using UnityEngine;

namespace RedCub.Editor
{
    public static partial class EndlessArt
    {
        [MenuItem("Tools/RedCub/Endless/Refresh Board Artwork")]
        public static void RefreshBoardArtwork()
        {
            manifest.Clear();
            PrepareBoardSurfaces();
            manifest.Clear();
        }

        private static void PrepareBoardSurfaces()
        {
            var tileSheet = new BoardSheet("01.png");
            tileSheet.Tile("tile-blue", new RectInt(34, 33, 185, 186));
            tileSheet.Tile("tile-yellow", new RectInt(433, 33, 185, 186));
            tileSheet.Tile("tile-purple", new RectInt(835, 32, 186, 187));
            Save("cell", 256, 256, Pocket, Vector4.zero);
            Save("frame", 256, 256, Tray, new Vector4(42, 42, 42, 42));
            var metalSheet = new BoardSheet("04.png");
            metalSheet.Obstacle("red", new RectInt(42, 203, 168, 161));
            metalSheet.Obstacle("red-crack", new RectInt(245, 203, 170, 161));
        }

        private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        private static float Inside(float distance) => Mathf.Clamp01(.5f - distance);
        private static float Square(float value) => value * value;
        private static float SoftSpot(float x, float y, float cx, float cy, float rx, float ry)
            => Mathf.Exp(-Square((x - cx) / rx) - Square((y - cy) / ry));

        // A small cast shadow under the contact edge, with straight alpha at the silhouette.
        private static Color Silhouette(Color face, float distance, float shadowDistance, Color shadow, float opacity)
        {
            float cover = Inside(distance);
            if (cover >= 1f) return face;
            float underneath = opacity * Mathf.Exp(-Mathf.Max(0, shadowDistance) * .36f) * (1f - cover);
            float alpha = cover + underneath;
            var result = Color.Lerp(shadow, face, cover / Mathf.Max(.0001f, alpha));
            result.a = alpha;
            return result;
        }

        private static Color Pocket(float x, float y)
        {
            float outer = Sdf(x, y, 256, 256, 7, 42);
            float well = Sdf(x, y - 2, 256, 256, 13, 37);
            float light = Mathf.Clamp01((y + (256 - x) * .25f) / 280f);
            var lip = Color.Lerp(Rgb(255, 246, 215), Rgb(202, 167, 118), light);
            float upper = Mathf.Clamp01(.25f + .75f * y / 256f);
            var floor = Color.Lerp(Rgb(225, 199, 153), Rgb(247, 231, 198), .85f * SoftSpot(x, y, 152, 85, 175, 155));
            float shade = Mathf.Exp(Mathf.Min(0f, well) / 14f) * upper;
            floor = Color.Lerp(floor, Rgb(157, 119, 76), shade * .73f);
            var result = Color.Lerp(lip, floor, Inside(well));
            result.a = Inside(outer);
            return result;
        }

        private static Color Tray(float x, float y)
        {
            float outer = Sdf(x, y, 256, 256, 7, 32);
            float bevel = Sdf(x, y - 2, 256, 256, 12, 29);
            float light = Mathf.Clamp01(.14f + .68f * y / 256f + .18f * (1f - x / 256f));
            var edge = Color.Lerp(Rgb(171, 123, 66), Rgb(255, 236, 191), light);
            var rim = Color.Lerp(Rgb(236, 202, 145), Rgb(255, 252, 232), light);
            var face = Color.Lerp(edge, rim, Inside(bevel));
            float groove = Sdf(x, y, 256, 256, 21, 22);
            var bed = Color.Lerp(Rgb(250, 234, 199), Rgb(246, 222, 178), y / 256f);
            bed = Color.Lerp(bed, Rgb(193, 151, 96), .35f * Mathf.Exp(Mathf.Min(0f, groove) / 3f));
            face = Color.Lerp(face, bed, Inside(groove));
            return Silhouette(face, outer, Sdf(x, y + 3, 256, 256, 7, 32), Rgb(109, 76, 39), .30f);
        }

        // Sample the approved material at native resolution. Rectangles are in the
        // top-left coordinates printed by the source inventory.
        private sealed class BoardSheet
        {
            private readonly string file;
            private readonly Color32[] pixels;
            private readonly int width;
            private readonly int height;

            public BoardSheet(string file)
            {
                this.file = file;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!texture.LoadImage(System.IO.File.ReadAllBytes("Tools/Art/EndlessSources/" + file)))
                        throw new System.IO.InvalidDataException("Invalid board art source " + file);
                    width = texture.width;
                    height = texture.height;
                    pixels = texture.GetPixels32();
                }
                finally { Object.DestroyImmediate(texture); }
            }

            public void Tile(string id, RectInt source) => Paint(id, source, true);
            public void Obstacle(string id, RectInt source) => Paint(id, source, false);

            private void Paint(string id, RectInt source, bool normal)
            {
                string entry = "{\"id\":\"" + id + "\",\"sheet\":\"" + file + "\",\"cropTopLeft\":[" +
                    source.x + "," + source.y + "," + source.width + "," + source.height + "],\"treatment\":\"" +
                    (normal ? "rebuilt unlettered center from same-row enamel" : "original metal and damage") +
                    ", rounded silhouette and contact shadow\"}";
                float radius = normal ? 47 : 42;
                Save(id, 256, 256, (x, y) =>
                {
                    float u = (x - 10) / 236f;
                    float v = (246 - y) / 236f;
                    var face = Sample(source, u, v);
                    if (normal)
                    {
                        // The two strips flank the source digit. Interpolate only across its
                        // footprint so the actual crown reflection and side facets survive.
                        float across = Window(u, .18f, .26f, .72f, .82f);
                        float along = Window(v, .09f, .19f, .83f, .92f);
                        float blend = across * along;
                        if (blend > 0)
                        {
                            var unlettered = Color.Lerp(Sample(source, .19f, v), Sample(source, .81f, v),
                                Mathf.InverseLerp(.19f, .81f, u));
                            face = Color.Lerp(face, unlettered, blend);
                        }
                    }
                    float body = Sdf(x, y, 256, 256, 10, radius);
                    // Transparent exterior pixels in the source sheets include atlas debris.
                    // Keep the native paint inside the silhouette and use a single shared shadow.
                    float cover = Mathf.Min(Inside(body), face.a);
                    face.a = 1f;
                    return Silhouette(face, .5f - cover, Sdf(x - 1, y + 3, 256, 256, 10, radius),
                        Rgb(78, 55, 35), .30f);
                }, Vector4.zero, entry);
            }

            private Color Sample(RectInt rect, float u, float v)
            {
                float x = rect.x + Mathf.Clamp01(u) * (rect.width - 1);
                float y = height - 1 - rect.y - Mathf.Clamp01(v) * (rect.height - 1);
                int left = (int)x;
                int bottom = (int)y;
                int index = bottom * width + left;
                var lower = Color.Lerp(pixels[index], pixels[index + 1], x - left);
                var upper = Color.Lerp(pixels[index + width], pixels[index + width + 1], x - left);
                return Color.Lerp(lower, upper, y - bottom);
            }

            private static float Window(float value, float start, float fullStart, float fullEnd, float end)
            {
                float up = Mathf.InverseLerp(start, fullStart, value);
                float down = Mathf.InverseLerp(end, fullEnd, value);
                return Mathf.SmoothStep(0f, 1f, Mathf.Min(up, down));
            }
        }
    }
}
