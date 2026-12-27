using System.Diagnostics;
using System.IO;
using System.Text;

namespace Diablo1Trainer.Engine;

public sealed class LegitSeedSearchResult
{
    public bool Found { get; init; }
    public int Iterations { get; init; }
    public long ElapsedMs { get; init; }
    public GeneratedItem? MatchedItem { get; init; }
    public string Message { get; init; } = "";
}

/// <summary>
/// DevilutionX integration bridge:
/// 1) Detects running devilutionx.exe and %AppData%\diasurgical\devilution saves/mods folder.
/// 2) Serializes 19-byte ItemPack (shared by DevilutionX & original Diablo 1 .sv saves).
/// 3) Fast Legit Seed Finder (same principle as DevilutionX Source/lua/modules/dev/items.cpp).
/// 4) One-click DevilutionX 1.6+ Lua Mod generator (mods/diablo1_trainer/) for custom/cheat items.
/// 5) Debug chat command generator for DevilutionX debug builds.
/// </summary>
public sealed class DevilutionXBridge
{
    private readonly ItemOptionEngine _engine;

    public DevilutionXBridge(ItemOptionEngine engine)
    {
        _engine = engine;
    }

    public static string GetDefaultDataFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "diasurgical", "devilution");

    public static Process? FindDevilutionXProcess()
    {
        foreach (string name in new[] { "devilutionx", "DevilutionX" })
        {
            var procs = Process.GetProcessesByName(name);
            if (procs.Length > 0) return procs[0];
        }
        return null;
    }

    public static List<string> FindSaveFiles(string? folder = null)
    {
        string dir = string.IsNullOrWhiteSpace(folder) ? GetDefaultDataFolder() : folder;
        if (!Directory.Exists(dir)) return new List<string>();
        return Directory.GetFiles(dir, "*.sv")
            .Concat(Directory.GetFiles(dir, "*.hsv"))
            .OrderBy(f => f)
            .ToList();
    }

    /// <summary>
    /// Serializes a GeneratedItem into the exact 19-byte ItemPack struct (DevilutionX Source/pack.h).
    /// Used by both original Diablo 1 (.sv) and DevilutionX (.sv / .hsv) save files.
    /// </summary>
    public static byte[] ToItemPackBytes(GeneratedItem item)
    {
        byte[] buf = new byte[19];
        using var ms = new MemoryStream(buf);
        using var bw = new BinaryWriter(ms);

        bw.Write((uint)item.Seed);                            // 0x00 uint32 iSeed
        bw.Write(item.CreateInfo);                            // 0x04 uint16 iCreateInfo
        bw.Write((ushort)item.IdIdx);                         // 0x06 uint16 idx
        bw.Write((byte)(item.Identified ? 1 : 0));            // 0x08 uint8  bId
        bw.Write((byte)Math.Clamp(item.Durability, 0, 255));  // 0x09 uint8  bDur
        bw.Write((byte)Math.Clamp(item.MaxDur, 0, 255));      // 0x0A uint8  bMDur
        bw.Write((byte)Math.Clamp(item.Charges, 0, 255));     // 0x0B uint8  bCh
        bw.Write((byte)Math.Clamp(item.MaxCharges, 0, 255));  // 0x0C uint8  bMCh
        bw.Write((ushort)Math.Clamp(item.IdentifiedValue, 0, 65535)); // 0x0D uint16 wValue
        bw.Write((uint)0);                                    // 0x0F uint32 dwBuff
        return buf;
    }

    /// <summary>
    /// Searches for a genuine Diablo 1 / DevilutionX _iSeed that legitimately rolls
    /// the exact target Prefix and/or Suffix for the selected BaseItem and item level.
    /// Items created with this seed pass 100% Legit validation in both original Diablo.exe and DevilutionX!
    /// </summary>
    public Task<LegitSeedSearchResult> FindLegitSeedAsync(
        BaseItemData baseData,
        AffixData? targetPrefix,
        AffixData? targetSuffix,
        int itemLevel,
        bool onlyGood,
        int maxIterations = 250000,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            var seedRnd = new Random();

            // Quick feasibility check
            var mask = ItemOptionEngine.GetAffixTypeMask(baseData.ItemTypeEnum);
            int minLvl = Math.Min(itemLevel >> 1, 25);
            int maxLvl = itemLevel;

            if (targetPrefix != null)
            {
                if ((targetPrefix.AffixTypeMask & mask) == 0)
                    return new LegitSeedSearchResult { Found = false, Message = $"접두사 '{targetPrefix.Name}'은(는) {baseData.IName} 부위({mask})에 정규 생성 불가합니다." };
                if (targetPrefix.MinLvl < minLvl || targetPrefix.MinLvl > maxLvl)
                    return new LegitSeedSearchResult { Found = false, Message = $"접두사 '{targetPrefix.Name}'(qlvl {targetPrefix.MinLvl})은 현재 레벨 구간({minLvl}~{maxLvl})에서 나올 수 없습니다. ilvl을 {Math.Max(targetPrefix.MinLvl, Math.Min(60, targetPrefix.MinLvl * 2))} 부근으로 맞추세요." };
                if (onlyGood && !targetPrefix.Ok)
                    return new LegitSeedSearchResult { Found = false, Message = $"접두사 '{targetPrefix.Name}'은 저주 옵션입니다. OnlyGood를 해제하세요." };
            }

            if (targetSuffix != null)
            {
                if ((targetSuffix.AffixTypeMask & mask) == 0)
                    return new LegitSeedSearchResult { Found = false, Message = $"접미사 'of {targetSuffix.Name}'은(는) {baseData.IName} 부위({mask})에 정규 생성 불가합니다." };
                if (targetSuffix.MinLvl < minLvl || targetSuffix.MinLvl > maxLvl)
                    return new LegitSeedSearchResult { Found = false, Message = $"접미사 'of {targetSuffix.Name}'(qlvl {targetSuffix.MinLvl})은 현재 레벨 구간({minLvl}~{maxLvl})에서 나올 수 없습니다." };
                if (onlyGood && !targetSuffix.Ok)
                    return new LegitSeedSearchResult { Found = false, Message = $"접미사 'of {targetSuffix.Name}'은 저주 옵션입니다. OnlyGood를 해제하세요." };
                if (targetPrefix != null && (targetPrefix.Alignment | targetSuffix.Alignment) == (GoodOrEvil.Good | GoodOrEvil.Evil))
                    return new LegitSeedSearchResult { Found = false, Message = $"선/악(GOE) 충돌: '{targetPrefix.Name}'({targetPrefix.Alignment})과 'of {targetSuffix.Name}'({targetSuffix.Alignment})은 정규 조합 불가합니다." };
            }

            for (int i = 1; i <= maxIterations; i++)
            {
                if (ct.IsCancellationRequested)
                    return new LegitSeedSearchResult { Found = false, Iterations = i, ElapsedMs = sw.ElapsedMilliseconds, Message = "탐색 취소됨" };

                int seed = seedRnd.Next(1, int.MaxValue);
                var candidate = _engine.GenerateLegitRoll(baseData, itemLevel, onlyGood, 0, seed, forceMagic: true);

                bool preMatch = targetPrefix == null
                    ? candidate.AppliedPrefix == null
                    : candidate.AppliedPrefix?.Index == targetPrefix.Index;
                bool sufMatch = targetSuffix == null
                    ? candidate.AppliedSuffix == null
                    : candidate.AppliedSuffix?.Index == targetSuffix.Index;

                if (preMatch && sufMatch)
                {
                    sw.Stop();
                    return new LegitSeedSearchResult
                    {
                        Found = true,
                        Iterations = i,
                        ElapsedMs = sw.ElapsedMilliseconds,
                        MatchedItem = candidate,
                        Message = $"정규 시드 발견! Seed={seed} (시도 {i:N0}회, {sw.ElapsedMilliseconds}ms) — 원본 & DevilutionX 100% 정품 호환"
                    };
                }
            }

            sw.Stop();
            return new LegitSeedSearchResult
            {
                Found = false,
                Iterations = maxIterations,
                ElapsedMs = sw.ElapsedMilliseconds,
                Message = $"{maxIterations:N0}회 시도 내 시드를 찾지 못했습니다 ({sw.ElapsedMilliseconds}ms). ilvl 구간을 확인하거나 다시 시도하세요."
            };
        }, ct);
    }

    /// <summary>
    /// Generates a DevilutionX 1.6.0-dev Lua mod script that registers & spawns the generated item.
    /// Uses real DevilutionX Lua module APIs verified in d:\Git\DevilutionX\Source\lua\modules\items.cpp & player.cpp.
    /// </summary>
    public static string BuildDevilutionXLuaScript(GeneratedItem item)
    {
        var sb = new StringBuilder();
        sb.AppendLine("-- Auto-generated by Diablo1Trainer (for DevilutionX 1.6+)");
        sb.AppendLine($"-- Item: {item.IdentifiedName} ({item.IdentifiedNameLocalized})");
        sb.AppendLine($"-- Base IDidx={item.IdIdx}, Seed={item.Seed}, CreateInfo=0x{item.CreateInfo:X4}");
        sb.AppendLine();
        sb.AppendLine("local items = require('items')");
        sb.AppendLine("local player = require('player')");
        sb.AppendLine();

        if (item.AppliedUnique != null)
        {
            sb.AppendLine("-- [유니크 아이템 스폰 (디버그 빌드 콘솔/REPL)]");
            sb.AppendLine($"-- dev.items.spawnUniqueItem(\"{EscapeLua(item.AppliedUnique.Name)}\")");
            sb.AppendLine();
        }

        sb.AppendLine("-- 커스텀 아이템 정의 등록 (DevilutionX Lua API: items.addUniqueItemData)");
        sb.AppendLine("local CUSTOM_BASE_ID = 900");
        sb.AppendLine("local function registerCustomItem()");
        sb.AppendLine("    items.addUniqueItemData({");
        sb.AppendLine("        {");
        sb.AppendLine($"            name = \"{EscapeLua(item.IdentifiedName)}\",");
        sb.AppendLine($"            cursorGraphic = {item.Curs},");
        sb.AppendLine($"            minLevel = 1,");
        sb.AppendLine($"            value = {Math.Max(1, item.IdentifiedValue)},");
        sb.AppendLine("            powers = {");

        foreach (var (ptype, v1, v2) in ExtractPowersForLua(item))
        {
            sb.AppendLine($"                {{ type = {ptype}, value1 = {v1}, value2 = {v2} }},");
        }

        sb.AppendLine("            },");
        sb.AppendLine("        },");
        sb.AppendLine("    }, CUSTOM_BASE_ID)");
        sb.AppendLine("end");
        sb.AppendLine();
        sb.AppendLine("-- 플레이어 인벤토리에 베이스 아이템 지급 예시:");
        sb.AppendLine($"-- player.self():addItem({item.IdIdx}, 1)");
        sb.AppendLine("-- 바닥에 스폰 예시:");
        sb.AppendLine($"-- items.spawnQuestItem({item.IdIdx}, player.self().position, true)");
        return sb.ToString();
    }

    public static string BuildDevilutionXDebugCommands(GeneratedItem item)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# DevilutionX 디버그 빌드(Lua REPL / 채팅 명령) 스폰 명령어");
        if (item.AppliedUnique != null)
        {
            sb.AppendLine($"dev.items.spawnUniqueItem(\"{EscapeLua(item.AppliedUnique.Name)}\")");
        }
        else
        {
            sb.AppendLine($"dev.items.spawnItem(\"{EscapeLua(item.IdentifiedName)}\")");
        }
        sb.AppendLine($"player.self():addItem({item.IdIdx}, 1)");
        sb.AppendLine();
        sb.AppendLine("# 19-byte ItemPack (원본 .sv & DevilutionX .sv/.hsv 공용 포맷)");
        sb.AppendLine(Convert.ToHexString(ToItemPackBytes(item)));
        return sb.ToString();
    }

    public static (bool ok, string pathOrError) ExportLuaModFolder(GeneratedItem item, string targetRootDir)
    {
        try
        {
            string modDir = Path.Combine(targetRootDir, "mods", "diablo1_trainer");
            string luaDir = Path.Combine(modDir, "lua");
            Directory.CreateDirectory(luaDir);

            string manifest =
                "[mod]\r\n" +
                "name=Diablo1Trainer Custom Items\r\n" +
                "description=Generated by Diablo1Trainer WPF\r\n" +
                "author=Diablo1Trainer\r\n" +
                "version=1.0.0\r\n";

            File.WriteAllText(Path.Combine(modDir, "manifest.ini"), manifest, Encoding.UTF8);
            File.WriteAllText(Path.Combine(luaDir, "init.lua"), BuildDevilutionXLuaScript(item), Encoding.UTF8);
            return (true, modDir);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static List<(int type, int v1, int v2)> ExtractPowersForLua(GeneratedItem item)
    {
        var list = new List<(int, int, int)>();
        if (item.PLDam > 0) list.Add(((int)ItemEffectType.DamP, item.PLDam, item.PLDam));
        if (item.PLDam < 0) list.Add(((int)ItemEffectType.DamPCurse, -item.PLDam, -item.PLDam));
        if (item.PLToHit > 0) list.Add(((int)ItemEffectType.ToHit, item.PLToHit, item.PLToHit));
        if (item.PLToHit < 0) list.Add(((int)ItemEffectType.ToHitCurse, -item.PLToHit, -item.PLToHit));
        if (item.PLAc > 0) list.Add(((int)ItemEffectType.AcP, item.PLAc, item.PLAc));
        if (item.PLDamMod != 0) list.Add(((int)ItemEffectType.DamMod, item.PLDamMod, item.PLDamMod));
        if (item.PLStr > 0) list.Add(((int)ItemEffectType.Str, item.PLStr, item.PLStr));
        if (item.PLMag > 0) list.Add(((int)ItemEffectType.Mag, item.PLMag, item.PLMag));
        if (item.PLDex > 0) list.Add(((int)ItemEffectType.Dex, item.PLDex, item.PLDex));
        if (item.PLVit > 0) list.Add(((int)ItemEffectType.Vit, item.PLVit, item.PLVit));
        if (item.PLFireRes > 0) list.Add(((int)ItemEffectType.FireRes, item.PLFireRes, item.PLFireRes));
        if (item.PLLightRes > 0) list.Add(((int)ItemEffectType.LightRes, item.PLLightRes, item.PLLightRes));
        if (item.PLMagicRes > 0) list.Add(((int)ItemEffectType.MagicRes, item.PLMagicRes, item.PLMagicRes));
        if (item.PLHpDisplay > 0) list.Add(((int)ItemEffectType.Life, item.PLHpDisplay, item.PLHpDisplay));
        if (item.PLManaDisplay > 0) list.Add(((int)ItemEffectType.Mana, item.PLManaDisplay, item.PLManaDisplay));
        if (item.SplLvlAdd != 0) list.Add(((int)ItemEffectType.SplLvlAdd, item.SplLvlAdd, item.SplLvlAdd));
        if (item.MaxDur == GeneratedItem.DurIndestructible) list.Add(((int)ItemEffectType.Indestructible, 0, 0));
        return list.Take(6).ToList();
    }

    private static string EscapeLua(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
}
