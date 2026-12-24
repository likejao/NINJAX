global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Net;
global using System.Net.Http;
global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Threading;
global using System.Threading.Tasks;

using System.Security.Cryptography;
using Bloxstrap.Core;

int passed = 0, failed = 0;
string root = Path.Combine(Path.GetTempPath(), "ninjax-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);

async Task Test(string name, Func<Task> body)
{
    try { await body(); passed++; Console.WriteLine($"  OK     {name}"); }
    catch (Exception ex) { failed++; Console.WriteLine($"  FALHOU {name}: {ex.GetType().Name}: {ex.Message}"); }
}
Task TestSync(string name, Action body) => Test(name, () => { body(); return Task.CompletedTask; });
void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"esperado '{expected}', veio '{actual}'"); }
void True(bool value, string why) { if (!value) throw new Exception(why); }
async Task<T> Throws<T>(Func<Task> body) where T : Exception
{
    try { await body(); } catch (T ex) { return ex; }
    throw new Exception($"deveria lançar {typeof(T).Name}");
}

// ---------- download ----------
byte[] data = RandomNumberGenerator.GetBytes(3_000_000);
string md5 = Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant();

PackageDownloader Make(FakeServer server, int stallMs = 2000) => new(new HttpClient(server), _ => { })
    { RetryDelay = TimeSpan.FromMilliseconds(1), StallTimeout = TimeSpan.FromMilliseconds(stallMs) };

await Test("baixa, confere e soma os bytes", async () =>
{
    string dest = Path.Combine(root, "a"); long bytes = 0;
    await Make(new FakeServer(_ => FakeServer.Ok(data))).DownloadAsync("https://x/a", dest, md5, x => bytes += x, default);
    True(File.ReadAllBytes(dest).SequenceEqual(data), "conteúdo diferente");
    Equal((long)data.Length, bytes);
    True(!File.Exists(dest + ".part"), "sobrou .part");
});
await Test("arquivo corrompido uma vez: tenta de novo e dá certo", async () =>
{
    string dest = Path.Combine(root, "b"); long bytes = 0;
    var server = new FakeServer(n => FakeServer.Ok(n == 1 ? data[..^10] : data));
    await Make(server).DownloadAsync("https://x/b", dest, md5, x => bytes += x, default);
    Equal(2, server.Requests.Count); Equal((long)data.Length, bytes);
});
await Test("corrompido sempre: falha e não deixa arquivo", async () =>
{
    string dest = Path.Combine(root, "c"); long bytes = 0;
    var server = new FakeServer(_ => FakeServer.Ok(new byte[100]));
    await Throws<PackageChecksumException>(() => Make(server).DownloadAsync("https://x/c", dest, md5, x => bytes += x, default));
    Equal(5, server.Requests.Count); Equal(0L, bytes);
    True(!File.Exists(dest) && !File.Exists(dest + ".part"), "sobrou arquivo");
});
await Test("erro 503 é tratado como erro, não como pacote", async () =>
{
    string dest = Path.Combine(root, "d");
    var server = new FakeServer(n => n < 3 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("fora do ar") } : FakeServer.Ok(data));
    await Make(server).DownloadAsync("https://x/d", dest, md5, _ => { }, default);
    Equal(3, server.Requests.Count);
});
await Test("conexão travada no meio: desiste e tenta de novo", async () =>
{
    string dest = Path.Combine(root, "e"); long bytes = 0;
    var server = new FakeServer(n => n == 1 ? FakeServer.Stream(new BadStream(data, 200_000, hang: true)) : FakeServer.Ok(data));
    await Make(server, 200).DownloadAsync("https://x/e", dest, md5, x => bytes += x, default);
    Equal(2, server.Requests.Count); Equal((long)data.Length, bytes);
});
await Test("conexão cortada: segunda tentativa vai por HTTP", async () =>
{
    string dest = Path.Combine(root, "f");
    var server = new FakeServer(n => n == 1 ? FakeServer.Stream(new BadStream(data, 200_000, hang: false)) : FakeServer.Ok(data));
    await Make(server).DownloadAsync("https://x/f", dest, md5, _ => { }, default);
    Equal("http://x/f", server.Requests[1]);
});
await Test("cancelar no meio para na hora e limpa", async () =>
{
    string dest = Path.Combine(root, "g"); long bytes = 0;
    using var cts = new CancellationTokenSource(100);
    var server = new FakeServer(_ => FakeServer.Stream(new BadStream(data, 200_000, hang: true)));
    await Throws<OperationCanceledException>(() => Make(server, 60000).DownloadAsync("https://x/g", dest, md5, x => bytes += x, cts.Token));
    Equal(1, server.Requests.Count); Equal(0L, bytes); True(!File.Exists(dest + ".part"), "sobrou .part");
});

// ---------- gravação segura ----------
await TestSync("gravação mantém cópia da última versão e não deixa temporário", () =>
{
    string path = Path.Combine(root, "cfg", "Settings.json"), backups = Path.Combine(root, "cfg", "Backups");
    SafeFile.Write(path, "um", backups); SafeFile.Write(path, "dois", backups);
    Equal("dois", File.ReadAllText(path)); Equal("dois", File.ReadAllText(SafeFile.GetBackupPath(path, backups)));
    Equal(0, Directory.GetFiles(backups, "*.tmp").Length);
});

// ---------- flags ----------
await TestSync("lista oficial tem 18 flags e diferencia maiúsculas", () =>
{
    Equal(18, FlagAllowlist.Names.Count); True(FlagAllowlist.IsAccepted("FFlagDebugSkyGray"), "deveria aceitar");
    True(!FlagAllowlist.IsAccepted("fflagdebugskygray") && !FlagAllowlist.IsAccepted("DFIntTaskSchedulerTargetFps"), "não deveria aceitar");
});
await TestSync("perfis prontos só usam flags aceitas e controladas", () =>
{
    foreach (var profile in Enum.GetValues<GraphicsProfile>())
        foreach (string name in GraphicsProfiles.Get(profile).Keys)
            True(FlagAllowlist.IsAccepted(name) && GraphicsProfiles.ManagedFlags.Contains(name), $"{profile}: {name}");
});
await TestSync("perfil salvo volta igual, com acento no nome", () =>
{
    var store = new FlagProfileStore(Path.Combine(root, "perfis"));
    store.Save("Configuração PvP", new Dictionary<string, object> { ["FFlagX"] = "True", ["FIntY"] = 3 });
    Equal("Configuração PvP", store.List().Single());
    var flags = store.Load("Configuração PvP"); Equal("True", (string)flags["FFlagX"]); Equal("3", (string)flags["FIntY"]);
    store.Delete("Configuração PvP"); Equal(0, store.List().Count);
});
await TestSync("nome de perfil perigoso é recusado", () =>
{
    foreach (string name in new[] { "", " ", "..", "../fora", @"..\fora", "a/b", "CON", "nul.txt", "a:b", "fim.", " x", new string('a', 61) })
        True(!FlagProfileStore.IsValidName(name), $"aceitou '{name}'");
});

await TestSync("histórico soma tempo, partidas e teleportes", () =>
{
    string dir = Path.Combine(root, "hist"); var history = new PlayHistory(Path.Combine(dir, "h.json"), Path.Combine(dir, "Backups")); var start = new DateTime(2026, 12, 23, 5, 0, 0, DateTimeKind.Utc);
    history.Add(10, 100, start, start.AddMinutes(30), false); history.Add(10, 101, start.AddMinutes(30), start.AddMinutes(50), true); history.Add(10, 100, start.AddHours(2), start.AddHours(3), false);
    history.Add(20, 200, start, start.AddMinutes(5), true); history.Add(0, 1, start, start.AddHours(1), false); history.Add(30, 300, start, start.AddMinutes(-1), false);
    var games = history.Load(); Equal(2, games.Count); Equal(110 * 60d, games[0].TotalSeconds); Equal(2, games[0].Sessions); Equal(1, games[1].Sessions);
    history.SetDetails(10, "Jogo", 999); Equal("Jogo", history.Load()[0].Name); Equal(999L, history.Load()[0].PlaceId); Equal(110 * 60d, history.Load()[0].TotalSeconds);
    File.WriteAllText(Path.Combine(dir, "h.json"), "{quebrado"); Equal(2, history.Load().Count);
    history.Clear(); Equal(0, history.Load().Count);
});

