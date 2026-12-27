using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Line = System.Windows.Shapes.Line;
using Microsoft.Win32;
using Diablo1Trainer.Engine;
using Localization = Diablo1Trainer.Engine.Localization;

namespace Diablo1Trainer;

public partial class MainWindow : Window
{
    private readonly DiabloDatabase _db;
    private readonly ItemOptionEngine _engine;
    private readonly DiabloMemoryTrainer _memTrainer = new();
    private readonly DevilutionXBridge _devxBridge;
    private readonly UserSettings _settings;
    private readonly Random _sysRnd = new();
    private BaseItemData? _selectedBase;
    private GeneratedItem? _currentItem;
    private LoadedSaveHero? _loadedSave;
    private SaveHeroSlot? _selectedSaveSlot;
    private (int x, int y)? _selectedGridCell;
    private List<SaveSpellEntry> _saveSpells = new();
    private bool _suppressEvents = true;

    // Anchor state for drift-free proportional auto-scaling when typing Level/Vit/Mag
    private int _anchorLevel = 1;
    private int _anchorClass;
    private int _anchorVit;
    private int _anchorMag;
    private int _anchorStatPts;
    private int _anchorHpRaw;
    private int _anchorMaxHpRaw;
    private int _anchorManaRaw;
    private int _anchorMaxManaRaw;

    private static readonly AffixData NoneAffix = new() { Index = -1, Name = "(None)", Power = -1, PowerName = "NONE" };
    private static readonly SpellData NoneSpell = new() { Id = 0, Name = "(No Spell)" };

    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => _memTrainer.Dispose();

        _settings = UserSettings.Load();
        Localization.CurrentLanguage = string.IsNullOrWhiteSpace(_settings.Language) ? "ko" : _settings.Language;

