using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Diablo1Trainer.Engine;

public sealed record DiabloVersionProfile(
    string VersionName,
    uint MyPlrAddress,
    uint PlrArrayAddress,
    uint ItemArrayAddress,
    bool IsPatternDetected);

public sealed class LiveInventorySlot
{
    public string Area { get; init; } = ""; // "Equip", "Inv", "Hold"
    public int Index { get; init; }
    public string SlotLabel { get; init; } = "";
    public string Name { get; init; } = "";
    public int IdIdx { get; init; }
    public ItemQuality Quality { get; init; }
    public int Seed { get; init; }
    public int Value { get; init; }
    public bool IsEmpty { get; init; }

    public string DisplayText => IsEmpty
        ? $"[{SlotLabel}] (비어 있음)"
        : $"[{SlotLabel}] {Name}  (ID={IdIdx}, {Quality}, {Value:N0}g)";
}

public sealed class LivePlayerSnapshot
{
    public int PlayerIndex { get; init; }
    public string Name { get; init; } = "";
    public int ClassId { get; init; }
    public int Level { get; init; }
    public int Gold { get; init; }
    public int Hp { get; init; }
    public int MaxHp { get; init; }
    public int Mana { get; init; }
    public int MaxMana { get; init; }
    public int NumInv { get; init; }
    public sbyte[] InvGrid { get; init; } = new sbyte[40];
    public List<LiveInventorySlot> Equipped { get; init; } = new();
    public List<LiveInventorySlot> Inventory { get; init; } = new();
    public LiveInventorySlot? HoldItem { get; init; }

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
/// Real-time Win32 memory trainer for original Diablo.exe (v1.00 / v1.08 / v1.09 / v1.09b).
/// Byte-verified against extracted Diablo 1.00 & 1.08 executables and devilution structs.h.
/// </summary>
public sealed class DiabloMemoryTrainer : IDisposable
{
    // Verified PlayerStruct constants (32-bit retail Diablo 1)
    public const int ItemStructSize = 0x170;    // 368 bytes
    public const int PlayerStructSize = 0x54D8; // 21,720 bytes

    public const int Off_pName = 0x0140;
    public const int Off_pClass = 0x0160;
    public const int Off_pHPBase = 0x0190;
    public const int Off_pMaxHPBase = 0x0194;
    public const int Off_pHitPoints = 0x0198;
    public const int Off_pMaxHP = 0x019C;
    public const int Off_pManaBase = 0x01A4;
    public const int Off_pMaxManaBase = 0x01A8;
    public const int Off_pMana = 0x01AC;
    public const int Off_pMaxMana = 0x01B0;
    public const int Off_pLevel = 0x01B8;
    public const int Off_pGold = 0x01CC;
    public const int Off_InvBody = 0x037C;     // 7 * 0x170
    public const int Off_InvList = 0x0D8C;     // 40 * 0x170
    public const int Off_pNumInv = 0x470C;     // int32
    public const int Off_InvGrid = 0x4710;     // 40 bytes (10x4)
    public const int Off_SpdList = 0x4738;     // 8 * 0x170
    public const int Off_HoldItem = 0x52B8;    // 0x170

    private static readonly string[] EquipSlotNames =
    {
        "Head", "Ring-L", "Ring-R", "Amulet", "Hand-L", "Hand-R", "Chest"
    };

    public static readonly DiabloVersionProfile Profile100 = new("Diablo 1.00 (1996)", 0x005330B0, 0x005330B8, 0x0069BD10, false);
    public static readonly DiabloVersionProfile Profile108 = new("Diablo 1.08 (2000)", 0x00688494, 0x00688498, 0x00637AB8, false);

    private IntPtr _handle = IntPtr.Zero;
    public int AttachedPid { get; private set; }
    public string AttachedProcessName { get; private set; } = "";
    public DiabloVersionProfile? ActiveProfile { get; private set; }
    public bool IsAttached => _handle != IntPtr.Zero;

