namespace Diablo1Trainer.Engine;

public enum ItemQuality
{
    Normal = 0,
    Magic = 1,
    Unique = 2
}

public enum ItemClass
{
    None = 0,
    Weapon = 1,
    Armor = 2,
    Misc = 3,
    Gold = 4,
    Quest = 5
}

public enum ItemEquipLoc
{
    Invalid = -1,
    None = 0,
    OneHand = 1,
    TwoHand = 2,
    Armor = 3,
    Helm = 4,
    Ring = 5,
    Amulet = 6,
    Unequipable = 7,
    Belt = 8
}

public enum ItemType
{
    None = -1,
    Misc = 0,
    Sword = 1,
    Axe = 2,
    Bow = 3,
    Mace = 4,
    Shield = 5,
    LightArmor = 6,
    Helm = 7,
    MediumArmor = 8,
    HeavyArmor = 9,
    Staff = 10,
    Gold = 11,
    Ring = 12,
    Amulet = 13
}

[Flags]
public enum AffixItemType
{
    None = 0,
    Misc = 0x1,
    Bow = 0x10,
    Staff = 0x100,
    Weapon = 0x1000,
    Shield = 0x10000,
    Armor = 0x100000
}

[Flags]
public enum GoodOrEvil : byte
{
    Any = 0x00,
    Evil = 0x01,
    Good = 0x10
}

public enum ItemMiscId
{
    None = 0,
    Staff = 23,
    Ring = 24,
    Amulet = 25,
    Unique = 26
}

[Flags]
public enum ItemCreateFlags : ushort
{
    LevelMask = 0x003F,
    OnlyGood = 0x0040,
    Uper15 = 0x0080,
    Uper1 = 0x0100,
    Unique = 0x0200,
    Smith = 0x0400,
    SmithPremium = 0x0800,
    Boy = 0x1000,
    Witch = 0x2000,
    Healer = 0x4000,
    PreGen = 0x8000,
    Useful = Uper15 | Uper1,
    Town = Smith | SmithPremium | Boy | Witch | Healer
}

public enum ItemEffectType
{
    Invalid = -1,
    ToHit = 0x0,
    ToHitCurse = 0x1,
    DamP = 0x2,
    DamPCurse = 0x3,
    ToHitDamP = 0x4,
    ToHitDamPCurse = 0x5,
    AcP = 0x6,
    AcPCurse = 0x7,
    FireRes = 0x8,
    LightRes = 0x9,
    MagicRes = 0xA,
    AllRes = 0xB,
    SplCost = 0xC,
    SplDur = 0xD,
    SplLvlAdd = 0xE,
    Charges = 0xF,
    FireDam = 0x10,
    LightDam = 0x11,
    Str = 0x13,
    StrCurse = 0x14,
    Mag = 0x15,
    MagCurse = 0x16,
    Dex = 0x17,
    DexCurse = 0x18,
    Vit = 0x19,
    VitCurse = 0x1A,
    Attribs = 0x1B,
    AttribsCurse = 0x1C,
    GetHitCurse = 0x1D,
    GetHit = 0x1E,
    Life = 0x1F,
    LifeCurse = 0x20,
    Mana = 0x21,
    ManaCurse = 0x22,
    Dur = 0x23,
    DurCurse = 0x24,
    Indestructible = 0x25,
    Light = 0x26,
    LightCurse = 0x27,
    MultArrows = 0x29,
    FireArrows = 0x2A,
    LightArrows = 0x2B,
    InvCurs = 0x2C,
    Thorns = 0x2D,
    NoMana = 0x2E,
    NoHealPlr = 0x2F,
    AbsHalfTrap = 0x34,
    Knockback = 0x35,
    NoHealMon = 0x36,
    StealMana = 0x37,
    StealLife = 0x38,
    TargAc = 0x39,
    FastAttack = 0x3A,
    FastRecover = 0x3B,
    FastBlock = 0x3C,
    DamMod = 0x3D,
    RndArrowVel = 0x3E,
    SetDam = 0x3F,
    SetDur = 0x40,
    NoMinStr = 0x41,
    Spell = 0x42,
    FastSwing = 0x43,
    OneHand = 0x44,
    ThreeXDamVDem = 0x45,
    AllResZero = 0x46,
    DrainLife = 0x48,
    RndStealLife = 0x49,
    Infravision = 0x4A,
    SetAc = 0x4B,
    AddAcLife = 0x4C,
    AddManaAc = 0x4D,
    FireResClvl = 0x4E,
    AcCurse = 0x4F
}

[Flags]
public enum ItemSpecialEffect : uint
{
    None = 0x00000000,
    Infravision = 0x00000001,
    RndStealLife = 0x00000002,
    RndArrowVel = 0x00000004,
    FireArrows = 0x00000008,
    FireDam = 0x00000010,
    LightDam = 0x00000020,
    DrainLife = 0x00000040,
    NoHealPlr = 0x00000100,
    MultArrows = 0x00000200,
    Knockback = 0x00000800,
    NoHealMon = 0x00001000,
    StealMana3 = 0x00002000,
    StealMana5 = 0x00004000,
    StealLife3 = 0x00008000,
    StealLife5 = 0x00010000,
    QuickAttack = 0x00020000,
    FastAttack = 0x00040000,
    FasterAttack = 0x00080000,
    FastestAttack = 0x00100000,
    FastRecover = 0x00200000,
    FasterRecover = 0x00400000,
    FastestRecover = 0x00800000,
    FastBlock = 0x01000000,
    LightArrows = 0x02000000,
    Thorns = 0x04000000,
    NoMana = 0x08000000,
    AbsHalfTrap = 0x10000000,
    ThreeXDamVDem = 0x40000000,
    AllResZero = 0x80000000
}

/// <summary>
/// Exact Diablo 1 Borland C/C++ LCG PRNG (engine.cpp: RndMult = 0x015A4E35, RndInc = 1).
/// </summary>
public sealed class DiabloRng
{
    private const int RndMult = 0x015A4E35;
    private const int RndInc = 1;
    private int _seed;

    public int CurrentSeed => _seed;

    public DiabloRng(int seed)
    {
        _seed = seed;
    }

    public void SetSeed(int seed) => _seed = seed;

    public int GetRndSeed()
    {
        unchecked
        {
            _seed = RndMult * _seed + RndInc;
            return _seed == int.MinValue ? int.MinValue : Math.Abs(_seed);
        }
    }

    public int Random(int v)
    {
        if (v <= 0)
            return 0;
        int s = GetRndSeed();
        if (v < 0xFFFF)
            return (s >> 16) % v;
        return s % v;
    }

    public int RndPL(int param1, int param2)
    {
        if (param2 <= param1)
            return param1;
        return param1 + Random(param2 - param1 + 1);
    }
}
