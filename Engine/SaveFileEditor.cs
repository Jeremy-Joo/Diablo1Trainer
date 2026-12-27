using System.IO;
using System.Text;

namespace Diablo1Trainer.Engine;

/// <summary>
/// Exact Diablo 1 & Hellfire level-up, EXP, HP/Mana, and attribute scaling rules
/// ported directly from devilution/Source/player.cpp.
/// </summary>
public static class DiabloHeroRules
{
    // Exact ExpLvlsTbl[0..50] from player.cpp (index = level; Lv 1 starts at 0, Lv 2 at 2000, Lv 50 at 1583495809)
    public static readonly uint[] ExpLvlsTbl =
    {
        0, 2000, 4620, 8040, 12489, 18258, 25712, 35309, 47622, 63364,
        83419, 108879, 141086, 181683, 231075, 313656, 424067, 571190, 766569, 1025154,
        1366227, 1814568, 2401895, 3168651, 4166200, 5459523, 7130496, 9281874, 12042092, 15571031,
        20066900, 25774405, 32994399, 42095202, 53525811, 67831218, 85670061, 107834823, 135274799, 169122009,
        210720231, 261657253, 323800420, 399335440, 490808349, 601170414, 733825617, 892680222, 1082908612, 1310707109,
        1583495809
    };

    // Starting stats: [classId] = (Str, Mag, Dex, Vit)
    public static readonly (byte Str, byte Mag, byte Dex, byte Vit)[] StartStats =
    {
        (30, 10, 20, 25), // 0: Warrior
        (20, 15, 30, 20), // 1: Rogue
        (15, 35, 15, 20), // 2: Sorcerer
        (25, 15, 25, 20), // 3: Monk
        (20, 20, 25, 20), // 4: Bard
        (40,  0, 20, 25), // 5: Barbarian
    };

    // Max base stats per class: [classId] = (Str, Mag, Dex, Vit)
    public static readonly (byte Str, byte Mag, byte Dex, byte Vit)[] MaxStats =
    {
        (250,  50,  60, 100), // 0: Warrior
        ( 55,  70, 250,  80), // 1: Rogue
        ( 45, 250,  85,  80), // 2: Sorcerer
        (150,  80, 150,  80), // 3: Monk
        (120, 120, 120, 100), // 4: Bard
        (255,   0,  55, 150), // 5: Barbarian
    };

    public static (byte Str, byte Mag, byte Dex, byte Vit) GetStartStats(int classId) =>
        StartStats[Math.Clamp(classId, 0, StartStats.Length - 1)];

    public static (byte Str, byte Mag, byte Dex, byte Vit) GetMaxStats(int classId) =>
        MaxStats[Math.Clamp(classId, 0, MaxStats.Length - 1)];

    public static uint GetExpForLevel(int level)
    {
        int idx = Math.Clamp(level - 1, 0, ExpLvlsTbl.Length - 1);
        return ExpLvlsTbl[idx];
    }

    public static uint GetNextLevelExp(int level)
    {
        int idx = Math.Clamp(level, 0, ExpLvlsTbl.Length - 1);
        return ExpLvlsTbl[idx];
    }

    /// <summary>
    /// Computes exact Diablo 1 pMaxHPBase (in 1/64 fixed-point raw units) from class, level, and base Vitality.
    /// Matches CreatePlayer + (level-1)*NextPlrLevel + (vit-startVit)*ModifyPlrVit.
    /// </summary>
    public static int CalculateBaseHpRaw(int classId, int level, int baseVit, bool isSinglePlayer = true)
    {
        int cls = Math.Clamp(classId, 0, 5);
        int lv = Math.Clamp(level, 1, 50);
        var start = StartStats[cls];

        // Lv 1 HP (CreatePlayer)
        int hp = (start.Vit + 10) << 6;
        if (cls is 0 or 5) hp <<= 1;                // Warrior, Barbarian: x2
        else if (cls is 1 or 3 or 4) hp += hp >> 1; // Rogue, Monk, Bard: x1.5

        // Per-level gain (NextPlrLevel)
        int perLvl = (cls == 2 ? 64 : 128) + (isSinglePlayer ? 1 : 0);
        hp += (lv - 1) * perLvl;

        // Per-vitality gain (ModifyPlrVit)
        int vitDiff = baseVit - start.Vit;
        int perVit = (cls is 0 or 5) ? 128 : 64;
        hp += vitDiff * perVit;

        return Math.Max(64, hp);
    }

    /// <summary>
    /// Computes exact Diablo 1 pMaxManaBase (in 1/64 fixed-point raw units) from class, level, and base Magic.
    /// Matches CreatePlayer + (level-1)*NextPlrLevel + (mag-startMag)*ModifyPlrMag.
    /// </summary>
    public static int CalculateBaseManaRaw(int classId, int level, int baseMag, bool isSinglePlayer = true)
    {
        int cls = Math.Clamp(classId, 0, 5);
        if (cls == 5) return 0; // Barbarian has 0 mana
        int lv = Math.Clamp(level, 1, 50);
        var start = StartStats[cls];

        // Lv 1 Mana (CreatePlayer)
        int mana = start.Mag << 6;
        if (cls == 2) mana <<= 1;                      // Sorcerer: x2
        else if (cls == 4) mana += mana * 3 / 4;       // Bard: x1.75
        else if (cls is 1 or 3) mana += mana >> 1;     // Rogue, Monk: x1.5

        // Per-level gain (NextPlrLevel)
        int perLvl = (cls == 0 ? 64 : 128) + (isSinglePlayer ? 1 : 0);
        mana += (lv - 1) * perLvl;

        // Per-magic gain (ModifyPlrMag)
        int magDiff = baseMag - start.Mag;
        int perMag = cls switch
        {
            2 => 128, // Sorcerer: +2/mag
            4 => 96,  // Bard: +1.5/mag
            _ => 64   // Warrior, Rogue, Monk: +1/mag
        };
        mana += magDiff * perMag;

        return Math.Max(0, mana);
    }

    public static int CalculateDamageMod(int classId, int level, int str, int dex) => classId switch
    {
        3 => (str + dex) * level / 150,       // Monk
        1 or 4 => (str + dex) * level / 200,  // Rogue, Bard
        _ => str * level / 100                // Warrior, Sorcerer, Barbarian
    };

    public static int CalculateBaseToHit(int classId, int dex)
    {
        int bonus = classId switch
        {
            0 or 5 => 20, // Warrior/Barbarian melee bonus
            1 => 20,      // Rogue bow bonus
            _ => 10
        };
        return 50 + dex / 2 + bonus;
    }
}

