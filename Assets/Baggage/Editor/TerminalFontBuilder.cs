using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private static void ApplyTerminalFont(Transform station)
        {
            var font = TerminalFont();
            foreach (var text in station.GetComponentsInChildren<TMP_Text>(true))
                text.font = font;
        }

        private static TMP_FontAsset TerminalFont()
        {
            const string path = Generated + "/Terminal Korean SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null)
                return existing;

            const string sourcePath = "Assets/Baggage/Fonts/NanumGothic-Bold.ttf";
            var source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null)
                throw new FileNotFoundException("Terminal Korean font was not imported.", sourcePath);

            // Bake the complete Terminal UI character set for Quest. English filenames and tags are retained locally.
            var code = new[] { "Runtime", "Editor" }.SelectMany(folder =>
                Directory.EnumerateFiles("Assets/Baggage/" + folder, "*.cs", SearchOption.TopDirectoryOnly));
            string unique = new string(code.SelectMany(File.ReadAllText)
                .Where(character => character is >= '\uAC00' and <= '\uD7A3' || character == '·')
                .Concat(Enumerable.Range(32, 95).Select(number => (char)number))
                .Distinct().OrderBy(character => character).ToArray());

            var font = TMP_FontAsset.CreateFontAsset(source, 70, 7, GlyphRenderMode.SDFAA,
                2048, 2048, AtlasPopulationMode.Dynamic, false);
            if (!font.TryAddCharacters(unique, out string missing))
                throw new InvalidOperationException("Glyphs missing from the Terminal font atlas: " + missing);

            font.name = "Terminal Korean SDF";
            font.material.name = "Terminal Korean SDF Material";
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path);
            AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (var atlas in font.atlasTextures)
            {
                atlas.name = "Terminal Korean Atlas";
                AssetDatabase.AddObjectToAsset(atlas, font);
            }
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }
    }
}
