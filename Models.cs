using System.IO;
using System.Text.Json;

namespace WordCards;

public static class Levels
{
    /// <summary>Уровни в порядке отображения. "" — слова без уровня.</summary>
    public static readonly string[] All = { "A1", "A2", "B1", "B2", "C1", "C2", "Advanced", "Native" };
    public const string None = "";
}

public class WordItem
{
    public string English { get; set; } = "";
    public string Translation { get; set; } = "";
    public string Level { get; set; } = "";
    public string LevelText => Level.Length == 0 ? "—" : Level;
}

public class AppSettings
{
    public int IntervalSeconds { get; set; } = 5;
    public bool Shuffle { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public bool ClickThrough { get; set; } = false;
    public bool CardVisible { get; set; } = true;
    public string Anchor { get; set; } = "BottomRight"; // BottomRight, BottomLeft, BottomCenter
    public int Margin { get; set; } = 12;
    public double Opacity { get; set; } = 0.88;
    public int EnglishFontSize { get; set; } = 26;
    public int TranslationFontSize { get; set; } = 20;
    public int Index { get; set; } = 0;
    /// <summary>Какие уровни сейчас показываются ("" = слова без уровня).</summary>
    public List<string> ActiveLevels { get; set; } = new(Levels.All.Append(Levels.None));
    public string NewWordLevel { get; set; } = "";
    /// <summary>Показывать основной (встроенный) словарь по уровням.</summary>
    public bool UseBuiltIn { get; set; } = true;
    /// <summary>Главная галочка «Свои слова».</summary>
    public bool UseCustom { get; set; } = false;
    /// <summary>Имена отмеченных пользовательских словарей.</summary>
    public List<string> ActiveCustom { get; set; } = new();

    static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WordCards");
    static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

public class WordStore
{
    public List<WordItem> Words { get; private set; } = new();
    public event Action Changed;

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WordCards");
    public static string CustomDir => Path.Combine(Dir, "custom");

    /// <summary>Имя словаря (для основного — пустое).</summary>
    public string Name { get; }
    public string FilePath { get; }
    readonly bool _isMain;

    /// <summary>Основной словарь.</summary>
    public WordStore() : this("", Path.Combine(Dir, "words.txt"), true) { }

    /// <summary>Пользовательский словарь с именем и своим файлом.</summary>
    public WordStore(string name, string filePath, bool isMain = false)
    {
        Name = name; FilePath = filePath; _isMain = isMain;
    }

    /// <summary>Недопустимые в имени словаря символы (имя = имя файла).</summary>
    public static bool IsValidName(string name)
        => !string.IsNullOrWhiteSpace(name) && name.Length <= 40
           && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
           && !name.EndsWith('.') && name == name.Trim();

    public static List<WordStore> LoadCustoms()
    {
        var list = new List<WordStore>();
        try
        {
            if (Directory.Exists(CustomDir))
                foreach (var f in Directory.GetFiles(CustomDir, "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var s = new WordStore(Path.GetFileNameWithoutExtension(f), f);
                    s.Load();
                    list.Add(s);
                }
        }
        catch { }
        return list;
    }

    /// <summary>Создаёт пустой пользовательский словарь (файл создаётся сразу).</summary>
    public static WordStore CreateCustom(string name)
    {
        Directory.CreateDirectory(CustomDir);
        var path = Path.Combine(CustomDir, name + ".txt");
        File.WriteAllText(path, "");
        return new WordStore(name, path);
    }

    public void DeleteFile()
    {
        try { File.Delete(FilePath); } catch { }
    }

    HashSet<string> _keys = new(StringComparer.OrdinalIgnoreCase);

    public void Load()
    {
        Words.Clear();
        _keys.Clear();
        if (_isMain && !File.Exists(FilePath))
        {
            // Первый запуск: кладём встроенный словарь (7000+ слов по уровням).
            var seed = Path.Combine(AppContext.BaseDirectory, "words.default.txt");
            try
            {
                if (File.Exists(seed)) { Directory.CreateDirectory(Dir); File.Copy(seed, FilePath); }
            }
            catch { }
        }
        if (!File.Exists(FilePath)) return;
        foreach (var line in File.ReadLines(FilePath))
        {
            var w = Parse(line, null);
            if (w != null && _keys.Add(w.English)) Words.Add(w);
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllLines(FilePath, Words.Select(w => w.English + "\t" + w.Translation + "\t" + w.Level));
    }

    static readonly string[] Separators = { "\t", ";", "|", " - ", " — ", " – ", "=" };

    static string NormalizeLevel(string s)
    {
        s = (s ?? "").Trim();
        foreach (var l in Levels.All)
            if (string.Equals(l, s, StringComparison.OrdinalIgnoreCase)) return l;
        return "";
    }

    /// <summary>Формат строки: english [разделитель] перевод [TAB уровень].</summary>
    public static WordItem Parse(string line, string defaultLevel)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        string level = defaultLevel ?? "";
        var tabs = line.Split('\t');
        if (tabs.Length >= 3)
        {
            var lv = NormalizeLevel(tabs[2]);
            if (lv.Length > 0) level = lv;
            line = tabs[0] + "\t" + tabs[1];
        }
        foreach (var sep in Separators)
        {
            int i = line.IndexOf(sep, StringComparison.Ordinal);
            if (i > 0)
            {
                var en = line[..i].Trim();
                var tr = line[(i + sep.Length)..].Trim();
                if (en.Length > 0 && tr.Length > 0) return new WordItem { English = en, Translation = tr, Level = level };
            }
        }
        return null;
    }

    public (int added, int skipped) AddLines(IEnumerable<string> lines, string defaultLevel = "")
    {
        int added = 0, skipped = 0;
        foreach (var l in lines)
        {
            if (string.IsNullOrWhiteSpace(l)) continue;
            var w = Parse(l, defaultLevel);
            if (w == null || !_keys.Add(w.English)) { skipped++; continue; }
            Words.Add(w);
            added++;
        }
        if (added > 0) { Save(); Changed?.Invoke(); }
        return (added, skipped);
    }

    public void Remove(IEnumerable<WordItem> items)
    {
        var set = items.ToHashSet();
        Words.RemoveAll(w => set.Contains(w));
        _keys = new HashSet<string>(Words.Select(w => w.English), StringComparer.OrdinalIgnoreCase);
        Save();
        Changed?.Invoke();
    }
}
