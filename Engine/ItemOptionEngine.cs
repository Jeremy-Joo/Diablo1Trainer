namespace Diablo1Trainer.Engine;

/// <summary>
/// Faithful Diablo 1 item affix & option generation engine
/// (ported directly from devilution/Source/items.cpp and DevilutionX/Source/items.cpp).
/// </summary>
public sealed class ItemOptionEngine
{
    public DiabloDatabase Db { get; }
    /// <summary>
    /// False = Original Diablo 1 retail rules (v1.00~v1.09b); True = DevilutionX rules (bugfixes enabled).
    /// </summary>
    public bool IsDevilutionXMode { get; set; }

    public ItemOptionEngine(DiabloDatabase db)
    {
        Db = db;
    }

    public static AffixItemType GetAffixTypeMask(ItemType itemType) => itemType switch
    {
        ItemType.Sword or ItemType.Axe or ItemType.Mace => AffixItemType.Weapon,
        ItemType.Bow => AffixItemType.Bow,
        ItemType.Shield => AffixItemType.Shield,
        ItemType.LightArmor or ItemType.Helm or ItemType.MediumArmor or ItemType.HeavyArmor => AffixItemType.Armor,
        ItemType.Staff => AffixItemType.Staff,
        ItemType.Ring or ItemType.Amulet => AffixItemType.Misc,
        _ => AffixItemType.None
    };

    public static (int minToHit, int maxToHit) GetToHitRangeForToHitDamP(int param1, bool cursed)
    {
        if (cursed)
        {
            return param1 switch
            {
                25 => (1, 5),
                50 => (6, 10),
                _ => (1, 5)
            };
        }
        return param1 switch
        {
            20 => (1, 5),
            36 => (6, 10),
            51 => (11, 15),
            66 => (16, 20),
            81 => (21, 30),
            96 => (31, 40),
            111 => (41, 50),
            126 => (51, 75),
            151 => (76, 100),
            _ => (1, 5)
        };
    }

    public List<AffixData> FilterEligiblePrefixes(ItemType itemType, bool legitOnly, int minLvl = 0, int maxLvl = 60, bool onlyGood = false, bool excludeStaffCharges = false)
    {
        if (!legitOnly)
            return Db.Prefixes.ToList();

        var mask = GetAffixTypeMask(itemType);
        return Db.Prefixes.Where(p =>
            (p.AffixTypeMask & mask) != 0 &&
            p.MinLvl >= minLvl && p.MinLvl <= maxLvl &&
            (!onlyGood || p.Ok) &&
            (!excludeStaffCharges || mask != AffixItemType.Staff || p.EffectType != ItemEffectType.Charges)
        ).ToList();
    }

    public List<AffixData> FilterEligibleSuffixes(ItemType itemType, bool legitOnly, AffixData? selectedPrefix = null, int minLvl = 0, int maxLvl = 60, bool onlyGood = false)
    {
        if (!legitOnly)
            return Db.Suffixes.ToList();

        var mask = GetAffixTypeMask(itemType);
        GoodOrEvil preGoe = selectedPrefix?.Alignment ?? GoodOrEvil.Any;
        return Db.Suffixes.Where(s =>
            (s.AffixTypeMask & mask) != 0 &&
            s.MinLvl >= minLvl && s.MinLvl <= maxLvl &&
            (!onlyGood || s.Ok) &&
            (preGoe | s.Alignment) != (GoodOrEvil.Good | GoodOrEvil.Evil)
        ).ToList();
    }

    /// <summary>
    /// Port of GetItemAttrs: initializes base stats and rolls base AC.
    /// </summary>
    public GeneratedItem CreateBaseItem(BaseItemData baseData, DiabloRng rng, int seed)
    {
        int ac = baseData.IMinAC;
        if (baseData.IMaxAC > baseData.IMinAC)
            ac = baseData.IMinAC + rng.Random(baseData.IMaxAC - baseData.IMinAC + 1);

        var item = new GeneratedItem
        {
            Seed = seed,
            IdIdx = baseData.Id,
            ItemType = baseData.IType,
            Name = baseData.IName,
            IdentifiedName = baseData.IName,
            IdentifiedNameLocalized = baseData.LocalizedName,
            Loc = baseData.ILoc,
            Class = baseData.IClass,
            Curs = baseData.ICurs,
            MinDam = baseData.IMinDam,
            MaxDam = baseData.IMaxDam,
            Ac = ac,
            Flags = (uint)baseData.IFlags,
            MiscId = baseData.IMiscId,
            Spell = baseData.ISpell,
            Magical = ItemQuality.Normal,
            BaseValue = baseData.IValue,
            IdentifiedValue = baseData.IValue,
            Durability = baseData.IDurability,
            MaxDur = baseData.IDurability,
            MinStr = (sbyte)baseData.IMinStr,
            MinMag = (byte)baseData.IMinMag,
            MinDex = (sbyte)baseData.IMinDex
        };
        item.GenerationLog.Add($"[GetItemAttrs] Base={baseData.IName} (IDidx={baseData.Id}), AC={ac}, Dam={item.MinDam}-{item.MaxDam}");
        return item;
    }

