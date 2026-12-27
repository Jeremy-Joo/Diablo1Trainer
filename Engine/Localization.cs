namespace Diablo1Trainer.Engine;

public sealed record LanguageOption(string Code, string DisplayName);

public static class Localization
{
    public static readonly List<LanguageOption> SupportedLanguages = new()
    {
        new("ko", "한국어 (Korean)"),
        new("en", "English"),
        new("ja", "日本語 (Japanese)"),
        new("zh_CN", "简体中文 (Chinese Simplified)"),
        new("zh_TW", "繁體中文 (Chinese Traditional)"),
        new("es", "Español (Spanish)"),
        new("ru", "Русский (Russian)"),
        new("de", "Deutsch (German)"),
        new("fr", "Français (French)")
    };

    public static string CurrentLanguage { get; set; } = "ko";

    public static string GetName(string enName, Dictionary<string, string>? names)
    {
        if (CurrentLanguage == "en" || names == null)
            return enName;
        if (names.TryGetValue(CurrentLanguage, out string? v) && !string.IsNullOrWhiteSpace(v))
            return v;
        return enName;
    }

    public static string T(string key)
    {
        if (UiStrings.TryGetValue(key, out var map))
        {
            if (map.TryGetValue(CurrentLanguage, out string? val)) return val;
            if (map.TryGetValue("en", out string? en)) return en;
        }
        return key;
    }

