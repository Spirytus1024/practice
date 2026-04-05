using Microsoft.AspNetCore.Mvc.RazorPages;
using MyApp.Models.Astronomy;
using MyApp.Service.Astronomy;

namespace MyApp.Pages;
public class IndexModel : PageModel
{
    private readonly MoonPhaseService _MoonPhaseService;
    private readonly AstronomyService _AstronomyService;
    private readonly SunService _SunService;

    public IndexModel(
        MoonPhaseService moonPhaseService,
        AstronomyService astronomyService,
     SunService sunService)                 // ★追加
    {
        _MoonPhaseService = moonPhaseService;
        _AstronomyService = astronomyService;
        _SunService = sunService;              // ★追加
    }
       
    // Razor Page から参照するプロパティ
    public DateTime UtcNow { get; private set; }
    public DateTime JstNow { get; private set; }

    // 太陽情報
    public SunData? Sun { get; private set; }

    // 月齢情報
    public MoonPhase? MoonPhase { get; private set; }
        
    // 天文暦データ
    public EphemerisData? Ephemeris { get; private set; }
        
    public async Task OnGetAsync()
    {
        // UTC 現在時刻
        UtcNow = DateTime.UtcNow;

        // JST（日本時間）へ変換
        var jstZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        JstNow = TimeZoneInfo.ConvertTime(DateTime.UtcNow, jstZone);

       // 東京駅付近
        double latDeg = 35.681236;
        double lonDeg = 139.767022; 
        
        // 太陽情報を取得
        // JSTの今日
        var jstDate = JstNow.Date;

        // JSTの正午
        var jstNoon = jstDate.AddHours(12);

        // UTCに変換
        var utcForSun = TimeZoneInfo.ConvertTimeToUtc(jstNoon, jstZone);

        // 取得
        Sun = await _SunService.GetSunAsync(latDeg, lonDeg, utcForSun);

        Console.WriteLine(Sun is null
            ? "Sun=null"
            : $"Sun: Sunrise={Sun.Sunrise}, SolarNoon={Sun.SolarNoon}, Sunset={Sun.Sunset}, DayLength={Sun.DayLength}");

        // 月齢情報を取得
        MoonPhase = _MoonPhaseService.GetMoonPhase(DateTime.UtcNow);

        // 天文暦データを取得
        Ephemeris = await _AstronomyService.GetEphemerisDataAsync(DateTime.UtcNow, latDeg, lonDeg); // 東京の緯度経度
        // 緯度経度は適宜変更してください;
    }
}