    /// <summary>
    /// Full Diablo 1 authentic Legit Roll (SetupAllItems -> CheckUnique / GetItemBonus -> GetItemPower / GetStaffSpell).
    /// </summary>
    public GeneratedItem GenerateLegitRoll(BaseItemData baseData, int itemLevel, bool onlyGood, int uniqueChancePercent, int seed, bool forceMagic = true)
    {
        var rng = new DiabloRng(seed);
        var item = CreateBaseItem(baseData, rng, seed);

        ushort ci = (ushort)(itemLevel & (ushort)ItemCreateFlags.LevelMask);
        if (onlyGood) ci |= (ushort)ItemCreateFlags.OnlyGood;
        if (uniqueChancePercent == 15) ci |= (ushort)ItemCreateFlags.Uper15;
        else if (uniqueChancePercent == 1) ci |= (ushort)ItemCreateFlags.Uper1;
        item.CreateInfo = ci;

        int iblvl = itemLevel;
        if (uniqueChancePercent == 15)
            iblvl = itemLevel + 4;

        if (baseData.IsBook)
        {
            ApplyRandomBookSpell(item, Math.Max(1, itemLevel >> 1), rng);
            return item;
        }

        if (baseData.IsGold)
        {
            int g = Math.Clamp(5 * itemLevel + rng.Random(10 * itemLevel), 1, 5000);
            ApplyGoldAmount(item, g);
            return item;
        }

        // Check unique first if chance > 0
        if (uniqueChancePercent > 0)
        {
            int uRoll = rng.Random(100);
            item.GenerationLog.Add($"[CheckUnique] roll={uRoll} vs uper={uniqueChancePercent}");
            if (uRoll <= uniqueChancePercent)
            {
                var candidates = Db.Uniques
                    .Where(u => u.ItemId == baseData.IItemId && iblvl >= u.MinLvl)
                    .ToList();
                if (candidates.Count > 0)
                {
                    // Original Diablo 1 picks the last matching unique (known 1996 quirk); DevilutionX picks randomly.
                    var chosen = IsDevilutionXMode
                        ? candidates[rng.Random(candidates.Count)]
                        : candidates[^1];
                    item.GenerationLog.Add($"[CheckUnique] HIT ({(IsDevilutionXMode ? "DevilutionX" : "원본 D1")}) -> {chosen.Name} (uid={chosen.Uid})");
                    ApplyUniqueToItem(item, chosen, rng);
                    return item;
                }
            }
        }

        if (!forceMagic)
        {
            bool isMagic = rng.Random(100) <= 10 || rng.Random(100) <= itemLevel || onlyGood ||
                           baseData.ItemTypeEnum is ItemType.Staff or ItemType.Ring or ItemType.Amulet;
            if (!isMagic)
            {
                item.GenerationLog.Add("[SetupAllItems] 노말 아이템으로 결정됨");
                return item;
            }
        }

        int minLvl = Math.Min(iblvl >> 1, 25);
        int maxLvl = iblvl;
        var itemType = baseData.ItemTypeEnum;

        if (itemType == ItemType.Staff)
        {
            ApplyStaffSpell(item, baseData, maxLvl, onlyGood, rng);
        }
        else
        {
            var mask = GetAffixTypeMask(itemType);
            if (mask != AffixItemType.None)
                ApplyRandomItemPower(item, baseData, minLvl, maxLvl, mask, onlyGood, rng);
        }

        return item;
    }

    private void ApplyStaffSpell(GeneratedItem item, BaseItemData baseData, int lvl, bool onlyGood, DiabloRng rng)
    {
        if (rng.Random(4) == 0)
        {
            item.GenerationLog.Add("[GetStaffSpell] 25% 분기 → 일반 스태프 매직 옵션 (GetItemPower)");
            ApplyRandomItemPower(item, baseData, lvl >> 1, lvl, AffixItemType.Staff, onlyGood, rng);
            return;
        }

        int l = Math.Max(1, lvl >> 1);
        var validSpells = Db.Spells.Where(s => s.Id >= 1 && s.StaffLvl != -1 && l >= s.StaffLvl).ToList();
        if (validSpells.Count == 0)
            validSpells = Db.Spells.Where(s => s.Id == 1).ToList();

        var chosen = validSpells[rng.Random(validSpells.Count)];
        int charges = chosen.StaffMin + rng.Random(Math.Max(1, chosen.StaffMax - chosen.StaffMin + 1));

        item.Spell = chosen.Id;
        item.SpellName = chosen.Name;
        item.Charges = charges;
        item.MaxCharges = charges;
        item.MinMag = (byte)Math.Clamp(chosen.MinInt, 0, 255);
        int v = charges * chosen.StaffCost / 5;
        item.BaseValue += v;
        item.IdentifiedValue += v;
        item.Name = $"{baseData.IName} of {chosen.Name}";
        item.IdentifiedName = item.Name;
        item.IdentifiedNameLocalized = $"{baseData.LocalizedName} ({chosen.LocalizedName})";
        item.GenerationLog.Add($"[GetStaffSpell] 주문={chosen.Name}, 차지={charges}, 추가가치=+{v}g");

        // GetStaffPower: 10% chance (or 100% if onlyGood) to add a staff prefix
        int tmp = rng.Random(10);
        if (tmp == 0 || onlyGood)
        {
            var pool = BuildWeightedPool(Db.Prefixes, AffixItemType.Staff, 0, lvl, onlyGood, GoodOrEvil.Any, excludeStaffCharges: false);
            if (pool.Count > 0)
            {
                var pre = pool[rng.Random(pool.Count)];
                item.Magical = ItemQuality.Magic;
                item.AppliedPrefix = pre;
                item.PrePower = (sbyte)pre.Power;
                SaveItemPower(item, pre.EffectType, pre.Param1, pre.Param2, pre.MinVal, pre.MaxVal, pre.MultVal, rng);
                item.IdentifiedName = $"{pre.Name} {item.IdentifiedName}";
                item.IdentifiedNameLocalized = $"{pre.LocalizedName} {item.IdentifiedNameLocalized}";
                item.GenerationLog.Add($"[GetStaffPower] 접두사={pre.Name} ({pre.PowerName})");
            }
        }
        CalcItemValue(item);
    }