    private static readonly Dictionary<string, Dictionary<string, string>> UiStrings = new()
    {
        ["app_title"] = new()
        {
            ["ko"] = "DIABLO I & DEVILUTIONX — 통합 트레이너 & 아이템 옵션 생성기",
            ["en"] = "DIABLO I & DEVILUTIONX — Trainer & Item Option Generator",
            ["ja"] = "DIABLO I & DEVILUTIONX — トレーナー＆アイテム生成ツール",
            ["zh_CN"] = "DIABLO I & DEVILUTIONX — 修改器与装备词缀生成器",
            ["zh_TW"] = "DIABLO I & DEVILUTIONX — 修改器與裝備詞綴生成器",
            ["es"] = "DIABLO I & DEVILUTIONX — Entrenador y Generador de Objetos",
            ["ru"] = "DIABLO I & DEVILUTIONX — Трейнер и Генератор Предметов",
            ["de"] = "DIABLO I & DEVILUTIONX — Trainer & Gegenstands-Generator",
            ["fr"] = "DIABLO I & DEVILUTIONX — Trainer & Générateur d'Objets"
        },
        ["lbl_lang"] = new()
        {
            ["ko"] = "언어:", ["en"] = "Lang:", ["ja"] = "言語:", ["zh_CN"] = "语言:", ["zh_TW"] = "語言:",
            ["es"] = "Idioma:", ["ru"] = "Язык:", ["de"] = "Sprache:", ["fr"] = "Langue:"
        },
        ["lbl_rule"] = new()
        {
            ["ko"] = "규칙:", ["en"] = "Rules:", ["ja"] = "ルール:", ["zh_CN"] = "规则:", ["zh_TW"] = "規則:",
            ["es"] = "Reglas:", ["ru"] = "Правила:", ["de"] = "Regeln:", ["fr"] = "Règles:"
        },
        ["sec_base"] = new()
        {
            ["ko"] = "1. 베이스 아이템 선택", ["en"] = "1. Select Base Item", ["ja"] = "1. ベースアイテム選択",
            ["zh_CN"] = "1. 选择基础物品", ["zh_TW"] = "1. 選擇基礎物品", ["es"] = "1. Objeto Base",
            ["ru"] = "1. Базовый предмет", ["de"] = "1. Basisgegenstand", ["fr"] = "1. Objet de Base"
        },
        ["sec_gen"] = new()
        {
            ["ko"] = "2. 옵션 생성 & 트레이너 / 세이브 연동", ["en"] = "2. Option Generator & Trainer / Save Editor",
            ["ja"] = "2. オプション生成・トレーナー・セーブ編集", ["zh_CN"] = "2. 词缀生成 / 内存修改 / 存档编辑",
            ["zh_TW"] = "2. 詞綴生成 / 記憶體修改 / 存檔編輯", ["es"] = "2. Generador, Entrenador y Guardado",
            ["ru"] = "2. Генератор, Трейнер и Сейвы", ["de"] = "2. Generator, Trainer & Spielstände",
            ["fr"] = "2. Générateur, Trainer & Sauvegardes"
        },
        ["sec_preview"] = new()
        {
            ["ko"] = "3. 생성 결과 미리보기", ["en"] = "3. Generated Item Preview", ["ja"] = "3. 生成結果プレビュー",
            ["zh_CN"] = "3. 生成结果预览", ["zh_TW"] = "3. 生成結果預覽", ["es"] = "3. Vista Previa",
            ["ru"] = "3. Предпросмотр предмета", ["de"] = "3. Vorschau", ["fr"] = "3. Aperçu de l'Objet"
        },
        ["tab_legit"] = new()
        {
            ["ko"] = "랜덤 생성 (Legit)", ["en"] = "Random (Legit)", ["ja"] = "ランダム生成",
            ["zh_CN"] = "随机生成 (正版)", ["zh_TW"] = "隨機生成 (正版)", ["es"] = "Aleatorio (Legit)",
            ["ru"] = "Случайный (Legit)", ["de"] = "Zufall (Legit)", ["fr"] = "Aléatoire (Legit)"
        },
        ["tab_custom"] = new()
        {
            ["ko"] = "옵션/책/골드 조합", ["en"] = "Affix / Book / Gold", ["ja"] = "接辞・本・ゴールド",
            ["zh_CN"] = "词缀/魔法书/金币", ["zh_TW"] = "詞綴/魔法書/金幣", ["es"] = "Afijos / Libro / Oro",
            ["ru"] = "Аффиксы / Книга / Золото", ["de"] = "Affixe / Buch / Gold", ["fr"] = "Affixes / Livre / Or"
        },
        ["tab_unique"] = new()
        {
            ["ko"] = "유니크 (90)", ["en"] = "Uniques (90)", ["ja"] = "ユニーク (90)",
            ["zh_CN"] = "暗金 (90)", ["zh_TW"] = "暗金 (90)", ["es"] = "Únicos (90)",
            ["ru"] = "Уники (90)", ["de"] = "Uniques (90)", ["fr"] = "Uniques (90)"
        },
        ["tab_save"] = new()
        {
            ["ko"] = "세이브(.sv) 주입", ["en"] = "Save (.sv) Editor", ["ja"] = "セーブ(.sv)編集",
            ["zh_CN"] = "存档(.sv)注入", ["zh_TW"] = "存檔(.sv)注入", ["es"] = "Editor (.sv)",
            ["ru"] = "Сейв (.sv)", ["de"] = "Spielstand (.sv)", ["fr"] = "Sauvegarde (.sv)"
        },
        ["tab_mem"] = new()
        {
            ["ko"] = "Diablo.exe 메모리", ["en"] = "Diablo.exe Memory", ["ja"] = "Diablo.exeメモリ",
            ["zh_CN"] = "原版内存修改", ["zh_TW"] = "原版記憶體修改", ["es"] = "Memoria Diablo.exe",
            ["ru"] = "Память Diablo.exe", ["de"] = "Diablo.exe Speicher", ["fr"] = "Mémoire Diablo.exe"
        },
        ["tab_devx"] = new()
        {
            ["ko"] = "DevilutionX", ["en"] = "DevilutionX", ["ja"] = "DevilutionX",
            ["zh_CN"] = "DevilutionX", ["zh_TW"] = "DevilutionX", ["es"] = "DevilutionX",
            ["ru"] = "DevilutionX", ["de"] = "DevilutionX", ["fr"] = "DevilutionX"
        },
        ["cat_all"] = new() { ["ko"] = "전체 장비", ["en"] = "All Equipment", ["ja"] = "全装備", ["zh_CN"] = "全部装备", ["zh_TW"] = "全部裝備", ["es"] = "Todo el equipo", ["ru"] = "Вся экипировка", ["de"] = "Alle Ausrüstung", ["fr"] = "Tout l'équipement" },
        ["cat_sword"] = new() { ["ko"] = "검 (Sword)", ["en"] = "Swords", ["ja"] = "剣 (Sword)", ["zh_CN"] = "剑 (Sword)", ["zh_TW"] = "劍 (Sword)", ["es"] = "Espadas", ["ru"] = "Мечи", ["de"] = "Schwerter", ["fr"] = "Épées" },
        ["cat_axe"] = new() { ["ko"] = "도끼 (Axe)", ["en"] = "Axes", ["ja"] = "斧 (Axe)", ["zh_CN"] = "斧 (Axe)", ["zh_TW"] = "斧 (Axe)", ["es"] = "Hachas", ["ru"] = "Топоры", ["de"] = "Äxte", ["fr"] = "Haches" },
        ["cat_mace"] = new() { ["ko"] = "둔기 (Mace)", ["en"] = "Maces / Clubs", ["ja"] = "鈍器 (Mace)", ["zh_CN"] = "锤/棒 (Mace)", ["zh_TW"] = "錘/棒 (Mace)", ["es"] = "Mazas", ["ru"] = "Булавы", ["de"] = "Streitkolben", ["fr"] = "Masses" },
        ["cat_bow"] = new() { ["ko"] = "활 (Bow)", ["en"] = "Bows", ["ja"] = "弓 (Bow)", ["zh_CN"] = "弓 (Bow)", ["zh_TW"] = "弓 (Bow)", ["es"] = "Arcos", ["ru"] = "Луки", ["de"] = "Bögen", ["fr"] = "Arcs" },
        ["cat_staff"] = new() { ["ko"] = "스태프 (Staff)", ["en"] = "Staves", ["ja"] = "杖 (Staff)", ["zh_CN"] = "法杖 (Staff)", ["zh_TW"] = "法杖 (Staff)", ["es"] = "Bastones", ["ru"] = "Посохи", ["de"] = "Stäbe", ["fr"] = "Bâtons" },
        ["cat_shield"] = new() { ["ko"] = "방패 (Shield)", ["en"] = "Shields", ["ja"] = "盾 (Shield)", ["zh_CN"] = "盾牌 (Shield)", ["zh_TW"] = "盾牌 (Shield)", ["es"] = "Escudos", ["ru"] = "Щиты", ["de"] = "Schilde", ["fr"] = "Boucliers" },
        ["cat_helm"] = new() { ["ko"] = "투구 (Helm)", ["en"] = "Helms", ["ja"] = "兜 (Helm)", ["zh_CN"] = "头盔 (Helm)", ["zh_TW"] = "頭盔 (Helm)", ["es"] = "Yelmos", ["ru"] = "Шлемы", ["de"] = "Helme", ["fr"] = "Casques" },
        ["cat_armor"] = new() { ["ko"] = "갑옷 (Armor)", ["en"] = "Armor", ["ja"] = "鎧 (Armor)", ["zh_CN"] = "护甲 (Armor)", ["zh_TW"] = "護甲 (Armor)", ["es"] = "Armaduras", ["ru"] = "Доспехи", ["de"] = "Rüstungen", ["fr"] = "Armures" },
        ["cat_jewel"] = new() { ["ko"] = "반지/아뮬렛", ["en"] = "Rings & Amulets", ["ja"] = "指輪・アミュレット", ["zh_CN"] = "戒指/护身符", ["zh_TW"] = "戒指/護身符", ["es"] = "Anillos / Amuletos", ["ru"] = "Кольца / Амулеты", ["de"] = "Ringe & Amulette", ["fr"] = "Anneaux / Amulettes" },
        ["cat_book"] = new() { ["ko"] = "마법책/두루마리 (Book/Scroll)", ["en"] = "Books & Scrolls", ["ja"] = "魔導書・巻物", ["zh_CN"] = "魔法书/卷轴", ["zh_TW"] = "魔法書/捲軸", ["es"] = "Libros y Pergaminos", ["ru"] = "Книги и Свитки", ["de"] = "Bücher & Rollen", ["fr"] = "Livres & Parchemins" },
        ["cat_other"] = new() { ["ko"] = "골드/포션/기타", ["en"] = "Gold / Potions / Misc", ["ja"] = "ゴールド・薬・その他", ["zh_CN"] = "金币/药水/杂项", ["zh_TW"] = "金幣/藥水/雜項", ["es"] = "Oro / Pociones / Otros", ["ru"] = "Золото / Зелья / Прочее", ["de"] = "Gold / Tränke / Sonst.", ["fr"] = "Or / Potions / Divers" },
        ["btn_roll"] = new() { ["ko"] = "🎲 원본 규칙으로 옵션 굴리기", ["en"] = "🎲 Roll Legit Options", ["ja"] = "🎲 正規ルールで生成", ["zh_CN"] = "🎲 按原版规则随机生成", ["zh_TW"] = "🎲 按原版規則隨機生成", ["es"] = "🎲 Generar Opciones", ["ru"] = "🎲 Сгенерировать", ["de"] = "🎲 Optionen auswürfeln", ["fr"] = "🎲 Générer les Options" },
        ["btn_max"] = new() { ["ko"] = "✨ 최대치 (Max Roll)", ["en"] = "✨ Max Roll", ["ja"] = "✨ 最大値", ["zh_CN"] = "✨ 最大属性", ["zh_TW"] = "✨ 最大屬性", ["es"] = "✨ Máximo", ["ru"] = "✨ Макс. статы", ["de"] = "✨ Maximum", ["fr"] = "✨ Max Roll" },
        ["btn_find_seed"] = new() { ["ko"] = "🔍 정품 시드 찾기", ["en"] = "🔍 Find Legit Seed", ["ja"] = "🔍 正規シード検索", ["zh_CN"] = "🔍 搜索正版种子", ["zh_TW"] = "🔍 搜尋正版種子", ["es"] = "🔍 Buscar Semilla Legit", ["ru"] = "🔍 Найти Legit Seed", ["de"] = "🔍 Legit-Seed suchen", ["fr"] = "🔍 Trouver Seed Legit" },
        ["btn_open_sv"] = new() { ["ko"] = "📂 세이브 파일(.sv/.hsv) 열기", ["en"] = "📂 Open Save (.sv/.hsv)", ["ja"] = "📂 セーブ(.sv/.hsv)を開く", ["zh_CN"] = "📂 打开存档 (.sv/.hsv)", ["zh_TW"] = "📂 開啟存檔 (.sv/.hsv)", ["es"] = "📂 Abrir Partida (.sv/.hsv)", ["ru"] = "📂 Открыть сейв (.sv/.hsv)", ["de"] = "📂 Spielstand öffnen (.sv)", ["fr"] = "📂 Ouvrir Sauvegarde (.sv)" },
        ["btn_pick_folder"] = new() { ["ko"] = "📁 폴더 지정...", ["en"] = "📁 Browse Folder...", ["ja"] = "📁 フォルダ選択...", ["zh_CN"] = "📁 选择文件夹...", ["zh_TW"] = "📁 選擇資料夾...", ["es"] = "📁 Elegir Carpeta...", ["ru"] = "📁 Выбрать папку...", ["de"] = "📁 Ordner wählen...", ["fr"] = "📁 Choisir Dossier..." },
        ["btn_rescan"] = new() { ["ko"] = "🔄 재탐지", ["en"] = "🔄 Rescan", ["ja"] = "🔄 再検出", ["zh_CN"] = "🔄 重新扫描", ["zh_TW"] = "🔄 重新掃描", ["es"] = "🔄 Reescanear", ["ru"] = "🔄 Обновить", ["de"] = "🔄 Neu scannen", ["fr"] = "🔄 Actualiser" },
        ["btn_export_custom_dir"] = new() { ["ko"] = "📁 폴더 선택 후 Lua 내보내기...", ["en"] = "📁 Export Lua to Folder...", ["ja"] = "📁 フォルダ選択してLua出力...", ["zh_CN"] = "📁 选择目录导出Lua...", ["zh_TW"] = "📁 選擇資料夾匯出Lua...", ["es"] = "📁 Exportar Lua a Carpeta...", ["ru"] = "📁 Экспорт Lua в папку...", ["de"] = "📁 Lua in Ordner exportieren...", ["fr"] = "📁 Exporter Lua vers Dossier..." },
        ["btn_save_inject"] = new() { ["ko"] = "➕ 빈 칸/선택 위치에 부여", ["en"] = "➕ Place in Inv", ["ja"] = "➕ インベントリに付与", ["zh_CN"] = "➕ 放入背包", ["zh_TW"] = "➕ 放入背包", ["es"] = "➕ Colocar en Inv", ["ru"] = "➕ В инвентарь", ["de"] = "➕ Ins Inventar", ["fr"] = "➕ Placer dans Inv" },
        ["btn_save_replace"] = new() { ["ko"] = "🔁 선택 슬롯 교체", ["en"] = "🔁 Replace Slot", ["ja"] = "🔁 スロット置換", ["zh_CN"] = "🔁 替换槽位", ["zh_TW"] = "🔁 替換槽位", ["es"] = "🔁 Reemplazar", ["ru"] = "🔁 Заменить", ["de"] = "🔁 Ersetzen", ["fr"] = "🔁 Remplacer" },
        ["btn_save_delete"] = new() { ["ko"] = "🗑 선택 슬롯 삭제", ["en"] = "🗑 Delete Slot", ["ja"] = "🗑 スロット削除", ["zh_CN"] = "🗑 删除槽位", ["zh_TW"] = "🗑 刪除槽位", ["es"] = "🗑 Eliminar", ["ru"] = "🗑 Удалить", ["de"] = "🗑 Löschen", ["fr"] = "🗑 Supprimer" },
        ["btn_save_write"] = new() { ["ko"] = "💾 세이브 저장 (.bak)", ["en"] = "💾 Save (.bak)", ["ja"] = "💾 保存 (.bak)", ["zh_CN"] = "💾 保存 (.bak)", ["zh_TW"] = "💾 儲存 (.bak)", ["es"] = "💾 Guardar (.bak)", ["ru"] = "💾 Сохранить (.bak)", ["de"] = "💾 Speichern (.bak)", ["fr"] = "💾 Enregistrer (.bak)" }
    };
}
