// Plays one effect on the real keyboard and reports how regular the frames were:
//   dotnet run --project tools/Luminator.Play -c Release -- ocean 60
using Luminator.Core.Effects;
using Luminator.Core.Engine;

var info = EffectCatalog.All.FirstOrDefault(e => e.Id == args.FirstOrDefault());
if (info is null || !double.TryParse(args.ElementAtOrDefault(1) ?? "60", out double seconds))
{
    Console.WriteLine($"Usage: Luminator.Play <{string.Join('|', EffectCatalog.All.Select(e => e.Id))}> [seconds]");
    return 1;
}

var gaps = new List<double>();
using (var engine = new LightingEngine(info, new EffectSettings()))
{
    engine.FrameShown += gaps.Add;
    engine.Start();
    Console.WriteLine($"{info.Name}, {seconds} s");
    Thread.Sleep(TimeSpan.FromSeconds(seconds));
    Console.WriteLine($"state: {engine.State}");
}
if (gaps.Count < 60) return 1;
var sorted = gaps.Skip(30).Order().ToList();
double At(double share) => sorted[(int)((sorted.Count - 1) * share)];
Console.WriteLine($"{gaps.Count / seconds:0} frames per second, ms between frames: median {At(0.5):0.0}, 99 % under {At(0.99):0.0}, worst {At(1):0.0}, over 33 ms: {sorted.Count(g => g > 33)}");
return 0;
