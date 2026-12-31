using System;
using System.Globalization;

namespace CalculadoraAvalonia.Core;

public enum CalcMode
{
    Basic,
    Scientific,
    Degrees
}

public sealed class CalculatorEngine
{
    public bool UseDegreesForTrig { get; set; }

    public double CalculateBasic(double a, double b, string op) => op switch
    {
        "+" => a + b,
        "-" => a - b,
        "*" => a * b,
        "/" => b == 0 ? throw new DivideByZeroException("Divisão por zero.") : a / b,
        _ => b
    };

    public double ScientificUnary(double x, string func) => func switch
    {
        "sin" => Math.Sin(ToRadians(x)),
        "cos" => Math.Cos(ToRadians(x)),
        "tan" => Math.Tan(ToRadians(x)),
        "sqrt" => x < 0 ? throw new ArgumentException("Raiz de número negativo.") : Math.Sqrt(x),
        "log" => x <= 0 ? throw new ArgumentException("Logaritmo indefinido.") : Math.Log10(x),
        "ln" => x <= 0 ? throw new ArgumentException("Ln indefinido.") : Math.Log(x),
        "x2" => x * x,
        _ => x
    };

    public string DecimalToDms(double decimalDegrees)
    {
        double sign = decimalDegrees < 0 ? -1 : 1;
        double abs = Math.Abs(decimalDegrees);

        int deg = (int)Math.Floor(abs);
        double remMin = (abs - deg) * 60.0;
        int min = (int)Math.Floor(remMin);
        double sec = (remMin - min) * 60.0;

        return $"{(sign < 0 ? "-" : "")}{deg}° {min}' {sec:0.##}\"";
    }

    public double DmsToDecimal(int degrees, int minutes, double seconds)
    {
        double sign = degrees < 0 ? -1 : 1;
        return sign * (Math.Abs(degrees) + minutes / 60.0 + seconds / 3600.0);
    }

    public double DegToRad(double deg) => deg * Math.PI / 180.0;
    public double RadToDeg(double rad) => rad * 180.0 / Math.PI;

    private double ToRadians(double angle) => UseDegreesForTrig ? DegToRad(angle) : angle;

    public string FormatNumber(double value) => value.ToString("G12", CultureInfo.InvariantCulture);
}