    public (bool ok, string message) Attach(DiabloVersionProfile? manualProfile = null)
    {
        Detach();

        var proc = FindOriginalDiabloProcess();
        if (proc == null)
            return (false, "실행 중인 원본 Diablo.exe 프로세스를 찾지 못했습니다. 게임을 실행한 뒤 다시 시도하세요.");

        IntPtr h = OpenProcess(ProcessAllAccess, false, proc.Id);
        if (h == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            return (false, $"OpenProcess 실패 (PID={proc.Id}, Win32 Error={err}). 관리자 권한이 필요할 수 있습니다.");
        }

        _handle = h;
        AttachedPid = proc.Id;
        AttachedProcessName = proc.ProcessName;

        if (manualProfile != null)
        {
            ActiveProfile = manualProfile;
            return (true, $"연결됨: {proc.ProcessName}.exe (PID={proc.Id}) — 수동 프로필 [{manualProfile.VersionName}]");
        }

        // 1) Try automatic x86 code pattern scan inside .text of Diablo.exe (works for 1.00, 1.08, 1.09, 1.09b!)
        var scanned = TryPatternScanDiablo(proc);
        if (scanned != null)
        {
            ActiveProfile = scanned;
            return (true, $"연결됨: {proc.ProcessName}.exe (PID={proc.Id}) — 자동 감지 [{scanned.VersionName}] (plr=0x{scanned.PlrArrayAddress:X8}, myplr=0x{scanned.MyPlrAddress:X8})");
        }

        // 2) Fallback: check file version info
        try
        {
            string? fv = proc.MainModule?.FileVersionInfo.ProductVersion;
            if (fv != null && fv.StartsWith("96"))
                ActiveProfile = Profile100;
            else
                ActiveProfile = Profile108;
        }
        catch
        {
            ActiveProfile = Profile108;
        }

        return (true, $"연결됨: {proc.ProcessName}.exe (PID={proc.Id}) — 기본 프로필 [{ActiveProfile.VersionName}]");
    }

