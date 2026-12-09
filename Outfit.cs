namespace LuluPet;

// These numbers are used in local settings and outfit collections.
internal enum Garment { Rose = 0, Mist = 1, Removed = 2, Laurel = 3 }
internal enum ClothingSlot { Top, Bottom, Legwear, Shoes, Accessory }

internal readonly record struct Outfit(Garment Top, Garment Bottom, Garment Legwear, Garment Shoes, Garment Accessory)
{
    public static Outfit Rose => default;
    public static Outfit Mist => new(Garment.Mist, Garment.Mist, Garment.Mist, Garment.Mist, Garment.Mist);
    public static Outfit Laurel => new(Garment.Laurel, Garment.Laurel, Garment.Laurel, Garment.Laurel, Garment.Laurel);

    public Garment this[ClothingSlot slot] => slot switch
    {
        ClothingSlot.Top => Top, ClothingSlot.Bottom => Bottom, ClothingSlot.Legwear => Legwear,
        ClothingSlot.Shoes => Shoes, ClothingSlot.Accessory => Accessory, _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    public Outfit With(ClothingSlot slot, Garment item) => slot switch
    {
        ClothingSlot.Top => this with { Top = item }, ClothingSlot.Bottom => this with { Bottom = item },
        ClothingSlot.Legwear => this with { Legwear = item }, ClothingSlot.Shoes => this with { Shoes = item },
        ClothingSlot.Accessory => this with { Accessory = item }, _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    public Outfit Normalize()
    {
        static Garment Valid(Garment item) => Enum.IsDefined(item) ? item : Garment.Rose;
        return new(Valid(Top), Valid(Bottom), Valid(Legwear), Valid(Shoes), Valid(Accessory));
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string Name => this == Rose ? "玫瑰原装" : this == Mist ? "雾蓝学院" : this == Laurel ? "月桂茶会" : "混搭";
}
