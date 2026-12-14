using System.Net.Security;
using System.Text.RegularExpressions;

public record Bulgu(string Seviye, string Baslik, string Cozum);

public class Tarayici
{
    private readonly List<Bulgu> _bulgular = new();
    private DateTime? _sertifikaBitis;

    public async Task<List<Bulgu>> TaraAsync(Uri hedef)
    {
        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ServerCertificateCustomValidationCallback = (_, sertifika, _, hata) =>
            {
                _sertifikaBitis = sertifika?.NotAfter;
                return hata == SslPolicyErrors.None; 
            }
        };
        using var istemci = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        istemci.DefaultRequestHeaders.UserAgent.ParseAdd("WebZafiyetTarayici/1.0");

        var adres = hedef;
        var yanit = await istemci.GetAsync(adres);
        CerezKontrol(yanit);

        for (var i = 0; i < 5 && (int)yanit.StatusCode is >= 300 and < 400; i++)
        {
            if (yanit.Headers.Location is not { } konum) break;
            var yeni = new Uri(adres, konum);
            if (yeni.Host != hedef.Host)
            {
                Ekle("Bilgi", $"Başka sunucuya yönlendirme: {yeni.Host}", "Yetkin varsa o adresi ayrıca tara.");
                return _bulgular;
            }
            adres = yeni;
            yanit = await istemci.GetAsync(adres);
            CerezKontrol(yanit);
        }

        BaslikKontrol(yanit, adres);
        SertifikaKontrol();
        await HttpsKontrol(istemci, hedef);
        FormKontrol(await yanit.Content.ReadAsStringAsync());
        return _bulgular;
    }

    private void Ekle(string seviye, string baslik, string cozum) =>
        _bulgular.Add(new Bulgu(seviye, baslik, cozum));

    private void BaslikKontrol(HttpResponseMessage yanit, Uri adres)
    {
        void Gerekli(string ad, string seviye)
        {
            if (!yanit.Headers.Contains(ad))
                Ekle(seviye, $"{ad} başlığı eksik", $"Sunucu yanıtına {ad} ekle.");
        }

        Gerekli("Content-Security-Policy", "Orta");
        Gerekli("X-Content-Type-Options", "Düşük");
        Gerekli("Referrer-Policy", "Düşük");
        if (adres.Scheme == Uri.UriSchemeHttps) Gerekli("Strict-Transport-Security", "Orta");

        var csp = yanit.Headers.TryGetValues("Content-Security-Policy", out var d) ? string.Join(";", d) : "";
        if (!csp.Contains("frame-ancestors")) Gerekli("X-Frame-Options", "Orta");

        var sunucu = yanit.Headers.Server.ToString();
        if (sunucu.Any(char.IsDigit))
            Ekle("Düşük", $"Sunucu sürümü görünüyor: {sunucu}", "Server başlığından sürümü kaldır.");
    }

    private void CerezKontrol(HttpResponseMessage yanit)
    {
        if (!yanit.Headers.TryGetValues("Set-Cookie", out var cerezler)) return;

        foreach (var cerez in cerezler)
        {
            var parcalar = cerez.Split(';', StringSplitOptions.TrimEntries);
            var ad = parcalar[0].Split('=')[0];
            foreach (var bayrak in new[] { "Secure", "HttpOnly", "SameSite" })
                if (!parcalar.Skip(1).Any(p => p.StartsWith(bayrak, StringComparison.OrdinalIgnoreCase)))
                    Ekle("Orta", $"'{ad}' çerezinde {bayrak} yok", $"Çereze {bayrak} özelliğini ekle.");
        }
    }

    private void SertifikaKontrol()
    {
        if (_sertifikaBitis is { } bitis && (bitis - DateTime.Now).TotalDays < 30)
            Ekle("Orta", $"Sertifika {bitis:dd.MM.yyyy} tarihinde bitiyor", "SSL sertifikasını yenile.");
    }

    private async Task HttpsKontrol(HttpClient istemci, Uri hedef)
    {
        if (!hedef.IsDefaultPort) return;
        try
        {
            var yanit = await istemci.GetAsync($"http://{hedef.Host}/");
            if (yanit.Headers.Location?.ToString().StartsWith("https://") != true)
                Ekle("Yüksek", "HTTP, HTTPS'e yönlendirilmiyor", "Tüm HTTP isteklerini HTTPS'e yönlendir.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            
        }
    }

    private void FormKontrol(string html)
    {
        var formlar = Regex.Matches(html, @"<form\b[^>]*>.*?</form>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(2));

        foreach (Match form in formlar)
        {
            var post = Regex.IsMatch(form.Value, @"method\s*=\s*[""']?post", RegexOptions.IgnoreCase);
            var token = Regex.IsMatch(form.Value, "csrf|xsrf|RequestVerificationToken", RegexOptions.IgnoreCase);
            if (post && !token)
                Ekle("Bilgi", "CSRF token'ı görünmeyen POST formu", "Formda CSRF koruması olduğunu elle doğrula.");
        }
    }
}
