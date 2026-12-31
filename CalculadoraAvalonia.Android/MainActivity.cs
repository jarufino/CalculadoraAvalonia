using System;
using System.Globalization;
using Android.App;
using Android.Graphics;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;
using CalculadoraAvalonia.Core;

namespace CalculadoraAvalonia.Android;

[Activity(Label = "Calculadora", MainLauncher = true)]
public class MainActivity : Activity
{
    private readonly CalculatorEngine _engine = new();

    private LinearLayout _root = null!;
    private Button _cycleModeButton = null!;
    private TextView _exprView = null!;
    private TextView _displayView = null!;
    private LinearLayout _basicView = null!;
    private LinearLayout _scientificView = null!;

    // 0 = Básica, 1 = Científica (DEG), 2 = Científica (RAD)
    private int _viewState;

    private bool ScientificMode => _viewState != 0;
    private bool DegreesMode => _viewState != 2;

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

        _root = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent)
        };
        _root.SetBackgroundColor(Color.ParseColor("#0F1216"));
        _root.SetPadding(Dp(12), statusBarHeight + Dp(8), Dp(12), Dp(12));

        // 1 único botão acima do visor que substitui o rótulo conforme o ciclo:
        // Básica -> "Científica" | Científica (DEG) -> "DEG" | Científica (RAD) -> "RAD" (e volta para Básica no 3º clique)
        _cycleModeButton = CreateButton("Científica", "#1E293B", "#93C5FD", 15f, _ =>
        {
            _viewState = (_viewState + 1) % 3;
            ApplyState();
        });
        var modeBtnParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            Dp(44));
        modeBtnParams.BottomMargin = Dp(8);
        _root.AddView(_cycleModeButton, modeBtnParams);

        // Visor
        var displayCard = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical
        };
        displayCard.SetBackgroundColor(Color.ParseColor("#171C24"));
        displayCard.SetPadding(Dp(14), Dp(8), Dp(14), Dp(10));
        var displayParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent);
        displayParams.BottomMargin = Dp(10);

        _exprView = new TextView(this)
        {
            Text = "BÁSICA",
            TextSize = 14f,
            Gravity = GravityFlags.End
        };
        _exprView.SetIncludeFontPadding(false);
        _exprView.SetMaxLines(1);
        _exprView.SetTextColor(Color.ParseColor("#7B8794"));
        displayCard.AddView(_exprView);

        _displayView = new TextView(this)
        {
            Text = "0",
            TextSize = 42f,
            Gravity = GravityFlags.End,
            Ellipsize = TextUtils.TruncateAt.Start
        };
        _displayView.SetIncludeFontPadding(false);
        _displayView.SetMaxLines(1);
        _displayView.SetTextColor(Color.White);
        _displayView.SetPadding(0, Dp(4), 0, 0);
        displayCard.AddView(_displayView);

        _root.AddView(displayCard, displayParams);

        // Layout 1: Básica (botões largos, sem painel científico)
        _basicView = BuildBasicLayout();
        _root.AddView(_basicView, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        // Layout 2: Científica (visual distinto com faixa superior de funções + teclado compacto)
        _scientificView = BuildScientificLayout();
        _root.AddView(_scientificView, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        SetContentView(_root);
        ApplyState();
    }

    private void ApplyState()
    {
        switch (_viewState)
        {
            case 0:
                _cycleModeButton.Text = "Científica";
                _cycleModeButton.SetBackgroundColor(Color.ParseColor("#1E293B"));
                _cycleModeButton.SetTextColor(Color.ParseColor("#93C5FD"));
                _exprView.Text = "BÁSICA";
                _basicView.Visibility = ViewStates.Visible;
                _scientificView.Visibility = ViewStates.Gone;
                break;

            case 1:
                _cycleModeButton.Text = "DEG";
                _cycleModeButton.SetBackgroundColor(Color.ParseColor("#1D4ED8"));
                _cycleModeButton.SetTextColor(Color.White);
                _exprView.Text = "CIENTÍFICA • DEG";
                _basicView.Visibility = ViewStates.Gone;
                _scientificView.Visibility = ViewStates.Visible;
                break;

            default:
                _cycleModeButton.Text = "RAD";
                _cycleModeButton.SetBackgroundColor(Color.ParseColor("#0F766E"));
                _cycleModeButton.SetTextColor(Color.White);
                _exprView.Text = "CIENTÍFICA • RAD";
                _basicView.Visibility = ViewStates.Gone;
                _scientificView.Visibility = ViewStates.Visible;
                break;
        }
    }

    private LinearLayout BuildBasicLayout()
    {
        var container = new LinearLayout(this) { Orientation = Orientation.Vertical };

        AddRow(container, 1f, false,
            ("C",  "#334155", "#FCA5A5", 1f, (Action)ClearAll),
            ("CE", "#334155", "#FDE68A", 1f, ClearEntry),
            ("⌫",  "#334155", "#E5E7EB", 1f, Backspace),
            ("÷",  "#D97706", "#FFFFFF", 1f, () => SetOperator("/")));

        AddRow(container, 1f, false,
            ("7", "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("7"))),
            ("8", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("8")),
            ("9", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("9")),
            ("×", "#D97706", "#FFFFFF", 1f, () => SetOperator("*")));

        AddRow(container, 1f, false,
            ("4", "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("4"))),
            ("5", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("5")),
            ("6", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("6")),
            ("−", "#D97706", "#FFFFFF", 1f, () => SetOperator("-")));

        AddRow(container, 1f, false,
            ("1", "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("1"))),
            ("2", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("2")),
            ("3", "#1F2937", "#FFFFFF", 1f, () => AppendDigit("3")),
            ("+", "#D97706", "#FFFFFF", 1f, () => SetOperator("+")));

        AddRow(container, 1f, true,
            ("0", "#1F2937", "#FFFFFF", 2f, (Action)(() => AppendDigit("0"))),
            (",", "#1F2937", "#E5E7EB", 1f, AppendDecimal),
            ("=", "#2563EB", "#FFFFFF", 1f, EvaluateEquals));

        return container;
    }

    private LinearLayout BuildScientificLayout()
    {
        var container = new LinearLayout(this) { Orientation = Orientation.Vertical };

        // Faixa científica horizontal rolável para diferenciar visualmente do modo básico
        var sciScroll = new HorizontalScrollView(this)
        {
            HorizontalScrollBarEnabled = false
        };
        var sciStrip = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        sciStrip.SetPadding(0, 0, 0, Dp(6));

        (string Label, Action Action)[] sciItems =
        {
            ("sin", () => ApplyUnary("sin")),
            ("cos", () => ApplyUnary("cos")),
            ("tan", () => ApplyUnary("tan")),
            ("√",   () => ApplyUnary("sqrt")),
            ("x²",  () => ApplyUnary("square")),
            ("xʸ",  () => SetOperator("^")),
            ("log", () => ApplyUnary("log10")),
            ("ln",  () => ApplyUnary("ln")),
            ("1/x", () => ApplyUnary("inv")),
            ("|x|", () => ApplyUnary("abs")),
            ("π",   () => InsertConstant(Math.PI, "π")),
            ("e",   () => InsertConstant(Math.E, "e"))
        };

        foreach (var (label, action) in sciItems)
        {
            var chip = CreateButton(label, "#172554", "#BFDBFE", 14f, _ => action());
            var chipParams = new LinearLayout.LayoutParams(Dp(68), Dp(46));
            chipParams.RightMargin = Dp(6);
            sciStrip.AddView(chip, chipParams);
        }

        sciScroll.AddView(sciStrip);
        container.AddView(sciScroll, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));

        // Grade compacta de 5 colunas no modo científico (inclui "BÁS" para voltar rápido)
        AddRow(container, 1f, false,
            ("7",   "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("7"))),
            ("8",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("8")),
            ("9",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("9")),
            ("⌫",   "#334155", "#E5E7EB", 1f, Backspace),
            ("÷",   "#D97706", "#FFFFFF", 1f, () => SetOperator("/")));

        AddRow(container, 1f, false,
            ("4",   "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("4"))),
            ("5",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("5")),
            ("6",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("6")),
            ("CE",  "#334155", "#FDE68A", 1f, ClearEntry),
            ("×",   "#D97706", "#FFFFFF", 1f, () => SetOperator("*")));

        AddRow(container, 1f, false,
            ("1",   "#1F2937", "#FFFFFF", 1f, (Action)(() => AppendDigit("1"))),
            ("2",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("2")),
            ("3",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("3")),
            ("C",   "#334155", "#FCA5A5", 1f, ClearAll),
            ("−",   "#D97706", "#FFFFFF", 1f, () => SetOperator("-")));

        AddRow(container, 1f, true,
            ("BÁS", "#1E293B", "#93C5FD", 1f, (Action)(() => { _viewState = 0; ApplyState(); })),
            ("0",   "#1F2937", "#FFFFFF", 1f, () => AppendDigit("0")),
            (",",   "#1F2937", "#E5E7EB", 1f, AppendDecimal),
            ("+",   "#D97706", "#FFFFFF", 1f, () => SetOperator("+")),
            ("=",   "#2563EB", "#FFFFFF", 1f, EvaluateEquals));

        return container;
    }

    private void AddRow(
        LinearLayout parent,
        float weight,
        bool lastRow,
        params (string Label, string Bg, string Fg, float Weight, Action OnClick)[] buttons)
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var rowParams = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, weight);
        if (!lastRow) rowParams.BottomMargin = Dp(8);
        parent.AddView(row, rowParams);

        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, bg, fg, btnWeight, onClick) = buttons[i];
            float textSize = label.Length >= 3 ? 14f : 20f;
            var btn = CreateButton(label, bg, fg, textSize, _ => onClick());
            var btnParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, btnWeight);
            if (i > 0) btnParams.LeftMargin = Dp(8);
            row.AddView(btn, btnParams);
        }
    }

    private Button CreateButton(string text, string bgHex, string fgHex, float textSize, Action<View> onClick)
    {
        var btn = new Button(this)
        {
            Text = text,
            TextSize = textSize
        };
        btn.SetIncludeFontPadding(false);
        btn.SetAllCaps(false);
        btn.SetPadding(Dp(4), 0, Dp(4), 0);
        btn.SetBackgroundColor(Color.ParseColor(bgHex));
        btn.SetTextColor(Color.ParseColor(fgHex));
        btn.Click += (_, _) => onClick(btn);
        return btn;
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
            _currentInput += digit;
        }
        _displayView.Text = _currentInput;
    }

    private void AppendDecimal()
    {
        if (_resetNextInput)
        {
            _currentInput = "0,";
            _resetNextInput = false;
        }
        else if (!_currentInput.Contains(',') && !_currentInput.Contains('.'))
        {
            _currentInput += ",";
        }
        _displayView.Text = _currentInput;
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
            _currentInput = _currentInput[..^1];
        }
        _displayView.Text = _currentInput;
    }

    private void ClearEntry()
    {
        _currentInput = "0";
        _resetNextInput = true;
        _displayView.Text = "0";
    }

    private void ClearAll()
    {
        _accumulator = null;
        _pendingOp = null;
        _currentInput = "0";
        _resetNextInput = true;
        _displayView.Text = "0";
    }

    private void InsertConstant(double value, string symbol)
    {
        _currentInput = FormatValue(value);
        _exprView.Text = symbol;
        _resetNextInput = true;
        _displayView.Text = _currentInput;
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
        _displayView.Text = FormatValue(_accumulator.Value);
    }

    private void EvaluateEquals()
    {
        if (_pendingOp is null || _accumulator is null) return;

        var rhs = ParseInput(_currentInput);
        var result = ComputeBinary(_accumulator.Value, rhs, _pendingOp);

        _exprView.Text = $"{FormatValue(_accumulator.Value)} {SymbolForOp(_pendingOp)} {FormatValue(rhs)} =";
        _currentInput = FormatValue(result);
        _displayView.Text = _currentInput;
        _accumulator = null;
        _pendingOp = null;
        _resetNextInput = true;
    }

    private void ApplyUnary(string fn)
    {
        var x = ParseInput(_currentInput);
        var angle = DegreesMode ? x * Math.PI / 180.0 : x;

        double result = fn switch
        {
            "sin"    => Math.Sin(angle),
            "cos"    => Math.Cos(angle),
            "tan"    => Math.Abs(Math.Cos(angle)) < 1e-15 ? double.NaN : Math.Tan(angle),
            "sqrt"   => x < 0 ? double.NaN : Math.Sqrt(x),
            "log10"  => x <= 0 ? double.NaN : Math.Log10(x),
            "ln"     => x <= 0 ? double.NaN : Math.Log(x),
            "square" => x * x,
            "inv"    => x == 0 ? double.NaN : 1.0 / x,
            "abs"    => Math.Abs(x),
            _        => x
        };

        _exprView.Text = $"{fn}({FormatValue(x)})";
        _currentInput = FormatValue(result);
        _displayView.Text = _currentInput;
        _resetNextInput = true;
    }

    private double ComputeBinary(double left, double right, string op)
    {
        if (op == "^")
            return Math.Pow(left, right);

        try
        {
            return _engine.CalculateBasic(left, right, op);
        }
        catch
        {
            return double.NaN;
        }
    }

    private static double ParseInput(string raw)
    {
        var normalized = raw.Replace(',', '.').Trim();
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v
            : 0d;
    }

    private string FormatValue(double val)
    {
        if (double.IsNaN(val) || double.IsInfinity(val))
            return "Erro";

        var formatted = _engine.FormatNumber(val);
        return formatted.Replace('.', ',');
    }

    private static string SymbolForOp(string op) => op switch
    {
        "/" => "÷",
        "*" => "×",
        "-" => "−",
        "^" => "^",
        _   => op
    };

    private int GetStatusBarHeight()
    {
        int resourceId = Resources!.GetIdentifier("status_bar_height", "dimen", "android");
        return resourceId > 0 ? Resources.GetDimensionPixelSize(resourceId) : Dp(24);
    }

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density);
}