    private void ApplyRandomItemPower(GeneratedItem item, BaseItemData baseData, int minLvl, int maxLvl, AffixItemType mask, bool onlyGood, DiabloRng rng)
    {
        int pre = rng.Random(4);   // 0이면 접두사 (25%)
        int post = rng.Random(3);  // !=0이면 접미사 (66.7%)
        if (pre != 0 && post == 0)
        {
            if (rng.Random(2) != 0) post = 1;
            else pre = 0;
        }

        bool effOnlyGood = onlyGood;
        if (!effOnlyGood && rng.Random(3) != 0)
            effOnlyGood = true;

        item.GenerationLog.Add($"[GetItemPower] lvl={minLvl}~{maxLvl}, mask={mask}, pre={(pre == 0)}, post={(post != 0)}, onlyGood={effOnlyGood}");

        GoodOrEvil goe = GoodOrEvil.Any;
        AffixData? chosenPre = null;
        AffixData? chosenSuf = null;

        if (pre == 0)
        {
            var pool = BuildWeightedPool(Db.Prefixes, mask, minLvl, maxLvl, effOnlyGood, GoodOrEvil.Any, excludeStaffCharges: true);
            if (pool.Count > 0)
            {
                chosenPre = pool[rng.Random(pool.Count)];
                item.Magical = ItemQuality.Magic;
                item.AppliedPrefix = chosenPre;
                item.PrePower = (sbyte)chosenPre.Power;
                goe = chosenPre.Alignment;
                SaveItemPower(item, chosenPre.EffectType, chosenPre.Param1, chosenPre.Param2, chosenPre.MinVal, chosenPre.MaxVal, chosenPre.MultVal, rng);
                item.GenerationLog.Add($"  → 접두사 선택: {chosenPre.Name} ({chosenPre.PowerName}, 풀 {pool.Count}개 중 1)");
            }
            else
            {
                item.GenerationLog.Add("  → 접두사 후보 없음");
            }
        }

        if (post != 0)
        {
            var pool = BuildWeightedPool(Db.Suffixes, mask, minLvl, maxLvl, effOnlyGood, goe, excludeStaffCharges: false);
            if (pool.Count > 0)
            {
                chosenSuf = pool[rng.Random(pool.Count)];
                item.Magical = ItemQuality.Magic;
                item.AppliedSuffix = chosenSuf;
                item.SufPower = (sbyte)chosenSuf.Power;
                SaveItemPower(item, chosenSuf.EffectType, chosenSuf.Param1, chosenSuf.Param2, chosenSuf.MinVal, chosenSuf.MaxVal, chosenSuf.MultVal, rng);
                item.GenerationLog.Add($"  → 접미사 선택: of {chosenSuf.Name} ({chosenSuf.PowerName}, 풀 {pool.Count}개 중 1)");
            }
            else
            {
                item.GenerationLog.Add("  → 접미사 후보 없음");
            }
        }

        BuildMagicNames(item, baseData, chosenPre, chosenSuf);
        if (chosenPre != null || chosenSuf != null)
            CalcItemValue(item);
    }

    public void ApplyRandomBookSpell(GeneratedItem item, int bookLvl, DiabloRng rng)
    {
        int lvl = Math.Max(1, bookLvl);
        var valid = Db.Spells.Where(s => s.Id >= 1 && s.BookLvl != -1 && lvl >= s.BookLvl).ToList();
        if (valid.Count == 0)
            valid = Db.Spells.Where(s => s.Id == 1).ToList();
        var chosen = valid[rng.Random(valid.Count)];
        ApplyBookSpell(item, chosen);
    }

    public static void ApplyBookSpell(GeneratedItem item, SpellData spell)
    {
        item.Spell = spell.Id;
        item.SpellName = spell.Name;
        item.MinMag = (byte)Math.Clamp(spell.MinInt, 0, 255);
        item.BaseValue += spell.BookCost;
        item.IdentifiedValue += spell.BookCost;
        item.Curs = spell.BookCursorId; // 87=Red(Fire), 88=Blue(Lightning), 86=Grey(Magic)
        item.Name = $"Book of {spell.Name}";
        item.IdentifiedName = item.Name;
        item.IdentifiedNameLocalized = Localization.CurrentLanguage == "en"
            ? item.Name
            : $"Book of {spell.LocalizedName} ({spell.BookColorLabel})";
        item.GenerationLog.Add($"[GetBookSpell] 주문={spell.Name} (BookLvl={spell.BookLvl}), MinMag={spell.MinInt}, Cost={spell.BookCost}g, iCurs={item.Curs} ({spell.BookColorLabel})");
    }

