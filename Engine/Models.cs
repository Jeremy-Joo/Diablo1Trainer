using System.Text;
using System.Text.Json.Serialization;

namespace Diablo1Trainer.Engine;

public sealed class DiabloDatabase
{
    [JsonPropertyName("source")]
    public string Source { get; set; } = "";

    [JsonPropertyName("baseItems")]
    public List<BaseItemData> BaseItems { get; set; } = new();

    [JsonPropertyName("prefixes")]
    public List<AffixData> Prefixes { get; set; } = new();

    [JsonPropertyName("suffixes")]
    public List<AffixData> Suffixes { get; set; } = new();

    [JsonPropertyName("uniques")]
    public List<UniqueItemData> Uniques { get; set; } = new();

    [JsonPropertyName("spells")]
    public List<SpellData> Spells { get; set; } = new();
}

public sealed class BaseItemData
{
    public const int MiscBookId = 0x18; // IMISC_BOOK = 24
    public const int MiscScrollId = 21; // IMISC_SCROLL
    public const int MiscScrollTId = 22; // IMISC_SCROLLT

    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("iRnd")] public int IRnd { get; set; }
    [JsonPropertyName("iClass")] public int IClass { get; set; }
    [JsonPropertyName("iLoc")] public int ILoc { get; set; }
    [JsonPropertyName("iCurs")] public int ICurs { get; set; }
    [JsonPropertyName("itype")] public int IType { get; set; }
    [JsonPropertyName("iItemId")] public int IItemId { get; set; }
    [JsonPropertyName("iName")] public string IName { get; set; } = "";
    [JsonPropertyName("iSName")] public string ISName { get; set; } = "";
    [JsonPropertyName("nameKo")] public string NameKo { get; set; } = "";
    [JsonPropertyName("names")] public Dictionary<string, string> Names { get; set; } = new();
    [JsonPropertyName("iMinMLvl")] public int IMinMLvl { get; set; }
    [JsonPropertyName("iDurability")] public int IDurability { get; set; }
    [JsonPropertyName("iMinDam")] public int IMinDam { get; set; }
    [JsonPropertyName("iMaxDam")] public int IMaxDam { get; set; }
    [JsonPropertyName("iMinAC")] public int IMinAC { get; set; }
    [JsonPropertyName("iMaxAC")] public int IMaxAC { get; set; }
    [JsonPropertyName("iMinStr")] public int IMinStr { get; set; }
    [JsonPropertyName("iMinMag")] public int IMinMag { get; set; }
    [JsonPropertyName("iMinDex")] public int IMinDex { get; set; }
    [JsonPropertyName("iFlags")] public int IFlags { get; set; }
    [JsonPropertyName("iMiscId")] public int IMiscId { get; set; }
    [JsonPropertyName("iSpell")] public int ISpell { get; set; }
    [JsonPropertyName("iUsable")] public bool IUsable { get; set; }
    [JsonPropertyName("iValue")] public int IValue { get; set; }
    [JsonPropertyName("iMaxValue")] public int IMaxValue { get; set; }

    public ItemType ItemTypeEnum => (ItemType)IType;
    public bool IsBook => IMiscId == MiscBookId;
    public bool IsScroll => IMiscId == MiscScrollId || IMiscId == MiscScrollTId;
    public bool IsGold => ItemTypeEnum == ItemType.Gold;

    public string LocalizedName => Localization.GetName(IName, Names);

    public string DisplayTitle
    {
        get
        {
            string loc = LocalizedName;
            if (IsBook)
                return Localization.CurrentLanguage == "en"
                    ? $"Book of ... (qlvl {IMinMLvl})"
                    : $"Book of ... ({loc}, qlvl {IMinMLvl})";
            return string.Equals(loc, IName, StringComparison.OrdinalIgnoreCase)
                ? IName
                : $"{IName} ({loc})";
        }
    }

    public string SummaryLine
    {
        get
        {
            var (w, h) = DiabloCursorGrid.GetSizeByCursor(ICurs);
            var sb = new StringBuilder();
            sb.Append($"[{ItemTypeEnum} {w}x{h}] ");
            if (IMaxDam > 0) sb.Append($"Dam {IMinDam}-{IMaxDam}  ");
            if (IMaxAC > 0) sb.Append($"AC {IMinAC}-{IMaxAC}  ");
            if (IDurability > 0) sb.Append($"Dur {IDurability}  ");
            sb.Append($"qlvl {IMinMLvl}");
            return sb.ToString();
        }
    }
}