// ---------- teclado ----------
const int Z = 'Z', A = 'A', D = 'D', X = 'X', F8 = 0x77, Win = 0x5B;
KeyboardConfig Keys(params KeyMacro[] macros) => new() { Enabled = true, Macros = macros.ToList() };
// roda uma sequência e devolve o que o jogo enxerga: "+Z" aperta, "-Z" solta
string Play(KeyboardRules rules, bool active, params (int key, bool down)[] events)
{
    var seen = new List<string>();
    foreach (var (key, down) in events)
    {
        var output = new List<KeyCommand>();
        bool swallow = rules.Process(key, down, active, false, output);
        foreach (var command in output)
            seen.AddRange(command switch
            {
                SendStrokes s => s.Strokes.Select(x => (x.Down ? "+" : "-") + (char)x.Key),
                StartTaps s => new[] { $"inicia({(char)s.Key},{s.Count},{s.IntervalMs})" },
                StopTaps s => new[] { $"para({(char)s.Key})" },
                StartCombo s => new[] { $"combo({s.Combo.Name})" },
                StopCombo s => new[] { $"fim({s.Trigger})" },
                _ => throw new Exception()
            });
        if (!swallow) seen.Add((down ? "+" : "-") + (char)key);
    }
    return string.Join(" ", seen);
}
await TestSync("boost tap: 1 aperto vira exatamente 30, e termina solto", () =>
{
    var rules = new KeyboardRules(Keys(new KeyMacro { Key = Z, Count = 30 }));
    var seen = Play(rules, true, (Z, true), (Z, true), (Z, true), (Z, false)).Split(' ');
    Equal(30, seen.Count(x => x == "+Z")); Equal(30, seen.Count(x => x == "-Z")); Equal("-Z", seen[^1]);
    for (int i = 0; i < seen.Length; i++) Equal(i % 2 == 0 ? "+Z" : "-Z", seen[i]);
});
await TestSync("fora do Roblox a tecla sai normal", () => Equal("+Z -Z", Play(new(Keys(new KeyMacro { Key = Z, Count = 30 })), false, (Z, true), (Z, false))));
await TestSync("tecla sem macro não muda, e várias macros convivem", () =>
{
    var rules = new KeyboardRules(Keys(new KeyMacro { Key = Z, Count = 2 }, new KeyMacro { Key = X, Count = 3 }));
    Equal("+D -D +Z -Z +Z +X -X +X -X +X -X -Z", Play(rules, true, (D, true), (D, false), (Z, true), (X, true), (X, false), (Z, false)));
});
await TestSync("Ctrl+Z continua sendo Ctrl+Z", () => True(!new KeyboardRules(Keys(new KeyMacro { Key = Z })).Process(Z, true, true, true, new()), "engoliu o atalho"));
await TestSync("sair do jogo com a tecla apertada não deixa nada preso", () =>
{
    var rules = new KeyboardRules(Keys(new KeyMacro { Key = Z, Count = 1 }, new KeyMacro { Key = X, Action = KeyMacroAction.ToggleHold }));
    Equal("+Z +X", Play(rules, true, (Z, true), (X, true), (X, false)));
    var output = new List<KeyCommand>(); rules.ReleaseAll(output);
    Equal("Z,X", string.Join(",", output.Cast<SendStrokes>().Select(x => (char)x.Strokes.Single(y => !y.Down).Key)));
    Equal("", Play(rules, false, (Z, false))); Equal("+Z -Z", Play(rules, false, (Z, true), (Z, false)));
});
await TestSync("repetição, travar e trocar tecla", () =>
{
    Equal("inicia(Z,0,1) para(Z)", Play(new(Keys(new KeyMacro { Key = Z, Action = KeyMacroAction.RapidFire })), true, (Z, true), (Z, true), (Z, false)));
    Equal("inicia(Z,20,5) para(Z)", Play(new(Keys(new KeyMacro { Key = Z, IntervalMs = 5 })), true, (Z, true), (Z, false)));
    Equal("+Z -Z", Play(new(Keys(new KeyMacro { Key = Z, Action = KeyMacroAction.ToggleHold })), true, (Z, true), (Z, false), (Z, true), (Z, false)));
    Equal("+X -X", Play(new(Keys(new KeyMacro { Key = Z, Action = KeyMacroAction.Remap, TargetKey = X })), true, (Z, true), (Z, false)));
});
await TestSync("snap tap: a última direção vence e a primeira volta", () =>
{
    var config = Keys(); config.SnapTapHorizontal = true;
    Equal("+A -A +D -D +A -A", Play(new(config), true, (A, true), (D, true), (A, true), (D, false), (A, false)));
    Equal("+A -A +D -D", Play(new(config), true, (A, true), (D, true), (A, false), (D, false)));
    Equal("+A +D -A -D", Play(new(config), false, (A, true), (D, true), (A, false), (D, false)));
});
await TestSync("tecla de pausa e tecla Windows", () =>
{
    var config = Keys(new KeyMacro { Key = Z, Count = 2 }); config.BlockWindowsKey = true; var rules = new KeyboardRules(config);
    Equal("", Play(rules, true, (Win, true), (Win, false), (F8, true), (F8, true), (F8, false))); True(rules.Paused, "deveria pausar");
    Equal("+Z -Z", Play(rules, true, (Z, true), (Z, false)));
    Equal("+Z -Z +Z -Z", Play(rules, true, (F8, true), (F8, false), (Z, true), (Z, false)));
});
await TestSync("configuração absurda é corrigida", () =>
{
    var clean = Keys(new KeyMacro { Key = Z, Count = 999999, IntervalMs = -5 }, new KeyMacro { Key = Z }, new KeyMacro { Key = Win }, new KeyMacro { Key = X, Action = KeyMacroAction.Remap }, new KeyMacro { Key = 0x12 }).Sanitize();
    Equal(1, clean.Macros.Count); Equal(50, clean.Macros[0].Count); Equal(0, clean.Macros[0].IntervalMs);
});

// ---------- 1.5.0: combos ----------
const int F = 'F', C = 'C', G = 'G', One = '1', Click = 1, Mouse4 = 5, Mouse5 = 6, Shift = 0xA0, Caps = 0x14;
KeyCombo Combo(string name, int trigger, KeyComboMode mode, params int[] keys) => new() { Name = name, Trigger = trigger, Mode = mode, Steps = keys.Select(x => new KeyComboStep { Key = x }).ToList() };
KeyboardConfig Combos(params KeyCombo[] combos) => new() { Enabled = true, Combos = combos.ToList() };
string Script(KeyCombo combo, int tapMs) => String.Join(' ', ComboScript.Build(combo, tapMs).Select(x => (x.Key == 0 ? "espera" : (x.Down ? "+" : "-") + (x.Key == Click ? "clique" : ((char)x.Key).ToString())) + (x.WaitMs == 0 ? "" : $":{x.WaitMs}")));

await TestSync("combo: um por clique, e o gatilho não chega ao jogo", () =>
{
    var rules = new KeyboardRules(Combos(Combo("anti ken", Mouse4, KeyComboMode.Once, Click, One, C)));
    Equal("combo(anti ken) combo(anti ken)", Play(rules, true, (Mouse4, true), (Mouse4, true), (Mouse4, false), (Mouse4, true), (Mouse4, false)));
});
await TestSync("combo: repete enquanto segura e para ao soltar", () =>
    Equal($"combo(FZ) fim({Caps})", Play(new(Combos(Combo("FZ", Caps, KeyComboMode.WhileHeld, F, Z))), true, (Caps, true), (Caps, true), (Caps, false))));
await TestSync("combo: liga num aperto e desliga no outro", () =>
    Equal($"combo(auto) fim({G}) combo(auto)", Play(new(Combos(Combo("auto", G, KeyComboMode.Toggle, Click))), true, (G, true), (G, false), (G, true), (G, false), (G, true), (G, false))));
await TestSync("combo: fora do jogo, desligado ou com Ctrl a tecla sai normal", () =>
{
    var combo = Combo("FX", G, KeyComboMode.Once, F, X);
    Equal("+G -G", Play(new(Combos(combo)), false, (G, true), (G, false)));
    True(!new KeyboardRules(Combos(combo)).Process(G, true, true, true, new()), "engoliu o atalho");
    combo.Enabled = false; Equal("+G -G", Play(new(Combos(combo)), true, (G, true), (G, false)));
    combo.Enabled = true; combo.Steps.Clear(); Equal("+G -G", Play(new(Combos(combo)), true, (G, true), (G, false)));
});
await TestSync("combo: sair do jogo encerra o que repete", () =>
{
    var rules = new KeyboardRules(Combos(Combo("a", G, KeyComboMode.WhileHeld, F), Combo("b", Mouse5, KeyComboMode.Toggle, Click), Combo("c", Shift, KeyComboMode.Once, F)));
    Equal("combo(a) combo(b) combo(c)", Play(rules, true, (G, true), (Mouse5, true), (Mouse5, false), (Shift, true)));
    var output = new List<KeyCommand>(); rules.ReleaseAll(output);
    Equal($"{G} {Mouse5}", String.Join(' ', output.Cast<StopCombo>().Select(x => x.Trigger).OrderDescending()));
    Equal("", Play(rules, false, (G, false), (Shift, false))); Equal("combo(b)", Play(rules, true, (Mouse5, true), (Mouse5, false)));
});
await TestSync("macro desligada não age", () => Equal("+Z -Z", Play(new(Keys(new KeyMacro { Key = Z, Enabled = false })), true, (Z, true), (Z, false))));
await TestSync("combo: ordem, repetições e tempos saem como foram pedidos", () =>
{
    var combo = Combo("FX", G, KeyComboMode.Once, F, X); combo.Steps[0].Count = 2; combo.IntervalMs = 5;
    Equal("+F:1 -F:5 +F:1 -F:5 +X:1 -X:5", Script(combo, 1));
    combo.Steps = new() { new() { Key = Click }, new() { WaitMs = 300 }, new() { Key = C } }; combo.IntervalMs = 0;
    Equal("+clique:2 -clique espera:300 +C:2 -C", Script(combo, 2));
});
await TestSync("combo absurdo no arquivo é corrigido", () =>
{
    var bad = Combo(new string('n', 500), Mouse4, (KeyComboMode)77, F, 0x5B, 0, Click); bad.IntervalMs = -9; bad.Steps[0].Count = 9999; bad.Steps.AddRange(Enumerable.Range(0, 100).Select(_ => new KeyComboStep { Key = Z }));
    var config = Combos(bad, Combo("mesmo gatilho", Mouse4, KeyComboMode.Once, F), Combo("clique esquerdo", Click, KeyComboMode.Once, F), Combo("tecla já usada", X, KeyComboMode.Once, F), Combo("vazio", 0, KeyComboMode.Once, F));
    config.Macros.Add(new KeyMacro { Key = X }); config.TapMs = 99999; config.Combos.Add(null!);
    var clean = config.Sanitize();
    Equal(1, clean.Combos.Count); var c = clean.Combos[0]; Equal(KeyComboMode.Once, c.Mode); Equal(0, c.IntervalMs); Equal(50, c.Steps[0].Count); Equal(20, c.Steps.Count); True(c.Name.Length <= 40, "nome"); True(c.Steps.All(x => x.Key != 0x5B), "passo proibido"); Equal(100, clean.TapMs);
});
await TestSync("pacote do Blox Fruits: os combos e delays do print", () =>
{
    string Steps(KeyCombo c) => String.Join('>', c.Steps.Select(x => (x.Key == Click ? "clique" : ((char)x.Key).ToString()) + (x.Count > 1 ? "x" + x.Count : "")));
    Equal("Anti Ken|5|Once|10|clique>1>C|True; C Long|160|Once|1|F>1>C|False; FZ|20|WhileHeld|10|F>F>Z>Z|True; FX|71|Once|1|Fx3>Xx9|True; Spam de R|6|WhileHeld|10|R|True; Auto clique|117|Toggle|50|clique|False",
        String.Join("; ", BloxFruitsPack.CreateCombos().Select(x => $"{x.Name}|{x.Trigger}|{x.Mode}|{x.IntervalMs}|{Steps(x)}|{x.Enabled}")));
    Equal("Z1 X2 C3 F1 T3 E5", String.Join(' ', BloxFruitsPack.CreateKeys().Select(x => $"{(char)x.Key}{x.IntervalMs}"))); True(BloxFruitsPack.CreateKeys().All(x => x.Action == KeyMacroAction.RapidFire), "ação");
});
await TestSync("pacote do Blox Fruits: não apaga o que a pessoa já tinha, e avisa das teclas repetidas", () =>
{
    var config = Keys(new KeyMacro { Key = Z, Count = 20 }, new KeyMacro { Key = 'Q', Count = 5 }); config.Combos.Add(Combo("meu", G, KeyComboMode.Once, Z)); config.Combos.Add(Combo("outro", 'H', KeyComboMode.Once, Z));
    Equal("G Z", String.Join(' ', BloxFruitsPack.GetConflicts(config).Select(x => (char)x).Order()));
    BloxFruitsPack.Apply(config); var clean = config.Sanitize();
    Equal("Q Z X C F T E", String.Join(' ', config.Macros.OrderBy(x => x.Key == 'Q' ? 0 : 1).Select(x => (char)x.Key))); Equal(KeyMacroAction.RapidFire, config.Macros.Single(x => x.Key == Z).Action);
    True(config.Combos.Any(x => x.Name == "outro") && config.Combos.All(x => x.Name != "meu"), "combos"); Equal(7, config.Combos.Count); Equal(5, clean.Combos.Count(x => x.Enabled)); Equal(0, BloxFruitsPack.GetConflicts(config).Count);
    config.Combos.Single(x => x.Name == "FZ").IntervalMs = 99; BloxFruitsPack.Apply(config); Equal(7, config.Combos.Count); Equal(10, config.Combos.Single(x => x.Name == "FZ").IntervalMs);
});
await TestSync("medidor de intervalo: média dos últimos toques", () =>
{
    var meter = new IntervalMeter(); Equal<double?>(null, meter.AverageMs); meter.Tap(100); Equal<double?>(null, meter.AverageMs); meter.Tap(102); meter.Tap(106); Equal<double?>(3, meter.AverageMs);
    for (int i = 0; i < 500; i++) meter.Tap(1000 + i * 2); Equal<double?>(2, meter.AverageMs); meter.Reset(); Equal<double?>(null, meter.AverageMs);
});