        string dataPath = Path.Combine(AppContext.BaseDirectory, "Data", "diablo1_data.json");
        if (!File.Exists(dataPath))
            dataPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "diablo1_data.json");

        string json = File.ReadAllText(dataPath, Encoding.UTF8);
        _db = JsonSerializer.Deserialize<DiabloDatabase>(json)
              ?? throw new InvalidOperationException("diablo1_data.json 로드 실패");
        _engine = new ItemOptionEngine(_db)
        {
            IsDevilutionXMode = string.Equals(_settings.EngineRuleMode, "DEVX", StringComparison.OrdinalIgnoreCase)
        };
        _devxBridge = new DevilutionXBridge(_engine);

        TxtHeaderStats.Text =
            $"Base {_db.BaseItems.Count} | Prefix {_db.Prefixes.Count} | Suffix {_db.Suffixes.Count} | Unique {_db.Uniques.Count} | Spell {_db.Spells.Count} | 9 Languages";

        InitLanguageCombo();
        InitEngineRuleCombo();
        InitCategoryCombo();
        InitSpellCombos();
        ApplyUiLanguage();
        RefreshUniqueList();
        RefreshBaseItemList();
        RefreshSaveFolderDiscovery();
        RenderDiabloInventoryUi();
        RefreshDevilutionXStatus();

        _suppressEvents = false;
        if (_selectedBase != null)
            RunLegitRoll(newSeed: false);
    }

    private void InitLanguageCombo()
    {
        CmbLanguage.ItemsSource = Localization.SupportedLanguages;
        CmbLanguage.DisplayMemberPath = nameof(LanguageOption.DisplayName);
        int idx = Localization.SupportedLanguages.FindIndex(l => l.Code == Localization.CurrentLanguage);
        CmbLanguage.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void InitEngineRuleCombo()
    {
        CmbEngineRuleMode.SelectedIndex = _engine.IsDevilutionXMode ? 1 : 0;
    }

    private void InitCategoryCombo()
    {
        string prevTag = (CmbCategory.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";
        var cats = new (string key, string tag)[]
        {
            ("cat_all", "ALL"),
            ("cat_sword", "SWORD"),
            ("cat_axe", "AXE"),
            ("cat_mace", "MACE"),
            ("cat_bow", "BOW"),
            ("cat_staff", "STAFF"),
            ("cat_shield", "SHIELD"),
            ("cat_helm", "HELM"),
            ("cat_armor", "ARMOR"),
            ("cat_jewel", "JEWEL"),
            ("cat_book", "BOOK"),
            ("cat_other", "OTHER")
        };

        CmbCategory.Items.Clear();
        int selIdx = 0;
        for (int i = 0; i < cats.Length; i++)
        {
            var item = new ComboBoxItem { Content = Localization.T(cats[i].key), Tag = cats[i].tag };
            CmbCategory.Items.Add(item);
            if (cats[i].tag == prevTag) selIdx = i;
        }
        CmbCategory.SelectedIndex = selIdx;
    }

    private void InitSpellCombos()
    {
        var staffSpells = new List<SpellData> { NoneSpell };
        staffSpells.AddRange(_db.Spells.Where(s => s.Id > 0 && s.StaffLvl > 0));
        CmbStaffSpell.ItemsSource = staffSpells;
        CmbStaffSpell.DisplayMemberPath = nameof(SpellData.DisplayLabel);
        CmbStaffSpell.SelectedIndex = 0;

        var bookSpells = _db.Spells.Where(s => s.Id > 0 && s.BookLvl > 0).ToList();
        CmbBookSpell.ItemsSource = bookSpells;
        CmbBookSpell.DisplayMemberPath = nameof(SpellData.BookDisplayLabel);
        if (bookSpells.Count > 0) CmbBookSpell.SelectedIndex = 0;
    }

    private void ApplyUiLanguage()
    {
        TxtAppTitle.Text = Localization.T("app_title");
        TxtLblLang.Text = Localization.T("lbl_lang");
        TxtLblRule.Text = Localization.T("lbl_rule");
        TxtSecBase.Text = Localization.T("sec_base");
        TxtSecGen.Text = Localization.T("sec_gen");
        TxtSecPreview.Text = Localization.T("sec_preview");

        TabLegit.Header = Localization.T("tab_legit");
        TabCustom.Header = Localization.T("tab_custom");
        TabUnique.Header = Localization.T("tab_unique");
        TabSave.Header = Localization.T("tab_save");
        TabMem.Header = Localization.T("tab_mem");
        TabDevX.Header = Localization.T("tab_devx");

        BtnLegitRoll.Content = Localization.T("btn_roll");
        BtnMaxRoll.Content = Localization.T("btn_max");
        BtnFindSeedCustom.Content = Localization.T("btn_find_seed");
        BtnRunSeedSearch.Content = Localization.T("btn_find_seed");
        BtnOpenSaveFile.Content = Localization.T("btn_open_sv");
        BtnPickSaveFolder.Content = Localization.T("btn_pick_folder");
        BtnRescanSaveFolders.Content = Localization.T("btn_rescan");
        BtnExportDevXModCustom.Content = Localization.T("btn_export_custom_dir");
        BtnSaveGrantItem.Content = Localization.T("btn_save_inject");
        BtnSaveReplaceSlot.Content = Localization.T("btn_save_replace");
        BtnSaveDeleteSlot.Content = Localization.T("btn_save_delete");
        BtnSaveWriteDisk.Content = Localization.T("btn_save_write");
    }

    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        if (CmbLanguage.SelectedItem is not LanguageOption lang) return;

        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            Localization.CurrentLanguage = lang.Code;
            _settings.Language = lang.Code;
            _settings.Save();
            ApplyUiLanguage();
            InitCategoryCombo();
            InitSpellCombos();
            RefreshUniqueList();
            int prevBaseId = _selectedBase?.Id ?? -1;
            RefreshBaseItemList();
            if (prevBaseId >= 0 && LstBaseItems.ItemsSource is List<BaseItemData> list)
            {
                var found = list.FirstOrDefault(b => b.Id == prevBaseId);
                if (found != null) LstBaseItems.SelectedItem = found;
            }
            RefreshCustomAffixCombos();
        }
        finally
        {
            _suppressEvents = prev;
        }

        if (_selectedBase != null)
        {
            if (TabMode.SelectedIndex == 1) RebuildCustomItem();
            else RunLegitRoll(newSeed: false);
        }
    }

    private void RefreshBaseItemList()
    {
        if (_db == null || LstBaseItems == null) return;

        string tag = (CmbCategory.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";
        string q = (TxtBaseSearch.Text ?? "").Trim().ToLowerInvariant();

        var filtered = _db.BaseItems.Where(b =>
        {
            if (string.IsNullOrWhiteSpace(b.IName)) return false;
            bool catOk = tag switch
            {
                "ALL" => b.ItemTypeEnum is ItemType.Sword or ItemType.Axe or ItemType.Mace or ItemType.Bow or ItemType.Staff
                         or ItemType.Shield or ItemType.Helm or ItemType.LightArmor or ItemType.MediumArmor or ItemType.HeavyArmor
                         or ItemType.Ring or ItemType.Amulet || b.IsBook,
                "SWORD" => b.ItemTypeEnum == ItemType.Sword,
                "AXE" => b.ItemTypeEnum == ItemType.Axe,
                "MACE" => b.ItemTypeEnum == ItemType.Mace,
                "BOW" => b.ItemTypeEnum == ItemType.Bow,
                "STAFF" => b.ItemTypeEnum == ItemType.Staff,
                "SHIELD" => b.ItemTypeEnum == ItemType.Shield,
                "HELM" => b.ItemTypeEnum == ItemType.Helm,
                "ARMOR" => b.ItemTypeEnum is ItemType.LightArmor or ItemType.MediumArmor or ItemType.HeavyArmor,
                "JEWEL" => b.ItemTypeEnum is ItemType.Ring or ItemType.Amulet,
                "BOOK" => b.IsBook || b.IsScroll,
                "OTHER" => (b.ItemTypeEnum is ItemType.Misc or ItemType.Gold) && !b.IsBook && !b.IsScroll,
                _ => true
            };
            if (!catOk) return false;
            if (q.Length > 0 &&
                !b.IName.ToLowerInvariant().Contains(q) &&
                !b.LocalizedName.ToLowerInvariant().Contains(q))
                return false;
            return true;
        }).ToList();

        LstBaseItems.ItemsSource = filtered;
        if (filtered.Count > 0)
            LstBaseItems.SelectedIndex = 0;
    }

    private void RefreshUniqueList()
    {
        if (_db == null || LstUniques == null) return;
        string q = (TxtUniqueSearch?.Text ?? "").Trim().ToLowerInvariant();
        var filtered = _db.Uniques.Where(u =>
            q.Length == 0 ||
            u.Name.ToLowerInvariant().Contains(q) ||
            u.LocalizedName.ToLowerInvariant().Contains(q)).ToList();
        LstUniques.ItemsSource = filtered;
    }

    private void RefreshCustomAffixCombos()
    {
        if (_selectedBase == null) return;
        bool prevSuppress = _suppressEvents;
        _suppressEvents = true;
        try
        {
            PanelBookSpell.Visibility = _selectedBase.IsBook ? Visibility.Visible : Visibility.Collapsed;
            PanelGoldAmount.Visibility = _selectedBase.IsGold ? Visibility.Visible : Visibility.Collapsed;

            bool legit = ChkLegitFilter.IsChecked == true;
            var prevPre = CmbPrefix.SelectedItem as AffixData;
            var prevSuf = CmbSuffix.SelectedItem as AffixData;

            var preList = new List<AffixData> { NoneAffix };
            preList.AddRange(_engine.FilterEligiblePrefixes(_selectedBase.ItemTypeEnum, legit));
            CmbPrefix.ItemsSource = preList;
            CmbPrefix.DisplayMemberPath = nameof(AffixData.DisplayLabel);
            CmbPrefix.SelectedItem = preList.FirstOrDefault(p => prevPre != null && p.Index == prevPre.Index) ?? NoneAffix;

            var activePre = GetSelectedAffix(CmbPrefix);
            var sufList = new List<AffixData> { NoneAffix };
            sufList.AddRange(_engine.FilterEligibleSuffixes(_selectedBase.ItemTypeEnum, legit, activePre));
            CmbSuffix.ItemsSource = sufList;
            CmbSuffix.DisplayMemberPath = nameof(AffixData.DisplayLabel);
            CmbSuffix.SelectedItem = sufList.FirstOrDefault(s => prevSuf != null && s.Index == prevSuf.Index) ?? NoneAffix;

            ConfigurePrefixSliders(activePre);
            ConfigureSuffixSliders(GetSelectedAffix(CmbSuffix));
        }
        finally
        {
            _suppressEvents = prevSuppress;
        }
    }

    private static AffixData? GetSelectedAffix(ComboBox cmb)
    {
        var a = cmb.SelectedItem as AffixData;
        return a != null && a.Index >= 0 ? a : null;
    }

    private void ConfigurePrefixSliders(AffixData? pre)
    {
        if (pre == null)
        {
            SldPrefixVal1.IsEnabled = false;
            TxtPrefixVal1.Text = "-";
            GridPrefixVal2.Visibility = Visibility.Collapsed;
            return;
        }

        SldPrefixVal1.IsEnabled = pre.Param2 > pre.Param1;
        SldPrefixVal1.Minimum = pre.Param1;
        SldPrefixVal1.Maximum = Math.Max(pre.Param1, pre.Param2);
        SldPrefixVal1.Value = pre.Param2;
        TxtPrefixVal1.Text = $"{(int)SldPrefixVal1.Value}";

        if (pre.EffectType is ItemEffectType.ToHitDamP or ItemEffectType.ToHitDamPCurse)
        {
            var (min2, max2) = ItemOptionEngine.GetToHitRangeForToHitDamP(pre.Param1, pre.EffectType == ItemEffectType.ToHitDamPCurse);
            GridPrefixVal2.Visibility = Visibility.Visible;
            SldPrefixVal2.Minimum = min2;
            SldPrefixVal2.Maximum = max2;
            SldPrefixVal2.Value = max2;
            TxtPrefixVal2.Text = $"{max2}%";
        }
        else
        {
            GridPrefixVal2.Visibility = Visibility.Collapsed;
        }
    }

    private void ConfigureSuffixSliders(AffixData? suf)
    {
        if (suf == null)
        {
            SldSuffixVal1.IsEnabled = false;
            TxtSuffixVal1.Text = "-";
            return;
        }

        SldSuffixVal1.IsEnabled = suf.Param2 > suf.Param1;
        SldSuffixVal1.Minimum = suf.Param1;
        SldSuffixVal1.Maximum = Math.Max(suf.Param1, suf.Param2);
        SldSuffixVal1.Value = suf.Param2;
        TxtSuffixVal1.Text = $"{(int)SldSuffixVal1.Value}";
    }

    private void RebuildCustomItem()
    {
        if (_selectedBase == null) return;

        var pre = GetSelectedAffix(CmbPrefix);
        var suf = GetSelectedAffix(CmbSuffix);
        var staffSpell = CmbStaffSpell.SelectedItem as SpellData;
        if (staffSpell != null && staffSpell.Id <= 0) staffSpell = null;
        var bookSpell = CmbBookSpell.SelectedItem as SpellData;

        int? preR1 = pre != null ? (int)SldPrefixVal1.Value : null;
        int? preR2 = pre != null && GridPrefixVal2.Visibility == Visibility.Visible ? (int)SldPrefixVal2.Value : null;
        int? sufR1 = suf != null ? (int)SldSuffixVal1.Value : null;
        int? charges = staffSpell != null ? (int)SldCharges.Value : null;
        int? goldAmt = _selectedBase.IsGold ? (int)SldGoldAmount.Value : null;

        var item = _engine.BuildCustomItem(_selectedBase, pre, preR1, preR2, suf, sufR1, null, staffSpell, charges, ParseSeed(), bookSpell, goldAmt);
        DisplayGeneratedItem(item);
    }

    private void RunLegitRoll(bool newSeed)
    {
        if (_selectedBase == null) return;
        if (newSeed)
            TxtSeed.Text = _sysRnd.Next(1, int.MaxValue).ToString();

        int seed = ParseSeed();
        int ilvl = (int)SldItemLevel.Value;
        bool onlyGood = ChkOnlyGood.IsChecked == true;
        bool forceMagic = ChkForceMagic.IsChecked == true;
        int uper = int.Parse(((CmbUniqueChance.SelectedItem as ComboBoxItem)?.Tag?.ToString()) ?? "0");

        var item = _engine.GenerateLegitRoll(_selectedBase, ilvl, onlyGood, uper, seed, forceMagic);
        DisplayGeneratedItem(item);
    }

    private int ParseSeed() => int.TryParse(TxtSeed.Text.Trim(), out int s) ? s : 12345678;

    private void DisplayGeneratedItem(GeneratedItem item)
    {
        _currentItem = item;

        Brush titleBrush = item.Magical switch
        {
            ItemQuality.Magic => (Brush)FindResource("MagicBlue"),
            ItemQuality.Unique => (Brush)FindResource("UniqueGold"),
            _ => (Brush)FindResource("TextMain")
        };

        TooltipCard.BorderBrush = titleBrush;
        TxtTooltipTitleEn.Foreground = titleBrush;
        TxtTooltipTitleEn.Text = item.IdentifiedName;
        TxtTooltipTitleLoc.Text = string.Equals(item.IdentifiedNameLocalized, item.IdentifiedName, StringComparison.OrdinalIgnoreCase)
            ? ""
            : item.IdentifiedNameLocalized;
        LstTooltipLines.ItemsSource = ItemOptionEngine.FormatTooltipLines(item);

        TxtGenLog.Text = string.Join(Environment.NewLine, item.GenerationLog);
        TxtStructInspector.Text = BuildStructInspectorText(item);

        TxtDevXDebugCmds.Text = DevilutionXBridge.BuildDevilutionXDebugCommands(item);
        TxtDevXLua.Text = DevilutionXBridge.BuildDevilutionXLuaScript(item);

        string modeLabel = _engine.IsDevilutionXMode ? "DevilutionX" : "Diablo 1";
        var (gw, gh) = DiabloCursorGrid.GetSizeByCursor(item.Curs);
        TxtStatus.Text = $"[{modeLabel}] {item.IdentifiedName} | {item.Magical} | Grid={gw}x{gh} (iCurs={item.Curs}) | Value={item.IdentifiedValue:N0}g | Seed={item.Seed}";
    }

    private static string BuildStructInspectorText(GeneratedItem it)
    {
        var (gw, gh) = DiabloCursorGrid.GetSizeByCursor(it.Curs);
        var sb = new StringBuilder();
        sb.AppendLine($"IDidx         = {it.IdIdx}  (_itype={(ItemType)it.ItemType}({it.ItemType}), _iCurs={it.Curs} [{gw}x{gh}])");
        sb.AppendLine($"_iSeed        = {it.Seed} (0x{it.Seed:X8})");
        sb.AppendLine($"_iCreateInfo  = 0x{it.CreateInfo:X4}   _iMiscId={it.MiscId}");
        sb.AppendLine($"_iMagical     = {(int)it.Magical} ({it.Magical})  _iUid={it.Uid}");
        sb.AppendLine($"_iPrePower    = {it.PrePower} ({(ItemEffectType)it.PrePower})");
        sb.AppendLine($"_iSufPower    = {it.SufPower} ({(ItemEffectType)it.SufPower})");
        sb.AppendLine($"_iMinDam/Max  = {it.MinDam} / {it.MaxDam}  _iAC={it.Ac} (Eff {it.EffectiveAc})");
        sb.AppendLine($"_iDurability  = {it.Durability} / {it.MaxDur}");
        sb.AppendLine($"_iPLDam       = {it.PLDam}%   _iPLToHit={it.PLToHit}%   _iPLAC={it.PLAc}%");
        sb.AppendLine($"_iPLDamMod    = {it.PLDamMod}   _iPLGetHit={it.PLGetHit}   _iPLEnAc={it.PLEnAc}");
        sb.AppendLine($"_iPLStr/Mag   = {it.PLStr} / {it.PLMag}   _iPLDex/Vit={it.PLDex} / {it.PLVit}");
        sb.AppendLine($"_iPLFR/LR/MR  = {it.PLFireRes}% / {it.PLLightRes}% / {it.PLMagicRes}%");
        sb.AppendLine($"_iPLHP (<<6)  = {it.PLHpRaw}  (Display: {it.PLHpDisplay})");
        sb.AppendLine($"_iPLMana(<<6) = {it.PLManaRaw}  (Display: {it.PLManaDisplay})");
        sb.AppendLine($"_iPLLight     = {it.PLLight}   _iSplLvlAdd={it.SplLvlAdd}");
        sb.AppendLine($"_iSpell/Chg   = {it.Spell} ({it.SpellName})  {it.Charges}/{it.MaxCharges}  MinMag={it.MinMag}");
        sb.AppendLine($"_iFlags       = 0x{it.Flags:X8} ({(ItemSpecialEffect)it.Flags})");
        sb.AppendLine($"_iVAdd1/Mult1 = {it.VAdd1} / {it.VMult1}");
        sb.AppendLine($"_iVAdd2/Mult2 = {it.VAdd2} / {it.VMult2}");
        sb.AppendLine($"_ivalue/_iIval= {it.BaseValue} / {it.IdentifiedValue}");
        sb.AppendLine($"ItemPack(19B) = {Convert.ToHexString(DevilutionXBridge.ToItemPackBytes(it))}");
        return sb.ToString();
    }

    // === Engine rule mode ===
    private void CmbEngineRuleMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || _engine == null) return;
        string tag = (CmbEngineRuleMode.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ORIG";
        _engine.IsDevilutionXMode = tag == "DEVX";
        _settings.EngineRuleMode = tag;
        _settings.Save();
        if (_selectedBase != null)
        {
            if (TabMode.SelectedIndex == 1) RebuildCustomItem();
            else RunLegitRoll(newSeed: false);
        }
    }

    // === Base item & Generator events ===
    private void FilterBaseItems_Changed(object sender, EventArgs e)
    {
        if (_suppressEvents) return;
        RefreshBaseItemList();
    }

    private void LstBaseItems_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedBase = LstBaseItems.SelectedItem as BaseItemData;
        if (_selectedBase == null) return;

        RefreshCustomAffixCombos();
        if (_suppressEvents) return;
        if (TabMode.SelectedIndex == 1) RebuildCustomItem();
        else RunLegitRoll(newSeed: false);
    }

    private void SldItemLevel_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtItemLevelVal != null)
            TxtItemLevelVal.Text = ((int)SldItemLevel.Value).ToString();
    }

    private void BtnNewSeed_Click(object sender, RoutedEventArgs e) => RunLegitRoll(newSeed: true);
    private void BtnLegitRoll_Click(object sender, RoutedEventArgs e) => RunLegitRoll(newSeed: true);
    private void BtnReplaySeed_Click(object sender, RoutedEventArgs e) => RunLegitRoll(newSeed: false);

    private void ChkLegitFilter_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        RefreshCustomAffixCombos();
        RebuildCustomItem();
    }

    private void CmbBookSpell_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        RebuildCustomItem();
    }

    private void CmbPrefix_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        var pre = GetSelectedAffix(CmbPrefix);
        _suppressEvents = true;
        try
        {
            ConfigurePrefixSliders(pre);
            if (ChkLegitFilter.IsChecked == true && _selectedBase != null)
            {
                var prevSuf = CmbSuffix.SelectedItem as AffixData;
                var sufList = new List<AffixData> { NoneAffix };
                sufList.AddRange(_engine.FilterEligibleSuffixes(_selectedBase.ItemTypeEnum, true, pre));
                CmbSuffix.ItemsSource = sufList;
                CmbSuffix.SelectedItem = sufList.FirstOrDefault(s => prevSuf != null && s.Index == prevSuf.Index) ?? NoneAffix;
                ConfigureSuffixSliders(GetSelectedAffix(CmbSuffix));
            }
        }
        finally { _suppressEvents = false; }
        RebuildCustomItem();
    }

    private void CmbSuffix_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        _suppressEvents = true;
        try { ConfigureSuffixSliders(GetSelectedAffix(CmbSuffix)); }
        finally { _suppressEvents = false; }
        RebuildCustomItem();
    }

    private void CmbStaffSpell_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        var sp = CmbStaffSpell.SelectedItem as SpellData;
        _suppressEvents = true;
        try
        {
            if (sp != null && sp.Id > 0)
            {
                SldCharges.IsEnabled = true;
                SldCharges.Minimum = Math.Max(1, sp.StaffMin);
                SldCharges.Maximum = Math.Max(SldCharges.Minimum, sp.StaffMax);
                SldCharges.Value = sp.StaffMax;
                TxtCharges.Text = $"{(int)SldCharges.Value}";
            }
            else
            {
                SldCharges.IsEnabled = false;
                TxtCharges.Text = "-";
            }
        }
        finally { _suppressEvents = false; }
        RebuildCustomItem();
    }

    private void CustomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents) return;
        if (sender == SldPrefixVal1 && TxtPrefixVal1 != null) TxtPrefixVal1.Text = $"{(int)SldPrefixVal1.Value}";
        if (sender == SldPrefixVal2 && TxtPrefixVal2 != null) TxtPrefixVal2.Text = $"{(int)SldPrefixVal2.Value}%";
        if (sender == SldSuffixVal1 && TxtSuffixVal1 != null) TxtSuffixVal1.Text = $"{(int)SldSuffixVal1.Value}";
        if (sender == SldCharges && TxtCharges != null) TxtCharges.Text = $"{(int)SldCharges.Value}";
        if (sender == SldGoldAmount && TxtGoldAmount != null) TxtGoldAmount.Text = $"{(int)SldGoldAmount.Value}";
        RebuildCustomItem();
    }

    private void BtnMaxRoll_Click(object sender, RoutedEventArgs e)
    {
        _suppressEvents = true;
        try
        {
            if (SldPrefixVal1.IsEnabled) { SldPrefixVal1.Value = SldPrefixVal1.Maximum; TxtPrefixVal1.Text = $"{(int)SldPrefixVal1.Value}"; }
            if (GridPrefixVal2.Visibility == Visibility.Visible) { SldPrefixVal2.Value = SldPrefixVal2.Maximum; TxtPrefixVal2.Text = $"{(int)SldPrefixVal2.Value}%"; }
            if (SldSuffixVal1.IsEnabled) { SldSuffixVal1.Value = SldSuffixVal1.Maximum; TxtSuffixVal1.Text = $"{(int)SldSuffixVal1.Value}"; }
            if (SldCharges.IsEnabled) { SldCharges.Value = SldCharges.Maximum; TxtCharges.Text = $"{(int)SldCharges.Value}"; }
            if (PanelGoldAmount.Visibility == Visibility.Visible) { SldGoldAmount.Value = 5000; TxtGoldAmount.Text = "5000"; }
        }
        finally { _suppressEvents = false; }
        RebuildCustomItem();
    }

    private void BtnRandomRollValues_Click(object sender, RoutedEventArgs e)
    {
        _suppressEvents = true;
        try
        {
            if (SldPrefixVal1.IsEnabled) { SldPrefixVal1.Value = _sysRnd.Next((int)SldPrefixVal1.Minimum, (int)SldPrefixVal1.Maximum + 1); TxtPrefixVal1.Text = $"{(int)SldPrefixVal1.Value}"; }
            if (GridPrefixVal2.Visibility == Visibility.Visible) { SldPrefixVal2.Value = _sysRnd.Next((int)SldPrefixVal2.Minimum, (int)SldPrefixVal2.Maximum + 1); TxtPrefixVal2.Text = $"{(int)SldPrefixVal2.Value}%"; }
            if (SldSuffixVal1.IsEnabled) { SldSuffixVal1.Value = _sysRnd.Next((int)SldSuffixVal1.Minimum, (int)SldSuffixVal1.Maximum + 1); TxtSuffixVal1.Text = $"{(int)SldSuffixVal1.Value}"; }
            if (SldCharges.IsEnabled) { SldCharges.Value = _sysRnd.Next((int)SldCharges.Minimum, (int)SldCharges.Maximum + 1); TxtCharges.Text = $"{(int)SldCharges.Value}"; }
        }
        finally { _suppressEvents = false; }
        RebuildCustomItem();
    }

    private void BtnClearCustom_Click(object sender, RoutedEventArgs e)
    {
        _suppressEvents = true;
        try
        {
            CmbPrefix.SelectedIndex = 0;
            CmbSuffix.SelectedIndex = 0;
            CmbStaffSpell.SelectedIndex = 0;
            ConfigurePrefixSliders(null);
            ConfigureSuffixSliders(null);
            SldCharges.IsEnabled = false;
            TxtCharges.Text = "-";
        }
        finally { _suppressEvents = false; }
        RebuildCustomItem();
    }

    private void TxtUniqueSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents) return;
        RefreshUniqueList();
    }

    private void LstUniques_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LstUniques.SelectedItem is not UniqueItemData u) return;
        var item = _engine.BuildUniqueItem(u, ParseSeed());
        DisplayGeneratedItem(item);
    }

    // === Character Save (.sv / .hsv) Editor Events (Portable, Remember Last Path) ===
    private void RefreshSaveFolderDiscovery(string? selectFolder = null)
    {
        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            var folders = _settings.DiscoverSaveFolders();
            CmbSaveFolders.ItemsSource = folders;
            CmbSaveFolders.DisplayMemberPath = nameof(SaveFolderCandidate.DisplayText);
            if (folders.Count > 0)
            {
                int idx = 0;
                if (!string.IsNullOrWhiteSpace(selectFolder))
                {
                    int found = folders.FindIndex(f => string.Equals(f.Path, selectFolder, StringComparison.OrdinalIgnoreCase));
                    if (found >= 0) idx = found;
                }
                CmbSaveFolders.SelectedIndex = idx;
                PopulateQuickSaveFiles(folders[idx].Path);
            }
            else
            {
                CmbQuickSaveFiles.ItemsSource = null;
            }
        }
        finally
        {
            _suppressEvents = prev;
        }
    }

    private void PopulateQuickSaveFiles(string folder)
    {
        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            var files = DevilutionXBridge.FindSaveFiles(folder);
            var items = files.Select(f => new KeyValuePair<string, string>(Path.GetFileName(f), f)).ToList();
            CmbQuickSaveFiles.ItemsSource = items;
            CmbQuickSaveFiles.DisplayMemberPath = "Key";
            CmbQuickSaveFiles.SelectedIndex = -1;
        }
        finally
        {
            _suppressEvents = prev;
        }
    }

    private void CmbSaveFolders_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        if (CmbSaveFolders.SelectedItem is not SaveFolderCandidate cand) return;
        _settings.RememberSaveFolder(cand.Path);
        PopulateQuickSaveFiles(cand.Path);
        TxtSaveFileStatus.Text = $"세이브 폴더 선택됨: {cand.Path} (.sv/.hsv {cand.SaveCount}개)";
    }

    private void CmbQuickSaveFiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        if (CmbQuickSaveFiles.SelectedItem is KeyValuePair<string, string> kv && !string.IsNullOrWhiteSpace(kv.Value))
            LoadSaveFile(kv.Value);
    }

    private void BtnRescanSaveFolders_Click(object sender, RoutedEventArgs e)
    {
        RefreshSaveFolderDiscovery(_settings.LastSaveDirectory);
        TxtSaveFileStatus.Text = "세이브 폴더 목록을 다시 스캔했습니다.";
    }

    private void BtnPickSaveFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Diablo 1 / DevilutionX 세이브 폴더 선택",
            InitialDirectory = _settings.GetBestInitialSaveDirectory()
        };
        if (dlg.ShowDialog() != true) return;
        _settings.RememberSaveFolder(dlg.FolderName);
        RefreshSaveFolderDiscovery(dlg.FolderName);
        TxtSaveFileStatus.Text = $"폴더 기억됨: {dlg.FolderName} (오른쪽 드롭다운에서 .sv/.hsv 파일을 선택하세요)";
    }

    private void BtnOpenSaveFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Diablo 1 / DevilutionX Save File (.sv / .hsv)",
            Filter = "Diablo Save Files (*.sv;*.hsv)|*.sv;*.hsv|All Files (*.*)|*.*",
            InitialDirectory = _settings.GetBestInitialSaveDirectory()
        };
        if (dlg.ShowDialog() != true) return;
        LoadSaveFile(dlg.FileName);
    }

    private void LoadSaveFile(string filePath)
    {
        string? dir = Path.GetDirectoryName(filePath);
        _settings.RememberSaveFolder(dir, filePath);

        var (hero, msg) = SaveFileEditor.LoadSave(filePath, _db, _engine);
        TxtSaveFileStatus.Text = msg;
        TxtStatus.Text = msg;
        if (hero == null)
        {
            MessageBox.Show(msg, "세이브 로드 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _loadedSave = hero;
        _selectedSaveSlot = null;
        _selectedGridCell = null;
        SnapshotScaleAnchor(hero);
        RefreshSaveFolderDiscovery(dir);
        RefreshSaveHeroView();
    }

    private void SnapshotScaleAnchor(LoadedSaveHero h)
    {
        _anchorLevel = h.Level;
        _anchorClass = h.ClassId;
        _anchorVit = h.BaseVit;
        _anchorMag = h.BaseMag;
        _anchorStatPts = h.StatPts;
        _anchorHpRaw = h.HpBaseRaw;
        _anchorMaxHpRaw = h.MaxHpBaseRaw;
        _anchorManaRaw = h.ManaBaseRaw;
        _anchorMaxManaRaw = h.MaxManaBaseRaw;
    }

    private void RefreshSaveHeroView()
    {
        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            if (_loadedSave == null)
            {
                TxtSaveHeroHeader.Text = "세이브 파일을 열어주세요";
                TxtSaveInvCounter.Text = "0 / 40";
                RenderDiabloInventoryUi();
                return;
            }

            var h = _loadedSave;
            string gameNote = h.HasGameEntry ? " · game 있음(New Game 진입)" : "";
            TxtSaveHeroHeader.Text = $"{h.Name} — {h.DetectedOrigin}{gameNote}";
            TxtSaveInvCounter.Text = $"{h.NumInv} / 40";

            TxtSaveName.Text = h.Name;
            CmbSaveClass.SelectedIndex = Math.Clamp((int)h.ClassId, 0, 5);
            TxtSaveLv.Text = h.Level.ToString();
            TxtSaveStatPts.Text = h.StatPts.ToString();
            TxtSaveExp.Text = h.Experience.ToString();
            TxtSaveNextExp.Text = h.Level >= 50 ? "MAX" : DiabloHeroRules.GetNextLevelExp(h.Level).ToString("N0");
            TxtSaveGold.Text = h.Gold.ToString();

            TxtSaveStr.Text = h.BaseStr.ToString();
            TxtSaveMag.Text = h.BaseMag.ToString();
            TxtSaveDex.Text = h.BaseDex.ToString();
            TxtSaveVit.Text = h.BaseVit.ToString();

            TxtSaveHp.Text = h.HpDisplay.ToString();
            TxtSaveMaxHp.Text = h.MaxHpDisplay.ToString();
            TxtSaveMana.Text = h.ManaDisplay.ToString();
            TxtSaveMaxMana.Text = h.MaxManaDisplay.ToString();

            ChkWarpCatacombs.IsChecked = (h.TownWarps & 1) != 0;
            ChkWarpCaves.IsChecked = (h.TownWarps & 2) != 0;
            ChkWarpHell.IsChecked = (h.TownWarps & 4) != 0;
            CmbDiabloKillLevel.SelectedIndex = Math.Clamp((int)h.DiabloKillLevel, 0, 3);

            UpdateDerivedCombatLabels(h);
            RefreshSaveSpellCombo(h);
        }
        finally
        {
            _suppressEvents = prev;
        }

        RenderDiabloInventoryUi();
    }

    private void UpdateDerivedCombatLabels(LoadedSaveHero h)
    {
        var max = DiabloHeroRules.GetMaxStats(h.ClassId);
        TxtSaveStrMax.Text = $"/ {max.Str}";
        TxtSaveMagMax.Text = $"/ {max.Mag}";
        TxtSaveDexMax.Text = $"/ {max.Dex}";
        TxtSaveVitMax.Text = $"/ {max.Vit}";

        int dmgBonus = DiabloHeroRules.CalculateDamageMod(h.ClassId, h.Level, h.BaseStr, h.BaseDex);
        int baseAc = h.BaseDex / 5;
        int baseHit = DiabloHeroRules.CalculateBaseToHit(h.ClassId, h.BaseDex);
        TxtSaveDmgBonus.Text = $"Dmg +{dmgBonus}";
        TxtSaveToHitAc.Text = $"AC {baseAc} | Hit {baseHit}%";

        TxtSaveVitRate.Text = (h.ClassId is 0 or 5) ? "+2 HP/Vit" : "+1 HP/Vit";
        TxtSaveMagRate.Text = h.ClassId switch
        {
            2 => "+2 MP/Mag",
            4 => "+1.5 MP/Mag",
            5 => "No Mana",
            _ => "+1 MP/Mag"
        };
        TxtSaveNextExp.Text = h.Level >= 50 ? "MAX" : DiabloHeroRules.GetNextLevelExp(h.Level).ToString("N0");
    }

    private void RefreshSaveSpellCombo(LoadedSaveHero h)
    {
        int prevId = (CmbSaveSpell.SelectedItem as SaveSpellEntry)?.SpellId ?? 1;
        _saveSpells = new List<SaveSpellEntry>();
        for (int id = 1; id < 37; id++)
        {
            var sp = _db.Spells.FirstOrDefault(s => s.Id == id);
            string name = sp != null && !string.IsNullOrWhiteSpace(sp.Name) ? sp.Name : $"Spell #{id}";
            bool learned = (h.MemSpells & (1UL << (id - 1))) != 0;
            byte lv = h.SpellLevels[id];
            _saveSpells.Add(new SaveSpellEntry
            {
                SpellId = id,
                Name = $"{name} {(learned ? $"[Lv.{lv}]" : "")}".Trim(),
                Level = lv,
                Learned = learned
            });
        }
        CmbSaveSpell.ItemsSource = _saveSpells;
        CmbSaveSpell.DisplayMemberPath = nameof(SaveSpellEntry.DisplayLabel);
        var sel = _saveSpells.FirstOrDefault(s => s.SpellId == prevId) ?? _saveSpells[0];
        CmbSaveSpell.SelectedItem = sel;
        ChkSaveSpellLearned.IsChecked = sel.Learned;
        SldSaveSpellLv.Value = Math.Clamp((int)sel.Level, 0, 15);
        TxtSaveSpellLv.Text = sel.Level.ToString();
    }

    // === Proportional Auto-Scaling Logic (Exact Diablo 1 player.cpp formulas) ===
    private void ApplyProportionalScaling(LoadedSaveHero h, bool updateExpAndPts)
    {
        if (ChkSaveAutoScale.IsChecked != true)
        {
            UpdateDerivedCombatLabels(h);
            return;
        }

        if (updateExpAndPts)
        {
            int deltaLv = h.Level - _anchorLevel;
            h.Experience = DiabloHeroRules.GetExpForLevel(h.Level);
            h.StatPts = (byte)Math.Clamp(_anchorStatPts + deltaLv * 5, 0, 255);
        }

        int anchorFormulaHp = DiabloHeroRules.CalculateBaseHpRaw(_anchorClass, _anchorLevel, _anchorVit, h.IsSinglePlayer);
        int newFormulaHp = DiabloHeroRules.CalculateBaseHpRaw(h.ClassId, h.Level, h.BaseVit, h.IsSinglePlayer);
        int deltaHp = newFormulaHp - anchorFormulaHp;
        h.MaxHpBaseRaw = Math.Max(64, _anchorMaxHpRaw + deltaHp);
        h.HpBaseRaw = Math.Max(64, _anchorHpRaw + deltaHp);

        if (h.ClassId == 5)
        {
            h.ManaBaseRaw = 0;
            h.MaxManaBaseRaw = 0;
        }
        else
        {
            int anchorFormulaMp = DiabloHeroRules.CalculateBaseManaRaw(_anchorClass, _anchorLevel, _anchorMag, h.IsSinglePlayer);
            int newFormulaMp = DiabloHeroRules.CalculateBaseManaRaw(h.ClassId, h.Level, h.BaseMag, h.IsSinglePlayer);
            int deltaMp = newFormulaMp - anchorFormulaMp;
            h.MaxManaBaseRaw = Math.Max(0, _anchorMaxManaRaw + deltaMp);
            h.ManaBaseRaw = Math.Max(0, _anchorManaRaw + deltaMp);
        }

        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            TxtSaveStatPts.Text = h.StatPts.ToString();
            TxtSaveExp.Text = h.Experience.ToString();
            TxtSaveHp.Text = h.HpDisplay.ToString();
            TxtSaveMaxHp.Text = h.MaxHpDisplay.ToString();
            TxtSaveMana.Text = h.ManaDisplay.ToString();
            TxtSaveMaxMana.Text = h.MaxManaDisplay.ToString();
            UpdateDerivedCombatLabels(h);
        }
        finally
        {
            _suppressEvents = prev;
        }
    }

    private void TxtSaveLv_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        if (!int.TryParse(TxtSaveLv.Text.Trim(), out int lv)) return;
        lv = Math.Clamp(lv, 1, 50);
        _loadedSave.Level = (byte)lv;
        ApplyProportionalScaling(_loadedSave, updateExpAndPts: true);
    }

    private void BtnSaveLevelUp_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null || _loadedSave.Level >= 50) return;
        SnapshotScaleAnchor(_loadedSave);
        _loadedSave.Level++;
        ApplyProportionalScaling(_loadedSave, updateExpAndPts: true);
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = $"레벨업! Lv.{_loadedSave.Level} (HP {_loadedSave.MaxHpDisplay}, Mana {_loadedSave.MaxManaDisplay}, StatPts {_loadedSave.StatPts})";
    }

    private void BtnSaveLv50_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        SnapshotScaleAnchor(_loadedSave);
        _loadedSave.Level = 50;
        ApplyProportionalScaling(_loadedSave, updateExpAndPts: true);
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = $"Lv.50 적용 완료 (EXP {_loadedSave.Experience:N0}, HP {_loadedSave.MaxHpDisplay}, Mana {_loadedSave.MaxManaDisplay})";
    }

    private void CmbSaveClass_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        if (CmbSaveClass.SelectedItem is not ComboBoxItem item || !byte.TryParse(item.Tag?.ToString(), out byte cls)) return;
        _loadedSave.ClassId = cls;
        if (ChkSaveAutoScale.IsChecked == true)
        {
            int hpRaw = DiabloHeroRules.CalculateBaseHpRaw(cls, _loadedSave.Level, _loadedSave.BaseVit, _loadedSave.IsSinglePlayer);
            int mpRaw = DiabloHeroRules.CalculateBaseManaRaw(cls, _loadedSave.Level, _loadedSave.BaseMag, _loadedSave.IsSinglePlayer);
            _loadedSave.HpBaseRaw = hpRaw;
            _loadedSave.MaxHpBaseRaw = hpRaw;
            _loadedSave.ManaBaseRaw = mpRaw;
            _loadedSave.MaxManaBaseRaw = mpRaw;
            SnapshotScaleAnchor(_loadedSave);
            RefreshSaveHeroView();
        }
        else
        {
            UpdateDerivedCombatLabels(_loadedSave);
        }
    }

    private void SaveAttr_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        if (sender == TxtSaveStr && byte.TryParse(TxtSaveStr.Text.Trim(), out byte str))
        {
            _loadedSave.BaseStr = str;
            UpdateDerivedCombatLabels(_loadedSave);
        }
        else if (sender == TxtSaveDex && byte.TryParse(TxtSaveDex.Text.Trim(), out byte dex))
        {
            _loadedSave.BaseDex = dex;
            UpdateDerivedCombatLabels(_loadedSave);
        }
        else if (sender == TxtSaveVit && byte.TryParse(TxtSaveVit.Text.Trim(), out byte vit))
        {
            _loadedSave.BaseVit = vit;
            ApplyProportionalScaling(_loadedSave, updateExpAndPts: false);
        }
        else if (sender == TxtSaveMag && byte.TryParse(TxtSaveMag.Text.Trim(), out byte mag))
        {
            _loadedSave.BaseMag = mag;
            ApplyProportionalScaling(_loadedSave, updateExpAndPts: false);
        }
    }

    private void BtnSaveAddStat_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null || sender is not Button btn) return;
        string tag = btn.Tag?.ToString() ?? "";
        SnapshotScaleAnchor(_loadedSave);

        bool changed = false;
        switch (tag)
        {
            case "STR" when _loadedSave.BaseStr < 255: _loadedSave.BaseStr++; changed = true; break;
            case "MAG" when _loadedSave.BaseMag < 255: _loadedSave.BaseMag++; changed = true; break;
            case "DEX" when _loadedSave.BaseDex < 255: _loadedSave.BaseDex++; changed = true; break;
            case "VIT" when _loadedSave.BaseVit < 255: _loadedSave.BaseVit++; changed = true; break;
        }
        if (!changed) return;

        if (_loadedSave.StatPts > 0 && ChkSaveAutoScale.IsChecked == true)
            _loadedSave.StatPts--;

        ApplyProportionalScaling(_loadedSave, updateExpAndPts: false);
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
    }

    private void BtnSaveMaxStats_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        SnapshotScaleAnchor(_loadedSave);
        var max = DiabloHeroRules.GetMaxStats(_loadedSave.ClassId);
        _loadedSave.BaseStr = max.Str;
        _loadedSave.BaseMag = max.Mag;
        _loadedSave.BaseDex = max.Dex;
        _loadedSave.BaseVit = max.Vit;
        ApplyProportionalScaling(_loadedSave, updateExpAndPts: false);
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = $"{_loadedSave.ClassName} 직업 최대 스탯 ({max.Str}/{max.Mag}/{max.Dex}/{max.Vit}) 적용 완료.";
    }

    private void BtnSaveAll255_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        SnapshotScaleAnchor(_loadedSave);
        _loadedSave.BaseStr = 255;
        _loadedSave.BaseMag = 255;
        _loadedSave.BaseDex = 255;
        _loadedSave.BaseVit = 255;
        ApplyProportionalScaling(_loadedSave, updateExpAndPts: false);
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = "모든 기본 스탯 255 적용 완료.";
    }

    private void BtnSaveRecalcHpMana_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        int hpRaw = DiabloHeroRules.CalculateBaseHpRaw(_loadedSave.ClassId, _loadedSave.Level, _loadedSave.BaseVit, _loadedSave.IsSinglePlayer);
        int mpRaw = DiabloHeroRules.CalculateBaseManaRaw(_loadedSave.ClassId, _loadedSave.Level, _loadedSave.BaseMag, _loadedSave.IsSinglePlayer);
        _loadedSave.HpBaseRaw = hpRaw;
        _loadedSave.MaxHpBaseRaw = hpRaw;
        _loadedSave.ManaBaseRaw = mpRaw;
        _loadedSave.MaxManaBaseRaw = mpRaw;
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = $"원본 공식 재계산 완료: Life {_loadedSave.MaxHpDisplay} / Mana {_loadedSave.MaxManaDisplay}";
    }

    private void BtnSaveFullHpMana_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        _loadedSave.HpBaseRaw = _loadedSave.MaxHpBaseRaw;
        _loadedSave.ManaBaseRaw = _loadedSave.MaxManaBaseRaw;
        SnapshotScaleAnchor(_loadedSave);
        RefreshSaveHeroView();
    }

    private void SaveStatField_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        if (sender == TxtSaveName) _loadedSave.Name = TxtSaveName.Text.Trim();
        else if (sender == TxtSaveStatPts && byte.TryParse(TxtSaveStatPts.Text.Trim(), out byte pts))
        {
            _loadedSave.StatPts = pts;
            _anchorStatPts = pts;
            _anchorLevel = _loadedSave.Level;
        }
        else if (sender == TxtSaveExp && uint.TryParse(TxtSaveExp.Text.Trim(), out uint exp)) _loadedSave.Experience = exp;
        else if (sender == TxtSaveGold && int.TryParse(TxtSaveGold.Text.Trim(), out int gold)) _loadedSave.Gold = Math.Max(0, gold);
        else if (sender == TxtSaveHp && int.TryParse(TxtSaveHp.Text.Trim(), out int hp))
        {
            _loadedSave.HpBaseRaw = Math.Max(64, hp << 6);
            _anchorHpRaw = _loadedSave.HpBaseRaw;
        }
        else if (sender == TxtSaveMaxHp && int.TryParse(TxtSaveMaxHp.Text.Trim(), out int mhp))
        {
            _loadedSave.MaxHpBaseRaw = Math.Max(64, mhp << 6);
            _anchorMaxHpRaw = _loadedSave.MaxHpBaseRaw;
        }
        else if (sender == TxtSaveMana && int.TryParse(TxtSaveMana.Text.Trim(), out int mp))
        {
            _loadedSave.ManaBaseRaw = Math.Max(0, mp << 6);
            _anchorManaRaw = _loadedSave.ManaBaseRaw;
        }
        else if (sender == TxtSaveMaxMana && int.TryParse(TxtSaveMaxMana.Text.Trim(), out int mmp))
        {
            _loadedSave.MaxManaBaseRaw = Math.Max(0, mmp << 6);
            _anchorMaxManaRaw = _loadedSave.MaxManaBaseRaw;
        }
    }

    private void SaveProgression_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        byte warps = 0;
        if (ChkWarpCatacombs.IsChecked == true) warps |= 1;
        if (ChkWarpCaves.IsChecked == true) warps |= 2;
        if (ChkWarpHell.IsChecked == true) warps |= 4;
        _loadedSave.TownWarps = warps;

        if (CmbDiabloKillLevel.SelectedItem is ComboBoxItem ci && uint.TryParse(ci.Tag?.ToString(), out uint killLv))
            _loadedSave.DiabloKillLevel = killLv;
    }

    private void CmbSaveSpell_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        if (CmbSaveSpell.SelectedItem is not SaveSpellEntry sp) return;
        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            ChkSaveSpellLearned.IsChecked = sp.Learned;
            SldSaveSpellLv.Value = Math.Clamp((int)sp.Level, 0, 15);
            TxtSaveSpellLv.Text = sp.Level.ToString();
        }
        finally { _suppressEvents = prev; }
    }

    private void SaveSpellEditor_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents || _loadedSave == null) return;
        if (CmbSaveSpell.SelectedItem is not SaveSpellEntry sp) return;
        bool learned = ChkSaveSpellLearned.IsChecked == true;
        ulong bit = 1UL << (sp.SpellId - 1);
        if (learned)
        {
            _loadedSave.MemSpells |= bit;
            if (_loadedSave.SpellLevels[sp.SpellId] == 0) _loadedSave.SpellLevels[sp.SpellId] = 1;
        }
        else
        {
            _loadedSave.MemSpells &= ~bit;
            _loadedSave.SpellLevels[sp.SpellId] = 0;
        }
        bool prev = _suppressEvents;
        _suppressEvents = true;
        try { RefreshSaveSpellCombo(_loadedSave); }
        finally { _suppressEvents = prev; }
    }

    private void SldSaveSpellLv_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtSaveSpellLv != null) TxtSaveSpellLv.Text = ((int)SldSaveSpellLv.Value).ToString();
        if (_suppressEvents || _loadedSave == null) return;
        if (CmbSaveSpell.SelectedItem is not SaveSpellEntry sp) return;

        byte lv = (byte)Math.Clamp((int)SldSaveSpellLv.Value, 0, 15);
        _loadedSave.SpellLevels[sp.SpellId] = lv;
        ulong bit = 1UL << (sp.SpellId - 1);
        if (lv > 0) _loadedSave.MemSpells |= bit;
        else _loadedSave.MemSpells &= ~bit;

        bool prev = _suppressEvents;
        _suppressEvents = true;
        try { RefreshSaveSpellCombo(_loadedSave); }
        finally { _suppressEvents = prev; }
    }

    private void BtnSaveMasterAllSpells_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        for (int id = 1; id < 37; id++)
        {
            var sp = _db.Spells.FirstOrDefault(s => s.Id == id);
            if (sp != null && (sp.BookLvl > 0 || sp.StaffLvl > 0))
            {
                _loadedSave.SpellLevels[id] = 15;
                _loadedSave.MemSpells |= 1UL << (id - 1);
            }
        }
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = "모든 학습 가능 마법을 Lv.15로 마스터했습니다.";
    }

    private void BtnSaveResetSpells_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null) return;
        Array.Clear(_loadedSave.SpellLevels, 0, 37);
        _loadedSave.MemSpells = 0;
        RefreshSaveHeroView();
        TxtSaveFileStatus.Text = "모든 마법을 초기화했습니다.";
    }

    // === Diablo 1 In-Game Visual Inventory Renderer (Paperdoll + 10x4 Grid + 8-Slot Belt) ===
    private static (Brush bg, Brush border, Brush text) GetSlotColors(SaveHeroSlot? slot, bool isSelected)
    {
        if (slot == null || slot.IsEmpty)
        {
            return (
                new SolidColorBrush(Color.FromRgb(0x17, 0x13, 0x10)),
                isSelected ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x6A)) : new SolidColorBrush(Color.FromRgb(0x4A, 0x3A, 0x26)),
                new SolidColorBrush(Color.FromRgb(0x6D, 0x60, 0x4E))
            );
        }

        Brush bg, border, text;
        if (slot.Quality == ItemQuality.Unique)
        {
            bg = new SolidColorBrush(Color.FromRgb(0x33, 0x27, 0x13));
            border = new SolidColorBrush(Color.FromRgb(0xE5, 0xC1, 0x68));
            text = new SolidColorBrush(Color.FromRgb(0xF5, 0xD8, 0x84));
        }
        else if (slot.Quality == ItemQuality.Magic)
        {
            bg = new SolidColorBrush(Color.FromRgb(0x16, 0x24, 0x3D));
            border = new SolidColorBrush(Color.FromRgb(0x6F, 0xA8, 0xFF));
            text = new SolidColorBrush(Color.FromRgb(0x9C, 0xC6, 0xFF));
        }
        else if (slot.ShortName.EndsWith("g", StringComparison.Ordinal) && slot.ResolvedName.EndsWith("Gold", StringComparison.Ordinal))
        {
            bg = new SolidColorBrush(Color.FromRgb(0x30, 0x26, 0x10));
            border = new SolidColorBrush(Color.FromRgb(0xD4, 0xA8, 0x43));
            text = new SolidColorBrush(Color.FromRgb(0xFF, 0xDE, 0x7A));
        }
        else
        {
            bg = new SolidColorBrush(Color.FromRgb(0x28, 0x21, 0x1A));
            border = new SolidColorBrush(Color.FromRgb(0x9C, 0x8A, 0x72));
            text = new SolidColorBrush(Color.FromRgb(0xF0, 0xE8, 0xDA));
        }

        if (isSelected)
            border = new SolidColorBrush(Color.FromRgb(0xFF, 0xE5, 0x7F));
        return (bg, border, text);
    }

    private static string BuildSlotTooltip(SaveHeroSlot slot)
    {
        if (slot.IsEmpty) return $"[{slot.SlotLabel}] 비어 있음 (클릭 후 교체 가능)";
        var sb = new StringBuilder();
        sb.AppendLine(slot.ResolvedName);
        sb.AppendLine($"Slot: {slot.SlotLabel} | Quality: {slot.Quality} | Size: {slot.GridWidth}×{slot.GridHeight}");
        sb.AppendLine($"ID={slot.Idx} | Seed=0x{slot.Seed:X8} | CreateInfo=0x{slot.CreateInfo:X4}");
        if (slot.MaxDur > 0) sb.AppendLine($"Durability: {slot.Dur}/{slot.MaxDur}");
        if (slot.MaxCharges > 0) sb.AppendLine($"Charges: {slot.Charges}/{slot.MaxCharges}");
        sb.Append($"Value: {slot.Value:N0}");
        return sb.ToString();
    }

    private void RenderDiabloInventoryUi()
    {
        if (CanvasPaperdoll == null || CanvasInvGrid == null || GridBeltSlots == null) return;

        // 1. Paperdoll (7 authentic Diablo 1 slots)
        CanvasPaperdoll.Children.Clear();

        // Subtle connecting lines resembling Diablo 1 paperdoll frame
        void DrawLine(double x1, double y1, double x2, double y2)
        {
            var ln = new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = new SolidColorBrush(Color.FromRgb(0x3B, 0x2E, 0x1D)),
                StrokeThickness = 1.5
            };
            CanvasPaperdoll.Children.Add(ln);
        }
        DrawLine(160, 66, 160, 72);   // Head -> Chest
        DrawLine(88, 116, 124, 116);  // Hand-L -> Chest
        DrawLine(196, 116, 232, 116); // Chest -> Hand-R
        DrawLine(192, 45, 204, 45);   // Head/Neck -> Amulet
        DrawLine(68, 160, 68, 166);   // Hand-L -> Ring-L
        DrawLine(252, 160, 252, 166); // Hand-R -> Ring-R

        var paperdollLayout = new (int equipIdx, string tag, double left, double top, double w, double h)[]
        {
            (0, "HEAD",   128,   4, 64, 62),
            (3, "AMULET", 204,  26, 48, 38),
            (4, "HAND-L",  16,  72, 72, 88),
            (6, "CHEST",  124,  72, 72, 88),
            (5, "HAND-R", 232,  72, 72, 88),
            (1, "RING-L",  44, 166, 48, 36),
            (2, "RING-R", 228, 166, 48, 36)
        };

        foreach (var (equipIdx, tag, left, top, w, h) in paperdollLayout)
        {
            SaveHeroSlot? slot = _loadedSave != null && equipIdx < _loadedSave.Equipped.Count
                ? _loadedSave.Equipped[equipIdx]
                : new SaveHeroSlot { Area = "Equip", Index = equipIdx, SlotLabel = tag, IsEmpty = true };
            bool isSel = _selectedSaveSlot != null && _selectedSaveSlot.Area == "Equip" && _selectedSaveSlot.Index == equipIdx;
            var (bg, border, fg) = GetSlotColors(slot, isSel);

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2) };
            stack.Children.Add(new TextBlock
            {
                Text = tag,
                FontSize = 8.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x85, 0x62)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = slot.IsEmpty ? "—" : slot.ShortName,
                FontSize = w >= 64 ? 10.5 : 9,
                FontWeight = slot.IsEmpty ? FontWeights.Normal : FontWeights.SemiBold,
                Foreground = fg,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = h - 18
            });

            var box = new Border
            {
                Width = w,
                Height = h,
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(isSel ? 2 : 1),
                CornerRadius = new CornerRadius(3),
                Cursor = Cursors.Hand,
                ToolTip = BuildSlotTooltip(slot),
                Child = stack
            };
            box.MouseLeftButtonDown += (_, _) => SelectSaveSlot(slot);
            Canvas.SetLeft(box, left);
            Canvas.SetTop(box, top);
            CanvasPaperdoll.Children.Add(box);
        }

        // 2. 10x4 Visual Inventory Grid (32x32 px per cell)
        const double cell = 32.0;
        CanvasInvGrid.Children.Clear();

        for (int gy = 0; gy < 4; gy++)
        {
            for (int gx = 0; gx < 10; gx++)
            {
                int cx = gx, cy = gy;
                bool isTargetCell = _selectedGridCell.HasValue && _selectedGridCell.Value.x == cx && _selectedGridCell.Value.y == cy;
                var cellBorder = new Border
                {
                    Width = cell,
                    Height = cell,
                    Background = isTargetCell
                        ? new SolidColorBrush(Color.FromRgb(0x28, 0x45, 0x22))
                        : new SolidColorBrush(Color.FromRgb(0x16, 0x12, 0x0E)),
                    BorderBrush = isTargetCell
                        ? new SolidColorBrush(Color.FromRgb(0x8B, 0xE8, 0x72))
                        : new SolidColorBrush(Color.FromRgb(0x36, 0x2B, 0x1E)),
                    BorderThickness = new Thickness(isTargetCell ? 1.5 : 0.7),
                    Cursor = Cursors.Hand,
                    ToolTip = $"빈 칸 ({cx}, {cy}) — 클릭: 배치 위치 지정 / 더블클릭: 즉시 배치"
                };
                cellBorder.MouseLeftButtonDown += (_, ev) =>
                {
                    _selectedSaveSlot = null;
                    _selectedGridCell = (cx, cy);
                    TxtSelectedSaveSlot.Text = $"선택된 빈 위치: ({cx}, {cy}) — [➕ 빈 칸/선택 위치에 부여]를 누르거나 더블클릭하면 현재 아이템이 여기에 배치됩니다.";
                    RenderDiabloInventoryUi();
                    if (ev.ClickCount == 2 && _loadedSave != null && _currentItem != null)
                        BtnSaveGrantItem_Click(this, new RoutedEventArgs());
                };
                Canvas.SetLeft(cellBorder, gx * cell);
                Canvas.SetTop(cellBorder, gy * cell);
                CanvasInvGrid.Children.Add(cellBorder);
            }
        }

        if (_loadedSave != null)
        {
            foreach (var item in _loadedSave.Inventory)
            {
                if (item.IsEmpty || item.GridX < 0 || item.GridY < 0) continue;
                bool isSel = _selectedSaveSlot != null && _selectedSaveSlot.Area == "Inv" && _selectedSaveSlot.Index == item.Index;
                var (bg, border, fg) = GetSlotColors(item, isSel);

                double tileW = Math.Max(1, item.GridWidth) * cell - 2;
                double tileH = Math.Max(1, item.GridHeight) * cell - 2;

                var tileText = new TextBlock
                {
                    Text = item.ShortName,
                    FontSize = item.GridWidth >= 2 ? 10 : 8.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = fg,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(2)
                };

                var tile = new Border
                {
                    Width = tileW,
                    Height = tileH,
                    Background = bg,
                    BorderBrush = border,
                    BorderThickness = new Thickness(isSel ? 2 : 1.2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = Cursors.Hand,
                    ToolTip = BuildSlotTooltip(item),
                    Child = tileText
                };
                tile.MouseLeftButtonDown += (_, _) => SelectSaveSlot(item);
                Canvas.SetLeft(tile, item.GridX * cell + 1);
                Canvas.SetTop(tile, item.GridY * cell + 1);
                CanvasInvGrid.Children.Add(tile);
            }
        }

        // 3. 8-Slot Belt Bar (SpdList[0..7])
        GridBeltSlots.Children.Clear();
        for (int i = 0; i < 8; i++)
        {
            int idx = i;
            SaveHeroSlot slot = _loadedSave != null && idx < _loadedSave.Belt.Count
                ? _loadedSave.Belt[idx]
                : new SaveHeroSlot { Area = "Belt", Index = idx, SlotLabel = $"Belt #{idx + 1}", IsEmpty = true };
            bool isSel = _selectedSaveSlot != null && _selectedSaveSlot.Area == "Belt" && _selectedSaveSlot.Index == idx;
            var (bg, border, fg) = GetSlotColors(slot, isSel);

            var beltGrid = new Grid();
            beltGrid.Children.Add(new TextBlock
            {
                Text = (idx + 1).ToString(),
                FontSize = 8,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0x7A, 0x5E)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2, 0, 0, 0)
            });
            beltGrid.Children.Add(new TextBlock
            {
                Text = slot.IsEmpty ? "" : (slot.ShortName.Length > 6 ? slot.ShortName[..6] : slot.ShortName),
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(1, 0, 1, 2)
            });

            var beltBox = new Border
            {
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(isSel ? 2 : 1),
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = BuildSlotTooltip(slot),
                Child = beltGrid
            };
            beltBox.MouseLeftButtonDown += (_, _) => SelectSaveSlot(slot);
            GridBeltSlots.Children.Add(beltBox);
        }
    }

    private void SelectSaveSlot(SaveHeroSlot slot)
    {
        _selectedSaveSlot = slot;
        _selectedGridCell = null;
        TxtSelectedSaveSlot.Text = slot.IsEmpty
            ? $"[{slot.SlotLabel}] 비어 있음 — [🔁 선택 슬롯 교체]로 현재 아이템을 넣을 수 있습니다."
            : $"[{slot.SlotLabel}] {slot.ResolvedName} ({slot.Quality}, {slot.GridWidth}×{slot.GridHeight}, ID={slot.Idx}, Val={slot.Value:N0})";
        RenderDiabloInventoryUi();
    }

    private void BtnSaveGrantItem_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null || _currentItem == null)
        {
            MessageBox.Show("먼저 세이브 파일(.sv/.hsv)을 열고 부여할 아이템을 생성하세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        int? prefX = _selectedGridCell?.x;
        int? prefY = _selectedGridCell?.y;
        var (ok, msg) = SaveFileEditor.GrantItemToInventoryAt(_loadedSave, _currentItem, _db, _engine, prefX, prefY);
        TxtSaveFileStatus.Text = msg;
        TxtStatus.Text = msg;
        if (ok)
        {
            _selectedGridCell = null;
            RefreshSaveHeroView();
        }
        else MessageBox.Show(msg, "세이브 주입", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void BtnSaveReplaceSlot_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null || _currentItem == null)
        {
            MessageBox.Show("먼저 세이브 파일을 열고 부여할 아이템을 생성하세요.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (_selectedSaveSlot == null)
        {
            MessageBox.Show("교체할 장착/인벤토리/벨트 슬롯을 클릭해 선택하세요.", "슬롯 선택", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var (ok, msg) = SaveFileEditor.ReplaceSlot(_loadedSave, _selectedSaveSlot.Area, _selectedSaveSlot.Index, _currentItem, _db, _engine);
        TxtSaveFileStatus.Text = msg;
        TxtStatus.Text = msg;
        if (ok)
        {
            _selectedSaveSlot = null;
            RefreshSaveHeroView();
        }
        else MessageBox.Show(msg, "슬롯 교체", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void BtnSaveDeleteSlot_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null || _selectedSaveSlot == null || _selectedSaveSlot.IsEmpty)
        {
            MessageBox.Show("삭제할 아이템 슬롯을 먼저 클릭해 선택하세요.", "슬롯 선택", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var (ok, msg) = SaveFileEditor.DeleteSlot(_loadedSave, _selectedSaveSlot.Area, _selectedSaveSlot.Index, _db, _engine);
        TxtSaveFileStatus.Text = msg;
        TxtStatus.Text = msg;
        if (ok)
        {
            _selectedSaveSlot = null;
            TxtSelectedSaveSlot.Text = msg;
            RefreshSaveHeroView();
        }
    }

    private void BtnSaveWriteDisk_Click(object sender, RoutedEventArgs e)
    {
        if (_loadedSave == null)
        {
            MessageBox.Show("열려 있는 세이브 파일이 없습니다.", "알림", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!string.IsNullOrWhiteSpace(TxtSaveName.Text)) _loadedSave.Name = TxtSaveName.Text.Trim();
        if (byte.TryParse(TxtSaveLv.Text.Trim(), out byte lv)) _loadedSave.Level = Math.Clamp(lv, (byte)1, (byte)50);
        if (byte.TryParse(TxtSaveStatPts.Text.Trim(), out byte pts)) _loadedSave.StatPts = pts;
        if (uint.TryParse(TxtSaveExp.Text.Trim(), out uint exp)) _loadedSave.Experience = exp;
        if (byte.TryParse(TxtSaveStr.Text.Trim(), out byte str)) _loadedSave.BaseStr = str;
        if (byte.TryParse(TxtSaveMag.Text.Trim(), out byte mag)) _loadedSave.BaseMag = mag;
        if (byte.TryParse(TxtSaveDex.Text.Trim(), out byte dex)) _loadedSave.BaseDex = dex;
        if (byte.TryParse(TxtSaveVit.Text.Trim(), out byte vit)) _loadedSave.BaseVit = vit;
        if (int.TryParse(TxtSaveGold.Text.Trim(), out int gold)) _loadedSave.Gold = Math.Max(0, gold);
        if (int.TryParse(TxtSaveHp.Text.Trim(), out int hp)) _loadedSave.HpBaseRaw = Math.Max(64, hp << 6);
        if (int.TryParse(TxtSaveMaxHp.Text.Trim(), out int mhp)) _loadedSave.MaxHpBaseRaw = Math.Max(64, mhp << 6);
        if (int.TryParse(TxtSaveMana.Text.Trim(), out int mp)) _loadedSave.ManaBaseRaw = Math.Max(0, mp << 6);
        if (int.TryParse(TxtSaveMaxMana.Text.Trim(), out int mmp)) _loadedSave.MaxManaBaseRaw = Math.Max(0, mmp << 6);

        var (ok, msg) = SaveFileEditor.WriteSaveToDisk(_loadedSave);
        TxtSaveFileStatus.Text = msg;
        TxtStatus.Text = msg;
        if (ok)
        {
            SnapshotScaleAnchor(_loadedSave);
            RefreshSaveHeroView();
            MessageBox.Show(msg, "세이브 저장 완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            MessageBox.Show(msg, "세이브 저장 실패", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // === Original Diablo.exe Real-Time Memory Trainer Events ===
    private void BtnAttachDiablo_Click(object sender, RoutedEventArgs e)
    {
        string tag = (CmbDiabloProfile.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "AUTO";
        DiabloVersionProfile? manual = tag switch
        {
            "100" => DiabloMemoryTrainer.Profile100,
            "108" => DiabloMemoryTrainer.Profile108,
            _ => null
        };
        var (ok, msg) = _memTrainer.Attach(manual);
        TxtDiabloConnStatus.Text = msg;
        TxtStatus.Text = msg;
        if (ok) RefreshLiveDiabloView();
    }

    private void BtnRefreshDiablo_Click(object sender, RoutedEventArgs e) => RefreshLiveDiabloView();

    private void BtnDetachDiablo_Click(object sender, RoutedEventArgs e)
    {
        _memTrainer.Detach();
        TxtDiabloConnStatus.Text = "Disconnected.";
        TxtLivePlayerInfo.Text = "Player: (Disconnected)";
        LstLiveSlots.ItemsSource = null;
    }

    private void RefreshLiveDiabloView()
    {
        var snap = _memTrainer.ReadPlayerSnapshot();
        if (snap == null)
        {
            TxtLivePlayerInfo.Text = "Player: (Not available)";
            LstLiveSlots.ItemsSource = null;
            return;
        }

        TxtLivePlayerInfo.Text =
            $"[{snap.Name}] Lv.{snap.Level} {snap.ClassName} | HP {snap.Hp}/{snap.MaxHp} | MP {snap.Mana}/{snap.MaxMana} | Gold {snap.Gold:N0} | Inv {snap.NumInv}/40";
        TxtGoldInput.Text = snap.Gold.ToString();

        var allSlots = new List<LiveInventorySlot>();
        if (snap.HoldItem != null) allSlots.Add(snap.HoldItem);
        allSlots.AddRange(snap.Equipped);
        allSlots.AddRange(snap.Inventory);
        LstLiveSlots.ItemsSource = allSlots;
    }

    private void BtnRestoreHpMana_Click(object sender, RoutedEventArgs e)
    {
        var (ok, msg) = _memTrainer.RestoreHpMana();
        TxtStatus.Text = msg;
        if (ok) RefreshLiveDiabloView();
    }

    private void BtnSetGold_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtGoldInput.Text.Trim(), out int gold)) return;
        var (ok, msg) = _memTrainer.SetGold(gold);
        TxtStatus.Text = msg;
        if (ok) RefreshLiveDiabloView();
    }

    private void BtnInjectAddInv_Click(object sender, RoutedEventArgs e)
    {
        if (_currentItem == null) return;
        var (ok, msg) = _memTrainer.AddItemToFreeInventorySlot(_currentItem);
        TxtStatus.Text = msg;
        if (ok) RefreshLiveDiabloView();
        else MessageBox.Show(msg, "Diablo.exe Inject", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnInjectReplaceSlot_Click(object sender, RoutedEventArgs e)
    {
        if (_currentItem == null) return;
        if (LstLiveSlots.SelectedItem is not LiveInventorySlot slot)
        {
            MessageBox.Show("Select a target slot first.", "Slot Required", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var (ok, msg) = _memTrainer.WriteItemToSlot(slot.Area, slot.Index, _currentItem);
        TxtStatus.Text = msg;
        if (ok) RefreshLiveDiabloView();
        else MessageBox.Show(msg, "Replace Slot", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void BtnInjectHold_Click(object sender, RoutedEventArgs e)
    {
        if (_currentItem == null) return;
        var (ok, msg) = _memTrainer.WriteItemToSlot("Hold", 0, _currentItem);
        TxtStatus.Text = msg;
        if (ok) RefreshLiveDiabloView();
        else MessageBox.Show(msg, "HoldItem", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // === DevilutionX Integration Events ===
    private void RefreshDevilutionXStatus()
    {
        var proc = DevilutionXBridge.FindDevilutionXProcess();
        string dataDir = DevilutionXBridge.GetDefaultDataFolder();
        var saves = DevilutionXBridge.FindSaveFiles(dataDir);

        TxtDevXStatus.Text = proc != null
            ? $"Running: {proc.ProcessName}.exe (PID={proc.Id}) | Data: {dataDir}"
            : $"devilutionx.exe not running | Data: {dataDir}";

        TxtDevXSaves.Text = saves.Count > 0
            ? $"Saves ({saves.Count}): {string.Join(", ", saves.Select(Path.GetFileName))}"
            : "No .sv / .hsv save files found in default AppData folder.";
    }

    private void BtnRefreshDevX_Click(object sender, RoutedEventArgs e) => RefreshDevilutionXStatus();

    private async void BtnFindLegitSeed_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedBase == null) return;

        var pre = GetSelectedAffix(CmbPrefix);
        var suf = GetSelectedAffix(CmbSuffix);
        int ilvl = (int)SldItemLevel.Value;
        bool onlyGood = ChkOnlyGood.IsChecked == true;

        BtnRunSeedSearch.IsEnabled = false;
        TxtSeedSearchStatus.Text = "Searching... (up to 250,000 tries)";
        TxtStatus.Text = "Searching legit seed...";

        var res = await _devxBridge.FindLegitSeedAsync(_selectedBase, pre, suf, ilvl, onlyGood);
        BtnRunSeedSearch.IsEnabled = true;
        TxtSeedSearchStatus.Text = res.Message;
        TxtStatus.Text = res.Message;

        if (res.Found && res.MatchedItem != null)
        {
            TxtSeed.Text = res.MatchedItem.Seed.ToString();
            DisplayGeneratedItem(res.MatchedItem);
        }
    }

    private void BtnCopyDevXDebug_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(TxtDevXDebugCmds.Text ?? "");
        TxtStatus.Text = "Copied DevilutionX debug commands & 19B ItemPack.";
    }

    private void BtnCopyDevXLua_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(TxtDevXLua.Text ?? "");
        TxtStatus.Text = "Copied DevilutionX Lua mod code.";
    }

    private void BtnExportDevXModAppData_Click(object sender, RoutedEventArgs e) => ExportDevXMod(DevilutionXBridge.GetDefaultDataFolder());

    private void BtnExportDevXModCustom_Click(object sender, RoutedEventArgs e)
    {
        string initDir = !string.IsNullOrWhiteSpace(_settings.LastLuaExportDirectory) && Directory.Exists(_settings.LastLuaExportDirectory)
            ? _settings.LastLuaExportDirectory
            : DevilutionXBridge.GetDefaultDataFolder();

        var dlg = new OpenFolderDialog
        {
            Title = "DevilutionX Lua 모드 내보낼 상위 폴더 선택 (내부에 mods\\diablo1_trainer 생성)",
            InitialDirectory = Directory.Exists(initDir) ? initDir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog() != true) return;
        _settings.RememberLuaExportFolder(dlg.FolderName);
        ExportDevXMod(dlg.FolderName);
    }

    private void ExportDevXMod(string targetRoot)
    {
        if (_currentItem == null) return;
        var (ok, res) = DevilutionXBridge.ExportLuaModFolder(_currentItem, targetRoot);
        if (ok)
        {
            TxtStatus.Text = $"Exported DevilutionX Lua mod: {res}";
            MessageBox.Show($"Exported DevilutionX Lua mod:\n{res}", "DevilutionX Mod Export", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            MessageBox.Show($"Export failed: {res}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // === Clipboard Export Buttons ===
    private void BtnCopyJson_Click(object sender, RoutedEventArgs e)
    {
        if (_currentItem == null) return;
        Clipboard.SetText(JsonSerializer.Serialize(_currentItem, new JsonSerializerOptions { WriteIndented = true }));
        TxtStatus.Text = "Copied item JSON.";
    }

    private void BtnCopyItemPack_Click(object sender, RoutedEventArgs e)
    {
        if (_currentItem == null) return;
        Clipboard.SetText(Convert.ToHexString(DevilutionXBridge.ToItemPackBytes(_currentItem)));
        TxtStatus.Text = "Copied 19-byte ItemPack Hex.";
    }

    private void BtnCopyHex_Click(object sender, RoutedEventArgs e)
    {
        if (_currentItem == null) return;
        byte[] bytes = _currentItem.ToNativeItemStructBytes();
        Clipboard.SetText(Convert.ToHexString(bytes));
        TxtStatus.Text = $"Copied 368-byte ItemStruct Hex ({bytes.Length} bytes).";
    }
}
