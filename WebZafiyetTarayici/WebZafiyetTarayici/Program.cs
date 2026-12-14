using System.Text.Encodings.Web;
using System.Text.Json;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var girdi = args.Length > 0 ? args[0] : Sor("Hedef URL (örn. https://localhost:5001): ");
if (!Uri.TryCreate(girdi, UriKind.Absolute, out var hedef) ||
    (hedef.Scheme != Uri.UriSchemeHttp && hedef.Scheme != Uri.UriSchemeHttps))
{
    Console.WriteLine("Geçersiz URL. http:// veya https:// ile başlamalı.");
    return;
}

if (Sor("Bu siteyi taramak için yetkin var mı? (e/h): ").Trim().ToLower() != "e")
    return;

try
{
    var bulgular = await new Tarayici().TaraAsync(hedef);

    foreach (var b in bulgular)
        Console.WriteLine($"[{b.Seviye}] {b.Baslik}\n    Çözüm: {b.Cozum}");
    Console.WriteLine($"\nToplam bulgu: {bulgular.Count}");

    var ayar = new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    var rapor = new { Hedef = hedef.ToString(), Tarih = DateTime.Now, Bulgular = bulgular };
    await File.WriteAllTextAsync("rapor.json", JsonSerializer.Serialize(rapor, ayar));
    Console.WriteLine("Rapor kaydedildi: rapor.json");
}
catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
{
    Console.WriteLine($"Bağlantı kurulamadı: {ex.InnerException?.Message ?? ex.Message}");
}

static string Sor(string soru)
{
    Console.Write(soru);
    return Console.ReadLine() ?? "";
}