public sealed class AffixData
{
    [JsonPropertyName("index")] public int Index { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameKo")] public string NameKo { get; set; } = "";
    [JsonPropertyName("names")] public Dictionary<string, string> Names { get; set; } = new();
    [JsonPropertyName("power")] public int Power { get; set; }
    [JsonPropertyName("powerName")] public string PowerName { get; set; } = "";
    [JsonPropertyName("param1")] public int Param1 { get; set; }
    [JsonPropertyName("param2")] public int Param2 { get; set; }
    [JsonPropertyName("minLvl")] public int MinLvl { get; set; }
    [JsonPropertyName("iType")] public int IType { get; set; }
    [JsonPropertyName("goe")] public int Goe { get; set; }
    [JsonPropertyName("isDouble")] public bool IsDouble { get; set; }
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("minVal")] public int MinVal { get; set; }
    [JsonPropertyName("maxVal")] public int MaxVal { get; set; }
    [JsonPropertyName("multVal")] public int MultVal { get; set; }

    public ItemEffectType EffectType => (ItemEffectType)Power;
    public AffixItemType AffixTypeMask => (AffixItemType)IType;
    public GoodOrEvil Alignment => (GoodOrEvil)Goe;
    public string LocalizedName => Localization.GetName(Name, Names);

    public string DisplayLabel
    {
        get
        {
            string loc = LocalizedName;
            string locPart = string.Equals(loc, Name, StringComparison.OrdinalIgnoreCase) ? "" : $" ({loc})";
            string range = Param1 == Param2 ? $"{Param1}" : $"{Param1}~{Param2}";
            string curse = Ok ? "" : " [Curse]";
            return $"{Name}{locPart} — {PowerName} ({range}, qlvl {MinLvl}){curse}";
        }
    }
}

public sealed class UniquePowerData
{
    [JsonPropertyName("power")] public int Power { get; set; }
    [JsonPropertyName("powerName")] public string PowerName { get; set; } = "";
    [JsonPropertyName("param1")] public int Param1 { get; set; }
    [JsonPropertyName("param2")] public int Param2 { get; set; }
}

public sealed class UniqueItemData
{
    [JsonPropertyName("uid")] public int Uid { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameKo")] public string NameKo { get; set; } = "";
    [JsonPropertyName("names")] public Dictionary<string, string> Names { get; set; } = new();
    [JsonPropertyName("itemId")] public int ItemId { get; set; }
    [JsonPropertyName("minLvl")] public int MinLvl { get; set; }
    [JsonPropertyName("value")] public int Value { get; set; }
    [JsonPropertyName("powers")] public List<UniquePowerData> Powers { get; set; } = new();

    public string LocalizedName => Localization.GetName(Name, Names);

    public string DisplayLabel =>
        string.Equals(LocalizedName, Name, StringComparison.OrdinalIgnoreCase)
            ? $"{Name} (qlvl {MinLvl})"
            : $"{Name} ({LocalizedName}, qlvl {MinLvl})";
}

public sealed class SpellData
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("spellType")] public int SpellType { get; set; } // 0=Fire(Red), 1=Lightning(Blue), 2=Magic(Grey)
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameKo")] public string NameKo { get; set; } = "";
    [JsonPropertyName("names")] public Dictionary<string, string> Names { get; set; } = new();
    [JsonPropertyName("bookLvl")] public int BookLvl { get; set; }
    [JsonPropertyName("staffLvl")] public int StaffLvl { get; set; }
    [JsonPropertyName("minInt")] public int MinInt { get; set; }
    [JsonPropertyName("staffMin")] public int StaffMin { get; set; }
    [JsonPropertyName("staffMax")] public int StaffMax { get; set; }
    [JsonPropertyName("bookCost")] public int BookCost { get; set; }
    [JsonPropertyName("staffCost")] public int StaffCost { get; set; }

    public string LocalizedName => Localization.GetName(Name, Names);

    public string BookColorLabel => SpellType switch
    {
        0 => "Red/Fire",
        1 => "Blue/Light",
        _ => "Grey/Magic"
    };

    public int BookCursorId => SpellType switch
    {
        0 => 87, // ICURS_BOOK_RED
        1 => 88, // ICURS_BOOK_BLUE
        _ => 86  // ICURS_BOOK_GREY
    };

    public string DisplayLabel =>
        string.Equals(LocalizedName, Name, StringComparison.OrdinalIgnoreCase)
            ? $"{Name} (Charges {StaffMin}~{StaffMax}, StaffLvl {StaffLvl})"
            : $"{Name} ({LocalizedName}, Charges {StaffMin}~{StaffMax})";

    public string BookDisplayLabel =>
        string.Equals(LocalizedName, Name, StringComparison.OrdinalIgnoreCase)
            ? $"{Name} [{BookColorLabel}] (BookLvl {BookLvl}, MinMag {MinInt}, {BookCost:N0}g)"
            : $"{Name} ({LocalizedName}) [{BookColorLabel}] (MinMag {MinInt}, {BookCost:N0}g)";
}

