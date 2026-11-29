using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace WordCards;

public partial class App : Application
{
    public static AppSettings Settings;
    public static WordStore Store;
    /// <summary>Пользовательские словари («свои слова»).</summary>
    public static List<WordStore> Customs = new();
    CardWindow _card;
    ManagerWindow _manager;
    Forms.NotifyIcon _tray;
    System.Windows.Threading.DispatcherTimer _timer;
    static System.Threading.Mutex _mutex;
    readonly Random _rnd = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _mutex = new System.Threading.Mutex(true, "WordCards_SingleInstance", out bool first);
        if (!first) { Shutdown(); return; }

        Settings = AppSettings.Load();
        Store = new WordStore();
        Store.Load();
        Store.Changed += RebuildActive;
        Customs = WordStore.LoadCustoms();
        foreach (var c in Customs) c.Changed += RebuildActive;

        _card = new CardWindow();
        _card.Show();

        _timer = new System.Windows.Threading.DispatcherTimer();
        _timer.Tick += (_, _) => Next();
        ApplySettings();

        BuildTray();
        Next();
        if (ActiveCount == 0 || e.Args.Contains("--settings")) ShowManager();
    }

    public void ApplySettings()
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(1, Settings.IntervalSeconds));
        _timer.Start();
        RebuildActive();
        _card.ApplySettings();
        Settings.Save();
    }

    List<WordItem> _active = new();

    /// <summary>Пересобирает список слов выбранных уровней.</summary>
    public void RebuildActive()
    {
        var list = new List<WordItem>();
        if (Settings.UseBuiltIn)
        {
            var set = Settings.ActiveLevels.ToHashSet();
            list.AddRange(Store.Words.Where(w => set.Contains(w.Level)));
        }
        if (Settings.UseCustom)
        {
            var names = Settings.ActiveCustom.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var d in Customs.Where(d => names.Contains(d.Name))) list.AddRange(d.Words);
        }
        _active = list;
        if (Settings.Index >= _active.Count) Settings.Index = 0;
    }

    public int ActiveCount => _active.Count;

    public void Next()
    {
        _card.EnsureTopmost();
        var words = _active;
        if (words.Count == 0) { _card.ShowWord(null); return; }
        WordItem w;
        if (Settings.Shuffle) w = words[_rnd.Next(words.Count)];
        else
        {
            Settings.Index = (Settings.Index + 1) % words.Count;
            w = words[Settings.Index];
        }
        _card.ShowWord(w);
    }

    void BuildTray()
    {
        _tray = new Forms.NotifyIcon { Icon = SystemIcons.Information, Text = "WordCards", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Слова и настройки…", null, (_, _) => ShowManager());
        menu.Items.Add("Следующее слово", null, (_, _) => Next());
        var pause = new Forms.ToolStripMenuItem("Пауза");
        pause.Click += (_, _) =>
        {
            pause.Checked = !pause.Checked;
            if (pause.Checked) _timer.Stop(); else _timer.Start();
        };
        menu.Items.Add(pause);
        var show = new Forms.ToolStripMenuItem("Показывать карточку") { Checked = Settings.CardVisible };
        show.Click += (_, _) => { show.Checked = !show.Checked; Settings.CardVisible = show.Checked; ApplySettings(); };
        menu.Items.Add(show);
        menu.Items.Add("-");
        menu.Items.Add("Выход", null, (_, _) => { _tray.Visible = false; Settings.Save(); Shutdown(); });
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowManager();
    }

    public void ShowManager()
    {
        if (_manager == null || !_manager.IsLoaded)
        {
            _manager = new ManagerWindow();
            _manager.Show();
        }
        _manager.Activate();
    }
}