public sealed class SaveHeroSlot
{
    public string Area { get; init; } = ""; // "Equip", "Inv", "Belt"
    public int Index { get; init; }
    public string SlotLabel { get; init; } = "";
    public bool IsEmpty { get; init; }
    public ushort Idx { get; init; }
    public uint Seed { get; init; }
    public ushort CreateInfo { get; init; }
    public byte Dur { get; init; }
    public byte MaxDur { get; init; }
    public byte Charges { get; init; }
    public byte MaxCharges { get; init; }
    public ushort Value { get; init; }
    public int CursorId { get; init; }
    public int GridWidth { get; set; } = 1;
    public int GridHeight { get; set; } = 1;
    public int GridX { get; set; } = -1;
    public int GridY { get; set; } = -1;
    public ItemQuality Quality { get; init; } = ItemQuality.Normal;
    public string ResolvedName { get; init; } = "";
    public string ShortName { get; init; } = "";

    public string DisplayText => IsEmpty
        ? $"[{SlotLabel}] (Empty)"
        : $"[{SlotLabel}] {ResolvedName}  (ID={Idx}, Seed=0x{Seed:X8}, Val={Value})";
}

public sealed class SaveSpellEntry
{
    public int SpellId { get; init; }
    public string Name { get; init; } = "";
    public byte Level { get; set; }
    public bool Learned { get; set; }

    public string DisplayLabel => $"{SpellId:D2}. {Name}";
}

public sealed class LoadedSaveHero
{
    public string FilePath { get; init; } = "";
    public string UsedPassword { get; init; } = "";
    public string DetectedOrigin { get; init; } = "";
    public bool HasGameEntry { get; init; }
    public bool HasDevilutionXExtras { get; init; }
    public bool IsSinglePlayer => UsedPassword is "xrgyrkj1" or "adslhfb1";

    public byte[] RawHeroBytes { get; init; } = Array.Empty<byte>();
    public int HeroMpqBlockIndex { get; init; }
    public uint HeroMpqOffset { get; set; }
    public uint HeroMpqArchSize { get; set; }
    public uint HeroMpqFlags { get; set; }

    public string Name { get; set; } = "";
    public byte ClassId { get; set; }
    public byte Level { get; set; }
    public byte StatPts { get; set; }
    public uint Experience { get; set; }
    public byte BaseStr { get; set; }
    public byte BaseMag { get; set; }
    public byte BaseDex { get; set; }
    public byte BaseVit { get; set; }
    public int Gold { get; set; }
    public int HpBaseRaw { get; set; }      // 1/64 fixed point
    public int MaxHpBaseRaw { get; set; }   // 1/64 fixed point
    public int ManaBaseRaw { get; set; }    // 1/64 fixed point
    public int MaxManaBaseRaw { get; set; } // 1/64 fixed point
    public byte[] SpellLevels { get; set; } = new byte[37];
    public ulong MemSpells { get; set; }
    public byte NumInv { get; set; }
    public sbyte[] InvGrid { get; set; } = new sbyte[40];
    public byte TownWarps { get; set; }     // bit0=Catacombs, bit1=Caves, bit2=Hell
    public byte IsHellfire { get; set; }
    public uint DiabloKillLevel { get; set; }
    public uint Difficulty { get; set; }

    public List<SaveHeroSlot> Equipped { get; init; } = new();
    public List<SaveHeroSlot> Inventory { get; init; } = new();
    public List<SaveHeroSlot> Belt { get; init; } = new();

    public int HpDisplay => HpBaseRaw >> 6;
    public int MaxHpDisplay => MaxHpBaseRaw >> 6;
    public int ManaDisplay => ManaBaseRaw >> 6;
    public int MaxManaDisplay => MaxManaBaseRaw >> 6;

    public string ClassName => ClassId switch
    {
        0 => "Warrior",
        1 => "Rogue",
        2 => "Sorcerer",
        3 => "Monk",
        4 => "Bard",
        5 => "Barbarian",
        _ => $"Class({ClassId})"
    };
}

/// <summary>
/// Pure C# reader & writer for Diablo 1 and DevilutionX .sv / .hsv character save files.
/// </summary>
public sealed class SaveFileEditor
{
    public const int Off_pName = 16;             // char[32]
    public const int Off_pClass = 48;            // uint8
    public const int Off_pBaseStr = 49;          // uint8
    public const int Off_pBaseMag = 50;          // uint8
    public const int Off_pBaseDex = 51;          // uint8
    public const int Off_pBaseVit = 52;          // uint8
    public const int Off_pLevel = 53;            // uint8
    public const int Off_pStatPts = 54;          // uint8
    public const int Off_pExperience = 55;       // uint32
    public const int Off_pGold = 59;             // int32
    public const int Off_pHPBase = 63;           // int32
    public const int Off_pMaxHPBase = 67;        // int32
    public const int Off_pManaBase = 71;         // int32
    public const int Off_pMaxManaBase = 75;      // int32
    public const int Off_pSplLvl = 79;           // uint8[37]
    public const int Off_pMemSpells = 116;       // uint64
    public const int Off_InvBody = 124;          // 7 * 19 = 133
    public const int Off_InvList = 257;          // 40 * 19 = 760
    public const int Off_InvGrid = 1017;         // int8[40]
    public const int Off_pNumInv = 1057;         // uint8
    public const int Off_SpdList = 1058;         // 8 * 19 = 152
    public const int Off_pTownWarps = 1210;      // int8
    public const int Off_bIsHellfire = 1216;     // int8
    public const int Off_pDiabloKillLevel = 1232;// uint32
    public const int Off_pDifficulty = 1236;     // uint32
    public const int ItemPackSize = 19;

    private static readonly string[] EquipNames = { "Head", "Ring-L", "Ring-R", "Amulet", "Hand-L", "Hand-R", "Chest" };
    private static readonly string[] SavePasswords = { "xrgyrkj1", "szqnlsk1", "adslhfb1", "lshbkfg1" };
    private static readonly uint[] MpqCryptTable = BuildMpqCryptTable();