// ---------- 1.5.0: servidor privado ----------
const string ShareCode = "0a1b2c3d4e5f60718293a4b5c6d7e8f9";
await TestSync("link de servidor privado em todos os formatos", () =>
{
    string share = $"roblox://navigation/share_links?code={ShareCode}&type=Server", old = "roblox://experiences/start?placeId=2753915549&linkCode=12345678901234567890";
    foreach (string text in new[] { $"https://www.roblox.com/share?code={ShareCode}&type=Server", $"  roblox.com/share?type=Server&code={ShareCode} ", $"https://www.roblox.com/share-links?code={ShareCode}&type=Server", $"https://www.roblox.com/pt/share?code={ShareCode}&type=Server",
        $"entra aí mano: https://www.roblox.com/share?code={ShareCode}&type=Server#ancora valeu", share, $"https://ro.blox.com/Ebh5?pid=share&is_retargeting=true&af_dp=roblox%3A%2F%2Fnavigation%2Fshare_links%3Fcode%3D{ShareCode}%26type%3DServer&af_web_dp=https%3A%2F%2Fwww.roblox.com%2Fshare-links" })
        Equal(share, PrivateServerLink.Parse(text)?.LaunchUri);
    foreach (string text in new[] { "https://www.roblox.com/games/2753915549/Blox-Fruits?privateServerLinkCode=12345678901234567890", "https://www.roblox.com/pt/games/2753915549?privateServerLinkCode=12345678901234567890", "http://roblox.com/games/2753915549/DRACO-Blox-Fruits?foo=1&privateServerLinkCode=12345678901234567890",
        old, "roblox://placeId=2753915549&linkCode=12345678901234567890", "roblox-player:1+launchmode:play+gameinfo:SEGREDO+launchtime:1+placelauncherurl:https%3A%2F%2Fwww.roblox.com%2FGame%2FPlaceLauncher.ashx%3Frequest%3DRequestPrivateGame%26browserTrackerId%3D1%26placeId%3D2753915549%26accessCode%3D0a1b2c3d-0000-0000-0000-000000000000%26linkCode%3D12345678901234567890+browsertrackerid:1" })
        Equal(old, PrivateServerLink.Parse(text)?.LaunchUri);
});
await TestSync("o que não é link de servidor privado é recusado", () =>
{
    foreach (string? text in new[] { null, "", "oi", "https://www.roblox.com/games/2753915549/Blox-Fruits", $"https://www.roblox.com/share?code={ShareCode}&type=ExperienceInvite", $"https://fakeroblox.com/share?code={ShareCode}&type=Server", $"https://roblox.com.golpe.net/share?code={ShareCode}&type=Server", "https://www.roblox.com/share?type=Server",
        "https://www.roblox.com/games/2753915549/X?privateServerLinkCode=", "https://www.roblox.com/games/1/X?privateServerLinkCode=a\" --channel mau", "roblox://experiences/start?placeId=1800&gameInstanceId=11111111-2222-3333-4444-555555555555", "roblox-player:1+launchmode:play+placelauncherurl:https%3A%2F%2Fwww.roblox.com%2FGame%2FPlaceLauncher.ashx%3Frequest%3DRequestGame%26placeId%3D1800%26linkCode%3D" })
        Equal(null, PrivateServerLink.Parse(text));
});
await TestSync("recentes: ordem, jogo, nome próprio e apagar", () =>
{
    var store = new PrivateServers(Path.Combine(root, "ps", "PrivateServers.json"), Path.Combine(root, "ps", "bak")); var t = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
    PrivateServerLink a = new(0, ShareCode, true), b = new(2753915549, "111222333", false);
    store.Joined(a, t); store.Joined(b, t.AddMinutes(1)); store.Joined(a, t.AddMinutes(2)); Equal($"{a.Key} {b.Key}", String.Join(' ', store.Load().Select(x => x.GetLink().Key)));
    store.SetGame(a.Key, 2753915549, 994732206, "Blox Fruits", "job1"); store.Rename(a.Key, "  Treino do João  "); store.Joined(a, t.AddMinutes(3)); var x = store.Load()[0];
    Equal("Treino do João|Blox Fruits|994732206|2753915549", $"{x.Name}|{x.GameName}|{x.UniverseId}|{x.GamePlaceId}"); Equal(t.AddMinutes(3), x.LastJoinedUtc); store.Rename(a.Key, "   "); Equal(null, store.Load()[0].Name); store.Rename("não existe", "x");
    store.Remove(a.Key); Equal(b.Key, store.Load().Single().GetLink().Key); store.SetGame("não existe", 1, 1, "x", "y"); Equal(1, store.Load().Count);
});
await TestSync("recentes: o mesmo servidor por dois links vira um só", () =>
{
    var store = new PrivateServers(Path.Combine(root, "ps2", "PrivateServers.json"), Path.Combine(root, "ps2", "bak")); var t = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
    PrivateServerLink a = new(0, ShareCode, true), b = new(2753915549, "111222333", false);
    store.Joined(a, t); store.SetGame(a.Key, 9, 5, "Jogo", "job1"); store.Rename(a.Key, "Casa"); store.Joined(b, t.AddMinutes(1)); store.SetGame(b.Key, 9, 5, "Jogo", "job2"); Equal(2, store.Load().Count);
    store.Joined(b, t.AddMinutes(2)); store.SetGame(b.Key, 9, 5, "Jogo", "job1"); var x = store.Load().Single(); Equal(b.Key, x.GetLink().Key); Equal("Casa", x.Name);
});
await TestSync("recentes: tirar da lista dá para desfazer", () =>
{
    var store = new PrivateServers(Path.Combine(root, "ps4", "PrivateServers.json"), Path.Combine(root, "ps4", "bak")); var t = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
    PrivateServerLink a = new(0, ShareCode, true), b = new(2753915549, "111222333", false);
    store.Joined(a, t); store.Joined(b, t.AddMinutes(1)); store.Rename(a.Key, "Casa"); var removed = store.Load()[1];
    store.Remove(a.Key); Equal(1, store.Load().Count); store.Restore(removed); store.Restore(removed);
    Equal($"{b.Key} {a.Key}", String.Join(' ', store.Load().Select(x => x.GetLink().Key))); Equal("Casa", store.Load()[1].Name);
});
await TestSync("recentes: lista não cresce para sempre e sobrevive a arquivo estragado", () =>
{
    string file = Path.Combine(root, "ps3", "PrivateServers.json"); var store = new PrivateServers(file, Path.Combine(root, "ps3", "bak")); var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    store.Joined(new(1, "comnome", false), t); store.Rename("1:comnome", "Fica"); for (int i = 0; i < 60; i++) store.Joined(new(2, "codigo" + i, false), t.AddMinutes(i + 1));
    var all = store.Load(); Equal(PrivateServers.Maximum, all.Count); Equal("codigo59", all[0].Code); True(all.Any(x => x.Name == "Fica"), "perdeu o que tinha nome");
    File.WriteAllText(file, "{quebrado"); Equal(PrivateServers.Maximum, store.Load().Count);
});
await TestSync("tempo em palavras", () =>
{
    var now = new DateTime(2026, 12, 23, 17, 3, 0); string At(DateTime x) { var (u, n) = RelativeTime.Get(now, x); return $"{u}{n}"; }
    Equal("Now0", At(now.AddSeconds(-30))); Equal("Now0", At(now.AddHours(3))); Equal("Minutes5", At(now.AddMinutes(-5.5))); Equal("Hours2", At(now.AddHours(-2.9))); Equal("Yesterday0", At(now.AddHours(-20))); Equal("Yesterday0", At(new(2026, 12, 22, 0, 1, 0))); Equal("Days3", At(now.AddDays(-3))); Equal("Date0", At(now.AddDays(-9)));
});

// ---------- windows ----------
await TestSync("preferência de GPU preserva os outros valores", () =>
{
    Equal("GpuPreference=2;", WindowsTweaks.SetHighPerformanceGpu(null, true));
    Equal("GpuPreference=2;AutoHDREnable=1;", WindowsTweaks.SetHighPerformanceGpu("GpuPreference=1;AutoHDREnable=1;", true));
    Equal("AutoHDREnable=1;", WindowsTweaks.SetHighPerformanceGpu("GpuPreference=2;AutoHDREnable=1;", false));
    Equal(null, WindowsTweaks.SetHighPerformanceGpu("GpuPreference=2;", false));
});
await TestSync("tela cheia preserva 'executar como administrador'", () =>
{
    Equal("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", WindowsTweaks.SetFullscreenOptimizationsDisabled(null, true));
    Equal("~ RUNASADMIN DISABLEDXMAXIMIZEDWINDOWEDMODE", WindowsTweaks.SetFullscreenOptimizationsDisabled("~ RUNASADMIN", true));
    Equal("~ RUNASADMIN", WindowsTweaks.SetFullscreenOptimizationsDisabled("~ DISABLEDXMAXIMIZEDWINDOWEDMODE RUNASADMIN", false));
    Equal(null, WindowsTweaks.SetFullscreenOptimizationsDisabled("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", false));
});

// ---------- roblox ----------
await TestSync("acha o arquivo mais novo e ignora o do Studio", () =>
{
    string dir = Path.Combine(root, "Roblox"); Directory.CreateDirectory(dir);
    foreach (string name in new[] { "GlobalBasicSettings_9.xml", "GlobalBasicSettings_13.xml", "GlobalBasicSettings_13_Studio.xml" }) File.WriteAllText(Path.Combine(dir, name), "");
    Equal("GlobalBasicSettings_13.xml", Path.GetFileName(RobloxClientSettings.FindFile(dir))); Equal(null, RobloxClientSettings.FindFile(dir + "x"));
});
await TestSync("limpeza respeita idade e não segue atalho de pasta", () =>
{
    string dir = Path.Combine(root, "logs"), outside = Path.Combine(root, "fora"); Directory.CreateDirectory(Path.Combine(dir, "sub")); Directory.CreateDirectory(outside);
    void Old(string path) { File.WriteAllText(path, "12345"); File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-30)); }
    Old(Path.Combine(dir, "velho.log")); Old(Path.Combine(dir, "sub", "velho2.log")); Old(Path.Combine(outside, "importante.txt")); File.WriteAllText(Path.Combine(dir, "novo.log"), "x");
    Directory.CreateSymbolicLink(Path.Combine(dir, "atalho"), outside);
    Equal(new CleanupResult(2, 10), JunkCleaner.Measure(dir, TimeSpan.FromDays(7)));
    Equal(new CleanupResult(2, 10), JunkCleaner.Clean(dir, TimeSpan.FromDays(7)));
    True(File.Exists(Path.Combine(dir, "novo.log")) && File.Exists(Path.Combine(outside, "importante.txt")), "apagou o que não devia");
});

