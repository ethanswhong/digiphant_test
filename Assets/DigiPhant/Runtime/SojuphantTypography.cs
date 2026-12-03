using UnityEngine;

namespace DigiPhant
{
    public static class SojuphantTypography
    {
        public static Font Body => body ? body : body = Load("Village Sans");
        public static Font Display => display ? display : display = Load("Village Display");

        static Font body, display;

        static Font Load(string fontName)
        {
            var font = Resources.Load<Font>("SojuphantFonts/" + fontName);
            if (font) return font;
            Debug.LogWarning($"Sojuphant font '{fontName}' is missing from Resources/SojuphantFonts.");
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