    public static (LoadedSaveHero? hero, string message) LoadSave(string filePath, DiabloDatabase db, ItemOptionEngine? engine = null)
    {
        if (!File.Exists(filePath))
            return (null, "파일이 존재하지 않습니다.");

        byte[] fileBytes = File.ReadAllBytes(filePath);
        if (fileBytes.Length < 32 || fileBytes[0] != 'M' || fileBytes[1] != 'P' || fileBytes[2] != 'Q' || fileBytes[3] != 0x1A)
            return (null, "유효한 MPQ(.sv/.hsv) 세이브 파일이 아닙니다.");

        uint sectorSizeShift = BitConverter.ToUInt16(fileBytes, 14);
        uint hashTableOffset = BitConverter.ToUInt32(fileBytes, 16);
        uint blockTableOffset = BitConverter.ToUInt32(fileBytes, 20);
        uint hashEntries = BitConverter.ToUInt32(fileBytes, 24);
        uint blockEntries = BitConverter.ToUInt32(fileBytes, 28);

        byte[] hashRaw = new byte[hashEntries * 16];
        Buffer.BlockCopy(fileBytes, (int)hashTableOffset, hashRaw, 0, hashRaw.Length);
        MpqDecrypt(hashRaw, MpqHash("(hash table)", 3));

        byte[] blockRaw = new byte[blockEntries * 16];
        Buffer.BlockCopy(fileBytes, (int)blockTableOffset, blockRaw, 0, blockRaw.Length);
        MpqDecrypt(blockRaw, MpqHash("(block table)", 3));

        int heroBlockIdx = FindMpqBlockIndex(hashRaw, (int)hashEntries, "hero");
        if (heroBlockIdx < 0)
            return (null, "세이브 파일 내부에 'hero' 엔트리가 없습니다.");

        bool hasGame = FindMpqBlockIndex(hashRaw, (int)hashEntries, "game") >= 0;
        bool hasDevXExtras =
            FindMpqBlockIndex(hashRaw, (int)hashEntries, "heroitems") >= 0 ||
            FindMpqBlockIndex(hashRaw, (int)hashEntries, "additional") >= 0 ||
            FindMpqBlockIndex(hashRaw, (int)hashEntries, "stash") >= 0;

        uint bOff = BitConverter.ToUInt32(blockRaw, heroBlockIdx * 16);
        uint bArch = BitConverter.ToUInt32(blockRaw, heroBlockIdx * 16 + 4);
        uint bSize = BitConverter.ToUInt32(blockRaw, heroBlockIdx * 16 + 8);
        uint bFlags = BitConverter.ToUInt32(blockRaw, heroBlockIdx * 16 + 12);

        byte[] heroEnc = ReadMpqEntry(fileBytes, bOff, bArch, bSize, bFlags, (int)(512 << (int)sectorSizeShift));

        byte[]? decoded = null;
        string usedPw = "";
        foreach (string pw in SavePasswords)
        {
            decoded = CodecDecode(heroEnc, pw);
            if (decoded != null) { usedPw = pw; break; }
        }

        if (decoded == null || decoded.Length < 1210)
            return (null, "hero 데이터 복호화에 실패했습니다.");

        byte bIsHf = decoded.Length > Off_bIsHellfire ? decoded[Off_bIsHellfire] : (byte)0;
        string origin = hasDevXExtras
            ? (bIsHf != 0 ? "DevilutionX (Hellfire)" : "DevilutionX (Diablo)")
            : (bIsHf != 0 || filePath.EndsWith(".hsv", StringComparison.OrdinalIgnoreCase)
                ? "Hellfire / DevilutionX"
                : "Original Diablo 1 (DevilutionX Compatible)");

        var hero = ParseHero(filePath, usedPw, origin, hasGame, hasDevXExtras, decoded, heroBlockIdx, bOff, bArch, bFlags, db, engine);
        return (hero, $"로드 완료: {hero.Name} (Lv.{hero.Level} {hero.ClassName}, {origin})");
    }

    public static LoadedSaveHero ParseHero(
        string filePath, string usedPw, string origin, bool hasGame, bool hasDevXExtras,
        byte[] dec, int blockIdx, uint bOff, uint bArch, uint bFlags, DiabloDatabase db, ItemOptionEngine? engine)
    {
        var hero = new LoadedSaveHero
        {
            FilePath = filePath,
            UsedPassword = usedPw,
            DetectedOrigin = origin,
            HasGameEntry = hasGame,
            HasDevilutionXExtras = hasDevXExtras,
            RawHeroBytes = (byte[])dec.Clone(),
            HeroMpqBlockIndex = blockIdx,
            HeroMpqOffset = bOff,
            HeroMpqArchSize = bArch,
            HeroMpqFlags = bFlags,
            Name = ReadAsciiZ(dec, Off_pName, 32),
            ClassId = dec[Off_pClass],
            BaseStr = dec[Off_pBaseStr],
            BaseMag = dec[Off_pBaseMag],
            BaseDex = dec[Off_pBaseDex],
            BaseVit = dec[Off_pBaseVit],
            Level = dec[Off_pLevel],
            StatPts = dec[Off_pStatPts],
            Experience = BitConverter.ToUInt32(dec, Off_pExperience),
            Gold = BitConverter.ToInt32(dec, Off_pGold),
            HpBaseRaw = BitConverter.ToInt32(dec, Off_pHPBase),
            MaxHpBaseRaw = BitConverter.ToInt32(dec, Off_pMaxHPBase),
            ManaBaseRaw = BitConverter.ToInt32(dec, Off_pManaBase),
            MaxManaBaseRaw = BitConverter.ToInt32(dec, Off_pMaxManaBase),
            MemSpells = BitConverter.ToUInt64(dec, Off_pMemSpells),
            NumInv = dec[Off_pNumInv],
            TownWarps = dec.Length > Off_pTownWarps ? dec[Off_pTownWarps] : (byte)0,
            IsHellfire = dec.Length > Off_bIsHellfire ? dec[Off_bIsHellfire] : (byte)0,
            DiabloKillLevel = dec.Length >= Off_pDiabloKillLevel + 4 ? BitConverter.ToUInt32(dec, Off_pDiabloKillLevel) : 0,
            Difficulty = dec.Length >= Off_pDifficulty + 4 ? BitConverter.ToUInt32(dec, Off_pDifficulty) : 0
        };

        Buffer.BlockCopy(dec, Off_pSplLvl, hero.SpellLevels, 0, 37);
        for (int i = 0; i < 40; i++)
            hero.InvGrid[i] = unchecked((sbyte)dec[Off_InvGrid + i]);

        RebuildSlotLists(hero, db, engine);
        return hero;
    }