// ---------- troca de nome ----------
int moveCount = 0;
(InstallMove move, string old, string @new) Installed(params string[] files)
{
    string old = Path.Combine(root, $"move{++moveCount}", "Bloxstrash"), dest = Path.Combine(root, $"move{moveCount}", "NINJAX");
    Fill(old, files); Directory.CreateDirectory(dest);
    return (new InstallMove(old, "Bloxstrash", dest, "NINJAX"), old, dest);
}
void Fill(string dir, params string[] files)
{
    foreach (string file in files) { string path = Path.Combine(dir, file); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, file); }
}
string List(string dir) => String.Join(' ', Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(x => Path.GetRelativePath(dir, x).Replace('\\', '/')).Order(StringComparer.Ordinal));

await TestSync("troca de nome leva tudo que é nosso", () =>
{
    var (move, old, dest) = Installed("Settings.json", "PlayHistory.json", "PlayerState.json", "Versions/v1/RobloxPlayerBeta.exe", "Modifications/content/a.png", "FlagProfiles/x.json");
    Equal("", String.Join(' ', move.MoveFiles(_ => { })));
    Equal("FlagProfiles/x.json Modifications/content/a.png PlayHistory.json PlayerState.json Settings.json Versions/v1/RobloxPlayerBeta.exe", List(dest));
    Equal("", List(old));
});
await TestSync("troca de nome deixa no lugar o que é do usuário", () =>
{
    var (move, old, dest) = Installed("Settings.json", "pessoal.txt", "Fotos/eu.png", "Bloxstrash.exe");
    move.MoveFiles(_ => { });
    Equal("Bloxstrash.exe Fotos/eu.png pessoal.txt", List(old)); Equal("Settings.json", List(dest));
});
await TestSync("troca de nome leva também a pasta de ícones, que tem nome traduzido", () =>
{
    var (_, old, dest) = Installed("Ícones/2017.ico", "Fotos/eu.png");
    var move = new InstallMove(old, "Bloxstrash", dest, "NINJAX", "Icons", "Ícones");
    Equal("", String.Join(' ', move.MoveFiles(_ => { }))); Equal("Ícones/2017.ico", List(dest)); Equal("Fotos/eu.png", List(old));
    Equal(@"D:\N\Ícones\2017.ico", new InstallMove(@"C:\B", "B", @"D:\N", "N", "Ícones").Relocate(@"C:\B\Ícones\2017.ico"));
});
await TestSync("troca de nome não sobrescreve arquivo que já estava na pasta nova", () =>
{
    var (move, old, dest) = Installed("Modifications/a.txt", "Modifications/b.txt");
    Directory.CreateDirectory(Path.Combine(dest, "Modifications")); File.WriteAllText(Path.Combine(dest, "Modifications", "a.txt"), "o novo");
    Equal("Modifications", String.Join(' ', move.MoveFiles(_ => { })));
    Equal("o novo", File.ReadAllText(Path.Combine(dest, "Modifications", "a.txt")));
    Equal("Modifications/a.txt", List(old)); Equal("Modifications/a.txt Modifications/b.txt", List(dest));
});
await TestSync("se a pasta do Roblox não foi inteira, o estado dela também não vai", () =>
{
    var (move, old, dest) = Installed("PlayerState.json", "StudioState.json", "Settings.json", "Versions/v1/a.dll");
    File.WriteAllText(Path.Combine(dest, "Versions"), "um arquivo no lugar da pasta");
    True(move.MoveFiles(_ => { }).Contains("Versions"), "deveria avisar");
    Equal("Settings.json Versions", List(dest)); Equal("PlayerState.json StudioState.json Versions/v1/a.dll", List(old));
});
await Test("mudança interrompida no meio pode ser terminada depois", async () =>
{
    var (move, old, dest) = Installed("Settings.json", "Modifications/a.txt", "Versions/v1/a.dll", "PlayerState.json");
    File.WriteAllText(Path.Combine(dest, "Modifications"), "no caminho");
    await Throws<InvalidOperationException>(() => { move.MoveFiles(_ => throw new InvalidOperationException("faltou luz")); return Task.CompletedTask; });
    True(!File.Exists(Path.Combine(dest, "Settings.json")), "com as configurações já na pasta nova, o instalador acharia que terminou");
    File.Delete(Path.Combine(dest, "Modifications"));
    Equal("", String.Join(' ', move.MoveFiles(_ => { }))); Equal("Modifications/a.txt PlayerState.json Settings.json Versions/v1/a.dll", List(dest));
});
await TestSync("troca de nome não entra em atalho de pasta", () =>
{
    var (move, old, dest) = Installed("Modifications/a.txt");
    string outside = Path.Combine(root, "fora-do-programa"); Fill(outside, "importante.txt");
    Directory.CreateSymbolicLink(Path.Combine(old, "Modifications", "atalho"), outside); Directory.CreateDirectory(Path.Combine(dest, "Modifications", "atalho"));
    move.MoveFiles(_ => { });
    Equal("importante.txt", List(outside)); Equal("Modifications/a.txt", List(dest));
});
if (Directory.Exists("/dev/shm"))
{
    await TestSync("troca de nome funciona entre discos diferentes", () =>
    {
        string old = "/dev/shm/ninjax-" + Guid.NewGuid().ToString("N"), dest = Path.Combine(root, "outro-disco"); Directory.CreateDirectory(dest);
        try
        {
            Fill(old, "Settings.json", "Versions/v1/a.dll", "Versions/v1/sub/b.dll");
            Equal("", String.Join(' ', new InstallMove(old, "Bloxstrash", dest, "NINJAX").MoveFiles(_ => { })));
            Equal("Settings.json Versions/v1/a.dll Versions/v1/sub/b.dll", List(dest)); Equal("", List(old));
        }
        finally { Directory.Delete(old, true); }
    });
}
await TestSync("instalar por cima da pasta antiga não mexe nos arquivos", () =>
{
    var (_, old, _) = Installed("Settings.json", "Versions/v1/a.dll");
    Equal("", String.Join(' ', new InstallMove(old, "Bloxstrash", old + Path.DirectorySeparatorChar, "NINJAX").MoveFiles(_ => { })));
    Equal("Settings.json Versions/v1/a.dll", List(old));
});

const string OldRoot = @"C:\Users\José\AppData\Local\Bloxstrash", NewRoot = @"D:\Jogos\NINJAX";
var renamed = new InstallMove(OldRoot, "Bloxstrash", NewRoot, "NINJAX");
await TestSync("caminho de arquivo que mudou de pasta é corrigido", () =>
{
    Equal(NewRoot + @"\Versions\v1\RobloxPlayerBeta.exe", renamed.Relocate(OldRoot + @"\Versions\v1\RobloxPlayerBeta.exe"));
    Equal(NewRoot + @"\Integrations", renamed.Relocate(OldRoot.ToUpperInvariant() + @"\Integrations"));
});
await TestSync("na mesma pasta só o executável muda de caminho", () =>
{
    var same = new InstallMove(OldRoot, "Bloxstrash", OldRoot, "NINJAX");
    Equal(null, same.Relocate(OldRoot + @"\Versions\v1\RobloxPlayerBeta.exe")); Equal(OldRoot + @"\NINJAX.exe", same.Relocate(OldRoot + @"\Bloxstrash.exe"));
});
await TestSync("caminho do executável ganha o nome novo", () =>
{
    Equal(OldRoot + @"\Bloxstrash.exe", renamed.OldExecutable); Equal(NewRoot + @"\NINJAX.exe", renamed.NewExecutable);
    Equal(NewRoot + @"\NINJAX.exe", renamed.Relocate(OldRoot + @"\bloxstrash.EXE"));
});
await TestSync("caminho de arquivo que ficou onde estava não muda", () =>
{
    foreach (string path in new[] { OldRoot + @"\pessoal.ico", OldRoot + @"2\Versions\a.exe", @"C:\Windows\notepad.exe", OldRoot, "" }) Equal(null, renamed.Relocate(path));
});
await TestSync("configurações com caminho antigo são corrigidas, o resto fica igual", () =>
{
    string json = JsonSerializer.Serialize(new { BootstrapperTitle = "Bloxstrash", Icone = OldRoot + @"\CustomThemes\i.ico", N = 20, Lista = new object[] { new { Location = OldRoot + @"\Integrations\é.exe", LaunchArgs = "-x" }, new { Location = OldRoot + @"\meu.exe", LaunchArgs = "" } } });
    using var result = JsonDocument.Parse(renamed.RelocateJson(json)); var r = result.RootElement;
    Equal("NINJAX", r.GetProperty("BootstrapperTitle").GetString()); Equal(NewRoot + @"\CustomThemes\i.ico", r.GetProperty("Icone").GetString()); Equal(20, r.GetProperty("N").GetInt32());
    Equal(NewRoot + @"\Integrations\é.exe", r.GetProperty("Lista")[0].GetProperty("Location").GetString()); Equal("-x", r.GetProperty("Lista")[0].GetProperty("LaunchArgs").GetString());
    Equal(OldRoot + @"\meu.exe", r.GetProperty("Lista")[1].GetProperty("Location").GetString());
});
await TestSync("título que o usuário escreveu não é trocado", () =>
{
    using var result = JsonDocument.Parse(renamed.RelocateJson("{\"BootstrapperTitle\":\"Bloxstrash do João\"}"));
    Equal("Bloxstrash do João", result.RootElement.GetProperty("BootstrapperTitle").GetString());
});