/// <summary>
/// Exact Diablo 1 InvItemWidth / InvItemHeight mapping verified from devilution/Source/cursor.cpp.
/// </summary>
public static class DiabloCursorGrid
{
    public static (int w, int h) GetSizeByCursor(int iCurs)
    {
        if (iCurs < 0) return (1, 1);
        if (iCurs <= 49) return (1, 1);   // Rings, Amulets, Potions, Scrolls, Gold, Elixirs
        if (iCurs <= 55) return (1, 2);   // Daggers
        if (iCurs <= 74) return (1, 3);   // 1H Swords, Maces, Clubs
        if (iCurs <= 99) return (2, 2);   // Helms, Bucklers/Small Shields, Books (86/87/88)
        return (2, 3);                    // Armor, Bows, Axes, Staves, Tower Shields, 2H Swords
    }
}

/// <summary>
/// Complete Diablo 1 ItemStruct representation matching devilution structs.h (368 bytes in retail x86).
/// </summary>
public sealed class GeneratedItem
{
    public const int DurIndestructible = 255;

    public int Seed { get; set; }
    public ushort CreateInfo { get; set; }
    public int ItemType { get; set; }
    public int IdIdx { get; set; }
    public bool Identified { get; set; } = true;
    public ItemQuality Magical { get; set; } = ItemQuality.Normal;
    public string Name { get; set; } = "";
    public string IdentifiedName { get; set; } = "";
    public string IdentifiedNameLocalized { get; set; } = "";
    public int Loc { get; set; }
    public int Class { get; set; }
    public int Curs { get; set; }
    public int BaseValue { get; set; }
    public int IdentifiedValue { get; set; }
    public int MinDam { get; set; }
    public int MaxDam { get; set; }
    public int Ac { get; set; }
    public uint Flags { get; set; }
    public int MiscId { get; set; }
    public int Spell { get; set; }
    public string SpellName { get; set; } = "";
    public int Charges { get; set; }
    public int MaxCharges { get; set; }
    public int Durability { get; set; }
    public int MaxDur { get; set; }