    public static void RebuildSlotLists(LoadedSaveHero hero, DiabloDatabase db, ItemOptionEngine? engine = null)
    {
        hero.Equipped.Clear();
        hero.Inventory.Clear();
        hero.Belt.Clear();

        for (int i = 0; i < 7; i++)
            hero.Equipped.Add(ParseItemPack(hero.RawHeroBytes, Off_InvBody + i * ItemPackSize, "Equip", i, EquipNames[i], db, engine));

        int invCount = Math.Min((int)hero.NumInv, 40);
        for (int i = 0; i < invCount; i++)
        {
            var slot = ParseItemPack(hero.RawHeroBytes, Off_InvList + i * ItemPackSize, "Inv", i, $"Inv #{i}", db, engine);
            // Locate exact top-left (GridX, GridY) from InvGrid[40]
            int minX = 99, minY = 99, maxX = -1, maxY = -1;
            int targetId = i + 1;
            for (int cell = 0; cell < 40; cell++)
            {
                if (Math.Abs(hero.InvGrid[cell]) == targetId)
                {
                    int cx = cell % 10;
                    int cy = cell / 10;
                    if (cx < minX) minX = cx;
                    if (cy < minY) minY = cy;
                    if (cx > maxX) maxX = cx;
                    if (cy > maxY) maxY = cy;
                }
            }
            if (maxX >= 0)
            {
                slot.GridX = minX;
                slot.GridY = minY;
                slot.GridWidth = maxX - minX + 1;
                slot.GridHeight = maxY - minY + 1;
            }
            hero.Inventory.Add(slot);
        }

        for (int i = 0; i < 8; i++)
            hero.Belt.Add(ParseItemPack(hero.RawHeroBytes, Off_SpdList + i * ItemPackSize, "Belt", i, $"Belt #{i + 1}", db, engine));
    }

    public static (bool ok, string msg) GrantItemToInventoryAt(LoadedSaveHero hero, GeneratedItem item, DiabloDatabase db, ItemOptionEngine? engine = null, int? preferredX = null, int? preferredY = null)
    {
        if (hero.NumInv >= 40)
            return (false, "세이브 인벤토리(40개)가 가득 찼습니다.");

        var (w, h) = DiabloCursorGrid.GetSizeByCursor(item.Curs);
        int fx = -1, fy = -1;

        bool CanFit(int x, int y)
        {
            if (x < 0 || y < 0 || x + w > 10 || y + h > 4) return false;
            for (int dy = 0; dy < h; dy++)
                for (int dx = 0; dx < w; dx++)
                    if (hero.InvGrid[(y + dy) * 10 + (x + dx)] != 0)
                        return false;
            return true;
        }

        if (preferredX.HasValue && preferredY.HasValue && CanFit(preferredX.Value, preferredY.Value))
        {
            fx = preferredX.Value;
            fy = preferredY.Value;
        }
        else
        {
            for (int y = 0; y <= 4 - h && fx == -1; y++)
                for (int x = 0; x <= 10 - w; x++)
                    if (CanFit(x, y)) { fx = x; fy = y; break; }
        }

        if (fx == -1)
            return (false, $"인벤토리에 {w}×{h} 빈 공간이 없습니다. 아이템을 삭제하거나 기존 슬롯을 교체하세요.");

        int slotIdx = hero.NumInv;
        byte[] pack = DevilutionXBridge.ToItemPackBytes(item);
        Buffer.BlockCopy(pack, 0, hero.RawHeroBytes, Off_InvList + slotIdx * ItemPackSize, ItemPackSize);

        sbyte posVal = (sbyte)(slotIdx + 1);
        sbyte negVal = (sbyte)(-(slotIdx + 1));
        for (int dy = 0; dy < h; dy++)
        {
            for (int dx = 0; dx < w; dx++)
            {
                bool isAnchor = (dx == 0 && dy == h - 1);
                sbyte v = isAnchor ? posVal : negVal;
                hero.InvGrid[(fy + dy) * 10 + (fx + dx)] = v;
                hero.RawHeroBytes[Off_InvGrid + (fy + dy) * 10 + (fx + dx)] = unchecked((byte)v);
            }
        }

        hero.NumInv++;
        hero.RawHeroBytes[Off_pNumInv] = hero.NumInv;
        RebuildSlotLists(hero, db, engine);
        return (true, $"인벤토리 ({fx},{fy}) [{w}×{h}]에 부여됨: {item.IdentifiedName} — [저장]을 눌러 파일에 기록하세요.");
    }

    public static (bool ok, string msg) ReplaceSlot(LoadedSaveHero hero, string area, int index, GeneratedItem item, DiabloDatabase db, ItemOptionEngine? engine = null)
    {
        if (area == "Inv" && index >= 0 && index < hero.NumInv)
        {
            var (w, h) = DiabloCursorGrid.GetSizeByCursor(item.Curs);
            int targetId = index + 1;

            // Find current top-left anchor before clearing
            int oldX = 99, oldY = 99;
            var backupGrid = (sbyte[])hero.InvGrid.Clone();
            for (int c = 0; c < 40; c++)
            {
                if (Math.Abs(hero.InvGrid[c]) == targetId)
                {
                    oldX = Math.Min(oldX, c % 10);
                    oldY = Math.Min(oldY, c / 10);
                    hero.InvGrid[c] = 0;
                }
            }

            bool CanFit(int x, int y)
            {
                if (x < 0 || y < 0 || x + w > 10 || y + h > 4) return false;
                for (int dy = 0; dy < h; dy++)
                    for (int dx = 0; dx < w; dx++)
                        if (hero.InvGrid[(y + dy) * 10 + (x + dx)] != 0)
                            return false;
                return true;
            }

            int fx = -1, fy = -1;
            if (oldX < 10 && oldY < 4 && CanFit(oldX, oldY)) { fx = oldX; fy = oldY; }
            else
            {
                for (int y = 0; y <= 4 - h && fx == -1; y++)
                    for (int x = 0; x <= 10 - w; x++)
                        if (CanFit(x, y)) { fx = x; fy = y; break; }
            }

            if (fx == -1)
            {
                Array.Copy(backupGrid, hero.InvGrid, 40);
                return (false, $"교체할 아이템 크기({w}×{h})가 들어갈 인벤토리 공간이 부족합니다.");
            }

            sbyte posVal = (sbyte)targetId;
            sbyte negVal = (sbyte)(-targetId);
            for (int dy = 0; dy < h; dy++)
                for (int dx = 0; dx < w; dx++)
                    hero.InvGrid[(fy + dy) * 10 + (fx + dx)] = (dx == 0 && dy == h - 1) ? posVal : negVal;

            for (int c = 0; c < 40; c++)
                hero.RawHeroBytes[Off_InvGrid + c] = unchecked((byte)hero.InvGrid[c]);

            byte[] invPack = DevilutionXBridge.ToItemPackBytes(item);
            Buffer.BlockCopy(invPack, 0, hero.RawHeroBytes, Off_InvList + index * ItemPackSize, ItemPackSize);
            RebuildSlotLists(hero, db, engine);
            return (true, $"인벤토리 #{index} ({fx},{fy}) [{w}×{h}] 교체됨 ← {item.IdentifiedName} — [저장]을 눌러 기록하세요.");
        }

        int offset = area switch
        {
            "Equip" when index is >= 0 and < 7 => Off_InvBody + index * ItemPackSize,
            "Belt" when index is >= 0 and < 8 => Off_SpdList + index * ItemPackSize,
            _ => -1
        };
        if (offset < 0) return (false, "잘못된 슬롯입니다.");

        byte[] pack = DevilutionXBridge.ToItemPackBytes(item);
        Buffer.BlockCopy(pack, 0, hero.RawHeroBytes, offset, ItemPackSize);
        RebuildSlotLists(hero, db, engine);
        return (true, $"슬롯 교체됨: {area}[{index}] ← {item.IdentifiedName} — [저장]을 눌러 파일에 기록하세요.");
    }