// ---------- 1.4.0: configurações do Roblox ----------
const string GameXml = "<roblox version=\"4\">\r\n\t<Item class=\"UserGameSettings\">\r\n\t\t<Properties>\r\n\t\t\t<token name=\"ControlMode\">0</token>\r\n\t\t\t<int name=\"FramerateCap\">-1</int>\r\n\t\t\t<bool name=\"Fullscreen\">false</bool>\r\n\t\t\t<float name=\"MasterVolume\">0.5</float>\r\n\t\t\t<float name=\"MasterVolumeStudio\">1</float>\r\n\t\t\t<string name=\"Name\">GameSettings</string>\r\n\t\t</Properties>\r\n\t</Item>\r\n</roblox>";
await TestSync("configurações do jogo: muda só o que foi pedido", () =>
{
    string result = RobloxClientSettings.Apply(GameXml, new Dictionary<string, string> { ["Fullscreen"] = "true", ["MasterVolume"] = "0.8", ["ControlMode"] = "1" }, out var missing);
    Equal(0, missing.Count);
    Equal(GameXml.Replace("\"Fullscreen\">false", "\"Fullscreen\">true").Replace("\"MasterVolume\">0.5", "\"MasterVolume\">0.8").Replace("\"ControlMode\">0", "\"ControlMode\">1"), result);
});
await TestSync("configurações do jogo: campo que o Roblox não tem não é inventado", () =>
{
    string result = RobloxClientSettings.Apply(GameXml, new Dictionary<string, string> { ["ReducedMotion"] = "true", ["FramerateCap"] = "144" }, out var missing);
    Equal("ReducedMotion", String.Join(' ', missing)); Equal(GameXml.Replace(">-1<", ">144<"), result);
});
await TestSync("configurações do jogo: lê o valor atual", () =>
{
    Equal("0.5", RobloxClientSettings.GetValue(GameXml, "MasterVolume")); Equal("-1", RobloxClientSettings.GetValue(GameXml, "FramerateCap")); Equal(null, RobloxClientSettings.GetValue(GameXml, "ReducedMotion"));
});
await TestSync("segundo plano do Roblox é desligado sem mexer no resto", () =>
{
    using var doc = JsonDocument.Parse(RobloxAppStorage.DisableBackground("{\"UserId\":\"123\",\"Nome\":\"João & Zé\",\"LaunchAtStartup\":\"true\"}")!);
    Equal("UserId Nome LaunchAtStartup MinimizeToTray", String.Join(' ', doc.RootElement.EnumerateObject().Select(x => x.Name)));
    Equal("false", doc.RootElement.GetProperty("LaunchAtStartup").GetString()); Equal("false", doc.RootElement.GetProperty("MinimizeToTray").GetString()); Equal("João & Zé", doc.RootElement.GetProperty("Nome").GetString());
});
await TestSync("arquivo do aplicativo do Roblox que não é o esperado fica como está", () =>
{
    foreach (string text in new[] { "", "{quebrado", "[]", "null" }) Equal(null, RobloxAppStorage.DisableBackground(text));
    Equal(null, RobloxAppStorage.DisableBackground("{\"LaunchAtStartup\":\"false\",\"MinimizeToTray\":\"false\"}"));
});

// ---------- 1.4.0: abertura do jogo ----------
await TestSync("descobre o jogo pelo link de abertura", () =>
{
    Equal(920587237L, LaunchTarget.GetPlaceId("roblox-player:1+launchmode:play+gameinfo:ABC+placelauncherurl:https%3A%2F%2Fwww.roblox.com%2FGame%2FPlaceLauncher.ashx%3Frequest%3DRequestGame%26browserTrackerId%3D17%26placeId%3D920587237%26isPlayTogetherGame%3Dfalse+robloxLocale:pt_br"));
    Equal(1818L, LaunchTarget.GetPlaceId("roblox://experiences/start?placeId=1818&gameInstanceId=6a1f"));
    Equal(null, LaunchTarget.GetPlaceId("--app")); Equal(null, LaunchTarget.GetPlaceId("roblox://navigation/home")); Equal(null, LaunchTarget.GetPlaceId(""));
});
await TestSync("escolha de versão do Roblox", () =>
{
    const string old = "version-aaaaaaaaaaaaaaaa", latest = "version-bbbbbbbbbbbbbbbb", pinned = "version-cccccccccccccccc"; int asked = 0;
    string Choose(UpdateMode mode, string pin, string installed, bool answer = false) => VersionChoice.Choose(mode, pin, installed, latest, () => { asked++; return answer; });
    Equal(latest, Choose(UpdateMode.Always, "", old)); Equal(old, Choose(UpdateMode.Never, "", old)); Equal(latest, Choose(UpdateMode.Never, "", "")); Equal(0, asked);
    Equal(old, Choose(UpdateMode.Ask, "", old)); Equal(latest, Choose(UpdateMode.Ask, "", old, true)); Equal(2, asked);
    Equal(latest, Choose(UpdateMode.Ask, "", latest)); Equal(latest, Choose(UpdateMode.Ask, "", "")); Equal(2, asked);
    Equal(pinned, Choose(UpdateMode.Always, pinned, old)); Equal(pinned, Choose(UpdateMode.Ask, $" {pinned} ", "")); Equal(latest, Choose(UpdateMode.Always, "version-xyz", old)); Equal(2, asked);
});
await TestSync("só volta ao jogo quando caiu sozinho", () =>
{
    var minutes = TimeSpan.FromMinutes(20);
    foreach (int reason in new[] { 1, 277, 278 }) True(RejoinPolicy.ShouldRejoin(reason, minutes), $"motivo {reason}");
    foreach (int? reason in new int?[] { null, 285, 267, 268, 264 }) True(!RejoinPolicy.ShouldRejoin(reason, minutes), $"motivo {reason}");
    True(!RejoinPolicy.ShouldRejoin(277, TimeSpan.FromSeconds(20)), "quem cai logo depois de entrar ficaria voltando sem parar");
    Equal(277, RejoinPolicy.ParseReason("[FLog::Network] Sending disconnect with reason: 277")); Equal(null, RejoinPolicy.ParseReason("[FLog::Network] Time to disconnect replication data: 5"));
});
await TestSync("reconectar volta para o mesmo servidor, ou não tenta", () =>
{
    Equal("roblox://experiences/start?placeId=1818&gameInstanceId=6a1f", RejoinPolicy.GetUri(1818, "6a1f", false, null));
    Equal(null, RejoinPolicy.GetUri(1818, "6a1f", true, null)); // sem o link, o Roblox jogaria a pessoa em um servidor público
    PrivateServerLink link = new(0, ShareCode, true); Equal(link.LaunchUri, RejoinPolicy.GetUri(1818, "6a1f", true, link)); Equal(link.LaunchUri, RejoinPolicy.GetUri(1818, "6a1f", false, link));
});

// ---------- atualização do próprio NINJAX ----------
await TestSync("atualização: só para uma versão mais nova", () =>
{
    foreach (string tag in new[] { "v1.5.3", "1.6.0", "v1.10.0", "v2.0" }) True(AppUpdate.IsNewer("1.5.2", tag), tag);
    // a mesma versão não pode atualizar, senão ele se baixa de novo toda vez que abre
    foreach (string tag in new[] { "v1.5.2", "v1.5.2.0", "v1.5.1", "v1.4.9", "", "teste", "v1.6.0-beta" }) True(!AppUpdate.IsNewer("1.5.2", tag), tag);
});
await TestSync("atualização: arquivo diferente do publicado é recusado", () =>
{
    byte[] file = Encoding.ASCII.GetBytes("abc"); const string hash = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
    void Check(bool expected, string? digest, long size, byte[] data) { using var stream = new MemoryStream(data); Equal(expected, AppUpdate.IsIntact(stream, size, digest)); }
    Check(true, hash, 3, file); Check(true, hash.ToUpperInvariant(), 3, file); Check(true, null, 3, file);
    Check(false, hash, 3, Encoding.ASCII.GetBytes("abd")); Check(false, null, 4, file); Check(false, hash, 0, Array.Empty<byte>());
});
await TestSync("atualização: depois dela o Roblox abre no mesmo lugar", () =>
{
    static string Args(bool studio, string link, params string[] args) => String.Join(' ', AppUpdate.GetArguments(args, studio, link));
    const string link = "roblox://navigation/share_links?code=abc&type=Server";
    Equal("-upgrade -player", Args(false, ""));
    Equal($"-upgrade -player {link}", Args(false, link));                        // escolhido no menu
    Equal($"-upgrade -player {link}", Args(false, link, link));                  // clicado no navegador
    Equal($"-upgrade -player {link}", Args(false, link, "-player", link));
    Equal("-upgrade -quiet -player", Args(false, "", "-quiet", "-settings", "-player"));
    Equal("-upgrade -channel teste -player", Args(false, "", "-channel", "teste"));
    Equal("-upgrade -studio C:\\a.rbxl", Args(true, "-task EditFile", "-studio", "C:\\a.rbxl"));
    Equal("-upgrade -studio", Args(true, ""));
});

// ---------- modo turbo ----------
await TestSync("turbo: liga o que alivia e tira o que segura", () =>
{
    var old = new BoostValues { FramerateCap = 30, CpuCores = 2, TrimMemory = true, GameOptions = { ["MouseSensitivity"] = "0.5" }, Flags = { ["FIntDebugForceMSAASamples"] = "4", ["Minha"] = "1" } };
    var turbo = PerformanceBoost.Raise(old);
    True(turbo.HighPerformanceGpu && turbo.GameMode && turbo.NoRecording && !turbo.TrimMemory, "opções");
    Equal(120, turbo.FramerateCap); Equal(0, turbo.CpuCores); Equal("1", turbo.GameOptions["SavedQualityLevel"]); Equal("0.5", turbo.GameOptions["MouseSensitivity"]);
    Equal("1", turbo.Flags["FIntDebugForceMSAASamples"]); Equal("1", turbo.Flags["Minha"]); Equal("0", turbo.Flags["DFIntTextureQualityOverride"]);
    Equal(30, old.FramerateCap); Equal("4", old.Flags["FIntDebugForceMSAASamples"]);   // o de antes não muda
    foreach (int cap in new[] { 144, 240 }) Equal(cap, PerformanceBoost.Raise(new BoostValues { FramerateCap = cap }).FramerateCap);
    Equal(2, PerformanceBoost.Raise(new BoostValues { Priority = 2 }).Priority); Equal(1, turbo.Priority);
});
await TestSync("turbo: desfazer volta também o que o Roblox tinha gravado", () =>
{
    const string xml = "<int name=\"FramerateCap\">60</int><token name=\"SavedQualityLevel\">7</token>";
    var back = PerformanceBoost.RememberRoblox(new BoostValues(), xml);
    Equal("7", back.GameOptions["SavedQualityLevel"]); Equal("60", back.GameOptions["FramerateCap"]); Equal(0, back.FramerateCap);
    var chosen = PerformanceBoost.RememberRoblox(new BoostValues { FramerateCap = 144, GameOptions = { ["SavedQualityLevel"] = "3" } }, xml);
    Equal("3", chosen.GameOptions["SavedQualityLevel"]); True(!chosen.GameOptions.ContainsKey("FramerateCap"), "limite escolhido no NINJAX manda");
    Equal(0, PerformanceBoost.RememberRoblox(new BoostValues(), null).GameOptions.Count);
    var loaded = JsonSerializer.Deserialize<BoostValues>(JsonSerializer.Serialize(back))!; Equal("7", loaded.GameOptions["SavedQualityLevel"]);
});

