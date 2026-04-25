using System.Collections.Generic;
using UnityEngine;

namespace Squishy
{
    public struct CompliancePreset
    {
        public string Label;
        public float EdgeC;
        public float RestC;
        public Color Color;

        public CompliancePreset(string label, float edgeC, float restC, Color color)
        {
            Label = label; EdgeC = edgeC; RestC = restC; Color = color;
        }
    }

    public static class Presets
    {
        public const float BG_EDGE_C = 2e-5f;
        public const float BG_REST_C = 5e-5f;

        public static readonly Dictionary<string, CompliancePreset> All =
            new Dictionary<string, CompliancePreset>
        {
            { "cheek",    new CompliancePreset("볼",     2e-4f,   8e-4f, Hex("#f87171")) },
            { "nose",     new CompliancePreset("코",     6e-5f,   3e-4f, Hex("#fb923c")) },
            { "chin",     new CompliancePreset("턱",     1e-4f,   4e-4f, Hex("#facc15")) },
            { "forehead", new CompliancePreset("이마",   3e-5f,   2e-4f, Hex("#4ade80")) },
            { "ear",      new CompliancePreset("귀",     8e-5f,   4e-4f, Hex("#60a5fa")) },
            { "lip",      new CompliancePreset("입술",   1.5e-4f, 6e-4f, Hex("#c084fc")) },
            { "neck",     new CompliancePreset("목",     2e-5f,   1e-4f, Hex("#67e8f9")) },
            { "arm",      new CompliancePreset("팔",     1.5e-4f, 8e-4f, Hex("#6ee7b7")) },
            { "belly",    new CompliancePreset("배",     3e-4f,   2e-3f, Hex("#f9a8d4")) },
            { "custom",   new CompliancePreset("커스텀", 1e-4f,   5e-4f, Hex("#a3e635")) },
        };

        public static bool TryGet(string key, out CompliancePreset p)
        {
            if (string.IsNullOrEmpty(key)) { p = default; return false; }
            return All.TryGetValue(key, out p);
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