    public static void ApplyGoldAmount(GeneratedItem item, int amount)
    {
        int g = Math.Clamp(amount, 1, 5000);
        item.BaseValue = g;
        item.IdentifiedValue = g;
        item.Curs = g >= 2500 ? 6 : (g <= 1000 ? 4 : 5); // Large(6) / Medium(5) / Small(4)
        item.Name = $"{g:N0} Gold Pieces";
        item.IdentifiedName = item.Name;
        item.IdentifiedNameLocalized = $"{g:N0} Gold";
        item.GenerationLog.Add($"[Gold] Amount={g}, iCurs={item.Curs}");
    }

    public GeneratedItem BuildCustomItem(
        BaseItemData baseData,
        AffixData? prefix,
        int? prefixRoll1,
        int? prefixRoll2,
        AffixData? suffix,
        int? suffixRoll1,
        int? suffixRoll2,
        SpellData? staffSpell,
        int? staffCharges,
        int seed,
        SpellData? bookSpell = null,
        int? goldAmount = null)
    {
        var rng = new DiabloRng(seed);
        var item = CreateBaseItem(baseData, rng, seed);

        if (baseData.IsBook)
        {
            if (bookSpell != null && bookSpell.Id > 0) ApplyBookSpell(item, bookSpell);
            else ApplyRandomBookSpell(item, 15, rng);
            return item;
        }

        if (baseData.IsGold)
        {
            ApplyGoldAmount(item, goldAmount ?? 5000);
            return item;
        }

        if (staffSpell != null && staffSpell.Id > 0)
        {
            int ch = staffCharges ?? staffSpell.StaffMax;
            item.Spell = staffSpell.Id;
            item.SpellName = staffSpell.Name;
            item.Charges = ch;
            item.MaxCharges = ch;
            item.MinMag = (byte)Math.Clamp(staffSpell.MinInt, 0, 255);
            int v = ch * staffSpell.StaffCost / 5;
            item.BaseValue += v;
            item.IdentifiedValue += v;
            item.Name = $"{baseData.IName} of {staffSpell.Name}";
            item.IdentifiedName = item.Name;
            item.GenerationLog.Add($"[Custom Staff] 주문={staffSpell.Name}, 차지={ch}");
        }

        if (prefix != null)
        {
            item.Magical = ItemQuality.Magic;
            item.AppliedPrefix = prefix;
            item.PrePower = (sbyte)prefix.Power;
            SaveItemPower(item, prefix.EffectType, prefix.Param1, prefix.Param2, prefix.MinVal, prefix.MaxVal, prefix.MultVal, rng, prefixRoll1, prefixRoll2);
            item.GenerationLog.Add($"[Custom Prefix] {prefix.Name} ({prefix.PowerName}) roll={prefixRoll1?.ToString() ?? "rnd"}");
        }

        if (suffix != null)
        {
            item.Magical = ItemQuality.Magic;
            item.AppliedSuffix = suffix;
            item.SufPower = (sbyte)suffix.Power;
            SaveItemPower(item, suffix.EffectType, suffix.Param1, suffix.Param2, suffix.MinVal, suffix.MaxVal, suffix.MultVal, rng, suffixRoll1, suffixRoll2);
            item.GenerationLog.Add($"[Custom Suffix] of {suffix.Name} ({suffix.PowerName}) roll={suffixRoll1?.ToString() ?? "rnd"}");
        }

        if (staffSpell != null && staffSpell.Id > 0)
        {
            string baseWithSpell = $"{baseData.IName} of {staffSpell.Name}";
            item.IdentifiedName = prefix != null ? $"{prefix.Name} {baseWithSpell}" : baseWithSpell;
            item.IdentifiedNameLocalized = prefix != null
                ? $"{prefix.LocalizedName} {baseData.LocalizedName} ({staffSpell.LocalizedName})"
                : $"{baseData.LocalizedName} ({staffSpell.LocalizedName})";
        }
        else
        {
            BuildMagicNames(item, baseData, prefix, suffix);
        }

        if (prefix != null || suffix != null)
            CalcItemValue(item);

        return item;
    }

    public GeneratedItem BuildUniqueItem(UniqueItemData unique, int seed)
    {
        var baseData = Db.BaseItems.FirstOrDefault(b => b.IItemId == unique.ItemId)
                       ?? Db.BaseItems.First(b => !string.IsNullOrEmpty(b.IName));
        var rng = new DiabloRng(seed);
        var item = CreateBaseItem(baseData, rng, seed);
        ApplyUniqueToItem(item, unique, rng);
        return item;
    }