await TestSync("turbo: o NINJAX se fecha e o Vulkan sai", () =>
{
    var old = new BoostValues { PowerPlan = true, LowerBackground = true, Flags = { ["FFlagDebugGraphicsPreferVulkan"] = "True", ["FFlagDebugGraphicsDisableDirect3D11"] = "true" } };
    var turbo = PerformanceBoost.Raise(old);
    True(turbo.ActivityTracking == false && !turbo.PowerPlan && !turbo.LowerBackground && !turbo.TrimMemory, "nada pode obrigar o NINJAX a ficar aberto");
    True(!turbo.Flags.ContainsKey("FFlagDebugGraphicsPreferVulkan") && !turbo.Flags.ContainsKey("FFlagDebugGraphicsDisableDirect3D11"), "Vulkan"); Equal("True", turbo.Flags["FFlagDebugGraphicsPreferD3D11"]);
    foreach (string name in turbo.Flags.Keys) True(PerformanceBoost.ManagedFlags.Contains(name) && FlagAllowlist.IsAccepted(name), name);
});
await TestSync("turbo: quem ligou na 1.5.4 ganha as novidades e ainda desfaz para o começo", () =>
{
    var before = new BoostValues { Version = 1, FramerateCap = 60, Flags = { ["FIntDebugForceMSAASamples"] = "4" } };   // como a 1.5.4 guardou
    var now = PerformanceBoost.Raise(before); now.ActivityTracking = true; now.Flags.Remove("FFlagDebugGraphicsPreferD3D11"); now.Flags["FFlagDebugGraphicsPreferVulkan"] = "True";
    foreach (string name in now.Flags.Keys.Where(x => x.StartsWith("DFIntCSG")).ToList()) now.Flags.Remove(name);   // a 1.5.4 não punha estas
    var updated = PerformanceBoost.Complete(before, now);
    Equal(60, updated.FramerateCap); Equal("4", updated.Flags["FIntDebugForceMSAASamples"]); Equal("True", updated.Flags["FFlagDebugGraphicsPreferVulkan"]); Equal(2, updated.Flags.Count);
    True(updated.ActivityTracking == true, "acompanhar"); Equal(PerformanceBoost.CurrentVersion, updated.Version);
    Equal(1, JsonSerializer.Deserialize<BoostValues>("{\"FramerateCap\":60}")!.Version);
});

await TestSync("turbo: peças com menos detalhe, para quem trava ao se mover rápido", () =>
{
    var turbo = PerformanceBoost.Raise(new BoostValues());
    foreach (string end in new[] { "", "L12", "L23", "L34" }) Equal("0", turbo.Flags["DFIntCSGLevelOfDetailSwitchingDistance" + end]);
    // quem já tinha o turbo da 1.5.5 ligado recebe, e desfazer tira
    var before = new BoostValues { Version = 2, ActivityTracking = true, Flags = { ["FIntDebugForceMSAASamples"] = "4" } };
    var now = new BoostValues { Flags = { ["DFIntCSGLevelOfDetailSwitchingDistanceL12"] = "250", ["FIntDebugForceMSAASamples"] = "1", ["FFlagDebugGraphicsPreferD3D11"] = "True" } };
    var updated = PerformanceBoost.Complete(before, now);
    Equal(3, updated.Version); Equal("250", updated.Flags["DFIntCSGLevelOfDetailSwitchingDistanceL12"]); Equal("4", updated.Flags["FIntDebugForceMSAASamples"]);
    True(!updated.Flags.ContainsKey("FFlagDebugGraphicsPreferD3D11"), "o D3D11 foi o próprio turbo da 1.5.5 que pôs");
});

await TestSync("turbo: liga o gerenciador de flags, senão quase nada dele chega no jogo", () =>
{
    var turbo = PerformanceBoost.Raise(new BoostValues { FlagManager = false }); True(turbo.FlagManager == true, "ligado");
    True(PerformanceBoost.Complete(new BoostValues { Version = 2 }, new BoostValues { FlagManager = false }).FlagManager == false, "desfazer volta para desligado");
});

// ---------- o que está pesando ----------
await TestSync("peso: acha o gráfico no máximo e alivia só ele", () =>
{
    var max = new Dictionary<string, string> { ["DFIntDebugFRMQualityLevelOverride"] = "21", ["FIntDebugForceMSAASamples"] = "4", ["DFFlagTextureQualityOverrideEnabled"] = "True", ["DFIntTextureQualityOverride"] = "3", ["DFFlagDisableDPIScale"] = "True" };
    string Find(Dictionary<string, string> flags, string? saved) => String.Join(' ', GraphicsLoad.Find(flags, saved));
    Equal("Quality Antialiasing Textures", Find(max, "10"));
    var light = GraphicsLoad.Lighten(max);
    Equal("", Find(light, "10")); Equal("True", light["DFFlagDisableDPIScale"]); Equal("21", max["DFIntDebugFRMQualityLevelOverride"]);
    // sem flag nenhuma quem manda é a barra do menu do Roblox: 10 é o máximo e 0 é automático
    Equal("Quality", Find(new(), "10")); Equal("", Find(new(), "0")); Equal("", Find(new(), null)); Equal("", Find(new(), "4")); Equal("", Find(GraphicsLoad.Lighten(new Dictionary<string, string>()), "10"));
    // a barra não vale nada com a flag
    Equal("", Find(new() { ["DFIntDebugFRMQualityLevelOverride"] = "1" }, "10"));
    // textura no máximo só vale com a outra flag ligada, e valor estranho não pode derrubar a página
    Equal("", Find(new() { ["DFIntTextureQualityOverride"] = "3" }, "x")); Equal("", Find(new() { ["DFIntDebugFRMQualityLevelOverride"] = "abc", ["FIntDebugForceMSAASamples"] = "" }, ""));
    foreach (var profile in Enum.GetValues<GraphicsProfile>()) Equal(profile == GraphicsProfile.Quality ? "Antialiasing Textures" : "", Find(new(GraphicsProfiles.Get(profile)), "3"));
    foreach (string name in light.Keys) True(FlagAllowlist.IsAccepted(name), name);
});
await TestSync("peso: lê do registro a placa que o Roblox usou e a falta de memória", () =>
{
    var info = RobloxLogInfo.Read(new[]
    {
        "2026-12-24T15:46:58.971Z,0.971498,5968,6 [FLog::Graphics] D3D11 Adapter: NVIDIA GeForce GTX 1660 SUPER",
        "2026-12-24T15:46:59.003Z,1.003479,5968,6,Warning [FLog::Graphics] D3D11: GfxCardName NVIDIA GeForce GTX 1660 SUPER GfxCardVendor 10de GfxFeatureLevel D3D11.1",
        "2026-12-24T16:02:45.482Z,947.482666,617c,6,Warning [FLog::LowMemoryWarning] Low memory warning received. Telemetry will be collected and sent after 5 seconds.",
        "2026-12-24T16:02:50.501Z,952.501770,7798,6,Warning [FLog::LowMemoryWarning] Low memory warning from Harmony received. Lua App has been unloaded."
    });
    Equal("NVIDIA GeForce GTX 1660 SUPER", info.Card); Equal("D3D11", info.Renderer); Equal(1, info.LowMemoryWarnings);
    var none = RobloxLogInfo.Read(new[] { "qualquer coisa" }); True(none.Card is null && none.Renderer is null && none.LowMemoryWarnings == 0, "registro sem nada");
});

// ---------- abertura do Roblox ----------
await TestSync("abertura: PC lento não é falha, Roblox fechado é", () =>
{
    // o relógio anda só quando alguém espera
    static string Run(double logAt, double diesAt)
    {
        double now = 0, slowAt = -1;
        string? log = RobloxStartup.WaitForLog(() => now >= logAt ? "log" : null, () => now < diesAt, () => slowAt = now, time => now += time.TotalSeconds);
        return $"{log ?? "falhou"} {Math.Round(now)} {Math.Round(slowAt)}";
    }

    Equal("log 5 -1", Run(5, 999)); Equal("log 17 10", Run(17, 999)); Equal("log 90 10", Run(90, 999));
    Equal("falhou 8 -1", Run(999, 3));              // fechou: espera só mais um pouco, porque quem cria o registro pode ser outro processo
    Equal("log 5 -1", Run(5, 3)); Equal("falhou 180 10", Run(9999, 9999));
});
await TestSync("abertura: só o registro do que foi aberto", () =>
{
    Equal(true, RobloxStartup.IsLog("0.751.0.7511602_20261224T134454Z_Player_90A73_last.log", false));
    Equal(false, RobloxStartup.IsLog("0.751.0.7511602_20261224T134454Z_Player_2276C_CrashHandler_last.log", false));
    Equal(false, RobloxStartup.IsLog("0.751.0.7511598_20261223T210500Z_Studio_09755_last.log", false)); Equal(true, RobloxStartup.IsLog("0.751.0.7511598_20261223T210500Z_Studio_09755_last.log", true));
    Equal(true, RobloxStartup.IsLog("formato_novo.log", false));
});
await TestSync("reabertura: acha o registro do Roblox que acabou de abrir", () =>
{
    var start = new DateTime(2026, 12, 24, 6, 4, 38, DateTimeKind.Utc);
    var files = new[]
    {
        ("0.751_20261224T060326Z_Player_3BBFF_last.log", start.AddSeconds(-72)), ("0.751_20261224T060440Z_Player_7BFBA_CrashHandler_last.log", start.AddSeconds(2)),
        ("0.751_20261224T060439Z_Player_8AF67_last.log", start.AddSeconds(1)), ("0.751_20261224T060441Z_Studio_1_last.log", start.AddSeconds(3))
    };
    Equal("0.751_20261224T060439Z_Player_8AF67_last.log", RobloxStartup.FindLog(files, start));
    Equal(null, RobloxStartup.FindLog(files.Take(2), start)); Equal(null, RobloxStartup.FindLog(Array.Empty<(string, DateTime)>(), start));
});
await TestSync("limite de FPS: volta para o arquivo se outro programa tirou", () =>
{
    const string field = "\t\t\t<int name=\"FramerateCap\">-1</int>\r\n"; True(GameXml.Contains(field), "modelo");
    string broken = GameXml.Replace(field, "\t\t\t<int name=\"intname=FramerateCap\">0</int>\r\n");
    string result = RobloxClientSettings.Apply(broken, new Dictionary<string, string> { ["FramerateCap"] = "120" }, out var missing);
    Equal(0, missing.Count); Equal("120", RobloxClientSettings.GetValue(result, "FramerateCap")); Equal(broken, result.Replace("<int name=\"FramerateCap\">120</int>", "")); System.Xml.Linq.XDocument.Parse(result);
    Equal("<x/>", RobloxClientSettings.Apply("<x/>", new Dictionary<string, string> { ["FramerateCap"] = "120" }, out missing)); Equal(1, missing.Count);
    Equal("-1", PerformanceBoost.RememberRoblox(new BoostValues(), broken).GameOptions["FramerateCap"]);
});

// ---------- lua ----------
await TestSync("lua: tamanho de textura que serve para a imagem escolhida", () =>
{
    Equal(512, MoonImage.GetSize(64, 64)); Equal(512, MoonImage.GetSize(300, 512)); Equal(1024, MoonImage.GetSize(513, 10)); Equal(1024, MoonImage.GetSize(8000, 4000));
});
await TestSync("lua: preto e transparente somem no céu, o resto só clareia", () =>
{
    // azul, verde, vermelho e opacidade: transparente, preto, branco e cinza meio transparente
    byte[] pixels = { 200, 200, 200, 0, 0, 0, 0, 255, 255, 255, 255, 255, 100, 100, 100, 128 };
    Equal("60 30 20 255 60 30 20 255 255 255 255 255 110 80 70 255", String.Join(' ', MoonImage.AddToSky(pixels, new Rgb(20, 30, 60))));
    Equal(200, (int)pixels[0]); // a imagem original não muda
});

