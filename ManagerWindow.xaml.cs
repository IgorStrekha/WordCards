using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace WordCards;

public partial class ManagerWindow : Window
{
    public ManagerWindow()
    {
        InitializeComponent();
        var s = App.Settings;
        TopChk.IsChecked = s.AlwaysOnTop;
        ShuffleChk.IsChecked = s.Shuffle;
        ClickChk.IsChecked = s.ClickThrough;
        VisibleChk.IsChecked = s.CardVisible;
        AutostartChk.IsChecked = Autostart.IsEnabled();
        IntervalBox.Text = s.IntervalSeconds.ToString();
        MarginBox.Text = s.Margin.ToString();
        EnSizeBox.Text = s.EnglishFontSize.ToString();
        RuSizeBox.Text = s.TranslationFontSize.ToString();
        OpacitySlider.Value = s.Opacity;
        foreach (ComboBoxItem it in AnchorBox.Items)
            if ((string)it.Tag == s.Anchor) AnchorBox.SelectedItem = it;
        if (AnchorBox.SelectedItem == null) AnchorBox.SelectedIndex = 0;
        BuiltInChk.IsChecked = s.UseBuiltIn;
        CustomChk.IsChecked = s.UseCustom;
        BuildLevels();
        BuildCustoms();
        NewLevelBox.Items.Add("Без уровня");
        foreach (var l in Levels.All) NewLevelBox.Items.Add(l);
        NewLevelBox.SelectedIndex = Math.Max(0, Array.IndexOf(Levels.All, s.NewWordLevel) + 1);
        UpdateViewUi();
        Refresh();
    }

    readonly List<CheckBox> _levelChecks = new();

    void BuildLevels()
    {
        LevelsPanel.Children.Clear();
        _levelChecks.Clear();
        var counts = App.Store.Words.GroupBy(w => w.Level).ToDictionary(g => g.Key, g => g.Count());
        foreach (var l in Levels.All.Append(Levels.None))
        {
            counts.TryGetValue(l, out var n);
            if (l.Length == 0 && n == 0) continue;
            var cb = new CheckBox
            {
                Tag = l,
                Content = (l.Length == 0 ? "Без уровня" : l) + $" ({n})",
                IsChecked = App.Settings.ActiveLevels.Contains(l),
                Margin = new Thickness(0, 0, 14, 4),
                MinWidth = 90
            };
            cb.Click += (_, _) => ApplyLevels();
            _levelChecks.Add(cb);
            LevelsPanel.Children.Add(cb);
        }
        UpdateActiveText();
    }

    void ApplyLevels()
    {
        App.Settings.ActiveLevels = _levelChecks.Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();
        ((App)Application.Current).ApplySettings();
        ((App)Application.Current).Next();
        UpdateActiveText();
    }

    void UpdateActiveText()
    {
        int n = ((App)Application.Current).ActiveCount;
        ActiveText.Text = n == 0 ? "Выбранных слов нет: отметьте основной словарь (уровни) или свои слова." : $"Сейчас в показе слов: {n}";
    }