    /// <summary>
    /// Removes an item from Equip / Belt / InvList cleanly (exact port of Player::RemoveInvItem).
    /// </summary>
    public static (bool ok, string msg) DeleteSlot(LoadedSaveHero hero, string area, int index, DiabloDatabase db, ItemOptionEngine? engine = null)
    {
        if (area == "Equip" && index is >= 0 and < 7)
        {
            WriteEmptyItemPack(hero.RawHeroBytes, Off_InvBody + index * ItemPackSize);
            RebuildSlotLists(hero, db, engine);
            return (true, $"장착 슬롯 {EquipNames[index]} 비움.");
        }
        if (area == "Belt" && index is >= 0 and < 8)
        {
            WriteEmptyItemPack(hero.RawHeroBytes, Off_SpdList + index * ItemPackSize);
            RebuildSlotLists(hero, db, engine);
            return (true, $"벨트 #{index + 1} 비움.");
        }
        if (area == "Inv" && index >= 0 && index < hero.NumInv)
        {
            int targetId = index + 1;
            for (int c = 0; c < 40; c++)
            {
                sbyte v = hero.InvGrid[c];
                if (v == targetId || v == -targetId) v = 0;
                else if (v > targetId) v--;
                else if (v < -targetId) v++;
                hero.InvGrid[c] = v;
                hero.RawHeroBytes[Off_InvGrid + c] = unchecked((byte)v);
            }

            // Shift InvList left
            for (int i = index; i < hero.NumInv - 1; i++)
            {
                Buffer.BlockCopy(hero.RawHeroBytes, Off_InvList + (i + 1) * ItemPackSize,
                                 hero.RawHeroBytes, Off_InvList + i * ItemPackSize, ItemPackSize);
            }
            WriteEmptyItemPack(hero.RawHeroBytes, Off_InvList + (hero.NumInv - 1) * ItemPackSize);
            hero.NumInv--;
            hero.RawHeroBytes[Off_pNumInv] = hero.NumInv;
            RebuildSlotLists(hero, db, engine);
            return (true, $"인벤토리 #{index} 삭제 완료 (남은 아이템 {hero.NumInv}/40).");
        }
        return (false, "삭제할 슬롯이 유효하지 않습니다.");
    }

    private static void WriteEmptyItemPack(byte[] buf, int off)
    {
        Array.Clear(buf, off, ItemPackSize);
        buf[off + 6] = 0xFF;
        buf[off + 7] = 0xFF;
    }

    public static void ApplyHeroStatsToBuffer(LoadedSaveHero hero)
    {
        // pName[32]
        Array.Clear(hero.RawHeroBytes, Off_pName, 32);
        byte[] nameBytes = Encoding.ASCII.GetBytes(hero.Name ?? "");
        Buffer.BlockCopy(nameBytes, 0, hero.RawHeroBytes, Off_pName, Math.Min(31, nameBytes.Length));

        hero.RawHeroBytes[Off_pClass] = hero.ClassId;
        hero.RawHeroBytes[Off_pBaseStr] = hero.BaseStr;
        hero.RawHeroBytes[Off_pBaseMag] = hero.BaseMag;
        hero.RawHeroBytes[Off_pBaseDex] = hero.BaseDex;
        hero.RawHeroBytes[Off_pBaseVit] = hero.BaseVit;
        hero.RawHeroBytes[Off_pLevel] = hero.Level;
        hero.RawHeroBytes[Off_pStatPts] = hero.StatPts;
        Buffer.BlockCopy(BitConverter.GetBytes(hero.Experience), 0, hero.RawHeroBytes, Off_pExperience, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(hero.Gold), 0, hero.RawHeroBytes, Off_pGold, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(hero.HpBaseRaw), 0, hero.RawHeroBytes, Off_pHPBase, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(hero.MaxHpBaseRaw), 0, hero.RawHeroBytes, Off_pMaxHPBase, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(hero.ManaBaseRaw), 0, hero.RawHeroBytes, Off_pManaBase, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(hero.MaxManaBaseRaw), 0, hero.RawHeroBytes, Off_pMaxManaBase, 4);
        Buffer.BlockCopy(hero.SpellLevels, 0, hero.RawHeroBytes, Off_pSplLvl, 37);
        Buffer.BlockCopy(BitConverter.GetBytes(hero.MemSpells), 0, hero.RawHeroBytes, Off_pMemSpells, 8);
        if (hero.RawHeroBytes.Length > Off_pTownWarps)
            hero.RawHeroBytes[Off_pTownWarps] = hero.TownWarps;
        if (hero.RawHeroBytes.Length >= Off_pDiabloKillLevel + 4)
            Buffer.BlockCopy(BitConverter.GetBytes(hero.DiabloKillLevel), 0, hero.RawHeroBytes, Off_pDiabloKillLevel, 4);
        if (hero.RawHeroBytes.Length >= Off_pDifficulty + 4)
            Buffer.BlockCopy(BitConverter.GetBytes(hero.Difficulty), 0, hero.RawHeroBytes, Off_pDifficulty, 4);
    }