await TestSync("foto de celular: gira para o lado que a câmera anotou", () =>
{
    // JPG com o bloco comum (JFIF), o da câmera (Exif) e o começo da imagem. "II" e "MM" são as duas ordens de bytes possíveis
    static byte[] Photo(bool little, byte orientation, int entriesBefore = 0)
    {
        byte[] Number(int value, int size) { var b = new byte[size]; for (int i = 0; i < size; i++) b[little ? i : size - 1 - i] = (byte)(value >> 8 * i); return b; }
        var tiff = new List<byte>(Encoding.ASCII.GetBytes(little ? "II" : "MM"));
        tiff.AddRange(Number(42, 2)); tiff.AddRange(Number(8, 4)); tiff.AddRange(Number(entriesBefore + 1, 2));
        for (int i = 0; i < entriesBefore; i++) { tiff.AddRange(Number(0x10F, 2)); tiff.AddRange(Number(2, 2)); tiff.AddRange(Number(6, 4)); tiff.AddRange(Number(6, 4)); }
        tiff.AddRange(Number(0x112, 2)); tiff.AddRange(Number(3, 2)); tiff.AddRange(Number(1, 4)); tiff.AddRange(Number(orientation, 2)); tiff.AddRange(new byte[2 + 4]);
        int length = 2 + 6 + tiff.Count;
        return new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 6, 1, 2, 3, 4, 0xFF, 0xE1, (byte)(length >> 8), (byte)length }
            .Concat(Encoding.ASCII.GetBytes("Exif\0\0")).Concat(tiff).Concat(new byte[] { 0xFF, 0xDA, 0, 2, 9, 9, 9 }).ToArray();
    }

    foreach (bool little in new[] { true, false })
        Equal("0 180 90 270", String.Join(' ', new byte[] { 1, 3, 6, 8 }.Select(x => PhotoRotation.GetDegrees(Photo(little, x, x)))));

    // cortado em qualquer ponto: ou ainda dá para ler, ou não gira, mas nunca dá erro
    byte[] whole = Photo(true, 6, 2);
    for (int i = 0; i < whole.Length; i++) True(PhotoRotation.GetDegrees(whole.AsSpan(0, i)) is 0 or 90, $"cortado em {i}");

    // endereço absurdo dentro do bloco, arquivo que não é JPG e JPG sem a anotação
    byte[] broken = Photo(true, 6); for (int i = 24; i < 28; i++) broken[i] = 0xFF; Equal(0, PhotoRotation.GetDegrees(broken));
    Equal(0, PhotoRotation.GetDegrees(new byte[] { 0x89, 0x50, 0x4E, 0x47, 13, 10, 26, 10 })); Equal(0, PhotoRotation.GetDegrees(new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0, 2, 1 })); Equal(0, PhotoRotation.GetDegrees(Array.Empty<byte>()));
});

// ---------- apps que abrem junto ----------
await TestSync("nome do app sai do arquivo", () =>
{
    Equal("gravador de tela", CompanionApps.GetName(@"C:\Apps\gravador de tela.exe")); Equal("otimizador", CompanionApps.GetName(@"D:\otimizador.ahk"));
    Equal("OBS Studio", CompanionApps.GetName(@"C:\Users\José\Desktop\OBS Studio - Atalho.lnk")); Equal("OBS Studio", CompanionApps.GetName(@"C:\x\OBS Studio - Shortcut.lnk")); Equal("a - Atalho", CompanionApps.GetName(@"C:\a - Atalho.exe"));
    Equal(".exe", CompanionApps.GetName(@"C:\.exe"));
});
await TestSync("reconhece um script do AutoHotkey que já está aberto", () =>
{
    const string path = @"C:\Meus Scripts\otimizador.ahk";
    True(CompanionApps.IsScriptWindow(path + " - AutoHotkey v2.0.18", path), "v2"); True(CompanionApps.IsScriptWindow(@"c:\meus scripts\OTIMIZADOR.AHK - AutoHotkey v1.1.37.02", path), "v1");
    True(!CompanionApps.IsScriptWindow(@"C:\Outra\otimizador.ahk - AutoHotkey v2.0.18", path), "outra pasta"); True(!CompanionApps.IsScriptWindow(path, path), "editor de texto com o arquivo aberto"); True(!CompanionApps.IsScriptWindow("", path), "vazio");
});
await TestSync("fecha também o que o app abriu, mas nunca o que não é dele", () =>
{
    // 10 abriu 11, que abriu 12. 20 não tem nada a ver, e 1 diz ser pai de si mesmo
    var processes = new (int Id, int Parent)[] { (1, 1), (10, 1), (11, 10), (12, 11), (20, 1), (0, 0) };
    Equal("10 11 12", String.Join(' ', CompanionApps.WithChildren(new[] { 10 }, processes).Order())); Equal("20 99", String.Join(' ', CompanionApps.WithChildren(new[] { 20, 99 }, processes).Order())); Equal("", String.Join(' ', CompanionApps.WithChildren(Array.Empty<int>(), processes)));
});
await TestSync("cada app abre na hora escolhida, uma vez só", () =>
{
    string Due(CompanionSchedule x, bool window, bool game) => String.Join(' ', x.Take(window, game));
    var all = new CompanionSchedule();
    Equal("", Due(all, false, false)); Equal("RobloxWindow", Due(all, true, false)); Equal("", Due(all, true, false));
    Equal("Game", Due(all, true, true)); Equal("", Due(all, true, false)); Equal("", Due(all, true, true)); Equal(0, all.Pending.Count);
    // direto em um jogo, sem ter visto a janela antes
    Equal("RobloxWindow Game", Due(new CompanionSchedule(), true, true));
    // entrou no jogo com a janela escondida: quem está no jogo já entrou no Roblox
    Equal("RobloxWindow Game", Due(new CompanionSchedule(), false, true));
    // o Roblox foi reaberto por outro programa: só o que ainda não tinha aberto
    var again = new CompanionSchedule(new[] { CompanionAppMoment.Game });
    Equal("", Due(again, true, false)); Equal("Game", Due(again, true, true));
    Equal("", Due(new CompanionSchedule(Array.Empty<CompanionAppMoment>()), true, true));
});
await TestSync("configuração antiga continua abrindo depois do Roblox", () =>
{
    Equal(CompanionAppMoment.AfterRoblox, default(CompanionAppMoment));
    True(!CompanionSchedule.NeedsWatcher(CompanionAppMoment.AfterRoblox), "depois"); True(!CompanionSchedule.NeedsWatcher(CompanionAppMoment.BeforeRoblox), "antes");
    True(CompanionSchedule.NeedsWatcher(CompanionAppMoment.RobloxWindow), "janela"); True(CompanionSchedule.NeedsWatcher(CompanionAppMoment.Game), "jogo");
});
await TestSync("nome de arquivo do atalho do jogo", () =>
{
    Equal("Blox Fruits - 2x XP", GameShortcut.GetFileName("Blox Fruits: 2x XP?", 1)); Equal("Roblox 77", GameShortcut.GetFileName("???", 77)); Equal("Roblox 77", GameShortcut.GetFileName(null, 77));
    Equal("Fim", GameShortcut.GetFileName("Fim. . .", 1)); Equal(80, GameShortcut.GetFileName(new string('a', 300), 1).Length); Equal("Roblox 5", GameShortcut.GetFileName("CON", 5));
});
await TestSync("ícone do atalho tem todos os tamanhos", () =>
{
    byte[] png = { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 }; byte[] small = Enumerable.Range(0, 16 * 16 * 4).Select(x => (byte)x).ToArray();
    byte[] ico = IcoWriter.Write(new[] { (16, small) }, png);
    Equal(1, BitConverter.ToInt16(ico, 2)); Equal(2, BitConverter.ToInt16(ico, 4));
    Equal(16, ico[6]); int size = BitConverter.ToInt32(ico, 14), offset = BitConverter.ToInt32(ico, 18); Equal(6 + 2 * 16, offset); Equal(40 + 16 * 16 * 4 + 16 * 4, size);
    Equal(32, BitConverter.ToInt32(ico, offset + 8)); True(ico.Skip(offset + 40).Take(64).SequenceEqual(small.Skip(15 * 64)), "a primeira linha gravada é a de baixo");
    Equal(0, ico[22]); Equal(png.Length, BitConverter.ToInt32(ico, 30)); Equal(offset + size, BitConverter.ToInt32(ico, 34)); True(ico.Skip(offset + size).SequenceEqual(png), "imagem grande");
});
await TestSync("título da janela com o nome do jogo", () =>
{
    Equal("Jogando Brookhaven", WindowTitle.Format("Jogando {jogo}", "Brookhaven")); Equal("Roblox", WindowTitle.Format("{jogo}", null)); Equal("Meu Roblox", WindowTitle.Format("Meu Roblox", "Brookhaven")); Equal("Brookhaven", WindowTitle.Format("{GAME}", "Brookhaven"));
});

