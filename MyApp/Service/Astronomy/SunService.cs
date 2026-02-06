using System;
using System.Net.Http;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualBasic;
using MyApp.Models.Astronomy;

namespace MyApp.Service.Astronomy
{
    public class SunService
    {
        private readonly HttpClient _http;

        public SunService(HttpClient http)
        {
            _http = http;
        }

        public async Task<SunData> GetSunAsync(double latDeg, double lonDeg, DateTime? utc = null)
        {
            utc ??= DateTime.UtcNow;

            // 例: SITE_COORD は "lon,lat,alt"（altは0固定でOK）
            var siteCoord = $"{lonDeg.ToString(CultureInfo.InvariantCulture)}," +
                            $"{latDeg.ToString(CultureInfo.InvariantCulture)},0";

            // 1日分だけ取りたいなら start/stop を当日で固定すると良い
            // とりあえず “今の日付(UTC)” の 00:00〜23:59 を例にする
            var baseUtc = utc ?? DateTime.UtcNow;
            var utcDate = baseUtc.Date;
            var start = utcDate.ToString("yyyy-MM-dd 00:00", CultureInfo.InvariantCulture);
            var stop  = utcDate.ToString("yyyy-MM-dd 23:59", CultureInfo.InvariantCulture);

            // Horizons（Observer）で太陽(10)の Rise/Transit/Set を取る
            // ※ QUANTITIES は R/T/S が出るセットを指定
            //   例では 4 を使っているが、環境により 4, 10, 11 等で出方が変わることがある
            //   もし r/t/s が出ない場合はここを調整する

            string url =
                "https://ssd.jpl.nasa.gov/api/horizons.api" +
                "?format=json" +
                "&COMMAND=10" + // 太陽のコマンドID
                "&CENTER='coord@399'" + // 地球中心
                $"&SITE_COORD='{Uri.EscapeDataString(siteCoord)}'" + // 観測地の緯度経度高度
                "&EPHEM_TYPE=OBSERVER" + // 観測者
                "&QUANTITIES='4'" + // 必要な量
                $"&START_TIME='{Uri.EscapeDataString(start)}'" + // 開始時間
                $"&STOP_TIME='{Uri.EscapeDataString(stop)}'" + // 終了時間
                "&STEP_SIZE='1min'"; // ステップサイズ
            
            var response = await _http.GetStringAsync(url);
            Console.WriteLine(response);
            // レスポンスの解析ロジックをここに実装してください
            // 解析後、SunData オブジェクトを作成して返します

            var text = response;

            // $$SOE 〜 $$EOE を切り出す
            var soe = text.IndexOf("$$SOE", StringComparison.Ordinal);
            var eoe = text.IndexOf("$$EOE", StringComparison.Ordinal);
            if (soe < 0 || eoe < 0 || eoe <= soe) return null;

            var body = text.Substring(soe, eoe - soe);

            // CSV_FORMAT=YES だと 1行がカンマ区切りになりやすい
            // r / t / s が “行のどこか” に入るので拾う（末尾に付くことが多い）
            DateTime? rise = null;
            DateTime? transit = null;
            DateTime? set = null;

            // 1列目が "2026-Feb-02 12:09" みたいな形式になることが多い
            // そこだけ抜く（UTCとして扱う）
            var lineRegex = new Regex(@"^\s*(\d{4}-[A-Za-z]{3}-\d{2}\s+\d{2}:\d{2}).*(\br\b|\bt\b|\bs\b)\s*$",
                                  RegexOptions.Compiled);

            foreach (var rawLine in body.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');

                // 空行などスキップ
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("$$SOE")) continue;

                var m = lineRegex.Match(line);
                if (!m.Success) continue;

                var dtStr = m.Groups[1].Value;     // "2026-Feb-02 12:09"
                var marker = m.Groups[2].Value;    // r / t / s

                if (!DateTime.TryParseExact(
                        dtStr,
                        "yyyy-MMM-dd HH:mm",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var persedUtc))
                {
                    continue;
                }

                switch (marker)
                {
                    case "r":
                        rise ??= utc;
                        break;
                    case "t":
                        transit ??= utc;
                        break;
                    case "s":
                        set ??= utc;
                        break;
                }
            }

            var Data = new SunData
            {
                Sunrise = rise,
                SolarNoon = transit,
                Sunset = set,
                DayLength = (rise.HasValue && set.HasValue)
                    ? (set.Value - rise.Value).TotalMilliseconds
                    : (double?)null
            };
            return Data;
        }
    }
}