    public void Detach()
    {
        if (_handle != IntPtr.Zero)
        {
            CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
        AttachedPid = 0;
        AttachedProcessName = "";
        ActiveProfile = null;
    }

    public static Process? FindOriginalDiabloProcess()
    {
        foreach (string name in new[] { "Diablo", "diablo", "DIABLO" })
        {
            var procs = Process.GetProcessesByName(name);
            if (procs.Length > 0)
                return procs[0];
        }
        return null;
    }

    /// <summary>
    /// Scans Diablo.exe .text for InvGetItem's signature:
    /// imul reg, reg, 0x54D8 (69 xx D8 54 00 00) followed nearby by lea edi, [reg + HoldItemAddr] (8D xx imm32) + rep movsd (F3 A5).
    /// This automatically locates plr[] (HoldItemAddr - 0x52B8) and myplr across v1.00, v1.08, v1.09, v1.09b.
    /// </summary>
    private DiabloVersionProfile? TryPatternScanDiablo(Process proc)
    {
        try
        {
            var mod = proc.MainModule;
            if (mod == null) return null;
            uint baseAddr = (uint)mod.BaseAddress.ToInt64();
            int scanLen = Math.Min(mod.ModuleMemorySize, 0x100000);
            byte[]? mem = ReadBytes(baseAddr, scanLen);
            if (mem == null) return null;

            for (int i = 0; i < mem.Length - 64; i++)
            {
                // Look for `imul reg, reg, 0x54D8`: 69 <modrm> D8 54 00 00
                if (mem[i] != 0x69 || mem[i + 2] != 0xD8 || mem[i + 3] != 0x54 || mem[i + 4] != 0x00 || mem[i + 5] != 0x00)
                    continue;

                // Look within next 40 bytes for `rep movsd` (F3 A5) copying 0x5C dwords (ItemStruct = 368 bytes)
                int repIdx = -1;
                for (int j = i + 6; j < Math.Min(i + 48, mem.Length - 2); j++)
                {
                    if (mem[j] == 0xF3 && mem[j + 1] == 0xA5)
                    {
                        repIdx = j;
                        break;
                    }
                }
                if (repIdx == -1) continue;

                // Find `lea edi, [reg + disp32]` (8D B8..BF disp32) between i and repIdx
                uint holdItemAddr = 0;
                for (int j = i + 6; j < repIdx - 5; j++)
                {
                    if (mem[j] == 0x8D && mem[j + 1] >= 0xB8 && mem[j + 1] <= 0xBF)
                    {
                        uint candidate = BitConverter.ToUInt32(mem, j + 2);
                        if (candidate >= 0x00480000 && candidate <= 0x00900000)
                        {
                            holdItemAddr = candidate;
                            break;
                        }
                    }
                }
                if (holdItemAddr == 0) continue;

                uint plrAddr = holdItemAddr - Off_HoldItem;

                // Look backwards 64 bytes for `mov eax, [myplr]` (A1 imm32) near plrAddr
                uint myPlrAddr = plrAddr - 4;
                for (int j = Math.Max(0, i - 80); j < i; j++)
                {
                    if (mem[j] == 0xA1)
                    {
                        uint cand = BitConverter.ToUInt32(mem, j + 1);
                        if (Math.Abs((long)cand - plrAddr) <= 0x100)
                        {
                            myPlrAddr = cand;
                            break;
                        }
                    }
                }

                string verLabel = plrAddr switch
                {
                    0x005330B8 => "Diablo 1.00 (패턴 감지)",
                    0x00688498 => "Diablo 1.08 (패턴 감지)",
                    _ => $"Diablo Retail (자동 패턴 감지, plr=0x{plrAddr:X8})"
                };
                return new DiabloVersionProfile(verLabel, myPlrAddr, plrAddr, 0, true);
            }
        }
        catch
        {
            // Ignore scan failure, fall back to static profile
        }
        return null;
    }

    public LivePlayerSnapshot? ReadPlayerSnapshot()
    {
        if (!IsAttached || ActiveProfile == null) return null;

        int myPlr = ReadInt32(ActiveProfile.MyPlrAddress);
        if (myPlr < 0 || myPlr > 3) myPlr = 0;

        uint plrBase = ActiveProfile.PlrArrayAddress + (uint)(myPlr * PlayerStructSize);
        byte[]? plrBytes = ReadBytes(plrBase, PlayerStructSize);
        if (plrBytes == null) return null;

        string name = ReadAsciiZ(plrBytes, Off_pName, 32);
        int cls = plrBytes[Off_pClass];
        int level = plrBytes[Off_pLevel];
        int gold = BitConverter.ToInt32(plrBytes, Off_pGold);
        int hp = BitConverter.ToInt32(plrBytes, Off_pHitPoints) >> 6;
        int maxHp = BitConverter.ToInt32(plrBytes, Off_pMaxHP) >> 6;
        int mana = BitConverter.ToInt32(plrBytes, Off_pMana) >> 6;
        int maxMana = BitConverter.ToInt32(plrBytes, Off_pMaxMana) >> 6;
        int numInv = Math.Clamp(BitConverter.ToInt32(plrBytes, Off_pNumInv), 0, 40);

        sbyte[] grid = new sbyte[40];
        for (int i = 0; i < 40; i++)
            grid[i] = unchecked((sbyte)plrBytes[Off_InvGrid + i]);

        var equipped = new List<LiveInventorySlot>();
        for (int i = 0; i < 7; i++)
            equipped.Add(ParseSlot(plrBytes, Off_InvBody + i * ItemStructSize, "Equip", i, EquipSlotNames[i]));

        var inv = new List<LiveInventorySlot>();
        for (int i = 0; i < numInv; i++)
            inv.Add(ParseSlot(plrBytes, Off_InvList + i * ItemStructSize, "Inv", i, $"Inv #{i}"));

        var hold = ParseSlot(plrBytes, Off_HoldItem, "Hold", 0, "HoldItem(커서)");

        return new LivePlayerSnapshot
        {
            PlayerIndex = myPlr,
            Name = name,
            ClassId = cls,
            Level = level,
            Gold = gold,
            Hp = hp,
            MaxHp = maxHp,
            Mana = mana,
            MaxMana = maxMana,
            NumInv = numInv,
            InvGrid = grid,
            Equipped = equipped,
            Inventory = inv,
            HoldItem = hold
        };
    }

    /// <summary>
    /// Replaces an existing InvList[slotIndex] or InvBody[slotIndex] or HoldItem directly with the generated 368-byte ItemStruct.
    /// </summary>
    public (bool ok, string msg) WriteItemToSlot(string area, int slotIndex, GeneratedItem item)
    {
        if (!IsAttached || ActiveProfile == null)
            return (false, "먼저 원본 Diablo.exe 프로세스에 연결하세요.");

        int myPlr = Math.Clamp(ReadInt32(ActiveProfile.MyPlrAddress), 0, 3);
        uint plrBase = ActiveProfile.PlrArrayAddress + (uint)(myPlr * PlayerStructSize);

        uint targetAddr = area switch
        {
            "Equip" when slotIndex is >= 0 and < 7 => plrBase + Off_InvBody + (uint)(slotIndex * ItemStructSize),
            "Inv" when slotIndex is >= 0 and < 40 => plrBase + Off_InvList + (uint)(slotIndex * ItemStructSize),
            "Hold" => plrBase + Off_HoldItem,
            _ => 0
        };

        if (targetAddr == 0)
            return (false, "잘못된 대상 슬롯입니다.");

        byte[] raw = item.ToNativeItemStructBytes();
        bool ok = WriteBytes(targetAddr, raw);
        return ok
            ? (true, $"주입 완료: {area}[{slotIndex}] @ 0x{targetAddr:X8} ← {item.IdentifiedName}")
            : (false, $"WriteProcessMemory 실패 (Win32 Error={Marshal.GetLastWin32Error()})");
    }

    /// <summary>
    /// Finds an empty WxH rectangle in plr[myplr].InvGrid[40], appends the item to InvList[_pNumInv],
    /// marks InvGrid cells, and increments _pNumInv.
    /// </summary>
    public (bool ok, string msg) AddItemToFreeInventorySlot(GeneratedItem item)
    {
        var snap = ReadPlayerSnapshot();
        if (snap == null || ActiveProfile == null)
            return (false, "먼저 원본 Diablo.exe 프로세스에 연결하세요.");

        if (snap.NumInv >= 40)
            return (false, "인벤토리 슬롯(_pNumInv=40)이 가득 찼습니다.");

        var (w, h) = DiabloCursorGrid.GetSizeByCursor(item.Curs);

        int foundX = -1, foundY = -1;
        for (int y = 0; y <= 4 - h && foundX == -1; y++)
        {
            for (int x = 0; x <= 10 - w; x++)
            {
                bool free = true;
                for (int dy = 0; dy < h && free; dy++)
                    for (int dx = 0; dx < w && free; dx++)
                        if (snap.InvGrid[(y + dy) * 10 + (x + dx)] != 0)
                            free = false;
                if (free)
                {
                    foundX = x;
                    foundY = y;
                    break;
                }
            }
        }

        if (foundX == -1)
            return (false, $"인벤토리에 {w}x{h} 빈 공간이 없습니다. 아이템을 정리하거나 기존 슬롯 교체 기능을 사용하세요.");

        int newIdx = snap.NumInv;
        uint plrBase = ActiveProfile.PlrArrayAddress + (uint)(snap.PlayerIndex * PlayerStructSize);
        uint itemAddr = plrBase + Off_InvList + (uint)(newIdx * ItemStructSize);

        if (!WriteBytes(itemAddr, item.ToNativeItemStructBytes()))
            return (false, $"ItemStruct 쓰기 실패 (Win32 Error={Marshal.GetLastWin32Error()})");

        // Mark InvGrid using exact Diablo 1 convention:
        // bottom-left anchor cell = +(newIdx + 1), all other occupied cells = -(newIdx + 1)
        sbyte[] newGrid = (sbyte[])snap.InvGrid.Clone();
        sbyte posVal = (sbyte)(newIdx + 1);
        sbyte negVal = (sbyte)(-(newIdx + 1));
        for (int dy = 0; dy < h; dy++)
        {
            for (int dx = 0; dx < w; dx++)
            {
                bool isAnchor = (dx == 0 && dy == h - 1);
                newGrid[(foundY + dy) * 10 + (foundX + dx)] = isAnchor ? posVal : negVal;
            }
        }

        byte[] gridBytes = new byte[40];
        Buffer.BlockCopy(newGrid, 0, gridBytes, 0, 40);
        if (!WriteBytes(plrBase + Off_InvGrid, gridBytes))
            return (false, "InvGrid 쓰기 실패");

        if (!WriteBytes(plrBase + Off_pNumInv, BitConverter.GetBytes(newIdx + 1)))
            return (false, "_pNumInv 갱신 실패");

        return (true, $"인벤토리 추가 완료: InvList[{newIdx}] (위치 {foundX},{foundY}, 크기 {w}x{h}) ← {item.IdentifiedName}");
    }

    public (bool ok, string msg) SetGold(int gold)
    {
        var snap = ReadPlayerSnapshot();
        if (snap == null || ActiveProfile == null)
            return (false, "먼저 원본 Diablo.exe에 연결하세요.");
        uint plrBase = ActiveProfile.PlrArrayAddress + (uint)(snap.PlayerIndex * PlayerStructSize);
        bool ok = WriteBytes(plrBase + Off_pGold, BitConverter.GetBytes(Math.Max(0, gold)));
        return ok ? (true, $"골드를 {gold:N0}로 변경했습니다.") : (false, "골드 쓰기 실패");
    }

    public (bool ok, string msg) RestoreHpMana()
    {
        var snap = ReadPlayerSnapshot();
        if (snap == null || ActiveProfile == null)
            return (false, "먼저 원본 Diablo.exe에 연결하세요.");
        uint plrBase = ActiveProfile.PlrArrayAddress + (uint)(snap.PlayerIndex * PlayerStructSize);
        int maxHpRaw = ReadInt32(plrBase + Off_pMaxHP);
        int maxHpBaseRaw = ReadInt32(plrBase + Off_pMaxHPBase);
        int maxManaRaw = ReadInt32(plrBase + Off_pMaxMana);
        int maxManaBaseRaw = ReadInt32(plrBase + Off_pMaxManaBase);
        WriteBytes(plrBase + Off_pHitPoints, BitConverter.GetBytes(maxHpRaw));
        WriteBytes(plrBase + Off_pHPBase, BitConverter.GetBytes(maxHpBaseRaw));
        WriteBytes(plrBase + Off_pMana, BitConverter.GetBytes(maxManaRaw));
        WriteBytes(plrBase + Off_pManaBase, BitConverter.GetBytes(maxManaBaseRaw));
        return (true, "HP / Mana를 최대치로 회복했습니다.");
    }

    public static (int w, int h) GetGridSize(ItemType type, ItemEquipLoc loc) => type switch
    {
        ItemType.Ring or ItemType.Amulet or ItemType.Misc or ItemType.Gold => (1, 1),
        ItemType.Helm => (2, 2),
        ItemType.LightArmor or ItemType.MediumArmor or ItemType.HeavyArmor => (2, 3),
        ItemType.Bow or ItemType.Axe => (2, 3),
        ItemType.Shield => (2, 2),
        ItemType.Staff => (1, 3),
        ItemType.Sword => loc == ItemEquipLoc.TwoHand ? (2, 3) : (1, 3),
        ItemType.Mace => loc == ItemEquipLoc.TwoHand ? (2, 3) : (1, 3),
        _ => (1, 1)
    };

    private static LiveInventorySlot ParseSlot(byte[] plrBytes, int offset, string area, int index, string label)
    {
        int itype = BitConverter.ToInt32(plrBytes, offset + 0x08);
        if (itype == -1)
            return new LiveInventorySlot { Area = area, Index = index, SlotLabel = label, IsEmpty = true };

        int seed = BitConverter.ToInt32(plrBytes, offset + 0x00);
        int magical = (sbyte)plrBytes[offset + 0x3C];
        string name = ReadAsciiZ(plrBytes, offset + 0x7D, 64);
        if (string.IsNullOrWhiteSpace(name))
            name = ReadAsciiZ(plrBytes, offset + 0x3D, 64);
        int val = BitConverter.ToInt32(plrBytes, offset + 0xC8);
        int idIdx = BitConverter.ToInt32(plrBytes, offset + 0x168);

        return new LiveInventorySlot
        {
            Area = area,
            Index = index,
            SlotLabel = label,
            Name = name,
            IdIdx = idIdx,
            Quality = (ItemQuality)Math.Clamp(magical, 0, 2),
            Seed = seed,
            Value = val,
            IsEmpty = false
        };
    }

    private static string ReadAsciiZ(byte[] buf, int offset, int maxLen)
    {
        int end = offset;
        int limit = Math.Min(buf.Length, offset + maxLen);
        while (end < limit && buf[end] != 0) end++;
        return Encoding.ASCII.GetString(buf, offset, end - offset);
    }

    private int ReadInt32(uint address)
    {
        byte[]? b = ReadBytes(address, 4);
        return b != null ? BitConverter.ToInt32(b, 0) : 0;
    }

    private byte[]? ReadBytes(uint address, int count)
    {
        byte[] buf = new byte[count];
        if (!ReadProcessMemory(_handle, new IntPtr(address), buf, count, out int read) || read <= 0)
            return null;
        return buf;
    }

    private bool WriteBytes(uint address, byte[] data)
    {
        return WriteProcessMemory(_handle, new IntPtr(address), data, data.Length, out int written) && written == data.Length;
    }

    public void Dispose() => Detach();

    private const uint ProcessAllAccess = 0x001F0FFF;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesWritten);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}