    private void ApplyUniqueToItem(GeneratedItem item, UniqueItemData unique, DiabloRng rng)
    {
        foreach (var p in unique.Powers)
        {
            SaveItemPower(item, (ItemEffectType)p.Power, p.Param1, p.Param2, 0, 0, 1, rng);
            item.GenerationLog.Add($"  [Unique Power] {p.PowerName} ({p.Param1}, {p.Param2})");
        }

        item.IdentifiedName = unique.Name;
        item.IdentifiedNameLocalized = unique.LocalizedName;
        item.IdentifiedValue = unique.Value;
        item.Uid = unique.Uid;
        item.Magical = ItemQuality.Unique;
        item.AppliedUnique = unique;
        item.CreateInfo |= (ushort)ItemCreateFlags.Unique;
    }

    private static List<AffixData> BuildWeightedPool(
        List<AffixData> source,
        AffixItemType mask,
        int minLvl,
        int maxLvl,
        bool onlyGood,
        GoodOrEvil existingGoe,
        bool excludeStaffCharges)
    {
        var pool = new List<AffixData>(128);
        foreach (var a in source)
        {
            if ((a.AffixTypeMask & mask) == 0) continue;
            if (a.MinLvl < minLvl || a.MinLvl > maxLvl) continue;
            if (onlyGood && !a.Ok) continue;
            if ((existingGoe | a.Alignment) == (GoodOrEvil.Good | GoodOrEvil.Evil)) continue;
            if (excludeStaffCharges && mask == AffixItemType.Staff && a.EffectType == ItemEffectType.Charges) continue;

            pool.Add(a);
            if (a.IsDouble)
                pool.Add(a);
        }
        return pool;
    }

    private static void BuildMagicNames(GeneratedItem item, BaseItemData baseData, AffixData? pre, AffixData? suf)
    {
        string en = baseData.IName;
        if (pre != null) en = $"{pre.Name} {en}";
        if (suf != null) en = $"{en} of {suf.Name}";
        if (en.Length > 34 && !string.IsNullOrWhiteSpace(baseData.ISName))
        {
            en = baseData.ISName;
            if (pre != null) en = $"{pre.Name} {en}";
            if (suf != null) en = $"{en} of {suf.Name}";
        }
        item.IdentifiedName = en;

        string locBase = baseData.LocalizedName;
        var locParts = new List<string>();
        if (pre != null) locParts.Add(pre.LocalizedName);
        if (suf != null) locParts.Add(suf.LocalizedName);
        locParts.Add(locBase);
        item.IdentifiedNameLocalized = Localization.CurrentLanguage == "en" ? en : string.Join(" ", locParts);
    }

    public static int PLVal(int pv, int p1, int p2, int minv, int maxv)
    {
        if (p1 == p2 || minv == maxv)
            return minv;
        return minv + (maxv - minv) * (100 * (pv - p1) / (p2 - p1)) / 100;
    }

    public static void CalcItemValue(GeneratedItem item)
    {
        int v = item.VMult1 + item.VMult2;
        if (v > 0)
            v *= item.BaseValue;
        else if (v < 0)
            v = item.BaseValue / v;

        v = item.VAdd1 + item.VAdd2 + v;
        if (v <= 0)
            v = 1;
        item.IdentifiedValue = v;
    }

