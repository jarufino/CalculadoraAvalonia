using System;
using System.Globalization;
using Android.App;
using Android.Graphics;
using Android.OS;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Widget;
using CalculadoraAvalonia.Core;

namespace CalculadoraAvalonia.Android;

[Activity(Label = "Calculadora", MainLauncher = true)]
public class MainActivity : Activity
{
    private const float DisplayMaxTextSizeSp = 48f;
    private const float DisplayMinTextSizeSp = 22f;

    private static readonly CultureInfo PtBrCulture = new("pt-BR");
    private readonly CalculatorEngine _engine = new();

    private TextView _exprView = null!;
    private TextView _displayView = null!;

    private double? _accumulator;
    private string? _pendingOp;
    private bool _resetNextInput = true;
    private string _currentInput = "0";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        ActionBar?.Hide();
        ApplySystemBarColors(Color.ParseColor("#0F1216"));

        int statusBarHeight = GetStatusBarHeight();
        int navBarHeight = GetNavigationBarHeight();

        var root = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent)
        };
        root.SetBackgroundColor(Color.ParseColor("#0F1216"));
        root.SetPadding(Dp(12), statusBarHeight + Dp(12), Dp(12), navBarHeight + Dp(12));

        var displayCard = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical
        };
        displayCard.SetBackgroundColor(Color.ParseColor("#171C24"));
        displayCard.SetPadding(Dp(14), Dp(12), Dp(14), Dp(14));
        var displayParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent);
        displayParams.BottomMargin = Dp(12);

        _exprView = new TextView(this)
        {
            Text = "",
            TextSize = 18f,
            Gravity = GravityFlags.End
        };
        _exprView.SetIncludeFontPadding(false);
        _exprView.SetMaxLines(1);
        _exprView.SetTextColor(Color.ParseColor("#7B8794"));
        displayCard.AddView(_exprView);

        _displayView = new TextView(this)
        {
            Text = "0",
            Gravity = GravityFlags.End,
            Ellipsize = TextUtils.TruncateAt.Start
        };
        _displayView.SetTextSize(ComplexUnitType.Sp, DisplayMaxTextSizeSp);
        _displayView.SetIncludeFontPadding(false);
        _displayView.SetMaxLines(1);
        _displayView.SetTextColor(Color.White);
        _displayView.SetPadding(0, Dp(6), 0, 0);
        _displayView.LayoutChange += (_, _) => AdjustDisplayTextSize();
        displayCard.AddView(_displayView);

        root.AddView(displayCard, displayParams);

        var keypad = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical
        };
        root.AddView(keypad, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        AddRow(keypad, false,
            ("C",  "#334155", "#FCA5A5", 1f, (Action)ClearAll),
            ("CE", "#334155", "#FDE68A", 1f, ClearEntry),
            ("⌫",  "#334155", "#E5E7EB", 1f, Backspace),
            ("÷",  "#D97706", "#FFFFFF", 1f, () => SetOperator("/")));

        AddRow(keypad, false,
            ("7", "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("7"))),
            ("8", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("8")),
            ("9", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("9")),
            ("×", "#D97706", "#FFFFFF", 1f, () => SetOperator("*")));

        AddRow(keypad, false,
            ("4", "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("4"))),
            ("5", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("5")),
            ("6", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("6")),
            ("−", "#D97706", "#FFFFFF", 1f, () => SetOperator("-")));

        AddRow(keypad, false,
            ("1", "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("1"))),
            ("2", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("2")),
            ("3", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("3")),
            ("+", "#D97706", "#FFFFFF", 1f, () => SetOperator("+")));

        AddRow(keypad, true,
            ("0", "#1F2937", "#FFFFFF", 2f, (Action)(() => AppendDigit("0"))),
            (",", "#1F2937", "#E5E7EB", 1f, AppendDecimal),
            ("=", "#2563EB", "#FFFFFF", 1f, EvaluateEquals));

        SetContentView(root);
        AdjustDisplayTextSize();
    }

    private void SetDisplayText(string text)
    {
        _displayView.Text = text;
        AdjustDisplayTextSize();
    }

    private void AdjustDisplayTextSize()
    {
        int availableWidth = _displayView.Width - _displayView.PaddingLeft - _displayView.PaddingRight;
        if (availableWidth <= 0)
            return;

        string text = _displayView.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            _displayView.SetTextSize(ComplexUnitType.Sp, DisplayMaxTextSizeSp);
            return;
        }

        float sizeSp = DisplayMaxTextSizeSp;
        var paint = _displayView.Paint!;

        while (sizeSp > DisplayMinTextSizeSp)
        {
            paint.TextSize = TypedValue.ApplyDimension(ComplexUnitType.Sp, sizeSp, Resources!.DisplayMetrics);
            if (paint.MeasureText(text) <= availableWidth)
                break;

            sizeSp -= 2f;
        }

        _displayView.SetTextSize(ComplexUnitType.Sp, Math.Max(sizeSp, DisplayMinTextSizeSp));
    }

    private void AddRow(
        LinearLayout parent,
        bool lastRow,
        params (string Label, string Bg, string Fg, float Weight, Action OnClick)[] buttons)
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var rowParams = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f);
        if (!lastRow) rowParams.BottomMargin = Dp(8);
        parent.AddView(row, rowParams);

        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, bg, fg, btnWeight, onClick) = buttons[i];
            var btn = new Button(this)
            {
                Text = label,
                TextSize = 22f
            };
            btn.SetIncludeFontPadding(false);
            btn.SetAllCaps(false);
            btn.SetPadding(Dp(4), 0, Dp(4), 0);
            btn.SetBackgroundColor(Color.ParseColor(bg));
            btn.SetTextColor(Color.ParseColor(fg));
            btn.Click += (_, _) => onClick();

            var btnParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, btnWeight);
            if (i > 0) btnParams.LeftMargin = Dp(8);
            row.AddView(btn, btnParams);
        }
    }

    private void ApplySystemBarColors(Color color)
    {
        if (Window is null) return;
#pragma warning disable CA1422
        if (OperatingSystem.IsAndroidVersionAtLeast(21) && !OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            Window.SetStatusBarColor(color);
            Window.SetNavigationBarColor(color);
        }
#pragma warning restore CA1422
    }

    private void AppendDigit(string digit)
    {
        if (_resetNextInput || _currentInput == "0")
        {
            _currentInput = digit;
            _resetNextInput = false;
        }
        else
        {
            _currentInput = FormatInputText(_currentInput + digit);
        }
        SetDisplayText(_currentInput);
    }

    private void AppendDecimal()
    {
        if (_resetNextInput)
        {
            _currentInput = "0,";
            _resetNextInput = false;
        }
        else if (!_currentInput.Contains(','))
        {
            _currentInput += ",";
        }
        SetDisplayText(_currentInput);
    }

    private void Backspace()
    {
        if (_resetNextInput || _currentInput.Length <= 1)
        {
            _currentInput = "0";
            _resetNextInput = true;
        }
        else
        {
            var trimmed = _currentInput[..^1].TrimEnd('.');
            _currentInput = string.IsNullOrEmpty(trimmed) || trimmed == "-" ? "0" : FormatInputText(trimmed);
        }
        SetDisplayText(_currentInput);
    }

    private void ClearEntry()
    {
        _currentInput = "0";
        _resetNextInput = true;
        SetDisplayText("0");
    }

    private void ClearAll()
    {
        _accumulator = null;
        _pendingOp = null;
        _currentInput = "0";
        _resetNextInput = true;
        _exprView.Text = "";
        SetDisplayText("0");
    }

    private void SetOperator(string op)
    {
        var currentVal = ParseInput(_currentInput);

        if (_accumulator is null)
        {
            _accumulator = currentVal;
        }
        else if (!_resetNextInput && _pendingOp is not null)
        {
            _accumulator = ComputeBinary(_accumulator.Value, currentVal, _pendingOp);
        }

        _pendingOp = op;
        _resetNextInput = true;
        _exprView.Text = $"{FormatValue(_accumulator.Value)} {SymbolForOp(op)}";
        SetDisplayText(FormatValue(_accumulator.Value));
    }

    private void EvaluateEquals()
    {
        if (_pendingOp is null || _accumulator is null) return;

        var rhs = ParseInput(_currentInput);
        var result = ComputeBinary(_accumulator.Value, rhs, _pendingOp);

        _exprView.Text = $"{FormatValue(_accumulator.Value)} {SymbolForOp(_pendingOp)} {FormatValue(rhs)} =";
        _currentInput = FormatValue(result);
        SetDisplayText(_currentInput);
        _accumulator = null;
        _pendingOp = null;
        _resetNextInput = true;
    }

    private double ComputeBinary(double left, double right, string op)
    {
        try
        {
            return _engine.CalculateBasic(left, right, op);
        }
        catch
        {
            return double.NaN;
        }
    }

    private static string FormatInputText(string raw)
    {
        bool negative = raw.StartsWith("-");
        string unsignedRaw = negative ? raw[1..] : raw;

        int commaIndex = unsignedRaw.IndexOf(',');
        string intPart = commaIndex >= 0 ? unsignedRaw[..commaIndex] : unsignedRaw;
        string fracPart = commaIndex >= 0 ? unsignedRaw[commaIndex..] : string.Empty;

        string digitsOnly = intPart.Replace(".", string.Empty);
        if (string.IsNullOrEmpty(digitsOnly))
            digitsOnly = "0";

        if (!long.TryParse(digitsOnly, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedInt))
            return raw;

        string formattedInt = parsedInt.ToString("#,0", PtBrCulture);
        return (negative ? "-" : string.Empty) + formattedInt + fracPart;
    }

    private static double ParseInput(string raw)
    {
        var normalized = raw.Replace(".", string.Empty).Replace(',', '.').Trim();
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v
            : 0d;
    }

    private string FormatValue(double val)
    {
        if (double.IsNaN(val) || double.IsInfinity(val))
            return "Erro";

        var formatted = _engine.FormatNumber(val);
        if (double.TryParse(formatted, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return parsed.ToString("0.############################", PtBrCulture).Replace('\u00A0', '.');

        return formatted.Replace('.', ',');
    }

    private static string SymbolForOp(string op) => op switch
    {
        "/" => "÷",
        "*" => "×",
        "-" => "−",
        _   => op
    };

    private int GetStatusBarHeight()
    {
        int resourceId = Resources!.GetIdentifier("status_bar_height", "dimen", "android");
        return resourceId > 0 ? Resources.GetDimensionPixelSize(resourceId) : Dp(24);
    }

    private int GetNavigationBarHeight()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && WindowManager?.CurrentWindowMetrics is not null)
        {
            var insets = WindowManager.CurrentWindowMetrics.WindowInsets.GetInsets(WindowInsets.Type.NavigationBars());
            return insets.Bottom;
        }

        int resourceId = Resources!.GetIdentifier("navigation_bar_height", "dimen", "android");
        return resourceId > 0 ? Resources.GetDimensionPixelSize(resourceId) : Dp(48);
    }

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density);
}