// ---------- 1.4.0: tela ----------
await TestSync("mira fica centralizada e simétrica", () =>
{
    foreach (var shape in Enum.GetValues<CrosshairShape>()) foreach (int thickness in new[] { 1, 2, 3, 6 }) foreach (int gap in new[] { 0, 1, 5 })
    {
        var config = new CrosshairConfig { Shape = shape, Size = 9, Thickness = thickness, Gap = gap }; int side = CrosshairGeometry.GetSide(config); var bars = CrosshairGeometry.GetBars(config);
        True(bars.Count > 0 || CrosshairGeometry.GetRingDiameter(config) > 0, $"{shape} vazia");
        foreach (var bar in bars)
        {
            True(bars.Contains(bar with { X = side - bar.X - bar.Width }) && bars.Contains(bar with { Y = side - bar.Y - bar.Height }) , $"{shape} {thickness} {gap}: {bar} sem par em {side}");
            True(bar.X >= 0 && bar.Y >= 0 && bar.X + bar.Width <= side && bar.Y + bar.Height <= side, $"{bar} fora de {side}");
        }
    }
});
await TestSync("vão da mira deixa o centro livre", () =>
{
    var config = new CrosshairConfig { Shape = CrosshairShape.Cross, Size = 8, Thickness = 2, Gap = 4 }; int center = CrosshairGeometry.GetSide(config) / 2; var bars = CrosshairGeometry.GetBars(config);
    Equal(4, bars.Count); True(bars.All(b => b.X + b.Width <= center - 4 || b.X >= center + 4 || b.Y + b.Height <= center - 4 || b.Y >= center + 4), String.Join(' ', bars));
    Equal(5, CrosshairGeometry.GetBars(new CrosshairConfig { Shape = CrosshairShape.CrossDot, Size = 8, Thickness = 2, Gap = 4 }).Count);
});
await TestSync("mira com valores absurdos no arquivo é limitada", () =>
{
    var config = new CrosshairConfig { Size = 99999, Thickness = -5, Gap = -3, Opacity = 900 }; True(CrosshairGeometry.GetSide(config) is > 0 and <= 600, "tamanho"); True(CrosshairGeometry.GetBars(config).All(b => b.Width > 0 && b.Height > 0), "barras");
});
float[] Paint(float[] m, float r, float g, float b) => Enumerable.Range(0, 3).Select(c => r * m[c] + g * m[5 + c] + b * m[10 + c] + m[20 + c]).ToArray();
void Near(float[] expected, float[] actual) => True(expected.Zip(actual).All(x => Math.Abs(x.First - x.Second) < 0.002f), $"esperado {String.Join(' ', expected)}, veio {String.Join(' ', actual)}");
await TestSync("cada formato da mira só usa as medidas que valem para ele", () =>
{
    int Side(CrosshairShape shape, int size, int gap) => CrosshairGeometry.GetSide(new CrosshairConfig { Shape = shape, Size = size, Gap = gap, Thickness = 2 });

    Equal(2, Side(CrosshairShape.Dot, 50, 30)); Equal(24, Side(CrosshairShape.Circle, 12, 0)); Equal(24, Side(CrosshairShape.Circle, 12, 30)); Equal(24, Side(CrosshairShape.CircleDot, 12, 30)); Equal(24, Side(CrosshairShape.Cross, 8, 4));
    foreach (var shape in Enum.GetValues<CrosshairShape>())
    {
        Equal(CrosshairGeometry.UsesSize(shape), Side(shape, 10, 4) != Side(shape, 20, 4)); Equal(CrosshairGeometry.UsesGap(shape), Side(shape, 10, 4) != Side(shape, 10, 14));
    }
});
await TestSync("relógio mostra a hora e o tempo de jogo", () =>
{
    var now = new DateTime(2026, 12, 23, 21, 5, 0); Equal("21:05", ClockText.Format(now, null)); Equal("21:05  ·  7 min", ClockText.Format(now, now.AddMinutes(-7.5)));
    Equal("21:05  ·  2 h 03 min", ClockText.Format(now, now.AddMinutes(-123))); Equal("21:05", ClockText.Format(now, now.AddMinutes(5)));
});
await TestSync("cores neutras não mudam nada", () => { var m = ScreenColors.Build(100, 100, 0); Near(new[] { .2f, .5f, .9f }, Paint(m, .2f, .5f, .9f)); True(ScreenColors.IsNeutral(100, 100, 0) && !ScreenColors.IsNeutral(130, 100, 0), "neutro"); });
await TestSync("saturação: zero vira cinza e o cinza nunca ganha cor", () =>
{
    var gray = Paint(ScreenColors.Build(0, 100, 0), 1, 0, 0); Near(new[] { gray[0], gray[0], gray[0] }, gray); Near(new[] { .4f, .4f, .4f }, Paint(ScreenColors.Build(180, 100, 0), .4f, .4f, .4f));
    var vivid = Paint(ScreenColors.Build(150, 100, 0), .8f, .4f, .4f); True(vivid[0] > .8f && vivid[1] < .4f, "mais vivo");
});
await TestSync("contraste gira em torno do cinza médio e a temperatura puxa para o vermelho", () =>
{
    Near(new[] { .5f, .5f, .5f }, Paint(ScreenColors.Build(100, 140, 0), .5f, .5f, .5f)); True(Paint(ScreenColors.Build(100, 140, 0), .8f, .8f, .8f)[0] > .8f, "claro fica mais claro");
    var warm = Paint(ScreenColors.Build(100, 100, 50), .5f, .5f, .5f); True(warm[0] > warm[1] && warm[1] > warm[2], String.Join(' ', warm));
});

// ---------- 1.4.0: aparência ----------
await TestSync("cor própria: texto sempre legível nos dois temas", () =>
{
    Rgb dark = new(0x20, 0x20, 0x20), light = new(0xF3, 0xF3, 0xF3);
    foreach (string hex in new[] { "#E60000", "#FFFF00", "#0000FF", "#000000", "#FFFFFF", "#7F7F7F", "#00FF88" })
    {
        True(Rgb.TryParse(hex, out var color), hex);
        foreach (bool isDark in new[] { true, false })
        {
            var p = AccentPalette.From(color, isDark); Equal(hex, p.Fill.ToString());
            True(Rgb.Contrast(p.Text, isDark ? dark : light) >= 4.5 && Rgb.Contrast(p.TextHover, isDark ? dark : light) >= 4.5, $"{hex} {isDark}: {p.Text}");
            True(Rgb.Contrast(p.OnFill, p.Fill) >= 4.5, $"{hex}: {p.OnFill} no botão");
        }
    }
    Equal("#FFFFFF", AccentPalette.From(new(0xE6, 0, 0), true).OnFill.ToString()); Equal("#000000", AccentPalette.From(new(0xFF, 0xFF, 0), true).OnFill.ToString());
});
await TestSync("cor própria: aceita os jeitos comuns de escrever e recusa o resto", () =>
{
    foreach (var (text, expected) in new[] { ("ff8800", "#FF8800"), (" #F80 ", "#FF8800"), ("#FF8800", "#FF8800") }) { True(Rgb.TryParse(text, out var c), text); Equal(expected, c.ToString()); }
    foreach (string? text in new[] { null, "", "vermelho", "#12345", "#GG0000", "#FF880011" }) True(!Rgb.TryParse(text, out _), $"'{text}'");
});

// ---------- 1.4.0: memória e importação ----------
await TestSync("memória só é solta depois de um tempo fora de foco", () =>
{
    var idle = new IdleTrimmer(); var t = new DateTime(2026, 1, 1); True(!idle.ShouldTrim(true, t) && !idle.ShouldTrim(false, t.AddSeconds(10)), "cedo demais"); True(!idle.ShouldTrim(false, t.AddSeconds(50)), "ainda cedo");
    True(idle.ShouldTrim(false, t.AddSeconds(75)), "deveria soltar"); True(!idle.ShouldTrim(false, t.AddSeconds(80)), "de novo tão rápido"); True(idle.ShouldTrim(false, t.AddMinutes(8)), "depois de minutos");
    True(!idle.ShouldTrim(true, t.AddMinutes(9)) && !idle.ShouldTrim(false, t.AddMinutes(9.5)), "a contagem recomeça");
});
await TestSync("importar soma os programas em vez de apagar os que já existem", () =>
{
    string Merge(string mine, string theirs) { var o = System.Text.Json.Nodes.JsonNode.Parse(mine)!.AsObject(); ForeignSettings.Merge(o, System.Text.Json.Nodes.JsonNode.Parse(theirs)!.AsObject()); return o.ToJsonString(); }

    string mine = "{\"AutoRejoin\":false,\"Theme\":1,\"CustomIntegrations\":[{\"Name\":\"Meu\",\"Location\":\"C:/a.exe\"}]}";
    Equal(mine.Replace("false", "true"), Merge(mine, "{\"AutoRejoin\":true,\"CustomIntegrations\":[]}"));
    Equal(mine.Replace("a.exe\"}", "a.exe\"},{\"Name\":\"B\",\"Location\":\"C:/b.exe\"}"), Merge(mine, "{\"CustomIntegrations\":[{\"Name\":\"Outro nome\",\"Location\":\"c:/A.EXE\"},{\"Name\":\"B\",\"Location\":\"C:/b.exe\"}]}"));
    Equal("{\"CustomIntegrations\":[{\"Location\":\"x\"}]}", Merge("{}", "{\"CustomIntegrations\":[{\"Location\":\"x\"}]}"));
});
await TestSync("importar de outro programa traz só o que quer dizer a mesma coisa", () =>
{
    var o = ForeignSettings.Convert("{\"UseDiscordRichPresence\":false,\"AutoRejoin\":true,\"AutoCloseCrashHandler\":true,\"UpdateRoblox\":false,\"MaxThreadDownload\":30,\"BootstrapperStyle\":\"FluentAeroDialog\",\"Theme\":3,\"BootstrapperTitle\":\"Froststrap\",\"HideRPCButtons\":\"sim\",\"CustomIntegrations\":[{\"Name\":\"OBS\",\"Location\":\"C:\\\\obs.exe\",\"LaunchArgs\":\"-x\",\"AutoClose\":true,\"RunAsAdmin\":true},{\"Name\":\"sem caminho\"}]}");
    Equal("AutoRejoin CloseCrashHandler CustomIntegrations DownloadThreads UpdateMode UseDiscordRichPresence", String.Join(' ', o.Select(x => x.Key).Order(StringComparer.Ordinal)));
    Equal("false", o["UseDiscordRichPresence"]!.ToJsonString()); Equal("8", o["DownloadThreads"]!.ToJsonString()); Equal(((int)UpdateMode.Never).ToString(), o["UpdateMode"]!.ToJsonString());
    Equal("[{\"Name\":\"OBS\",\"Location\":\"C:\\\\obs.exe\",\"LaunchArgs\":\"-x\",\"AutoClose\":true}]", o["CustomIntegrations"]!.ToJsonString());
    Equal("CloseCrashHandler DownloadThreads", String.Join(' ', ForeignSettings.Convert("{\"DisableCrash\":true,\"MaxConcurrentDownloads\":6,\"UpdateRoblox\":true}").Select(x => x.Key).Order(StringComparer.Ordinal)));
});
await TestSync("mods separados por pasta viram uma coisa só, na ordem certa", () =>
{
    string mods = Path.Combine(root, "frost-mods"); Fill(mods, "content/a.txt", "ClientSettings/ClientAppSettings.json", "Mod B/content/a.txt", "Mod A/content/a.txt", "Desligado/content/a.txt", "SóStudio/content/a.txt");
    const string state = "{\"Mods\":[{\"FolderName\":\"Mod B\",\"Priority\":2,\"Enabled\":true,\"Target\":\"Both\"},{\"FolderName\":\"Mod A\",\"Priority\":1,\"Enabled\":true},{\"FolderName\":\"Desligado\",\"Priority\":3,\"Enabled\":false},{\"FolderName\":\"SóStudio\",\"Priority\":4,\"Enabled\":true,\"Target\":\"Studio\"},{\"FolderName\":\"..\",\"Priority\":5,\"Enabled\":true}]}";
    Equal("content ClientSettings", String.Join(' ', ForeignMods.GetSharedFolders(mods).Select(Path.GetFileName).OrderDescending(StringComparer.Ordinal))); Equal("Mod A|Mod B", String.Join('|', ForeignMods.GetModFolders(mods, state).Select(Path.GetFileName)));
    Equal(0, ForeignMods.GetModFolders(mods, "{quebrado").Count);
});

Directory.Delete(root, true);
Console.WriteLine($"\n{passed} passaram, {failed} falharam");
return failed == 0 ? 0 : 1;

class FakeServer : HttpMessageHandler
{
    private readonly Func<int, HttpResponseMessage> _reply;
    public List<string> Requests { get; } = new();
    public FakeServer(Func<int, HttpResponseMessage> reply) => _reply = reply;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    { Requests.Add(request.RequestUri!.ToString()); return Task.FromResult(_reply(Requests.Count)); }
    public static HttpResponseMessage Ok(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
    public static HttpResponseMessage Stream(Stream body) => new(HttpStatusCode.OK) { Content = new StreamContent(body) };
}

class BadStream : MemoryStream
{
    private readonly int _limit; private readonly bool _hang;
    public BadStream(byte[] data, int limit, bool hang) : base(data) { _limit = limit; _hang = hang; }
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
    {
        if (Position >= _limit) { if (!_hang) throw new IOException("conexão cortada"); await Task.Delay(-1, token); }
        return await base.ReadAsync(buffer[..Math.Min(buffer.Length, _limit - (int)Position)], token);
    }
}