    public static (bool ok, string msg) WriteSaveToDisk(LoadedSaveHero hero)
    {
        try
        {
            ApplyHeroStatsToBuffer(hero);

            string bakPath = hero.FilePath + ".bak";
            if (!File.Exists(bakPath))
                File.Copy(hero.FilePath, bakPath, overwrite: false);

            byte[] encoded = CodecEncode(hero.RawHeroBytes, hero.UsedPassword);
            byte[] fileBytes = File.ReadAllBytes(hero.FilePath);

            uint blockTableOffset = BitConverter.ToUInt32(fileBytes, 20);
            uint blockEntries = BitConverter.ToUInt32(fileBytes, 28);
            byte[] blockRaw = new byte[blockEntries * 16];
            Buffer.BlockCopy(fileBytes, (int)blockTableOffset, blockRaw, 0, blockRaw.Length);
            MpqDecrypt(blockRaw, MpqHash("(block table)", 3));

            uint newOffset;
            uint newArchSize = (uint)encoded.Length;
            uint newFlags = 0x80000000u;

            if (hero.HeroMpqArchSize >= encoded.Length)
            {
                newOffset = hero.HeroMpqOffset;
                Buffer.BlockCopy(encoded, 0, fileBytes, (int)newOffset, encoded.Length);
            }
            else
            {
                newOffset = (uint)fileBytes.Length;
                byte[] grown = new byte[fileBytes.Length + encoded.Length];
                Buffer.BlockCopy(fileBytes, 0, grown, 0, fileBytes.Length);
                Buffer.BlockCopy(encoded, 0, grown, (int)newOffset, encoded.Length);
                fileBytes = grown;
                Buffer.BlockCopy(BitConverter.GetBytes((uint)fileBytes.Length), 0, fileBytes, 8, 4);
            }

            int bi = hero.HeroMpqBlockIndex * 16;
            Buffer.BlockCopy(BitConverter.GetBytes(newOffset), 0, blockRaw, bi, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(newArchSize), 0, blockRaw, bi + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((uint)encoded.Length), 0, blockRaw, bi + 8, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(newFlags), 0, blockRaw, bi + 12, 4);
            MpqEncrypt(blockRaw, MpqHash("(block table)", 3));
            Buffer.BlockCopy(blockRaw, 0, fileBytes, (int)blockTableOffset, blockRaw.Length);

            File.WriteAllBytes(hero.FilePath, fileBytes);
            hero.HeroMpqOffset = newOffset;
            hero.HeroMpqArchSize = newArchSize;
            hero.HeroMpqFlags = newFlags;
            return (true, $"저장 완료! ({Path.GetFileName(hero.FilePath)}, 백업: {Path.GetFileName(bakPath)})\n※ 싱글 세이브에 진행 중 게임(game)이 있는 경우 게임에서 [New Game]으로 진입하면 변경된 캐릭터/인벤토리가 반영됩니다.");
        }
        catch (Exception ex)
        {
            return (false, $"저장 실패: {ex.Message}");
        }
    }

    private static SaveHeroSlot ParseItemPack(byte[] buf, int off, string area, int index, string label, DiabloDatabase db, ItemOptionEngine? engine)
    {
        uint seed = BitConverter.ToUInt32(buf, off);
        ushort ci = BitConverter.ToUInt16(buf, off + 4);
        ushort idx = BitConverter.ToUInt16(buf, off + 6);
        byte dur = buf[off + 9];
        byte mdur = buf[off + 10];
        byte ch = buf[off + 11];
        byte mch = buf[off + 12];
        ushort val = BitConverter.ToUInt16(buf, off + 13);

        if (idx == 0xFFFF)
            return new SaveHeroSlot { Area = area, Index = index, SlotLabel = label, IsEmpty = true };

        var baseItem = idx < db.BaseItems.Count ? db.BaseItems[idx] : null;
        int curs = baseItem?.ICurs ?? 0;
        var (w, h) = DiabloCursorGrid.GetSizeByCursor(curs);
        ItemQuality quality = ItemQuality.Normal;
        string name = baseItem != null ? baseItem.IName : $"Item #{idx}";
        string shortName = baseItem != null ? (string.IsNullOrWhiteSpace(baseItem.ISName) ? baseItem.IName : baseItem.ISName) : $"#{idx}";

        if (baseItem != null && baseItem.IsGold)
        {
            curs = val >= 2500 ? 6 : (val <= 1000 ? 4 : 5);
            (w, h) = (1, 1);
            name = $"{val:N0} Gold";
            shortName = $"{val}g";
        }
        else if ((ci & (ushort)ItemCreateFlags.Useful) == (ushort)ItemCreateFlags.Useful)
        {
            // Potions, Scrolls, Elixirs (CF_USEFUL = CF_UPER15 | CF_UPER1)
            quality = ItemQuality.Normal;
        }
        else if ((ci & (ushort)ItemCreateFlags.Unique) != 0 && (ci & (ushort)ItemCreateFlags.Town) == 0)
        {
            quality = ItemQuality.Unique;
            var u = db.Uniques.FirstOrDefault(x => x.Uid == (int)seed)
                    ?? (baseItem != null ? db.Uniques.FirstOrDefault(x => x.ItemId == baseItem.IItemId) : null);
            if (u != null) { name = u.Name; shortName = u.Name; }
        }
        else if (engine != null && baseItem != null && !baseItem.IsGold && !baseItem.IsScroll && baseItem.ItemTypeEnum != ItemType.Misc && ci != 0)
        {
            // Reconstruct magic/unique/book name directly from seed & createInfo!
            try
            {
                int lv = ci & (ushort)ItemCreateFlags.LevelMask;
                bool onlyGood = (ci & (ushort)ItemCreateFlags.OnlyGood) != 0;
                int uper = (ci & (ushort)ItemCreateFlags.Uper15) != 0 ? 15 : ((ci & (ushort)ItemCreateFlags.Uper1) != 0 ? 1 : 0);
                var rec = engine.GenerateLegitRoll(baseItem, Math.Max(1, lv), onlyGood, uper, unchecked((int)seed), forceMagic: false);
                if (!string.IsNullOrWhiteSpace(rec.IdentifiedName))
                {
                    name = rec.IdentifiedName;
                    quality = rec.Magical;
                    curs = rec.Curs;
                    (w, h) = DiabloCursorGrid.GetSizeByCursor(curs);
                }
            }
            catch { }
        }

        return new SaveHeroSlot
        {
            Area = area,
            Index = index,
            SlotLabel = label,
            IsEmpty = false,
            Idx = idx,
            Seed = seed,
            CreateInfo = ci,
            Dur = dur,
            MaxDur = mdur,
            Charges = ch,
            MaxCharges = mch,
            Value = val,
            CursorId = curs,
            GridWidth = w,
            GridHeight = h,
            Quality = quality,
            ResolvedName = name,
            ShortName = shortName
        };
    }

    // === Diablo 1 Custom SHA-1 + Codec ===
    private static uint Sha1Shift(uint word, int bits) =>
        (word & 0x80000000u) != 0 ? ((0xFFFFFFFFu << bits) | (word >> (32 - bits))) : ((word << bits) | (word >> (32 - bits)));