    /// <summary>
    /// Exact port of devilution/Source/items.cpp SaveItemPower.
    /// </summary>
    public static void SaveItemPower(
        GeneratedItem item,
        ItemEffectType power,
        int param1,
        int param2,
        int minVal,
        int maxVal,
        int multVal,
        DiabloRng rng,
        int? overrideR1 = null,
        int? overrideR2 = null)
    {
        int r = overrideR1 ?? rng.RndPL(param1, param2);
        int r2 = 0;

        switch (power)
        {
            case ItemEffectType.ToHit:
                item.PLToHit += r;
                break;
            case ItemEffectType.ToHitCurse:
                item.PLToHit -= r;
                break;
            case ItemEffectType.DamP:
                item.PLDam += r;
                break;
            case ItemEffectType.DamPCurse:
                item.PLDam -= r;
                break;
            case ItemEffectType.ToHitDamP:
                if (!overrideR1.HasValue)
                    r = rng.RndPL(param1, param2);
                item.PLDam += r;
                var (thMin, thMax) = GetToHitRangeForToHitDamP(param1, cursed: false);
                r2 = overrideR2 ?? rng.RndPL(thMin, thMax);
                item.PLToHit += r2;
                break;
            case ItemEffectType.ToHitDamPCurse:
                item.PLDam -= r;
                var (cthMin, cthMax) = GetToHitRangeForToHitDamP(param1, cursed: true);
                r2 = overrideR2 ?? rng.RndPL(cthMin, cthMax);
                item.PLToHit -= r2;
                break;
            case ItemEffectType.AcP:
                item.PLAc += r;
                break;
            case ItemEffectType.AcPCurse:
                item.PLAc -= r;
                break;
            case ItemEffectType.SetAc:
                item.Ac = r;
                break;
            case ItemEffectType.AcCurse:
                item.Ac -= r;
                break;
            case ItemEffectType.FireRes:
                item.PLFireRes += r;
                break;
            case ItemEffectType.LightRes:
                item.PLLightRes += r;
                break;
            case ItemEffectType.MagicRes:
                item.PLMagicRes += r;
                break;
            case ItemEffectType.AllRes:
                item.PLFireRes = Math.Max(0, item.PLFireRes + r);
                item.PLLightRes = Math.Max(0, item.PLLightRes + r);
                item.PLMagicRes = Math.Max(0, item.PLMagicRes + r);
                break;
            case ItemEffectType.SplLvlAdd:
                item.SplLvlAdd = (sbyte)r;
                break;
            case ItemEffectType.Charges:
                item.Charges *= param1;
                item.MaxCharges = item.Charges;
                break;
            case ItemEffectType.Spell:
                item.Spell = param1;
                item.Charges = param2;
                item.MaxCharges = param2;
                break;
            case ItemEffectType.FireDam:
                item.Flags |= (uint)ItemSpecialEffect.FireDam;
                item.FMinDam = param1;
                item.FMaxDam = param2;
                break;
            case ItemEffectType.LightDam:
                item.Flags |= (uint)ItemSpecialEffect.LightDam;
                item.LMinDam = param1;
                item.LMaxDam = param2;
                break;
            case ItemEffectType.Str:
                item.PLStr += r;
                break;
            case ItemEffectType.StrCurse:
                item.PLStr -= r;
                break;
            case ItemEffectType.Mag:
                item.PLMag += r;
                break;
            case ItemEffectType.MagCurse:
                item.PLMag -= r;
                break;
            case ItemEffectType.Dex:
                item.PLDex += r;
                break;
            case ItemEffectType.DexCurse:
                item.PLDex -= r;
                break;
            case ItemEffectType.Vit:
                item.PLVit += r;
                break;
            case ItemEffectType.VitCurse:
                item.PLVit -= r;
                break;
            case ItemEffectType.Attribs:
                item.PLStr += r;
                item.PLMag += r;
                item.PLDex += r;
                item.PLVit += r;
                break;
            case ItemEffectType.AttribsCurse:
                item.PLStr -= r;
                item.PLMag -= r;
                item.PLDex -= r;
                item.PLVit -= r;
                break;
            case ItemEffectType.GetHitCurse:
                item.PLGetHit += r;
                break;
            case ItemEffectType.GetHit:
                item.PLGetHit -= r;
                break;
            case ItemEffectType.Life:
                item.PLHpRaw += r << 6;
                break;
            case ItemEffectType.LifeCurse:
                item.PLHpRaw -= r << 6;
                break;
            case ItemEffectType.Mana:
                item.PLManaRaw += r << 6;
                break;
            case ItemEffectType.ManaCurse:
                item.PLManaRaw -= r << 6;
                break;
            case ItemEffectType.Dur:
                r2 = r * item.MaxDur / 100;
                item.MaxDur += r2;
                item.Durability += r2;
                break;
            case ItemEffectType.DurCurse:
                item.MaxDur -= r * item.MaxDur / 100;
                if (item.MaxDur < 1) item.MaxDur = 1;
                item.Durability = item.MaxDur;
                break;
            case ItemEffectType.Indestructible:
                item.Durability = GeneratedItem.DurIndestructible;
                item.MaxDur = GeneratedItem.DurIndestructible;
                break;
            case ItemEffectType.Light:
                item.PLLight += param1;
                break;
            case ItemEffectType.LightCurse:
                item.PLLight -= param1;
                break;
            case ItemEffectType.FireArrows:
                item.Flags |= (uint)ItemSpecialEffect.FireArrows;
                item.FMinDam = param1;
                item.FMaxDam = param2;
                break;
            case ItemEffectType.LightArrows:
                item.Flags |= (uint)ItemSpecialEffect.LightArrows;
                item.LMinDam = param1;
                item.LMaxDam = param2;
                break;
            case ItemEffectType.Thorns:
                item.Flags |= (uint)ItemSpecialEffect.Thorns;
                break;
            case ItemEffectType.NoMana:
                item.Flags |= (uint)ItemSpecialEffect.NoMana;
                break;
            case ItemEffectType.NoHealPlr:
                item.Flags |= (uint)ItemSpecialEffect.NoHealPlr;
                break;
            case ItemEffectType.AbsHalfTrap:
                item.Flags |= (uint)ItemSpecialEffect.AbsHalfTrap;
                break;
            case ItemEffectType.Knockback:
                item.Flags |= (uint)ItemSpecialEffect.Knockback;
                break;
            case ItemEffectType.ThreeXDamVDem:
                item.Flags |= (uint)ItemSpecialEffect.ThreeXDamVDem;
                break;
            case ItemEffectType.AllResZero:
                item.Flags |= (uint)ItemSpecialEffect.AllResZero;
                break;
            case ItemEffectType.NoHealMon:
                item.Flags |= (uint)ItemSpecialEffect.NoHealMon;
                break;
            case ItemEffectType.StealMana:
                if (param1 == 3) item.Flags |= (uint)ItemSpecialEffect.StealMana3;
                if (param1 == 5) item.Flags |= (uint)ItemSpecialEffect.StealMana5;
                break;
            case ItemEffectType.StealLife:
                if (param1 == 3) item.Flags |= (uint)ItemSpecialEffect.StealLife3;
                if (param1 == 5) item.Flags |= (uint)ItemSpecialEffect.StealLife5;
                break;
            case ItemEffectType.TargAc:
                item.PLEnAc += r;
                break;
            case ItemEffectType.FastAttack:
                if (param1 == 1) item.Flags |= (uint)ItemSpecialEffect.QuickAttack;
                if (param1 == 2) item.Flags |= (uint)ItemSpecialEffect.FastAttack;
                if (param1 == 3) item.Flags |= (uint)ItemSpecialEffect.FasterAttack;
                if (param1 == 4) item.Flags |= (uint)ItemSpecialEffect.FastestAttack;
                break;
            case ItemEffectType.FastRecover:
                if (param1 == 1) item.Flags |= (uint)ItemSpecialEffect.FastRecover;
                if (param1 == 2) item.Flags |= (uint)ItemSpecialEffect.FasterRecover;
                if (param1 == 3) item.Flags |= (uint)ItemSpecialEffect.FastestRecover;
                break;
            case ItemEffectType.FastBlock:
                item.Flags |= (uint)ItemSpecialEffect.FastBlock;
                break;
            case ItemEffectType.DamMod:
                item.PLDamMod += r;
                break;
            case ItemEffectType.RndArrowVel:
                item.Flags |= (uint)ItemSpecialEffect.RndArrowVel;
                break;
            case ItemEffectType.SetDam:
                item.MinDam = param1;
                item.MaxDam = param2;
                break;
            case ItemEffectType.SetDur:
                item.Durability = param1;
                item.MaxDur = param1;
                break;
            case ItemEffectType.FastSwing:
                item.Flags |= (uint)ItemSpecialEffect.FasterAttack;
                break;
            case ItemEffectType.OneHand:
                item.Loc = (int)ItemEquipLoc.OneHand;
                break;
            case ItemEffectType.DrainLife:
                item.Flags |= (uint)ItemSpecialEffect.DrainLife;
                break;
            case ItemEffectType.RndStealLife:
                item.Flags |= (uint)ItemSpecialEffect.RndStealLife;
                break;
            case ItemEffectType.Infravision:
                item.Flags |= (uint)ItemSpecialEffect.Infravision;
                break;
            case ItemEffectType.NoMinStr:
                item.MinStr = 0;
                break;
            case ItemEffectType.InvCurs:
                item.Curs = param1;
                break;
        }

        if (item.VAdd1 != 0 || item.VMult1 != 0)
        {
            item.VAdd2 = PLVal(r, param1, param2, minVal, maxVal);
            item.VMult2 = multVal;
        }
        else
        {
            item.VAdd1 = PLVal(r, param1, param2, minVal, maxVal);
            item.VMult1 = multVal;
        }
    }

