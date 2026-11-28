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
        BuildLevels();
        NewLevelBox.Items.Add("Без уровня");
        foreach (var l in Levels.All) NewLevelBox.Items.Add(l);
        NewLevelBox.SelectedIndex = Math.Max(0, Array.IndexOf(Levels.All, s.NewWordLevel) + 1);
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
        ActiveText.Text = n == 0 ? "Выбранных слов нет: отметьте хотя бы один уровень." : $"Сейчас в показе слов: {n}";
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
        IEnumerable<WordItem> list = App.Store.Words;
        if (q.Length > 0)
            list = list.Where(w => w.English.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || w.Translation.Contains(q, StringComparison.OrdinalIgnoreCase));
        var arr = list.ToList();
        Grid.ItemsSource = arr;
        CountText.Text = $"Всего слов: {App.Store.Words.Count}" + (q.Length > 0 ? $" (найдено: {arr.Count})" : "");
    }

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    void AddOne_Click(object sender, RoutedEventArgs e)
    {
        var en = EnBox.Text.Trim();
        var ru = RuBox.Text.Trim();
        if (en.Length == 0 || ru.Length == 0) return;
        var (added, _) = App.Store.AddLines(new[] { en + "\t" + ru }, NewLevel());
        if (added == 0) MessageBox.Show(this, "Такое слово уже есть.", "WordCards");
        EnBox.Clear(); RuBox.Clear(); EnBox.Focus();
        BuildLevels();
        Refresh();
    }

    void RuBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddOne_Click(sender, e);
    }

    void AddBulk_Click(object sender, RoutedEventArgs e)
    {
        var lines = BulkBox.Text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        var (added, skipped) = App.Store.AddLines(lines, NewLevel());
        BulkBox.Clear();
        BuildLevels();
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
            var (added, skipped) = App.Store.AddLines(lines, NewLevel());
            BuildLevels();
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
        App.Store.Remove(sel);
        BuildLevels();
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