    public int PLDam { get; set; }
    public int PLToHit { get; set; }
    public int PLAc { get; set; }
    public int PLStr { get; set; }
    public int PLMag { get; set; }
    public int PLDex { get; set; }
    public int PLVit { get; set; }
    public int PLFireRes { get; set; }
    public int PLLightRes { get; set; }
    public int PLMagicRes { get; set; }
    public int PLManaRaw { get; set; }   // 1/64 fixed point (<< 6)
    public int PLHpRaw { get; set; }     // 1/64 fixed point (<< 6)
    public int PLDamMod { get; set; }
    public int PLGetHit { get; set; }
    public int PLLight { get; set; }
    public sbyte SplLvlAdd { get; set; }
    public int Uid { get; set; }
    public int FMinDam { get; set; }
    public int FMaxDam { get; set; }
    public int LMinDam { get; set; }
    public int LMaxDam { get; set; }
    public int PLEnAc { get; set; }
    public sbyte PrePower { get; set; } = -1;
    public sbyte SufPower { get; set; } = -1;
    public int VAdd1 { get; set; }
    public int VMult1 { get; set; }
    public int VAdd2 { get; set; }
    public int VMult2 { get; set; }
    public sbyte MinStr { get; set; }
    public byte MinMag { get; set; }
    public sbyte MinDex { get; set; }

    public AffixData? AppliedPrefix { get; set; }
    public AffixData? AppliedSuffix { get; set; }
    public UniqueItemData? AppliedUnique { get; set; }
    public List<string> GenerationLog { get; set; } = new();

    public int EffectiveAc => Ac + (Ac * PLAc / 100);
    public int PLHpDisplay => PLHpRaw >> 6;
    public int PLManaDisplay => PLManaRaw >> 6;

    public byte[] ToNativeItemStructBytes()
    {
        byte[] buf = new byte[368];
        using var ms = new System.IO.MemoryStream(buf);
        using var bw = new System.IO.BinaryWriter(ms, Encoding.ASCII);

        bw.Write(Seed);
        bw.Write(CreateInfo);
        bw.Write((ushort)0);
        bw.Write(ItemType);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write(0);
        bw.Write((byte)0);
        bw.Write(new byte[3]);
        bw.Write(0);
        bw.Write(Identified ? 1 : 0);
        bw.Write((sbyte)Magical);
        WriteFixedString(bw, Name, 64);
        WriteFixedString(bw, IdentifiedName, 64);
        bw.Write((sbyte)Loc);
        bw.Write((sbyte)Class);
        bw.Write((byte)0);
        bw.Write(Curs);
        bw.Write(BaseValue);
        bw.Write(IdentifiedValue);
        bw.Write(MinDam);
        bw.Write(MaxDam);
        bw.Write(Ac);
        bw.Write(Flags);
        bw.Write(MiscId);
        bw.Write(Spell);
        bw.Write(Charges);
        bw.Write(MaxCharges);
        bw.Write(Durability);
        bw.Write(MaxDur);
        bw.Write(PLDam);
        bw.Write(PLToHit);
        bw.Write(PLAc);
        bw.Write(PLStr);
        bw.Write(PLMag);
        bw.Write(PLDex);
        bw.Write(PLVit);
        bw.Write(PLFireRes);
        bw.Write(PLLightRes);
        bw.Write(PLMagicRes);
        bw.Write(PLManaRaw);
        bw.Write(PLHpRaw);
        bw.Write(PLDamMod);
        bw.Write(PLGetHit);
        bw.Write(PLLight);
        bw.Write(SplLvlAdd);
        bw.Write((byte)0);
        bw.Write((ushort)0);
        bw.Write(Uid);
        bw.Write(FMinDam);
        bw.Write(FMaxDam);
        bw.Write(LMinDam);
        bw.Write(LMaxDam);
        bw.Write(PLEnAc);
        bw.Write(PrePower);
        bw.Write(SufPower);
        bw.Write((ushort)0);
        bw.Write(VAdd1);
        bw.Write(VMult1);
        bw.Write(VAdd2);
        bw.Write(VMult2);
        bw.Write(MinStr);
        bw.Write(MinMag);
        bw.Write(MinDex);
        bw.Write((byte)0);
        bw.Write(1);
        bw.Write(IdIdx);
        bw.Write(0);

        return buf;
    }

    private static void WriteFixedString(System.IO.BinaryWriter bw, string value, int size)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value ?? "");
        int len = Math.Min(bytes.Length, size - 1);
        bw.Write(bytes, 0, len);
        for (int i = len; i < size; i++)
            bw.Write((byte)0);
    }
}
