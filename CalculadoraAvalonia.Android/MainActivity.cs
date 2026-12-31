using Android.App;
using Android.OS;
using Android.Widget;
using CalculadoraAvalonia.Core;

namespace CalculadoraAvalonia.Android;

[Activity(Label = "Calculadora", MainLauncher = true)]
public class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var engine = new CalculatorEngine();
        var layout = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var tv = new TextView(this) { Text = $"Core OK: {engine.FormatNumber(engine.CalculateBasic(2, 3, "+"))}" };
        layout.AddView(tv);
        SetContentView(layout);
    }
}