    private sealed class D1Sha1
    {
        public readonly uint[] State = { 0x67452301u, 0xEFCDAB89u, 0x98BADCFEu, 0x10325476u, 0xC3D2E1F0u };
        public void Calculate(uint[] block16)
        {
            uint[] w = new uint[80];
            Array.Copy(block16, w, 16);
            for (int i = 16; i < 80; i++) w[i] = w[i - 16] ^ w[i - 14] ^ w[i - 8] ^ w[i - 3];
            uint a = State[0], b = State[1], c = State[2], d = State[3], e = State[4];
            for (int i = 0; i < 80; i++)
            {
                uint f, k;
                if (i < 20) { f = (b & c) | ((~b) & d); k = 0x5A827999u; }
                else if (i < 40) { f = b ^ c ^ d; k = 0x6ED9EBA1u; }
                else if (i < 60) { f = (b & c) | (b & d) | (c & d); k = 0x8F1BBCDCu; }
                else { f = b ^ c ^ d; k = 0xCA62C1D6u; }
                uint temp = unchecked(Sha1Shift(a, 5) + f + e + w[i] + k);
                e = d; d = c; c = Sha1Shift(b, 30); b = a; a = temp;
            }
            unchecked { State[0] += a; State[1] += b; State[2] += c; State[3] += d; State[4] += e; }
        }
    }

    private static D1Sha1 CodecInitKey(string password)
    {
        byte[] pwSrc = Encoding.ASCII.GetBytes(password);
        byte[] pw64 = new byte[64];
        for (int i = 0; i < 64; i++) pw64[i] = pwSrc[i % pwSrc.Length];
        uint[] pw = new uint[16];
        for (int i = 0; i < 16; i++) pw[i] = BitConverter.ToUInt32(pw64, i * 4);
        var c1 = new D1Sha1();
        c1.Calculate(pw);
        uint[] key = { 2908958655u,4146550480u,658981742u,1113311088u,3927878744u,679301322u,1760465731u,3305370375u,2269115995u,3928541685u,580724401u,2607446661u,2233092279u,2416822349u,4106933702u,3046442503u };
        for (int i = 0; i < 16; i++) key[i] ^= c1.State[(i + 3) % 5];
        var ctx = new D1Sha1();
        ctx.Calculate(key);
        return ctx;
    }

    public static byte[]? CodecDecode(byte[] raw, string password)
    {
        if (raw.Length <= 8) return null;
        int size = raw.Length - 8;
        if (size % 64 != 0) return null;
        var ctx = CodecInitKey(password);
        byte[] output = new byte[size];
        uint[] buf = new uint[16];
        for (int off = 0; off < size; off += 64)
        {
            for (int i = 0; i < 16; i++) buf[i] = BitConverter.ToUInt32(raw, off + i * 4) ^ ctx.State[i % 5];
            ctx.Calculate(buf);
            for (int i = 0; i < 16; i++) Buffer.BlockCopy(BitConverter.GetBytes(buf[i]), 0, output, off + i * 4, 4);
        }
        uint checksum = BitConverter.ToUInt32(raw, size);
        byte err = raw[size + 4];
        byte lastChunk = raw[size + 5];
        if (err > 0 || checksum != ctx.State[0]) return null;
        int realLen = size + lastChunk - 64;
        if (realLen <= 0 || realLen > size) return null;
        byte[] trimmed = new byte[realLen];
        Buffer.BlockCopy(output, 0, trimmed, 0, realLen);
        return trimmed;
    }

    public static byte[] CodecEncode(byte[] plain, string password)
    {
        int padded = plain.Length % 64 == 0 ? plain.Length : plain.Length + (64 - plain.Length % 64);
        byte[] result = new byte[padded + 8];
        var ctx = CodecInitKey(password);
        uint[] buf = new uint[16];
        uint[] dst = new uint[5];
        int rem = plain.Length, srcOff = 0, dstOff = 0;
        byte lastChunk = 64;
        while (rem > 0)
        {
            int chunk = Math.Min(rem, 64);
            byte[] block = new byte[64];
            Buffer.BlockCopy(plain, srcOff, block, 0, chunk);
            for (int i = 0; i < 16; i++) buf[i] = BitConverter.ToUInt32(block, i * 4);
            Array.Copy(ctx.State, dst, 5);
            ctx.Calculate(buf);
            for (int i = 0; i < 16; i++) Buffer.BlockCopy(BitConverter.GetBytes(buf[i] ^ dst[i % 5]), 0, result, dstOff + i * 4, 4);
            srcOff += chunk; dstOff += 64; rem -= chunk; lastChunk = (byte)chunk;
        }
        Buffer.BlockCopy(BitConverter.GetBytes(ctx.State[0]), 0, result, padded, 4);
        result[padded + 4] = 0; result[padded + 5] = lastChunk; result[padded + 6] = 0; result[padded + 7] = 0;
        return result;
    }

    // === MPQ Helpers ===
    private static uint[] BuildMpqCryptTable()
    {
        uint[] tbl = new uint[0x500];
        uint seed = 0x00100001u;
        for (int i = 0; i < 256; i++)
        {
            int idx = i;
            for (int j = 0; j < 5; j++)
            {
                seed = (seed * 125 + 3) % 0x2AAAABu; uint t1 = (seed & 0xFFFF) << 16;
                seed = (seed * 125 + 3) % 0x2AAAABu; uint t2 = seed & 0xFFFF;
                tbl[idx] = t1 | t2; idx += 0x100;
            }
        }
        return tbl;
    }

    private static uint MpqHash(string text, int hashType)
    {
        uint s1 = 0x7FED7FEDu, s2 = 0xEEEEEEEEu;
        foreach (char c in text.ToUpperInvariant())
        {
            uint ch = c;
            s1 = MpqCryptTable[(hashType << 8) + (int)ch] ^ unchecked(s1 + s2);
            s2 = unchecked(ch + s1 + s2 + (s2 << 5) + 3);
        }
        return s1;
    }

    private static void MpqDecrypt(byte[] data, uint key)
    {
        uint s1 = key, s2 = 0xEEEEEEEEu;
        int n = data.Length / 4;
        for (int i = 0; i < n; i++)
        {
            s2 = unchecked(s2 + MpqCryptTable[0x400 + (int)(s1 & 0xFF)]);
            uint val = BitConverter.ToUInt32(data, i * 4) ^ unchecked(s1 + s2);
            s1 = unchecked(((~s1 << 0x15) + 0x11111111u) | (s1 >> 0x0B));
            s2 = unchecked(val + s2 + (s2 << 5) + 3);
            Buffer.BlockCopy(BitConverter.GetBytes(val), 0, data, i * 4, 4);
        }
    }