    /// <summary>
    /// Formats human-readable Diablo 1 tooltip stat lines.
    /// </summary>
    public static List<string> FormatTooltipLines(GeneratedItem item)
    {
        var lines = new List<string>();

        if (item.MaxDam > 0)
            lines.Add($"Damage: {item.MinDam}-{item.MaxDam}" + (item.PLDam != 0 ? $"  ({(item.PLDam > 0 ? "+" : "")}{item.PLDam}%)" : ""));
        if (item.Ac > 0)
            lines.Add($"Armor: {item.EffectiveAc}" + (item.PLAc != 0 ? $"  (Base {item.Ac}, {(item.PLAc > 0 ? "+" : "")}{item.PLAc}%)" : ""));

        if (item.MaxDur == GeneratedItem.DurIndestructible)
            lines.Add("Indestructible (파괴 불가)");
        else if (item.MaxDur > 0)
            lines.Add($"Durability: {item.Durability}/{item.MaxDur}");

        if (item.Spell > 0 && item.MaxCharges > 0)
            lines.Add($"Spell: {item.SpellName} ({item.Charges}/{item.MaxCharges} Charges)");

        var reqs = new List<string>();
        if (item.MinStr > 0) reqs.Add($"Str {item.MinStr}");
        if (item.MinMag > 0) reqs.Add($"Mag {item.MinMag}");
        if (item.MinDex > 0) reqs.Add($"Dex {item.MinDex}");
        if (reqs.Count > 0)
            lines.Add($"Required: {string.Join(", ", reqs)}");

        lines.Add("────────────────────────");

        if (item.PLToHit != 0) lines.Add($"Chance to Hit: {Sign(item.PLToHit)}%");
        if (item.PLDam != 0) lines.Add($"Damage: {Sign(item.PLDam)}%");
        if (item.PLDamMod != 0) lines.Add($"{Sign(item.PLDamMod)} to Damage");
        if (item.PLAc != 0) lines.Add($"Armor Class: {Sign(item.PLAc)}%");

        if (item.PLStr != 0 && item.PLStr == item.PLMag && item.PLStr == item.PLDex && item.PLStr == item.PLVit)
        {
            lines.Add($"{Sign(item.PLStr)} to All Attributes (모든 능력치)");
        }
        else
        {
            if (item.PLStr != 0) lines.Add($"{Sign(item.PLStr)} to Strength (힘)");
            if (item.PLMag != 0) lines.Add($"{Sign(item.PLMag)} to Magic (마력)");
            if (item.PLDex != 0) lines.Add($"{Sign(item.PLDex)} to Dexterity (민첩)");
            if (item.PLVit != 0) lines.Add($"{Sign(item.PLVit)} to Vitality (활력)");
        }

        if (item.PLFireRes != 0 && item.PLFireRes == item.PLLightRes && item.PLFireRes == item.PLMagicRes)
        {
            lines.Add($"Resist All: {Sign(item.PLFireRes)}% (모든 저항)");
        }
        else
        {
            if (item.PLFireRes != 0) lines.Add($"Resist Fire: {Sign(item.PLFireRes)}%");
            if (item.PLLightRes != 0) lines.Add($"Resist Lightning: {Sign(item.PLLightRes)}%");
            if (item.PLMagicRes != 0) lines.Add($"Resist Magic: {Sign(item.PLMagicRes)}%");
        }

        if (item.PLHpRaw != 0) lines.Add($"Hit Points: {Sign(item.PLHpDisplay)} (raw: {item.PLHpRaw})");
        if (item.PLManaRaw != 0) lines.Add($"Mana: {Sign(item.PLManaDisplay)} (raw: {item.PLManaRaw})");
        if (item.PLGetHit != 0) lines.Add($"{Sign(item.PLGetHit)} damage from enemies");
        if (item.PLLight != 0) lines.Add($"{Sign(item.PLLight * 10)}% Light Radius");
        if (item.SplLvlAdd != 0) lines.Add($"{Sign(item.SplLvlAdd)} to Spell Levels");
        if (item.PLEnAc != 0) lines.Add($"-{item.PLEnAc} Target Armor");

        var flags = (ItemSpecialEffect)item.Flags;
        if (flags.HasFlag(ItemSpecialEffect.FireDam)) lines.Add($"Fire Hit Damage: {item.FMinDam}-{item.FMaxDam}");
        if (flags.HasFlag(ItemSpecialEffect.LightDam)) lines.Add($"Lightning Hit Damage: {item.LMinDam}-{item.LMaxDam}");
        if (flags.HasFlag(ItemSpecialEffect.FireArrows)) lines.Add($"Fire Arrow Damage: {item.FMinDam}-{item.FMaxDam}");
        if (flags.HasFlag(ItemSpecialEffect.LightArrows)) lines.Add($"Lightning Arrow Damage: {item.LMinDam}-{item.LMaxDam}");
        if (flags.HasFlag(ItemSpecialEffect.StealLife3)) lines.Add("Hit steals 3% Life");
        if (flags.HasFlag(ItemSpecialEffect.StealLife5)) lines.Add("Hit steals 5% Life");
        if (flags.HasFlag(ItemSpecialEffect.StealMana3)) lines.Add("Hit steals 3% Mana");
        if (flags.HasFlag(ItemSpecialEffect.StealMana5)) lines.Add("Hit steals 5% Mana");
        if (flags.HasFlag(ItemSpecialEffect.QuickAttack)) lines.Add("Quick Attack");
        if (flags.HasFlag(ItemSpecialEffect.FastAttack)) lines.Add("Fast Attack");
        if (flags.HasFlag(ItemSpecialEffect.FasterAttack)) lines.Add("Faster Attack");
        if (flags.HasFlag(ItemSpecialEffect.FastestAttack)) lines.Add("Fastest Attack");
        if (flags.HasFlag(ItemSpecialEffect.FastRecover)) lines.Add("Fast Hit Recovery");
        if (flags.HasFlag(ItemSpecialEffect.FasterRecover)) lines.Add("Faster Hit Recovery");
        if (flags.HasFlag(ItemSpecialEffect.FastestRecover)) lines.Add("Fastest Hit Recovery");
        if (flags.HasFlag(ItemSpecialEffect.FastBlock)) lines.Add("Fast Block");
        if (flags.HasFlag(ItemSpecialEffect.Knockback)) lines.Add("Knocks target back");
        if (flags.HasFlag(ItemSpecialEffect.ThreeXDamVDem)) lines.Add("+200% Damage vs. Demons");
        if (flags.HasFlag(ItemSpecialEffect.NoHealMon)) lines.Add("Hit monster doesn't heal");
        if (flags.HasFlag(ItemSpecialEffect.Thorns)) lines.Add("Attacker takes 1-3 damage");
        if (flags.HasFlag(ItemSpecialEffect.AbsHalfTrap)) lines.Add("Absorbs half of trap damage");
        if (flags.HasFlag(ItemSpecialEffect.Infravision)) lines.Add("See with Infravision");
        if (flags.HasFlag(ItemSpecialEffect.RndStealLife)) lines.Add("Steals life on hit (0-12.5%)");
        if (flags.HasFlag(ItemSpecialEffect.DrainLife)) lines.Add("Constantly lose hit points");
        if (flags.HasFlag(ItemSpecialEffect.NoMana)) lines.Add("Reduces Mana to 0");
        if (flags.HasFlag(ItemSpecialEffect.NoHealPlr)) lines.Add("Disables healing");
        if (flags.HasFlag(ItemSpecialEffect.AllResZero)) lines.Add("Sets all resistances to 0%");

        lines.Add("────────────────────────");
        lines.Add($"Value: {item.IdentifiedValue:N0} Gold  (Base: {item.BaseValue:N0})");

        return lines;
    }

    private static string Sign(int v) => v > 0 ? $"+{v}" : v.ToString();
}
