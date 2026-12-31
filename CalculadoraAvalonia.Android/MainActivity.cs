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

    private TextView _modeBadge = null!;
    private TextView _exprView = null!;
    private TextView _displayView = null!;
    private LinearLayout _scientificPanel = null!;
    private Button _modeToggleButton = null!;
    private Button _degRadButton = null!;

    private bool _scientificMode;
    private bool _degreesMode = true;

    private double? _accumulator;
    private string? _pendingOp;
    private bool _resetNextInput = true;
    private string _currentInput = "0";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        ActionBar?.Hide();

        var root = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent)
        };
        root.SetBackgroundColor(Color.ParseColor("#121417"));
        root.SetPadding(Dp(12), Dp(14), Dp(12), Dp(12));

        // Barra superior: status do modo + botões Científica/Básica e DEG/RAD
        var topBar = new LinearLayout(this)
        {
            Orientation = Orientation.Horizontal
        };
        topBar.SetGravity(GravityFlags.CenterVertical);
        topBar.SetPadding(Dp(4), Dp(4), Dp(4), Dp(10));

        _modeBadge = new TextView(this)
        {
            Text = "BÁSICO • DEG",
            TextSize = 13f
        };
        _modeBadge.SetTextColor(Color.ParseColor("#9AA5B1"));
        topBar.AddView(_modeBadge, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        _modeToggleButton = CreateActionButton("Científica", "#1F2937", "#E5E7EB", _ =>
        {
            _scientificMode = !_scientificMode;
            _scientificPanel.Visibility = _scientificMode ? ViewStates.Visible : ViewStates.Gone;
            _modeToggleButton.Text = _scientificMode ? "Básica" : "Científica";
            RefreshBadge();
        });
        _modeToggleButton.TextSize = 14f;
        _modeToggleButton.SetPadding(Dp(12), 0, Dp(12), 0);
        topBar.AddView(_modeToggleButton, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(40)));

        _degRadButton = CreateActionButton("DEG", "#1F2937", "#93C5FD", _ =>
        {
            _degreesMode = !_degreesMode;
            _degRadButton.Text = _degreesMode ? "DEG" : "RAD";
            RefreshBadge();
        });
        _degRadButton.TextSize = 14f;
        _degRadButton.SetPadding(Dp(12), 0, Dp(12), 0);
        var degParams = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(40));
        degParams.LeftMargin = Dp(8);
        topBar.AddView(_degRadButton, degParams);

        root.AddView(topBar);

        // Visor de expressão e resultado
        _exprView = new TextView(this)
        {
            Text = "",
            TextSize = 16f,
            Gravity = GravityFlags.End
        };
        _exprView.SetTextColor(Color.ParseColor("#7B8794"));
        _exprView.SetPadding(0, Dp(2), Dp(4), 0);
        root.AddView(_exprView);

        _displayView = new TextView(this)
        {
            Text = "0",
            TextSize = 44f,
            Gravity = GravityFlags.End,
            Ellipsize = TextUtils.TruncateAt.Start
        };
        _displayView.SetMaxLines(1);
        _displayView.SetTextColor(Color.White);
        _displayView.SetPadding(0, Dp(4), Dp(4), Dp(14));
        root.AddView(_displayView);

        // Painel científico (oculto por padrão; aparece ao tocar em "Científica")
        _scientificPanel = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            Visibility = ViewStates.Gone
        };
        _scientificPanel.SetPadding(0, 0, 0, Dp(6));

        AddButtonRow(_scientificPanel, new[]
        {
            ("sin", "#1E293B", "#E2E8F0", (Action)(() => ApplyUnary("sin"))),
            ("cos", "#1E293B", "#E2E8F0", () => ApplyUnary("cos")),
            ("tan", "#1E293B", "#E2E8F0", () => ApplyUnary("tan")),
            ("√",   "#1E293B", "#E2E8F0", () => ApplyUnary("sqrt")),
            ("π",   "#1E293B", "#93C5FD", () => InsertConstant(Math.PI, "π"))
        });

        AddButtonRow(_scientificPanel, new[]
        {
            ("log", "#1E293B", "#E2E8F0", (Action)(() => ApplyUnary("log10"))),
            ("ln",  "#1E293B", "#E2E8F0", () => ApplyUnary("ln")),
            ("x²",  "#1E293B", "#E2E8F0", () => ApplyUnary("square")),
            ("1/x", "#1E293B", "#E2E8F0", () => ApplyUnary("inv")),
            ("e",   "#1E293B", "#93C5FD", () => InsertConstant(Math.E, "e"))
        });

        root.AddView(_scientificPanel);

        // Grade principal (sem botão ±)
        var keypad = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                0,
                1f)
        };

        AddButtonRow(keypad, new[]
        {
            ("C",   "#374151", "#FCA5A5", (Action)ClearAll),
            ("CE",  "#374151", "#FDE68A", ClearEntry),
            ("⌫",   "#374151", "#E5E7EB", Backspace),
            ("÷",   "#D97706", "#FFFFFF", () => SetOperator("/"))
        }, weight: 1f);

        AddButtonRow(keypad, new[]
        {
            ("7",   "#1F2937", "#FFFFFF", (Action)(() => AppendDigit("7"))),
            ("8",   "#1F2937", "#FFFFFF", () => AppendDigit("8")),
            ("9",   "#1F2937", "#FFFFFF", () => AppendDigit("9")),
            ("×",   "#D97706", "#FFFFFF", () => SetOperator("*"))
        }, weight: 1f);

        AddButtonRow(keypad, new[]
        {
            ("4",   "#1F2937", "#FFFFFF", (Action)(() => AppendDigit("4"))),
            ("5",   "#1F2937", "#FFFFFF", () => AppendDigit("5")),
            ("6",   "#1F2937", "#FFFFFF", () => AppendDigit("6")),
            ("−",   "#D97706", "#FFFFFF", () => SetOperator("-"))
        }, weight: 1f);

        AddButtonRow(keypad, new[]
        {
            ("1",   "#1F2937", "#FFFFFF", (Action)(() => AppendDigit("1"))),
            ("2",   "#1F2937", "#FFFFFF", () => AppendDigit("2")),
            ("3",   "#1F2937", "#FFFFFF", () => AppendDigit("3")),
            ("+",   "#D97706", "#FFFFFF", () => SetOperator("+"))
        }, weight: 1f);

        // Última linha: 0 ocupa 2 colunas, , e = ocupam 1 cada (sem ±)
        var lastRow = new LinearLayout(this)
        {
            Orientation = Orientation.Horizontal
        };
        var lastRowParams = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f);
        keypad.AddView(lastRow, lastRowParams);

        var zeroBtn = CreateActionButton("0", "#1F2937", "#FFFFFF", _ => AppendDigit("0"));
        lastRow.AddView(zeroBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 2f));

        var commaBtn = CreateActionButton(",", "#1F2937", "#E5E7EB", _ => AppendDecimal());
        var commaParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1f);
        commaParams.LeftMargin = Dp(8);
        lastRow.AddView(commaBtn, commaParams);

        var equalsBtn = CreateActionButton("=", "#2563EB", "#FFFFFF", _ => EvaluateEquals());
        var equalsParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1f);
        equalsParams.LeftMargin = Dp(8);
        lastRow.AddView(equalsBtn, equalsParams);

        root.AddView(keypad);
        SetContentView(root);
        RefreshBadge();
    }

    private void RefreshBadge()
    {
        var modo = _scientificMode ? "CIENTÍFICO" : "BÁSICO";
        var ang = _degreesMode ? "DEG" : "RAD";
        _modeBadge.Text = $"{modo} • {ang}";
    }

    private void AddButtonRow(LinearLayout parent, (string Label, string Bg, string Fg, Action OnClick)[] buttons, float weight = 0f)
    {
        var row = new LinearLayout(this)
        {
            Orientation = Orientation.Horizontal
        };
        var rowParams = weight > 0f
            ? new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, weight)
            : new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(50));
        rowParams.BottomMargin = Dp(8);
        parent.AddView(row, rowParams);

        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, bg, fg, onClick) = buttons[i];
            var btn = CreateActionButton(label, bg, fg, _ => onClick());
            var btnParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1f);
            if (i > 0) btnParams.LeftMargin = Dp(8);
            row.AddView(btn, btnParams);
        }
    }

    private Button CreateActionButton(string text, string bgHex, string fgHex, Action<View> onClick)
    {
        var btn = new Button(this)
        {
            Text = text,
            TextSize = 20f
        };
        btn.SetAllCaps(false);
        btn.SetBackgroundColor(Color.ParseColor(bgHex));
        btn.SetTextColor(Color.ParseColor(fgHex));
        btn.Click += (_, _) => onClick(btn);
        return btn;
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
        _exprView.Text = "";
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
        var angle = _degreesMode ? x * Math.PI / 180.0 : x;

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
            _        => x
        };

        _exprView.Text = $"{fn}({FormatValue(x)})";
        _currentInput = FormatValue(result);
        _displayView.Text = _currentInput;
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
        _   => op
    };

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density);
}
