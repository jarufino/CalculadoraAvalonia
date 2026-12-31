using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using CalculadoraAvalonia.Core;

namespace CalculadoraAvalonia.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}

public sealed class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }
}

public sealed class MainWindow : Window
{
    private readonly CalculatorEngine _engine = new();
    private readonly TextBox _display = new()
    {
        Text = "0",
        IsReadOnly = true,
        FontSize = 28,
        FontWeight = FontWeight.Bold,
        HorizontalContentAlignment = HorizontalAlignment.Right
    };

    private readonly UniformGrid _scientificPanel = new() { Columns = 7, IsVisible = false };
    private readonly StackPanel _degreesPanel = new() { Spacing = 6, IsVisible = false };
    private readonly TextBox _degBox = new() { Watermark = "°" };
    private readonly TextBox _minBox = new() { Watermark = "'" };
    private readonly TextBox _secBox = new() { Watermark = "\"" };

    private double? _accumulator;
    private string? _pendingOp;
    private bool _resetNextInput;

    public MainWindow()
    {
        Title = "Calculadora Avalonia";
        Width = 460;
        Height = 580;

        var root = new DockPanel { Margin = new Thickness(10) };

        // Barra de modos (Básica padrão)
        var modeBar = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 8) };
        modeBar.Children.Add(MakeBtn("Básica", (_, _) => SetMode(CalcMode.Basic)));
        modeBar.Children.Add(MakeBtn("Científica", (_, _) => SetMode(CalcMode.Scientific)));
        modeBar.Children.Add(MakeBtn("Graus", (_, _) => SetMode(CalcMode.Degrees)));
        DockPanel.SetDock(modeBar, Dock.Top);
        root.Children.Add(modeBar);

        // Visor
        _display.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(_display, Dock.Top);
        root.Children.Add(_display);

        // Painel Científico
        foreach (var fn in new[] { "sin", "cos", "tan", "sqrt", "log", "ln", "x2" })
            _scientificPanel.Children.Add(MakeBtn(fn, (_, _) => ApplyUnary(fn)));
        _scientificPanel.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(_scientificPanel, Dock.Top);
        root.Children.Add(_scientificPanel);

        // Painel Graus
        var dmsRow = new UniformGrid { Columns = 5 };
        dmsRow.Children.Add(_degBox);
        dmsRow.Children.Add(_minBox);
        dmsRow.Children.Add(_secBox);
        dmsRow.Children.Add(MakeBtn("DMS→Dec", (_, _) => ConvertDmsToDisplay()));
        dmsRow.Children.Add(MakeBtn("Dec→DMS", (_, _) => ConvertDisplayToDms()));
        _degreesPanel.Children.Add(dmsRow);

        var radRow = new UniformGrid { Columns = 2 };
        radRow.Children.Add(MakeBtn("° → rad", (_, _) => { _display.Text = _engine.FormatNumber(_engine.DegToRad(ReadDisplay())); _resetNextInput = true; }));
        radRow.Children.Add(MakeBtn("rad → °", (_, _) => { _display.Text = _engine.FormatNumber(_engine.RadToDeg(ReadDisplay())); _resetNextInput = true; }));
        _degreesPanel.Children.Add(radRow);
        _degreesPanel.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(_degreesPanel, Dock.Top);
        root.Children.Add(_degreesPanel);

        // Teclado Básico
        var keypad = new UniformGrid { Columns = 4, Rows = 5 };
        foreach (var key in new[]
        {
            "C", "/", "*", "-",
            "7", "8", "9", "+",
            "4", "5", "6", "=",
            "1", "2", "3", ".",
            "0", "", "", ""
        })
        {
            if (string.IsNullOrEmpty(key))
            {
                keypad.Children.Add(new Panel());
                continue;
            }
            keypad.Children.Add(MakeBtn(key, (_, _) => HandleKey(key)));
        }
        root.Children.Add(keypad);

        Content = root;
        SetMode(CalcMode.Basic);
    }

    private static Button MakeBtn(string text, EventHandler<Avalonia.Interactivity.RoutedEventArgs> onClick)
    {
        var btn = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2),
            FontSize = 15
        };
        btn.Click += onClick;
        return btn;
    }

    private void SetMode(CalcMode mode)
    {
        _scientificPanel.IsVisible = mode == CalcMode.Scientific;
        _degreesPanel.IsVisible = mode == CalcMode.Degrees;
        _engine.UseDegreesForTrig = mode == CalcMode.Degrees;
    }

    private void HandleKey(string key)
    {
        if (key.Length == 1 && (char.IsDigit(key[0]) || key == "."))
        {
            var current = _display.Text ?? "0";
            if (_resetNextInput || current == "0")
            {
                _display.Text = key == "." ? "0." : key;
                _resetNextInput = false;
            }
            else if (!(key == "." && current.Contains('.')))
            {
                _display.Text = current + key;
            }
            return;
        }

        if (key == "C")
        {
            _accumulator = null;
            _pendingOp = null;
            _display.Text = "0";
            _resetNextInput = false;
            return;
        }

        if (key is "+" or "-" or "*" or "/")
        {
            CommitPendingOperation();
            _pendingOp = key;
            _resetNextInput = true;
            return;
        }

        if (key == "=")
        {
            CommitPendingOperation();
            _pendingOp = null;
            _resetNextInput = true;
        }
    }

    private void CommitPendingOperation()
    {
        double current = ReadDisplay();
        try
        {
            if (_accumulator is null)
                _accumulator = current;
            else if (_pendingOp is not null)
                _accumulator = _engine.CalculateBasic(_accumulator.Value, current, _pendingOp);

            _display.Text = _engine.FormatNumber(_accumulator ?? current);
        }
        catch (Exception ex)
        {
            _display.Text = $"Erro: {ex.Message}";
            _accumulator = null;
            _pendingOp = null;
            _resetNextInput = true;
        }
    }

    private void ApplyUnary(string func)
    {
        try
        {
            var res = _engine.ScientificUnary(ReadDisplay(), func);
            _display.Text = _engine.FormatNumber(res);
            _accumulator = res;
            _resetNextInput = true;
        }
        catch (Exception ex)
        {
            _display.Text = $"Erro: {ex.Message}";
            _resetNextInput = true;
        }
    }

    private void ConvertDmsToDisplay()
    {
        int.TryParse(_degBox.Text, out int d);
        int.TryParse(_minBox.Text, out int m);
        double.TryParse(_secBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double s);
        _display.Text = _engine.FormatNumber(_engine.DmsToDecimal(d, m, s));
        _resetNextInput = true;
    }

    private void ConvertDisplayToDms()
    {
        _display.Text = _engine.DecimalToDms(ReadDisplay());
        _resetNextInput = true;
    }

    private double ReadDisplay() =>
        double.TryParse(_display.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
}