    void BuiltIn_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.UseBuiltIn = BuiltInChk.IsChecked == true;
        ApplyAndNext();
    }

    void CustomMaster_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.UseCustom = CustomChk.IsChecked == true;
        BuildCustoms();
        ApplyAndNext();
    }

    void ApplyAndNext()
    {
        ((App)Application.Current).ApplySettings();
        ((App)Application.Current).Next();
        UpdateActiveText();
    }

    // ---------- Свои словари ----------

    readonly List<CheckBox> _customChecks = new();

    void BuildCustoms()
    {
        CustomPanel.Children.Clear();
        _customChecks.Clear();
        bool on = CustomChk.IsChecked == true;
        foreach (var d in App.Customs)
        {
            var dict = d;
            var cb = new CheckBox
            {
                Tag = d.Name,
                Content = $"{d.Name} ({d.Words.Count})",
                IsChecked = App.Settings.ActiveCustom.Contains(d.Name, StringComparer.OrdinalIgnoreCase),
                IsEnabled = on,
                VerticalAlignment = VerticalAlignment.Center
            };
            cb.Click += (_, _) => ApplyCustoms();
            _customChecks.Add(cb);
            var open = new Button
            {
                Content = _view == d ? "● открыт" : "Открыть",
                Padding = new Thickness(8, 1, 8, 1),
                Margin = new Thickness(8, 0, 0, 0)
            };
            open.Click += (_, _) => OpenView(dict);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(open, Dock.Right);
            row.Children.Add(open);
            row.Children.Add(cb);
            CustomPanel.Children.Add(row);
        }
        NewDictBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        NoCustomText.Visibility = App.Customs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoCustomText.Text = on
            ? "Своих словарей пока нет. Нажмите «＋ Новый», например «Путешествие» или «Глаголы»."
            : "Поставьте галочку, чтобы создавать свои словари.";
        CustomButtons.Visibility = App.Customs.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        CustomButtons.IsEnabled = on;
        UpdateActiveText();
    }

    void ApplyCustoms()
    {
        App.Settings.ActiveCustom = _customChecks.Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();
        ApplyAndNext();
    }

    void CustomAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _customChecks) c.IsChecked = true;
        ApplyCustoms();
    }

    void CustomNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _customChecks) c.IsChecked = false;
        ApplyCustoms();
    }

    // ---------- Какой словарь открыт в таблице ----------

    WordStore _view; // null = основной словарь
    WordStore Current => _view ?? App.Store;
    bool IsMain => _view == null;

    void OpenView(WordStore d)
    {
        _view = d;
        BuildCustoms();
        UpdateViewUi();
        Refresh();
    }

    void OpenMain_Click(object sender, RoutedEventArgs e) => OpenView(null);

    void UpdateViewUi()
    {
        bool main = IsMain;
        ViewTitle.Text = main ? "Открыт: основной словарь" : $"Открыт: «{Current.Name}»";
        LevelCol.Visibility = main ? Visibility.Visible : Visibility.Collapsed;
        NewLevelPanel.Visibility = main ? Visibility.Visible : Visibility.Collapsed;
        DeleteDictBtn.Visibility = main ? Visibility.Collapsed : Visibility.Visible;
        AddTargetText.Text = main ? "Слова добавятся в основной словарь." : $"Слова добавятся в словарь «{Current.Name}».";
    }

    void NewDict_Click(object sender, RoutedEventArgs e)
    {
        var name = AskName();
        if (name == null) return;
        if (!WordStore.IsValidName(name))
        {
            MessageBox.Show(this, "Недопустимое имя. До 40 символов, без символов \\ / : * ? \" < > | и без пробелов по краям.", "WordCards");
            return;
        }
        if (name.Equals("Основной словарь", StringComparison.OrdinalIgnoreCase)
            || App.Customs.Any(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "Словарь с таким именем уже есть.", "WordCards");
            return;
        }
        WordStore d;
        try { d = WordStore.CreateCustom(name); }
        catch (Exception ex) { MessageBox.Show(this, "Не удалось создать словарь: " + ex.Message, "WordCards"); return; }
        d.Changed += ((App)Application.Current).RebuildActive;
        App.Customs.Add(d);
        // Сразу включаем «Свои слова» и новый словарь, чтобы человек видел результат.
        App.Settings.UseCustom = true;
        CustomChk.IsChecked = true;
        App.Settings.ActiveCustom.Add(d.Name);
        _view = d;
        BuildCustoms();
        UpdateViewUi();
        Refresh();
        ApplyAndNext();
        EnBox.Focus();
    }

    void DeleteDict_Click(object sender, RoutedEventArgs e)
    {
        if (IsMain) return;
        var d = Current;
        if (MessageBox.Show(this, $"Удалить словарь «{d.Name}» вместе со всеми его словами ({d.Words.Count})?",
                "WordCards", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        d.DeleteFile();
        App.Customs.Remove(d);
        App.Settings.ActiveCustom.RemoveAll(n => n.Equals(d.Name, StringComparison.OrdinalIgnoreCase));
        _view = null;
        BuildCustoms();
        UpdateViewUi();
        Refresh();
        ApplyAndNext();
    }

    /// <summary>Маленькое окно ввода имени нового словаря. null = отмена.</summary>
    string AskName()
    {
        var box = new TextBox { Margin = new Thickness(0, 6, 0, 10), Padding = new Thickness(3), MaxLength = 40 };
        var ok = new Button { Content = "Создать", Padding = new Thickness(14, 4, 14, 4), IsDefault = true };
        var cancel = new Button { Content = "Отмена", Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(6, 0, 0, 0), IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "Название словаря (например, Путешествие или Глаголы):", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(box); panel.Children.Add(buttons);
        var win = new Window
        {
            Title = "Новый словарь", Content = panel, Width = 360, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        ok.Click += (_, _) => win.DialogResult = true;
        win.Loaded += (_, _) => box.Focus();
        return win.ShowDialog() == true ? box.Text.Trim() : null;
    }

    void LevelsAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _levelChecks) c.IsChecked = true;
        ApplyLevels();
    }

    void LevelsNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var c in _levelChecks) c.IsChecked = false;
        ApplyLevels();
    }

    string NewLevel() => NewLevelBox.SelectedIndex <= 0 ? "" : Levels.All[NewLevelBox.SelectedIndex - 1];

    void Refresh()
    {
        var q = SearchBox.Text.Trim();
        IEnumerable<WordItem> list = Current.Words;
        if (q.Length > 0)
            list = list.Where(w => w.English.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || w.Translation.Contains(q, StringComparison.OrdinalIgnoreCase));
        var arr = list.ToList();
        Grid.ItemsSource = arr;
        CountText.Text = $"Всего слов: {Current.Words.Count}" + (q.Length > 0 ? $" (найдено: {arr.Count})" : "");
    }

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    void AddOne_Click(object sender, RoutedEventArgs e)
    {
        var en = EnBox.Text.Trim();
        var ru = RuBox.Text.Trim();
        if (en.Length == 0 || ru.Length == 0) return;
        var (added, _) = Current.AddLines(new[] { en + "\t" + ru }, IsMain ? NewLevel() : "");
        if (added == 0) MessageBox.Show(this, "Такое слово уже есть.", "WordCards");
        EnBox.Clear(); RuBox.Clear(); EnBox.Focus();
        BuildLevels();
        BuildCustoms();
        Refresh();
    }

    void RuBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddOne_Click(sender, e);
    }

    void AddBulk_Click(object sender, RoutedEventArgs e)
    {
        var lines = BulkBox.Text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        var (added, skipped) = Current.AddLines(lines, IsMain ? NewLevel() : "");
        BulkBox.Clear();
        BuildLevels();
        BuildCustoms();
        Refresh();
        MessageBox.Show(this, $"Добавлено: {added}\nПропущено (дубли/неверный формат): {skipped}", "WordCards");
    }

    void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Текстовые файлы|*.txt;*.csv;*.tsv|Все файлы|*.*" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            string[] lines;
            try { lines = File.ReadAllLines(dlg.FileName, new UTF8Encoding(false, true)); }
            catch { lines = File.ReadAllLines(dlg.FileName, Encoding.GetEncoding(1251)); }
            var (added, skipped) = Current.AddLines(lines, IsMain ? NewLevel() : "");
            BuildLevels();
            BuildCustoms();
            Refresh();
            MessageBox.Show(this, $"Добавлено: {added}\nПропущено (дубли/неверный формат): {skipped}", "WordCards");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Ошибка импорта"); }
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        var sel = Grid.SelectedItems.Cast<WordItem>().ToList();
        if (sel.Count == 0) return;
        if (MessageBox.Show(this, $"Удалить слов: {sel.Count}?", "WordCards", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        Current.Remove(sel);
        BuildLevels();
        BuildCustoms();
        Refresh();
    }

    void Apply_Click(object sender, RoutedEventArgs e)
    {
        var s = App.Settings;
        s.AlwaysOnTop = TopChk.IsChecked == true;
        s.Shuffle = ShuffleChk.IsChecked == true;
        s.ClickThrough = ClickChk.IsChecked == true;
        s.CardVisible = VisibleChk.IsChecked == true;
        try { Autostart.Set(AutostartChk.IsChecked == true); }
        catch (Exception ex) { MessageBox.Show(this, "Не удалось изменить автозапуск: " + ex.Message, "WordCards"); }
        if (int.TryParse(IntervalBox.Text, out var i) && i >= 1) s.IntervalSeconds = i;
        if (int.TryParse(MarginBox.Text, out var m) && m >= 0) s.Margin = m;
        if (int.TryParse(EnSizeBox.Text, out var f1) && f1 >= 8) s.EnglishFontSize = f1;
        if (int.TryParse(RuSizeBox.Text, out var f2) && f2 >= 8) s.TranslationFontSize = f2;
        s.Opacity = OpacitySlider.Value;
        s.NewWordLevel = NewLevel();
        if (AnchorBox.SelectedItem is ComboBoxItem it) s.Anchor = (string)it.Tag;
        ((App)Application.Current).ApplySettings();
    }
}
