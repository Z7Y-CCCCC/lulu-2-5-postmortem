using System.Globalization;
using System.Text;

namespace LuluPet;

internal sealed record OutfitPreset(string Name, Outfit Outfit);

internal static class OutfitCollection
{
    public const int SlotCount = 3;
    public const int NameLimit = 16;
    public const int InputLimit = 64;

    public static OutfitPreset?[] Normalize(OutfitPreset?[]? presets)
    {
        var slots = new OutfitPreset?[SlotCount];
        if (presets is null) return slots;
        for (int i = 0; i < Math.Min(SlotCount, presets.Length); i++)
            if (presets[i] is { } preset)
                slots[i] = new(NormalizeName(preset.Name, i), preset.Outfit.Normalize());
        return slots;
    }

    public static string NormalizeName(string? name, int index)
    {
        // Preserve composed characters and emoji while removing control/bidi marks that
        // could obscure which slot is selected. Whitespace inside a name becomes one space.
        var clean = new StringBuilder(InputLimit);
        bool gap = false;
        foreach (var rune in (name ?? "").EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                gap = clean.Length > 0;
                continue;
            }
            var category = Rune.GetUnicodeCategory(rune);
            if (category == UnicodeCategory.Control ||
                category == UnicodeCategory.Format && rune.Value is not (0x200C or 0x200D)) continue;
            if (clean.Length + rune.Utf16SequenceLength + (gap ? 1 : 0) > InputLimit) break;
            if (gap) clean.Append(' ');
            clean.Append(rune.ToString());
            gap = false;
        }
        var text = clean.ToString().Normalize(NormalizationForm.FormC);
        var starts = StringInfo.ParseCombiningCharacters(text);
        if (starts.Length > NameLimit) text = text[..starts[NameLimit]].TrimEnd();
        return text.Length == 0 ? $"搭配 {index + 1}" : text;
    }
}