    private static void MpqEncrypt(byte[] data, uint key)
    {
        uint s1 = key, s2 = 0xEEEEEEEEu;
        int n = data.Length / 4;
        for (int i = 0; i < n; i++)
        {
            s2 = unchecked(s2 + MpqCryptTable[0x400 + (int)(s1 & 0xFF)]);
            uint plain = BitConverter.ToUInt32(data, i * 4);
            uint enc = plain ^ unchecked(s1 + s2);
            s1 = unchecked(((~s1 << 0x15) + 0x11111111u) | (s1 >> 0x0B));
            s2 = unchecked(plain + s2 + (s2 << 5) + 3);
            Buffer.BlockCopy(BitConverter.GetBytes(enc), 0, data, i * 4, 4);
        }
    }

    private static int FindMpqBlockIndex(byte[] hashTable, int entries, string filename)
    {
        uint ha = MpqHash(filename, 1), hb = MpqHash(filename, 2);
        for (int i = 0; i < entries; i++)
        {
            uint a = BitConverter.ToUInt32(hashTable, i * 16);
            uint b = BitConverter.ToUInt32(hashTable, i * 16 + 4);
            uint idx = BitConverter.ToUInt32(hashTable, i * 16 + 12);
            if (a == ha && b == hb && idx < 0xFFFFFFFEu) return (int)idx;
        }
        return -1;
    }

    private static byte[] ReadMpqEntry(byte[] mpq, uint offset, uint archSize, uint realSize, uint flags, int sectorSize)
    {
        byte[] raw = new byte[archSize];
        Buffer.BlockCopy(mpq, (int)offset, raw, 0, (int)archSize);
        bool implode = (flags & 0x00000100u) != 0, compress = (flags & 0x00000200u) != 0, single = (flags & 0x01000000u) != 0;
        if (!implode && !compress)
        {
            byte[] plain = new byte[realSize];
            Buffer.BlockCopy(raw, 0, plain, 0, (int)Math.Min(realSize, archSize));
            return plain;
        }
        if (single) return raw.Length == realSize ? raw : PkwareExplode(implode ? raw : raw[1..]);
        int numSectors = (int)((realSize + sectorSize - 1) / sectorSize);
        uint[] pos = new uint[numSectors + 1];
        for (int i = 0; i <= numSectors; i++) pos[i] = BitConverter.ToUInt32(raw, i * 4);
        using var ms = new MemoryStream((int)realSize);
        int rem = (int)realSize;
        for (int i = 0; i < numSectors; i++)
        {
            int len = (int)(pos[i + 1] - pos[i]), exp = Math.Min(sectorSize, rem);
            byte[] sec = new byte[len];
            Buffer.BlockCopy(raw, (int)pos[i], sec, 0, len);
            if (len < exp) sec = implode ? PkwareExplode(sec) : PkwareExplode(sec[1..]);
            ms.Write(sec, 0, sec.Length); rem -= sec.Length;
        }
        return ms.ToArray();
    }

    private static readonly int[] LitLen = { 11,124,8,7,28,7,188,13,76,4,10,8,12,10,12,10,8,23,8,9,7,6,7,8,7,6,55,8,23,24,12,11,7,9,11,12,6,7,22,5,7,24,6,11,9,6,7,22,7,11,38,7,9,8,25,11,8,11,9,12,8,12,5,38,5,38,5,11,7,5,6,21,6,10,53,8,7,24,10,27,44,253,253,253,252,252,252,13,12,45,12,45,12,61,12,45,44,173 };
    private static readonly int[] LenLen = { 2, 35, 36, 53, 38, 23 };
    private static readonly int[] DistLen = { 2, 20, 53, 230, 247, 151, 248 };
    private static readonly int[] LenBase = { 3, 2, 4, 5, 6, 7, 8, 9, 10, 12, 16, 24, 40, 72, 136, 264 };
    private static readonly int[] LenExtra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 };
    private static readonly (int[] count, int[] sym) LitCode = BuildHuff(LitLen);
    private static readonly (int[] count, int[] sym) LenCode = BuildHuff(LenLen);
    private static readonly (int[] count, int[] sym) DistCode = BuildHuff(DistLen);

    private static (int[], int[]) BuildHuff(int[] rep)
    {
        var lengths = new List<int>();
        foreach (int b in rep) { int cnt = (b >> 4) + 1, val = b & 15; for (int k = 0; k < cnt; k++) lengths.Add(val); }
        int[] count = new int[14];
        foreach (int l in lengths) count[l]++;
        int[] offs = new int[14];
        for (int l = 1; l < 13; l++) offs[l + 1] = offs[l] + count[l];
        int[] sym = new int[lengths.Count];
        for (int s = 0; s < lengths.Count; s++) if (lengths[s] != 0) sym[offs[lengths[s]]++] = s;
        return (count, sym);
    }

    private static byte[] PkwareExplode(byte[] src)
    {
        int pos = 0, bitbuf = 0, bitcnt = 0;
        int Bits(int need) { int val = bitbuf; while (bitcnt < need) { val |= src[pos++] << bitcnt; bitcnt += 8; } bitbuf = val >> need; bitcnt -= need; return val & ((1 << need) - 1); }
        int Decode((int[] count, int[] sym) h)
        {
            int b = bitbuf, left = bitcnt, code = 0, first = 0, idx = 0, len = 1;
            while (true)
            {
                while (left > 0)
                {
                    code |= (b & 1) ^ 1; b >>= 1; left--;
                    int cnt = h.count[len];
                    if (code < first + cnt) { bitbuf = b; bitcnt = left; return h.sym[idx + (code - first)]; }
                    idx += cnt; first = (first + cnt) << 1; code <<= 1; len++;
                }
                b = src[pos++]; left = 8;
            }
        }
        int lit = Bits(8), dictBits = Bits(8);
        var outList = new List<byte>(4096);
        while (true)
        {
            if (Bits(1) != 0)
            {
                int sym = Decode(LenCode);
                int length = LenBase[sym] + Bits(LenExtra[sym]);
                if (length == 519) break;
                int db = length == 2 ? 2 : dictBits;
                int dist = (Decode(DistCode) << db) + Bits(db) + 1;
                for (int k = 0; k < length; k++) outList.Add(outList[outList.Count - dist]);
            }
            else outList.Add((byte)(lit != 0 ? Decode(LitCode) : Bits(8)));
        }
        return outList.ToArray();
    }

    private static string ReadAsciiZ(byte[] buf, int offset, int maxLen)
    {
        int end = offset, limit = Math.Min(buf.Length, offset + maxLen);
        while (end < limit && buf[end] != 0) end++;
        return Encoding.ASCII.GetString(buf, offset, end - offset);
    }
}
